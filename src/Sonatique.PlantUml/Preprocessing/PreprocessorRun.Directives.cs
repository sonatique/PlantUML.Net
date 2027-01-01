// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     What a line is for the preprocessor (PlantUML's <c>TLineType</c>).
/// </summary>
internal enum LineKind
{
    /// <summary>A line of the diagram.</summary>
    Plain,

    /// <summary><c>!$name = value</c>.</summary>
    Assignment,

    /// <summary><c>!define NAME value</c>.</summary>
    Define,

    /// <summary><c>!undef</c>.</summary>
    Undef,

    /// <summary><c>!assert</c>.</summary>
    Assert,

    /// <summary><c>!log</c>.</summary>
    Log,

    /// <summary><c>!dump_memory</c>.</summary>
    DumpMemory,

    /// <summary><c>!option</c>.</summary>
    Option,

    /// <summary><c>!startsub</c>.</summary>
    StartPart,

    /// <summary><c>!endsub</c>.</summary>
    EndPart,

    /// <summary><c>!include</c>, <c>!include_once</c>, <c>!include_many</c> or <c>!includeurl</c>.</summary>
    Include,

    /// <summary><c>!includesub</c>.</summary>
    IncludePart,

    /// <summary><c>!if</c>, <c>!ifdef</c> or <c>!ifndef</c>.</summary>
    If,

    /// <summary><c>!elseif</c>.</summary>
    ElseIf,

    /// <summary><c>!else</c>.</summary>
    Else,

    /// <summary><c>!endif</c>.</summary>
    EndIf,

    /// <summary><c>!while</c>.</summary>
    While,

    /// <summary><c>!endwhile</c>.</summary>
    EndWhile,

    /// <summary><c>!foreach</c>.</summary>
    Foreach,

    /// <summary><c>!endfor</c>.</summary>
    EndFor,

    /// <summary><c>!function</c>, also behind <c>!unquoted</c> and <c>!final</c>.</summary>
    Function,

    /// <summary><c>!procedure</c>, in the same way.</summary>
    Procedure,

    /// <summary><c>!define NAME(a) text</c>.</summary>
    Macro,

    /// <summary><c>!definelong NAME(a)</c>.</summary>
    LongMacro,

    /// <summary><c>!endfunction</c>, <c>!endprocedure</c> or <c>!enddefinelong</c>: each of them ends every kind of body.</summary>
    EndFunction,

    /// <summary><c>!return</c>.</summary>
    Return,

    /// <summary>A directive of PlantUML that is not supported.</summary>
    Unsupported,
}

/// <content>
///     The directives of one line, and the assignments (PlantUML's <c>Eater*</c>).
/// </content>
internal sealed partial class PreprocessorRun
{
    /// <summary>The units of a name in an <c>!ifdef</c>, on top of one for each character.</summary>
    private const long UnitsOfName = 10;

    /// <summary>The length of the last value that <c>!define</c> gave to each name, so that a loop does not count one again.</summary>
    private readonly Dictionary<string, int> _definedLengths = new(RandomHash<string>.Comparer);

    /// <summary>The sum of <see cref="_definedLengths"/>.</summary>
    private long _defined;

