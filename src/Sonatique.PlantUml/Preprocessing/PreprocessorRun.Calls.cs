// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <content>
///     The functions, the procedures and the macros with parameters: their declarations (PlantUML's
///     <c>EaterDeclare*</c>, <c>EaterLegacyDefine*</c>), their calls (<c>EaterFunctionCall</c>, <c>TFunctionImpl</c>), and
///     the built-in functions that need them.
/// </content>
internal sealed partial class PreprocessorRun
{
    /// <summary>The units of a call, on top of those for its lines and parameters.</summary>
    private const long UnitsOfCall = 100;

    /// <summary>The units of a declaration, on top of those for its lines and parameters.</summary>
    private const long UnitsOfDeclaration = 50;

    /// <summary>The units of each argument and each parameter, which takes memory for its name and its value.</summary>
    private const long UnitsOfParameter = 10;

    /// <summary>The units of each line that <c>%retrieve_procedure</c> joins, on top of those for its characters.</summary>
    private const long UnitsOfRetrievedLine = 8;

    /// <summary>The lines of a text that <c>%eval</c> reads, whose places are the line -1.</summary>
    private static readonly SourceLines NoLines = new(string.Empty, string.Empty, new PlantUmlLocation(-1, 0));

    /// <summary>The functions, the procedures and the macros with parameters of the text.</summary>
    private readonly FunctionTable _functions = new();

    /// <summary>The number of calls that run inside each other.</summary>
    private int _calls;

    /// <summary>The number of texts that are replaced inside each other.</summary>
    private int _texts;

    /// <summary>
    ///     What stands before the last call of a procedure, with the place of the call. It goes before the line that is
    ///     drawn next, which blanks may do also when the procedure has none (PlantUML's <c>pendingAdd</c>).
    /// </summary>
    private (string? Text, PlantUmlLocation Location) _pending;

    /// <inheritdoc/>
    public bool IsFunction(string name) => _functions.Named(name).Count > 0 || BuiltInFunctions.IsKnown(name);

    /// <inheritdoc/>
    public PreprocessorValue Call(string name, CallArguments arguments, PlantUmlLocation location) =>
        Call(name, arguments, ReadOnlyDictionary<string, PreprocessorValue>.Empty, location);

    /// <summary>
    ///     Reads a declaration with its lines, and adds the function.
    /// </summary>
    /// <param name="line">
    ///     The line, whose kind is <see cref="LineKind.Function"/>, <see cref="LineKind.Procedure"/>, <see cref="LineKind.Macro"/>
    ///     or <see cref="LineKind.LongMacro"/>.
    /// </param>
    /// <param name="source">The reader that stands at the line; moved to the last line of the body.</param>
    /// <exception cref="PlantUmlException">Thrown when the declaration or its body has a mistake, or there is no end.</exception>
    public void Declare(SourceStatement line, LineReader source)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var function = ReadDeclaration(line);
        Charge(UnitsOfDeclaration + (UnitsOfParameter * function.Parameters.Count), line.Location);
        var body = function.Body.Count == 0 ? ReadBody(function, line, source) : function.Body;
        if (function.Kind == FunctionKind.LongMacro && body is [var only])
        {
            // As in PlantUML it is a text in the line of the call then, with the blanks at its ends
            var text = only.WholeLine;
            var origins = Enumerable.Range(0, text.Length + 1).Select(i => only.OriginOf(i - only.Indent.Length));
            function = function with { Kind = FunctionKind.Macro };
            body = [new SourceStatement(text, [.. origins], only.Lines)];
        }

        _functions.Declare(function with { Body = function.Kind == FunctionKind.Macro ? body : WithoutComments(body) }, line.Location);
    }

    /// <summary>
    ///     Calls a function of the text or a built-in one.
    /// </summary>
    /// <param name="name">The name, for which <see cref="IsFunction"/> is true.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="counted">
    ///     The arguments with a name that count when the function is chosen: all of them in a line, and none in an
    ///     expression, as in PlantUML.
    /// </param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The value.</returns>
    private PreprocessorValue Call(string name, CallArguments arguments, IReadOnlyDictionary<string, PreprocessorValue> counted, PlantUmlLocation location)
    {
        if (_functions.Named(name).Count == 0)
        {
            return BuiltInFunctions.Call(name, arguments, location, units => Charge(units, location), CallWithText);
        }

        var (function, values) = Choose(name, arguments, counted, location);
        return function.GivesLines
            ? throw NoValue(name, location, function.IsMacro)
            : Run(function, values, location) ?? throw SvekSyntax.Error(
                $"'{name}' came to its end without a '!return'", location, "write a '!return' behind the last '!endif' of the function");

        // Those that need the variables, the functions, or the lines of the text
        PreprocessorValue CallWithText(IReadOnlyList<PreprocessorValue> values)
        {
            var first = values[0].ToString();

            // A name is looked for up to nine times, and the text of %eval gets places of its own
            Charge(first.Length, location);
            switch (name)
            {
                case "%variable_exists":
                    return PreprocessorValue.Of(_memory.Get(first) is not null);
                case "%get_variable_value":
                    return _memory.Get(first) ?? PreprocessorValue.Of(string.Empty);
                case "%set_variable_value":
                    _memory.Set(first, values[1], VariableScope.Global);
                    return PreprocessorValue.Of(string.Empty);
                case "%function_exists":
                    return PreprocessorValue.Of(IsFunction(first));
                case "%eval":
                    return Evaluate(first, location);
                case "%call_user_func":
                    return CallByName(first, WithoutFirst(arguments, location), location);
                case "%retrieve_procedure":
                    return Retrieve(first, WithoutFirst(arguments, location), location);
                default:
                    throw NoValue(name, location);
            }
        }
    }

    /// <summary>
    ///     Works out a text as an expression (<c>%eval</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The number that comes out; 0 for a text and for a JSON value, as in PlantUML.</returns>
    private PreprocessorValue Evaluate(string text, PlantUmlLocation location)
    {
        PlantUmlException mistake;
        try
        {
            Enter(ref _calls, location);
            var index = 0;
            return PreprocessorValue.Of(Expressions.Read(new SourceStatement(text, new int[text.Length + 1], NoLines), ref index).Number ?? 0);
        }
        catch (PlantUmlException e) when (e.Line < 0)
        {
            // A mistake in the text itself, and not in the body of a function that it calls
            mistake = e;
        }
        finally
        {
            _calls--;
        }

        // (a throw in the catch keeps the stack of this step, and there can be 200)
        throw new PlantUmlException(mistake.Code, mistake.Reason, location, mistake.Hint, mistake.InnerException);
    }

    /// <summary>
    ///     Calls the function that a value names (<c>%call_user_func</c>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The value.</returns>
    private PreprocessorValue CallByName(string name, CallArguments arguments, PlantUmlLocation location)
    {
        if (!IsFunction(name))
        {
            throw SvekSyntax.Error($"there is no function '{DiagramDetector.Shorten(name)}'", location, "give the name of a function as a text, with its '$' or '%'");
        }

        try
        {
            Enter(ref _calls, location);
            return Call(name, arguments, location);
        }
        finally
        {
            _calls--;
        }
    }

    /// <summary>
    ///     Gets the lines of a procedure as one text (<c>%retrieve_procedure</c>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The lines, with the mark of <c>%newline()</c> between them.</returns>
    private PreprocessorValue Retrieve(string name, CallArguments arguments, PlantUmlLocation location)
    {
        var (count, length) = (_lines.Count, _length);
        var (procedure, values) = ChooseProcedure(name, arguments, location);
        _ = Run(procedure, values, location);
        // (a value of line feeds alone gives a line for each character)
        Charge(UnitsOfRetrievedLine * (_lines.Count - count), location);
        var text = string.Join(LineMarks.Newline, _lines.Skip(count).Select(l => l.WholeLine));
        _lines.RemoveRange(count, _lines.Count - count);
        _length = length;
        return PreprocessorValue.Of(text);
    }

    /// <summary>
    ///     Finds the procedure that a call in a line means, also by <c>%invoke_procedure</c>.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The procedure and the values of its parameters, or null when the name is that of a function.</returns>
    private (PreprocessorFunction Procedure, Dictionary<string, PreprocessorValue> Values)? FindProcedure(string name, CallArguments arguments, PlantUmlLocation location)
    {
        if (name == "%invoke_procedure")
        {
            return ChooseProcedure(name, arguments, location);
        }

        // (as in PlantUML the arguments decide which one it is, when a function and a procedure have one name)
        return _functions.Named(name).Any(f => f.GivesLines) && Choose(name, arguments, arguments.Named, location) is { Function.GivesLines: true } found
            ? found
            : null;
    }

    /// <summary>
    ///     Finds the procedure that a value names.
    /// </summary>
    /// <param name="name">The name, which can be <c>%invoke_procedure</c> again.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The procedure and the values of its parameters.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is that of no procedure.</exception>
    private (PreprocessorFunction Procedure, Dictionary<string, PreprocessorValue> Values) ChooseProcedure(string name, CallArguments arguments, PlantUmlLocation location)
    {
        while (name == "%invoke_procedure")
        {
            BuiltInFunctions.CheckArguments(name, arguments, location);
            (name, arguments) = (arguments.Values[0].ToString(), WithoutFirst(arguments, location));
        }

        return _functions.Named(name).Count > 0 && Choose(name, arguments, ReadOnlyDictionary<string, PreprocessorValue>.Empty, location) is { Function.GivesLines: true } found
            ? found
            : throw SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' is no procedure", location, "give the name of a procedure as a text, with its '$'");
    }

    /// <summary>
    ///     Finds the function that the arguments of a call fit.
    /// </summary>
    /// <param name="name">The name, which the text declares.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="counted">The arguments with a name that count for the choice.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The function and the values of its parameters.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none.</exception>
    private (PreprocessorFunction Function, Dictionary<string, PreprocessorValue> Values) Choose(
        string name, CallArguments arguments, IReadOnlyDictionary<string, PreprocessorValue> counted, PlantUmlLocation location)
    {
        var declared = _functions.Named(name);
        Charge(UnitsOfCall + declared.Sum(f => (UnitsOfParameter * f.Parameters.Count) + (f.NameLength / 8)), location);
        var function = _functions.Find(name, arguments.Values.Count, counted);
        if (function?.Kind == FunctionKind.Macro && arguments.Named.Count > 0)
        {
            // PlantUML leaves them out in silence
            throw SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' takes no argument with a name", location, "write the values alone, in their order");
        }

        if (function?.Bind(arguments) is { } values)
        {
            return (function, values);
        }

        if (function is not null && arguments.Named.Keys.FirstOrDefault(n => function.Parameters.All(p => p.Name != n)) is { } left)
        {
            // PlantUML forgets the argument
            throw SvekSyntax.Error(
                $"'{FormOf(function)}', which the number of the other arguments chooses, has no parameter '{DiagramDetector.Shorten(left)}'",
                location,
                "give all arguments by their places, or take this one out");
        }

        var count = arguments.Values.Count;
        var names = string.Concat(arguments.Named.Keys.Take(3).Select(n => $" and '{DiagramDetector.Shorten(n)}'"));
        throw SvekSyntax.Error(
            string.Create(CultureInfo.InvariantCulture, $"'{name}' is not declared with {count} argument{(count == 1 ? "" : "s")}{names}"),
            location,
            $"write {string.Join(" or ", declared.TakeLast(3).Select(FormOf))}");

        static string FormOf(PreprocessorFunction function) =>
            $"{function.Name}({DiagramDetector.Shorten(string.Join(", ", function.Parameters.Take(9).Select(p => p.Default is null ? p.Name : p.Name + "=...")))})";
    }

    /// <summary>
    ///     Runs the lines of a function or a procedure, or gets the text of a macro, with variables of its own.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="values">The values of its parameters.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The value of the <c>!return</c> or of the macro, or null when the lines came to their end.</returns>
    private PreprocessorValue? Run(PreprocessorFunction function, Dictionary<string, PreprocessorValue> values, PlantUmlLocation location)
    {
        try
        {
            Enter(ref _calls, location);
            Charge(function.Body.Sum(ListReader.UnitsOf), location);
            return function.Kind == FunctionKind.Macro
                ? Expand(function.Body[0], _memory.ForCall(values))
                : Execute(function.Body, _memory.ForCall(values), function.Kind);
        }
        finally
        {
            _calls--;
        }
    }

    /// <summary>
    ///     Gets the text of a macro. A procedure that is called in it adds its lines to the diagram, and the text is empty then.
    /// </summary>
    /// <param name="text">The text as written.</param>
    /// <param name="memory">The variables that it sees, with the parameters.</param>
    /// <returns>The text with the values of its names and calls.</returns>
    private PreprocessorValue Expand(SourceStatement text, PreprocessorMemory memory)
    {
        var outer = _memory;
        _memory = memory;
        try
        {
            return PreprocessorValue.Of(Replace(text, isExpression: false, canAddLines: true), text.Location);
        }
        finally
        {
            _memory = outer;
        }
    }

    /// <summary>
    ///     Adds the lines of a procedure that is called in a line. As in PlantUML the text before the call goes to the first
    ///     line, and that behind it to the last one, without a change.
    /// </summary>
    /// <param name="procedure">The procedure.</param>
    /// <param name="values">The values of its parameters.</param>
    /// <param name="before">The text before the call, with the values of its names.</param>
    /// <param name="behind">The text behind the call.</param>
    /// <param name="location">The place of the call.</param>
    /// <exception cref="PlantUmlException">Thrown when there is no line for such a text: PlantUML loses it, or gives it to a line of others.</exception>
    private void AddLinesOf(PreprocessorFunction procedure, Dictionary<string, PreprocessorValue> values, string before, string behind, PlantUmlLocation location)
    {
        CheckPending();
        _pending = (before, location);
        var count = _lines.Count;
        _ = Run(procedure, values, location);
        CheckPending();
        if (_lines.Count == count)
        {
            _pending = string.IsNullOrWhiteSpace(behind) ? _pending : throw NoLine(behind, location);
            return;
        }

        if (behind.Length == 0)
        {
            return;
        }

        Count(behind.Length);

        // (each of the calls inside each other can write one long line again)
        var last = _lines[^1];
        Charge(last.WholeLength, location);
        var end = last.OriginOf(last.Text.Length);
        var line = new SourceStatement.Builder();
        line.Append(last);
        line.AppendInserted(behind, end);
        _lines[^1] = line.Build(last.Lines, end);

        void CheckPending()
        {
            if (!string.IsNullOrWhiteSpace(_pending.Text))
            {
                throw NoLine(_pending.Text, _pending.Location);
            }
        }

        static PlantUmlException NoLine(string text, PlantUmlLocation location) => SvekSyntax.Error(
            $"the text '{DiagramDetector.Shorten(text.Trim())}' beside the call of a procedure stands on no line",
            location,
            "the first and the last line of the procedure take the text beside its call, so they cannot be missing or be calls themselves; write the call on a line of its own");
    }

    /// <summary>
    ///     Gets the texts beside the call of a macro with several lines. PlantUML takes the one before it as it is written,
    ///     and loses the one behind it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="start">The index of the name of the macro.</param>
    /// <param name="end">The index behind the call.</param>
    /// <returns>The texts.</returns>
    /// <exception cref="PlantUmlException">Thrown when a text stands behind the call.</exception>
    private static (string Before, string Behind) BesideMacro(SourceStatement line, int start, int end)
    {
        var text = line.Text;
        return string.IsNullOrWhiteSpace(text[end..])
            ? (line.Indent + text[..start], string.Empty)
            : throw SvekSyntax.Error(
                $"the text '{DiagramDetector.Shorten(text[end..].Trim())}' cannot stand behind the call of '{DiagramDetector.Shorten(text[start..EndOfName(text, start)])}', which has several lines",
                line.Locate(SkipBlanks(text, end)),
                "write it on a line of its own");
    }

    /// <summary>
    ///     Reads the arguments of a call in a line (PlantUML's <c>EaterFunctionCall</c>).
    /// </summary>
    /// <param name="statement">The line.</param>
    /// <param name="name">The name of the function.</param>
    /// <param name="index">The index of the <c>(</c>; advanced behind the <c>)</c>.</param>
    /// <returns>The arguments.</returns>
    private CallArguments ReadArguments(SourceStatement statement, string name, ref int index)
    {
        var text = statement.Text;
        var declared = _functions.Named(name);
        var (isUnquoted, isMacro) = (declared.Any(f => f.IsUnquoted), declared.Any(f => f.IsMacro));
        var values = new List<PreprocessorValue>();
        var named = new Dictionary<string, PreprocessorValue>(RandomHash<string>.Comparer);
        index = RawLines.SkipBlanks(text, index + 1);
        if (index < text.Length && text[index] == ')')
        {
            index++;
            return new CallArguments(values, named);
        }

        do
        {
            // (a no-break space is a part of an argument without quotes)
            index = RawLines.SkipBlanks(text, index);
            var (start, end) = (index, IsNameStart(text, index) ? EndOfName(text, index + 1) : index);
            var equals = SkipBlanks(text, end);

            // (as in PlantUML an emoji can stand in the name of a variable, but not in that of an argument)
            var isNamed = !isMacro && end > start && equals < text.Length && text[equals] == '=' && !text.AsSpan(start, end - start).ContainsAnyInRange('\uD800', '\uDFFF');
            if (isNamed && equals + 1 < text.Length && text[equals + 1] == '=')
            {
                // The built-in functions have no parameters with names, so there it can only be a comparison
                isNamed = declared.Count == 0 ? false : throw SvekSyntax.Error(
                    $"'{DiagramDetector.Shorten(text[start..end])}' is taken for the name of an argument",
                    statement.Locate(start),
                    "put a comparison in parentheses, and a text in quotes");
            }

            Charge(UnitsOfParameter, statement.Location);
            index = isNamed ? RawLines.SkipBlanks(text, equals + 1) : index;
            var value = isUnquoted ? ReadUnquoted(statement, ref index) : Expressions.ReadArgument(statement, ref index);
            if (!isNamed)
            {
                values.Add(value);
            }
            else if (!named.TryAdd(text[start..end], value))
            {
                throw SvekSyntax.Error($"the argument '{DiagramDetector.Shorten(text[start..end])}' is given twice", statement.Locate(start), "leave one of them out");
            }
        }
        while (text[index++] == ',');

        return new CallArguments(values, named);
    }

    /// <summary>
    ///     Reads an argument of an <c>!unquoted</c> function or a macro: a text in quotes, or all up to the next <c>,</c> or <c>)</c>
    ///     that stands in no parentheses. The names and the calls in it are replaced.
    /// </summary>
    /// <param name="statement">The line.</param>
    /// <param name="index">The index to start at; advanced to the <c>,</c> or the <c>)</c>.</param>
    /// <returns>The text.</returns>
    private PreprocessorValue ReadUnquoted(SourceStatement statement, ref int index)
    {
        var text = statement.Text;
        while (index < text.Length && text[index] <= ' ')
        {
            index++;
        }

        var (start, end) = (index, 0);
        if (index < text.Length && text[index] is '"' or '\'')
        {
            start++;
            end = text.IndexOf(text[index], start);
            if (end < 0)
            {
                throw SvekSyntax.Error("the text is not closed", statement.Locate(index), $"close it with {text[index]}");
            }

            index = RawLines.SkipBlanks(text, end + 1);
            if (index < text.Length && text[index] is not (',' or ')'))
            {
                throw SvekSyntax.Error(
                    $"'{DiagramDetector.Shorten(text[index..])}' cannot follow the text in quotes",
                    statement.Locate(index),
                    "put the whole argument in quotes, or in other ones when it has quotes itself");
            }
        }
        else
        {
            for (var level = 0; index < text.Length && (level > 0 || text[index] is not (',' or ')')); index++)
            {
                level += text[index] switch { '(' => 1, ')' => -1, _ => 0 };
            }

            for (end = index; end > start && text[end - 1] <= ' '; end--)
            {
            }
        }

        return index < text.Length
            ? PreprocessorValue.Of(Replace(statement.Slice(start, end - start), isExpression: false), statement.Locate(start))
            : throw SvekSyntax.Error("the ')' of the call is missing", statement.Locate(index), "close the call with ')'");
    }

    /// <summary>
    ///     Reads the line of a declaration.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The function. Its body is empty, or what stands in the line itself: a <c>!return</c>, or the text of a macro.</returns>
    /// <exception cref="PlantUmlException">Thrown when the line has a mistake.</exception>
    private PreprocessorFunction ReadDeclaration(SourceStatement line)
    {
        var text = line.Text;
        var kind = line.Kind;
        var index = kind is LineKind.Macro or LineKind.LongMacro ? EndOfName(text, 1) : ReadDeclarationWords(text).End;
        var words = CheckWord(line, text[1..index]).Split();
        var name = ReadName(line, ref index);
        index = SkipBlanks(text, index);
        var hasParameters = index < text.Length && text[index] == '(';
        if (!hasParameters && kind != LineKind.LongMacro)
        {
            throw SvekSyntax.Error($"the '(' behind the name '{name}' is missing", line.Locate(index), $"write '{name}()', also without parameters");
        }

        index += hasParameters ? 1 : 0;
        var parameters = new List<FunctionParameter>();
        var names = new HashSet<string>(RandomHash<string>.Comparer);
        while (hasParameters)
        {
            // (as in PlantUML a comma may be missing, and there may be too many)
            while (index < text.Length && (char.IsWhiteSpace(text[index]) || text[index] == ','))
            {
                index++;
            }

            if (index == text.Length)
            {
                throw SvekSyntax.Error("the ')' behind the parameters is missing", line.Locate(index), "close them with ')'");
            }

            if (text[index] == ')')
            {
                index++;
                break;
            }

            var start = index;
            if (!IsNameStart(text, start))
            {
                throw SvekSyntax.Error(
                    $"a parameter cannot begin with '{DiagramDetector.Shorten(text[start..])}'", line.Locate(start), "a parameter is a name, such as $a, or a name with a default, such as $a=1");
            }

            index = EndOfName(text, start + 1);
            var parameter = text[start..index];
            if (!names.Add(parameter))
            {
                throw SvekSyntax.Error($"the parameter '{DiagramDetector.Shorten(parameter)}' stands there twice", line.Locate(start), "give one of them another name");
            }

            // The default is worked out now. An earlier parameter has no value here, so it is only its name
            var equals = SkipBlanks(text, index);
            PreprocessorValue? value = null;
            if (equals < text.Length && text[equals] == '=')
            {
                index = equals + 1;
                value = Expressions.ReadArgument(line, ref index);
            }

            parameters.Add(new FunctionParameter(parameter, value));
        }

        if (kind == LineKind.Macro)
        {
            return new PreprocessorFunction(name, FunctionKind.Macro, parameters, [ValueBehind(line, index)], IsUnquoted: true, IsFinal: false);
        }

        index = SkipBlanks(text, index);
        var rest = text.AsSpan(index);
        var word = kind != LineKind.Function ? 0 : rest.StartsWith("return") ? "return".Length : rest.StartsWith("!return") ? "!return".Length : 0;
        if (word == 0 && rest.Length > 0)
        {
            throw SvekSyntax.Error(
                $"'{DiagramDetector.Shorten(rest.ToString())}' cannot follow the declaration", line.Locate(index), "write the lines of the body below it, or 'return' and a value behind a '!function'");
        }

        SourceStatement[] body = [];
        if (word > 0)
        {
            var value = SkipBlanks(text, index + word);
            var statement = new SourceStatement.Builder();
            statement.AppendInserted("!return ", line.OriginOf(index));
            statement.Append(line.Slice(value, text.Length - value));
            body = [statement.Build(line.Lines, line.OriginOf(text.Length))];
        }

        var functionKind = kind switch
        {
            LineKind.Function => FunctionKind.Return,
            LineKind.Procedure => FunctionKind.Procedure,
            _ => FunctionKind.LongMacro,
        };
        return new PreprocessorFunction(name, functionKind, parameters, body, kind == LineKind.LongMacro || words.Contains("unquoted"), words.Contains("final"));
    }

    /// <summary>
    ///     Reads the lines of a function, a procedure or a macro. Only their kinds are looked at before the call.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="line">The line of its declaration.</param>
    /// <param name="source">The reader that stands at the line; moved to the end of the body.</param>
    /// <returns>The lines.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no end, or a line cannot stand there.</exception>
    private static List<SourceStatement> ReadBody(PreprocessorFunction function, SourceStatement line, LineReader source)
    {
        var isFunction = function.Kind == FunctionKind.Return;
        var (word, end) = function.Kind switch
        {
            FunctionKind.Procedure => ("procedure", "!endprocedure"),
            FunctionKind.LongMacro => ("macro", "!enddefinelong"),
            _ => ("function", "!endfunction"),
        };
        var body = new List<SourceStatement>();
        var hasReturn = false;
        while (true)
        {
            source.Next();
            if (source.Peek() is not { } next)
            {
                throw SvekSyntax.Error($"the {word} '{DiagramDetector.Shorten(function.Name)}' has no '{end}'", line.Location, $"write '{end}' behind its last line");
            }

            switch (next.Kind)
            {
                case LineKind.EndFunction:
                    return !isFunction || hasReturn
                        ? body
                        : throw SvekSyntax.Error($"the function '{function.Name}' has no '!return'", next.Location, "write '!return' and a value, or declare it with '!procedure'");
                case LineKind.Return when function.Kind == FunctionKind.Procedure:
                    throw SvekSyntax.Error("a procedure cannot have a '!return'", next.Location, "declare it with '!function', or take the line out");
                case LineKind.Function when !isFunction:
                    throw SvekSyntax.Error($"a function cannot be declared in a {word}", next.Location, $"declare it before the {word}");
                case LineKind.Return:
                    hasReturn = true;
                    break;
            }

            body.Add(next);
        }
    }

    /// <summary>
    ///     Takes the comments out of a body that its lines still have. PlantUML reads them a second time at each call, so
    ///     that of two comments at one end of a line both are gone.
    /// </summary>
    /// <param name="body">The lines.</param>
    /// <returns>The lines without the comments.</returns>
    /// <exception cref="PlantUmlException">Thrown when such a comment has no end, because the lines behind it would be lost.</exception>
    private static List<SourceStatement> WithoutComments(IReadOnlyList<SourceStatement> body)
    {
        var result = new List<SourceStatement>();
        SourceStatement? open = null;
        foreach (var line in body)
        {
            if (open is null && !line.Text.Contains('\''))
            {
                result.Add(line);
                continue;
            }

            var (inComment, rest) = (open is not null, new SourceStatement.Builder());
            if (!RawLines.ScanComments(line.WholeLine, 0, ref inComment, rest, line))
            {
                result.Add(rest.Length == line.WholeLine.Length ? line : rest.Build(line.Lines, line.OriginOf(line.Text.Length)));
            }

            open = inComment ? open ?? line : null;
        }

        return open is null
            ? result
            : throw SvekSyntax.Error("the comment that starts here with /' has no end", open.Location, "write '/ at the end of the last line of the comment; at another place in that line it is text");
    }

    /// <summary>
    ///     Takes the name out of the arguments of a function such as <c>%call_user_func</c>.
    /// </summary>
    /// <param name="arguments">The arguments, of which there is at least one without a name.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The other ones.</returns>
    private CallArguments WithoutFirst(CallArguments arguments, PlantUmlLocation location)
    {
        Charge(arguments.Values.Count, location);
        return arguments with { Values = [.. arguments.Values.Skip(1)] };
    }

    /// <summary>
    ///     Goes one step deeper. The caller counts the step back, also behind a refusal. On 1 MB of stack there is room for
    ///     all steps of the usual calls. As long as the code is not optimized there are fewer when each step needs much, such
    ///     as a call in an <c>!if</c> inside a JSON value.
    /// </summary>
    /// <param name="depth">The number of steps.</param>
    /// <param name="location">The place of the call.</param>
    /// <exception cref="PlantUmlException">Thrown when there are too many, or the stack is too short for one more.</exception>
    private static void Enter(ref int depth, PlantUmlLocation location)
    {
        depth++;
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                "the calls inside each other need more stack than the thread has",
                location,
                "put fewer calls inside each other, or draw on a thread with a larger stack");
        }

        if (depth > PlantUmlLimits.MaxCallDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"more than {PlantUmlLimits.MaxCallDepth} calls stand inside each other"),
                location,
                "check that a function or a procedure that calls itself comes to an end");
        }
    }

    /// <summary>
    ///     Creates the error of a procedure that is called where a value must stand.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="location">The place of the call.</param>
    /// <param name="isMacro">Whether it is a macro.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException NoValue(string name, PlantUmlLocation location, bool isMacro = false) =>
        SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' is {(isMacro ? "a macro of several lines" : "a procedure")}, which gives lines and no value", location, "call it in a line of the diagram, or get its lines as a text with %retrieve_procedure()");
}