    /// <summary>
    ///     Decides what a line is. A word behind a <c>!</c> that PlantUML does not know makes no directive.
    /// </summary>
    /// <param name="text">The line, trimmed.</param>
    /// <returns>The kind. Large and small letters are one here, as in PlantUML, which then refuses the large ones.</returns>
    public static LineKind KindOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length < 2 || text[0] != '!')
        {
            return LineKind.Plain;
        }

        if (ReadAssignment(text) is not null)
        {
            return LineKind.Assignment;
        }

        var end = EndOfName(text, 1);
        switch (text[1..end].ToLowerInvariant())
        {
            case "define" when StartsName(text, end, canHaveDollar: false):
                var name = EndOfName(text, SkipBlanks(text, end));
                return name < text.Length && text[name] == '(' ? LineKind.Macro : LineKind.Define;
            case "definelong" when StartsName(text, end, canHaveDollar: false):
                return LineKind.LongMacro;
            case "undef":
                return LineKind.Undef;
            case "assert":
                return LineKind.Assert;
            case "log":
                return LineKind.Log;
            case "dump_memory":
                return LineKind.DumpMemory;
            case "option":
                return LineKind.Option;
            case "startsub":
                return LineKind.StartPart;
            case "endsub":
                return LineKind.EndPart;
            case "include" or "include_once" or "include_many" or "includeurl":
                return LineKind.Include;
            case "includesub":
                return LineKind.IncludePart;
            case "if" or "ifdef" or "ifndef":
                return LineKind.If;
            case "elseif":
                return LineKind.ElseIf;
            case "else":
                return LineKind.Else;
            case "endif":
                return LineKind.EndIf;
            case "while":
                return LineKind.While;
            case "endwhile":
                return LineKind.EndWhile;
            case "foreach":
                return LineKind.Foreach;
            case "endfor":
                return LineKind.EndFor;
            case "return":
                return LineKind.Return;
            case "endfunction" or "endprocedure" or "enddefinelong":
            case "end" when text[SkipBlanks(text, end)..EndOfName(text, SkipBlanks(text, end))].ToLowerInvariant() is "function" or "procedure" or "definelong":
                return LineKind.EndFunction;
            case "function" or "procedure" or "unquoted" or "final":
                return ReadDeclarationWords(text).Kind;
            case "theme" or "includedef" or "import":
                return LineKind.Unsupported;
            default:
                return LineKind.Plain;
        }
    }

    /// <summary>
    ///     Carries out an assignment (PlantUML's <c>EaterAffectation</c>).
    /// </summary>
    /// <param name="line">The line, whose kind is <see cref="LineKind.Assignment"/>.</param>
    /// <param name="source">The reader that stands at the line. A JSON value over several lines moves it to its last line.</param>
    /// <exception cref="PlantUmlException">Thrown when the value has a mistake or is too large, or the variable cannot be local here.</exception>
    public void Assign(SourceStatement line, LineReader source)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var (place, scope, isConditional, index) = ReadAssignment(line.Text) ?? throw new ArgumentException("The line is no assignment.", nameof(line));
        var name = line.Text[place];
        var end = EndOfName(name, name[0] == '$' ? 1 : 0);
        if (end < name.Length)
        {
            throw SvekSyntax.Error($"'{name[end]}' cannot stand in a name", line.Locate(place.Start.Value + end), "a name has letters, digits, and '_'");
        }

        if (isConditional && _memory.Get(name) is not null)
        {
            return;
        }

        PreprocessorValue value;
        var rest = line.Text.AsSpan(index);
        if (rest is ['+', ..] or ['-', not (>= '0' and <= '9'), ..] && double.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            // PlantUML breaks at +5 and -.5. They are texts, as every number is that is not whole
            value = PreprocessorValue.Of(rest.ToString());
        }
        else
        {
            var statement = rest is ['{' or '[', ..] ? JoinJson(line, index, source) : line;
            value = Expressions.Read(statement, ref index);
        }

        Set(name, () => value, scope, line.Location);
    }

    /// <summary>
    ///     Works out the condition of an <c>!if</c>, <c>!ifdef</c>, <c>!ifndef</c>, <c>!elseif</c> or <c>!while</c>
    ///     (PlantUML's <c>EaterIf</c>, <c>EaterIfdef</c>, <c>EaterIfndef</c>, <c>EaterElseIf</c>, <c>EaterWhile</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>Whether it holds.</returns>
    /// <exception cref="PlantUmlException">Thrown when it has a mistake.</exception>
    public bool Holds(SourceStatement line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var word = CheckWord(line);
        var index = 1 + word.Length;
        return word switch
        {
            "ifdef" => DefinedNames.Read(line, index, IsDefined),

            // (as in PlantUML, words behind the name are passed over)
            "ifndef" => !IsDefined(ReadName(line, ref index)),
            _ => Expressions.Read(line, ref index).IsTrue,
        };

        bool IsDefined(string name)
        {
            // Both spellings of the name are looked for
            Charge(UnitsOfName + name.Length, line.Location);
            return _memory.Get(name) is not null || IsFunction(name);
        }
    }

    /// <summary>
    ///     Reads <c>!foreach $name in value</c> (PlantUML's <c>EaterForeach</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The name, and the list or the object; null for a text or a number, which gives no turn.</returns>
    /// <exception cref="PlantUmlException">Thrown when the line has a mistake, or a JSON value is neither of the two.</exception>
    public (string Name, JsonValue? Value) ReadForeach(SourceStatement line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var index = 1 + CheckWord(line).Length;
        var name = ReadName(line, ref index);
        index = SkipBlanks(line.Text, index);
        if (string.CompareOrdinal(line.Text, index, "in", 0, 2) != 0)
        {
            throw SvekSyntax.Error("the '!foreach' has no 'in' behind its name", line.Locate(index), "write '!foreach $item in $list'");
        }

        index = SkipBlanks(line.Text, index + 2);
        var start = index;
        var value = Expressions.Read(line, ref index);
        return value.Json is not JsonScalar
            ? (name, value.Json)
            : throw SvekSyntax.Error($"'{DiagramDetector.Shorten(value.ToString())}' is no list and no object", line.Locate(start), "write '!foreach $item in $list'");
    }

    /// <summary>
    ///     Refuses an <c>!if</c> without an end when its open branch does not run, because everything behind it is lost.
    ///     When the branch runs, nothing is.
    /// </summary>
    /// <exception cref="PlantUmlException">Thrown at the first one of those that are open.</exception>
    public void CheckConditions()
    {
        if (_memory.Conditions.LastOrDefault(c => !c.IsRunning) is { } condition)
        {
            throw NotClosed(condition.Line, "endif");
        }
    }

    /// <summary>
    ///     Creates the error of a line that goes on with a block, or ends it, when none is open.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="start">The word that starts such a block.</param>
    /// <returns>The error.</returns>
    public static PlantUmlException NotOpen(SourceStatement line, string start) =>
        SvekSyntax.Error($"no '!{start}' is open for this '!{WordOf(line)}'", line.Location, $"write '!{start}' before it, or take the line out");

    /// <summary>
    ///     Creates the error of a block without an end.
    /// </summary>
    /// <param name="line">Its first line.</param>
    /// <param name="end">The word that ends it.</param>
    /// <returns>The error.</returns>
    public static PlantUmlException NotClosed(SourceStatement line, string end) =>
        SvekSyntax.Error($"the '!{WordOf(line)}' has no '!{end}'", line.Location, $"write '!{end}' behind the last line of the block; one in a branch that does not run is not seen");

    /// <summary>
    ///     Reads the parts of an assignment.
    /// </summary>
    /// <param name="text">The line, trimmed.</param>
    /// <returns>
    ///     Where the name is, the word before it, whether only a new name gets the value (<c>?=</c>), and the index of the value; or
    ///     null when the line is no assignment.
    /// </returns>
    private static (Range Name, VariableScope Scope, bool IsConditional, int Value)? ReadAssignment(string text)
    {
        var start = SkipBlanks(text, 1);
        var end = EndOfVariable(text, start);
        var word = text.AsSpan(start, end - start);
        var scope = word.Equals("local", StringComparison.OrdinalIgnoreCase) ? VariableScope.Local
            : word.Equals("global", StringComparison.OrdinalIgnoreCase) ? VariableScope.Global
            : VariableScope.None;
        var next = SkipBlanks(text, end);
        if (scope != VariableScope.None && next < text.Length && EndOfVariable(text, next) is var second && second > next)
        {
            (start, end, next) = (next, second, SkipBlanks(text, second));
        }
        else
        {
            // A variable can have the name local
            scope = VariableScope.None;
        }

        var isConditional = next < text.Length && text[next] == '?';
        next += isConditional ? 1 : 0;
        return end > start && next < text.Length && text[next] == '=' ? (start..end, scope, isConditional, SkipBlanks(text, next + 1)) : null;
    }

    /// <summary>
    ///     Finds the end of what stands where a directive has a name. As in PlantUML, a <c>-</c> and the characters from
    ///     U+D800 on count here, so that <c>!$a-b = 1</c> is an assignment with a mistake, and not a line of the diagram.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index to start at, where a <c>$</c> may stand.</param>
    /// <returns>The index behind the name, or <paramref name="start"/> when none starts there.</returns>
    private static int EndOfVariable(string text, int start)
    {
        var first = start < text.Length && text[start] == '$' ? start + 1 : start;
        var end = first;
        while (end < text.Length && (IsNamePart(text[end]) || text[end] is '-' or >= '\uD800') && !(end == first && char.IsAsciiDigit(text[end])))
        {
            end++;
        }

        return end > first ? end : start;
    }

    /// <summary>
    ///     Checks whether a name can start at a character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the character.</param>
    /// <returns>True for a <c>$</c> and for a part of a name that is no digit.</returns>
    private static bool IsNameStart(string text, int index) =>
        index < text.Length && (text[index] == '$' || (IsNamePart(text[index]) && !char.IsAsciiDigit(text[index])));

    /// <summary>
    ///     Checks whether a name stands behind the word of a directive, with a blank between them.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="index">The index behind the word.</param>
    /// <param name="canHaveDollar">Whether the name may start with <c>$</c>.</param>
    /// <returns>True when one does.</returns>
    private static bool StartsName(string text, int index, bool canHaveDollar)
    {
        var start = SkipBlanks(text, index);
        return start > index && EndOfVariable(text, start) > start && (canHaveDollar || text[start] != '$');
    }

    /// <summary>
    ///     Reads the words before the name in a declaration: <c>unquoted</c> and <c>final</c>, then <c>function</c> or
    ///     <c>procedure</c>.
    /// </summary>
    /// <param name="text">The line, which starts with <c>!</c>.</param>
    /// <returns>The kind, and the index behind the last word; <see cref="LineKind.Plain"/> when no name follows.</returns>
    private static (LineKind Kind, int End) ReadDeclarationWords(string text)
    {
        for (var start = 1; ;)
        {
            var end = EndOfName(text, start);
            switch (text[start..end].ToLowerInvariant())
            {
                case "function" when StartsName(text, end, canHaveDollar: true):
                    return (LineKind.Function, end);
                case "procedure" when StartsName(text, end, canHaveDollar: true):
                    return (LineKind.Procedure, end);
                case "unquoted" or "final" when end < text.Length && char.IsWhiteSpace(text[end]):
                    start = end + 1;
                    break;
                default:
                    return (LineKind.Plain, 0);
            }
        }
    }

    /// <summary>
    ///     Carries out a line that is no assignment.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The value of a <c>!return</c>, or null.</returns>
    private PreprocessorValue? Execute(SourceStatement line)
    {
        var kind = line.Kind;
        if (kind is LineKind.Define or LineKind.Undef or LineKind.Assert or LineKind.Log or LineKind.DumpMemory or LineKind.Option or LineKind.Return)
        {
            _ = CheckWord(line);
        }

        switch (kind)
        {
            case LineKind.Plain:
                AddPlain(line);
                break;
            case LineKind.Define:
                Define(line);
                break;
            case LineKind.Undef:
                var start = SkipBlanks(line.Text, "!undef".Length);
                CheckName(line, start);
                _ = _memory.Remove(line.Text[start..EndOfName(line.Text, start + 1)]);
                break;
            case LineKind.Assert:
                Assert(line);
                break;
            case LineKind.Log:
                // Nobody reads the log of a drawing, but a mistake in it is one
                _ = Replace(line.Slice("!log".Length, line.Text.Length - "!log".Length), isExpression: false);
                break;
            case LineKind.Option:
                // The options are a language, a style by hand, and texts beside the drawing: none of them changes ours
                CheckName(line, SkipBlanks(line.Text, "!option".Length));
                break;
            case LineKind.DumpMemory:
                break;
            case LineKind.EndPart:
                throw NotOpen(line, "startsub");
            case LineKind.Include:
                Include(line);
                break;
            case LineKind.IncludePart:
                IncludePart(line);
                break;
            case LineKind.EndFunction:
                // (as in PlantUML an end alone is passed over, such as one behind a function on one line)
                break;
            case LineKind.Return when _kind == FunctionKind.Return:
                var index = "!return".Length;
                return Expressions.Read(line, ref index);
            case LineKind.Return:
                throw SvekSyntax.Error("a '!return' stands only in a function", line.Location, "take the line out, or declare a function around it");
            default:
                throw NotSupported(line);
        }

        return null;
    }

    /// <summary>
    ///     Applies <c>!define NAME [value]</c>. The names in the value are replaced now (PlantUML's <c>EaterAffectationDefine</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <exception cref="PlantUmlException">Thrown when the value has a mistake, or the values are longer than the limit allows.</exception>
    private void Define(SourceStatement line)
    {
        var text = line.Text;
        var start = SkipBlanks(text, "!define".Length);
        CheckName(line, start);
        var end = EndOfName(text, start);
        var name = text[start..end];
        var written = ValueBehind(line, end);
        var result = new SourceStatement.Builder();
        var value = Replace(written, result, _ => TooLong(), isExpression: false) == true ? result.ToString() : written.Text;

        // (macros that double the one before would fill the memory)
        _defined += value.Length - _definedLengths.GetValueOrDefault(name);
        _definedLengths[name] = value.Length;
        if (_defined > limits.MaxTextSize)
        {
            throw TooLong();
        }

        Set(name, () => PreprocessorValue.Of(value), VariableScope.Global, written.Location);

        PlantUmlException TooLong() => new(
            PlantUmlDiagnosticCodes.LimitExceeded,
            string.Create(CultureInfo.InvariantCulture, $"the values of the '!define' lines are together longer than the limit of {limits.MaxTextSize} characters"),
            written.Location);
    }

    /// <summary>
    ///     Gets the value of a <c>!define</c>, without the blanks before it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The index behind the name or the parameters.</param>
    /// <returns>The value as written.</returns>
    private static SourceStatement ValueBehind(SourceStatement line, int index)
    {
        // (as in PlantUML, a no-break space is a part of the value)
        while (index < line.Text.Length && char.IsWhiteSpace(line.Text[index]) && line.Text[index] is not ('\u00a0' or '\u2007' or '\u202f'))
        {
            index++;
        }

        return line.Slice(index, line.Text.Length - index);
    }

    /// <summary>
    ///     Checks <c>!assert condition [: message]</c> (PlantUML's <c>EaterAssert</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <exception cref="PlantUmlException">Thrown when the condition does not hold, or one of the two has a mistake.</exception>
    private void Assert(SourceStatement line)
    {
        var index = "!assert".Length;
        if (Expressions.ReadToColon(line, ref index).IsTrue)
        {
            return;
        }

        var message = string.Empty;
        if (index < line.Text.Length)
        {
            index++;
            message = $": {DiagramDetector.Shorten(Expressions.Read(line, ref index).ToString())}";
        }

        throw SvekSyntax.Error($"the '!assert' does not hold{message}", line.Location, "change the values that it looks at, or take the line out");
    }

    /// <summary>
    ///     Gets the word of a directive, which must have small letters.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The word without its <c>!</c>.</returns>
    /// <exception cref="PlantUmlException">Thrown when it has large ones.</exception>
    private static string CheckWord(SourceStatement line) => CheckWord(line, WordOf(line));

    /// <summary>
    ///     Refuses large letters in the words of a directive.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="word">The words without the <c>!</c>.</param>
    /// <returns>The words.</returns>
    /// <exception cref="PlantUmlException">Thrown when they have large letters.</exception>
    private static string CheckWord(SourceStatement line, string word)
    {
        return word.Any(char.IsUpper)
            ? throw SvekSyntax.Error($"'!{word}' is not written in small letters", line.Location, $"write '!{word.ToLowerInvariant()}'")
            : word;
    }

    /// <summary>
    ///     Reads the name behind the word of a directive.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The index behind the word; advanced behind the name.</param>
    /// <returns>The name.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none.</exception>
    private static string ReadName(SourceStatement line, ref int index)
    {
        var start = SkipBlanks(line.Text, index);
        CheckName(line, start);
        index = EndOfName(line.Text, start + 1);
        return line.Text[start..index];
    }

    /// <summary>
    ///     Refuses a directive without a name.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The index where the name must start.</param>
    /// <exception cref="PlantUmlException">Thrown when no name can start there.</exception>
    private static void CheckName(SourceStatement line, int index)
    {
        if (!IsNameStart(line.Text, index))
        {
            throw SvekSyntax.Error($"the '!{WordOf(line)}' has no name", line.Locate(index), "a name starts with '$', a letter, or '_'");
        }
    }

    /// <summary>
    ///     Gives a variable a value.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">Creates the value.</param>
    /// <param name="scope">Where the variable belongs.</param>
    /// <param name="location">The place that a refusal gets.</param>
    public void Set(string name, Func<PreprocessorValue> value, VariableScope scope, PlantUmlLocation location)
    {
        try
        {
            _memory.Set(name, value(), scope);
        }
        catch (PlantUmlException e) when (e.Line == 0)
        {
            throw new PlantUmlException(e.Code, e.Reason, location, e.Hint, e.InnerException);
        }
    }

    /// <summary>
    ///     Joins a line with those after it that belong to its JSON value, up to the bracket that closes the value. As in
    ///     PlantUML, nothing stands between two lines, so a word may go on in the next one.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="start">The index of the value.</param>
    /// <param name="source">The reader that stands at the line; moved to the last one.</param>
    /// <returns>The joined line. Without a closing bracket it has all lines, and the reading of the value finds the mistake.</returns>
    /// <exception cref="PlantUmlException">Thrown at an empty line, where PlantUML gives up too, and when a limit is reached.</exception>
    private SourceStatement JoinJson(SourceStatement line, int start, LineReader source)
    {
        var (depth, isText, isEscape) = (0, false, false);
        Follow(line.Text.AsSpan(start));
        if (depth <= 0)
        {
            return line;
        }

        var joined = new SourceStatement.Builder();
        var last = line;
        var length = line.WholeLength;
        var longest = (long)limits.MaxTextSize * Preprocessor.SourceLengthFactor;
        var depths = (_calls, _texts);
        joined.Append(line);
        while (depth > 0)
        {
            SourceStatement? next;
            try
            {
                source.Next();
                next = source.Peek();
                Charge(1 + (next?.WholeLength ?? 0), line.Location);
                if (length > longest)
                {
                    // (only a loop brings more characters than the whole text has)
                    throw new PlantUmlException(
                        PlantUmlDiagnosticCodes.LimitExceeded,
                        string.Create(CultureInfo.InvariantCulture, $"its lines are longer than the limit of {longest} characters before preprocessing"),
                        default);
                }
            }
            catch (PlantUmlException e) when (e.Code == PlantUmlDiagnosticCodes.LimitExceeded && (_calls, _texts) == depths)
            {
                // An open value takes the lines of the loops behind it, also those that end them. (A limit in a function that a
                // condition calls is not meant: the filter runs before the calls are counted back.)
                throw StillOpen(e, line.Locate(start));
            }

            if (next is null)
            {
                break;
            }

            if (next.Text.Length == 0)
            {
                throw SvekSyntax.Error("an empty line stands in a JSON value", next.Location, "take the empty line out");
            }

            last = next;
            length += next.WholeLength;
            joined.Append(next);
            Follow(next.Text);
        }

        return joined.Build(line.Lines, last.OriginOf(last.Text.Length));

        static PlantUmlException StillOpen(PlantUmlException e, PlantUmlLocation location) => new(
            e.Code,
            $"the JSON value that starts here is still open, and {e.Reason}{(e.Line > 0 ? $" ({e.Location.NameFor(location)})" : null)}",
            location,
            "close each '{' and '[' of the value, or check the loops in it and around it");

        void Follow(ReadOnlySpan<char> text)
        {
            foreach (var c in text)
            {
                (isText, isEscape) = (isEscape || c != '"' ? isText : !isText, isText && !isEscape && c == '\\');
                depth += isText ? 0 : c switch { '{' or '[' => 1, '}' or ']' => -1, _ => 0 };
            }
        }
    }

    /// <summary>
    ///     Gets the word of a directive as it is written.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The word without its <c>!</c>.</returns>
    private static string WordOf(SourceStatement line) => line.Text[1..EndOfName(line.Text, 1)];

    /// <summary>
    ///     Creates the error of a directive that is not supported, or not without files.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The error.</returns>
    private PlantUmlException NotSupported(SourceStatement line)
    {
        var word = WordOf(line).ToLowerInvariant();
        return word == "theme"
            ? new PlantUmlException(
                PlantUmlDiagnosticCodes.ThemeUnsupported,
                "'!theme' is not supported",
                line.Location,
                "remove '!theme' and set the look with 'skinparam' statements")
            : new PlantUmlException(
                PlantUmlDiagnosticCodes.IncludeUnsupported,
                _files.CanRead ? $"'!{word}' is not supported" : $"'!{word}' is refused: a diagram reads no file",
                line.Location,
                "copy what the file holds into the diagram");
    }
}
