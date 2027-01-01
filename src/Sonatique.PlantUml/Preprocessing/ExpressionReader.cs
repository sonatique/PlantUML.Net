// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The names that an expression may use (PlantUML's <c>Knowledge</c>).
/// </summary>
internal interface IExpressionNames
{
    /// <summary>
    ///     Gets the value of a variable or of a macro without parameters.
    /// </summary>
    /// <param name="name">The name as written. <c>$x</c> and <c>x</c> are one variable, whatever its first assignment wrote.</param>
    /// <returns>The value, or null when there is no such name.</returns>
    PreprocessorValue? Variable(string name);

    /// <summary>
    ///     Replaces the names in a text as in a line of the diagram, where a name counts only as its first assignment
    ///     wrote it. An expression asks for this in a word with a full stop or a bracket, as in <c>lib.$version</c>. The
    ///     method charges its work while it builds the text, and stops at <see cref="PlantUmlLimits.MaxTextSize"/>: a
    ///     word may hold the name of a long value many times. Other than in a line, a full stop behind a JSON value needs a
    ///     key behind it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with the values.</returns>
    /// <exception cref="PlantUmlException">Thrown when a path behind a name leads nowhere, or the text gets too long.</exception>
    string ReplaceInExpression(SourceStatement text);

    /// <summary>
    ///     Checks whether there is a function.
    /// </summary>
    /// <param name="name">The name as written, with <c>$</c> or <c>%</c>.</param>
    /// <returns>True for a function of the text and for a built-in one, whatever arguments it takes.</returns>
    bool IsFunction(string name);

    /// <summary>
    ///     Calls a function.
    /// </summary>
    /// <param name="name">The name, for which <see cref="IsFunction"/> is true.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="PlantUmlException">Thrown when the arguments do not fit, or the function fails.</exception>
    PreprocessorValue Call(string name, CallArguments arguments, PlantUmlLocation location);

    /// <summary>
    ///     Charges work to the budget of the call.
    /// </summary>
    /// <param name="units">The units.</param>
    /// <param name="location">The place that is worked on.</param>
    /// <exception cref="PlantUmlException">Thrown when the budget is used up.</exception>
    void Charge(long units, PlantUmlLocation location);
}

/// <summary>
///     The arguments of a call.
/// </summary>
/// <param name="Values">The arguments without a name, in order.</param>
/// <param name="Named">The arguments <c>name = value</c>.</param>
internal sealed record CallArguments(IReadOnlyList<PreprocessorValue> Values, IReadOnlyDictionary<string, PreprocessorValue> Named);

/// <summary>
///     Reads and works out the expressions of the preprocessor (PlantUML's <c>tim.expression</c>).
/// </summary>
/// <remarks>
///     <para>
///         As in PlantUML, the whole expression is read first, with the values of its variables, and is worked out
///         afterwards from left to right: a function that changes a variable does not change the rest of its expression.
///         Both sides of <c>&amp;&amp;</c> and <c>||</c> are worked out. Nothing here is recursive, but for the calls.
///     </para>
///     <para>
///         PlantUML gives the last value of <c>5 6</c> and loses the first one. Here two values without a sign between
///         them are refused, and a word that begins with a digit (<c>1.5</c>) is one text. An argument
///         <c>name = value</c> followed by a call, <c>=</c> followed by a comparison, and a name that is given twice are
///         refused too, because PlantUML mixes up their values.
///     </para>
/// </remarks>
/// <param name="names">The names.</param>
internal sealed class ExpressionReader(IExpressionNames names)
{
    /// <summary>What to write, for something that cannot stand in an expression.</summary>
    private const string Signs = "put a text in quotes; the signs are + - * / == != < <= > >= && ||";

    /// <summary>The units for a value or a sign, which takes about 100 bytes until the expression ends.</summary>
    private const long UnitsOfStep = 10;

    /// <summary>The units for a word with a path: a text that looks like JSON and is none costs an exception, about 5 microseconds.</summary>
    private const long UnitsOfPath = 150;

    /// <summary>
    ///     A sign, or a bracket or a call that is open.
    /// </summary>
    private enum Sign
    {
        /// <summary>No sign.</summary>
        None,

        /// <summary>An opening parenthesis.</summary>
        Group,

        /// <summary>A function and its opening parenthesis.</summary>
        Call,

        /// <summary><c>||</c>.</summary>
        Or,

        /// <summary><c>&amp;&amp;</c>.</summary>
        And,

        /// <summary><c>=</c> behind the name of an argument.</summary>
        Name,

        /// <summary><c>==</c>.</summary>
        Equal,

        /// <summary><c>!=</c>.</summary>
        NotEqual,

        /// <summary><c>&lt;</c>.</summary>
        Less,

        /// <summary><c>&lt;=</c>.</summary>
        LessOrEqual,

        /// <summary><c>&gt;</c>.</summary>
        Greater,

        /// <summary><c>&gt;=</c>.</summary>
        GreaterOrEqual,

        /// <summary><c>+</c>.</summary>
        Plus,

        /// <summary><c>-</c> between two values.</summary>
        Minus,

        /// <summary><c>*</c>.</summary>
        Times,

        /// <summary><c>/</c>.</summary>
        Divide,
    }

    /// <summary>
    ///     What ends an expression.
    /// </summary>
    private enum End
    {
        /// <summary>The end of the statement.</summary>
        Statement,

        /// <summary>The comma or the parenthesis behind an argument.</summary>
        Argument,

        /// <summary>A colon, or the end of the statement.</summary>
        Colon,
    }

    /// <summary>
    ///     Reads the expression that fills the rest of a statement. One that begins with <c>{</c> or <c>[</c> is a JSON
    ///     value.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">
    ///     The index to start at; advanced to the end. After a refusal of a JSON value it is the index of the character
    ///     that is wrong, which is the end when the value may go on in the next line.
    /// </param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown at the character that is wrong, or where a value is too large.</exception>
    public PreprocessorValue Read(SourceStatement statement, ref int index) => Read(statement, ref index, End.Statement);

    /// <summary>
    ///     Reads one argument of a call, up to the <c>,</c> or the <c>)</c> behind it.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index to start at; advanced to the <c>,</c> or the <c>)</c>.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown at the character that is wrong, or where a value is too large.</exception>
    public PreprocessorValue ReadArgument(SourceStatement statement, ref int index) => Read(statement, ref index, End.Argument);

    /// <summary>
    ///     Reads the condition of an <c>!assert</c>, up to the <c>:</c> before its message or to the end. As in PlantUML, a
    ///     colon that touches the word before it does not end it.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index to start at; advanced to the <c>:</c> or to the end.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown at the character that is wrong, or where a value is too large.</exception>
    public PreprocessorValue ReadToColon(SourceStatement statement, ref int index) => Read(statement, ref index, End.Colon);

    /// <summary>
    ///     Reads an expression.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index to start at; advanced to the end of the expression.</param>
    /// <param name="end">What ends it.</param>
    /// <returns>The value.</returns>
    private PreprocessorValue Read(SourceStatement statement, ref int index, End end)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var expression = new Expression(names, statement, index, end);
        try
        {
            return expression.Read();
        }
        catch (PlantUmlException e) when (e.Line == 0)
        {
            // A value that is too large does not know its place
            throw new PlantUmlException(e.Code, e.Message, statement.Locate(expression.Place), e.Hint, e.InnerException);
        }
        finally
        {
            index = expression.Index;
        }
    }

    /// <summary>
    ///     A sign that waits for the value behind it, or a bracket or a call that waits for its end.
    /// </summary>
    /// <param name="sign">The sign.</param>
    /// <param name="index">The index in the text; for a call, that of the name.</param>
    /// <param name="name">The name of the function, or null.</param>
    private sealed class Operation(Sign sign, int index, string? name = null)
    {
        /// <summary>Gets the sign.</summary>
        public Sign Sign { get; } = sign;

        /// <summary>Gets the index in the text.</summary>
        public int Index { get; } = index;

        /// <summary>Gets the name of the function, or null.</summary>
        public string? Name { get; } = name;

        /// <summary>Gets or sets the number of arguments read, those with a name included.</summary>
        public int Arguments { get; set; }

        /// <summary>Gets or sets the number of arguments with a name.</summary>
        public int NamedArguments { get; set; }

        /// <summary>
        ///     Gets the weight of the sign: the heavier one is worked out first. A bracket has none.
        /// </summary>
        public int Weight { get; } = sign switch
        {
            Sign.Group or Sign.Call => 0,
            Sign.Or => 1,
            Sign.And => 2,
            Sign.Name or Sign.Equal or Sign.NotEqual => 3,
            Sign.Plus or Sign.Minus => 5,
            Sign.Times or Sign.Divide => 6,
            _ => 4,
        };
    }

    /// <summary>
    ///     One expression that is read: PlantUML's <c>ShuntingYard</c>, which puts each sign behind its two values, and its
    ///     <c>ReversePolishInterpretor</c>, which works them out in that order.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index to start at.</param>
    /// <param name="end">What ends the expression.</param>
    private sealed class Expression(IExpressionNames names, SourceStatement statement, int start, End end)
    {
        /// <summary>The text of the statement.</summary>
        private readonly string _text = statement.Text;

        /// <summary>The values and the signs in the order in which they are worked out.</summary>
        private readonly List<(PreprocessorValue? Value, Operation? Operation)> _steps = [];

        /// <summary>The signs and brackets that wait.</summary>
        private readonly Stack<Operation> _open = [];

        /// <summary>The number of brackets and calls that are open.</summary>
        private int _brackets;

        /// <summary>The number of arguments with a name of the calls that are open.</summary>
        private int _named;

        /// <summary>Gets the index of the next character.</summary>
        public int Index { get; private set; } = start;

        /// <summary>Gets the index of what is worked on.</summary>
        public int Place { get; private set; } = start;

        /// <summary>
        ///     Reads and works out the expression.
        /// </summary>
        /// <returns>The value.</returns>
        public PreprocessorValue Read()
        {
            SkipSpaces(true);
            Place = Index;
            if (end == End.Statement && CharAt(Index) is '{' or '[')
            {
                names.Charge(JsonText.UnitsOfCharacter * (_text.Length - Index), statement.Locate(Index));
                var index = Index;
                try
                {
                    return PreprocessorValue.Of(JsonReader.ReadToEnd(statement, ref index, PlantUmlLimits.Default));
                }
                finally
                {
                    Index = index;
                }
            }

            var first = Index;
            ReadSteps();
            names.Charge((UnitsOfStep * _steps.Count) + Index - first, statement.Locate(first));
            return Run();
        }

        /// <summary>
        ///     Reads the values and signs up to the end of the expression.
        /// </summary>
        private void ReadSteps()
        {
            var needsValue = true;
            while (true)
            {
                SkipSpaces(end == End.Argument);
                if (Index == _text.Length || (end == End.Argument && _brackets == 0 && _text[Index] is ',' or ')') || IsLastColon())
                {
                    break;
                }

                Place = Index;
                needsValue = needsValue ? !ReadValue() : ReadSign();
            }

            if (needsValue)
            {
                throw _steps.Count + _open.Count == 0
                    ? Error("the expression is missing", Index, "write a value, or \"\" for an empty text")
                    : MissingValue();
            }

            CloseSigns(0);
            if (_open.TryPeek(out var bracket))
            {
                throw Error($"the '(' {(bracket.Name is null ? "" : $"of '{DiagramDetector.Shorten(bracket.Name)}' ")}is not closed", bracket.Index, "close it with ')'");
            }

            if (end == End.Argument && Index == _text.Length)
            {
                throw Error("the ')' of the call is missing", Index, "close the call with ')'");
            }
        }

        /// <summary>
        ///     Reads what stands where a value must stand: a value, or the opening of a bracket or a call.
        /// </summary>
        /// <returns>True when a whole value is read, false when one still has to follow.</returns>
        private bool ReadValue()
        {
            switch (_text[Index])
            {
                case '"' or '\'':
                    var close = _text.IndexOf(_text[Index], Index + 1);
                    if (close < 0)
                    {
                        throw Error("the text is not closed", Index, $"close it with {_text[Index]}");
                    }

                    Add(PreprocessorValue.Of(_text[(Index + 1)..close]));
                    Index = close + 1;
                    return true;
                case '-' or (>= '0' and <= '9'):
                    ReadNumber();
                    return true;
                case '(':
                    Open(new Operation(Sign.Group, Index));
                    return false;
                case ')' when _open.TryPeek(out var call) && call is { Sign: Sign.Call, Arguments: 0 }:
                    CloseBracket();
                    return true;
                default:
                    return IsBreak(Index) ? throw MissingValue() : ReadWord();
            }
        }

        /// <summary>
        ///     Reads a number. A word that begins with a digit is a text, so that <c>1.5</c>, <c>2e-3</c>, and <c>3rd</c>
        ///     stay as they are written.
        /// </summary>
        private void ReadNumber()
        {
            var first = Index;
            Index++;
            SkipDigits();
            if (Index == first + 1 && _text[first] == '-')
            {
                throw Error("no number follows the '-'", first, "write -5, or 0 - $name for the opposite of a value");
            }

            if (IsBreak(Index) || CharAt(Index) is '"' or '\'' || IsBlank(CharAt(Index)) || IsLastColon())
            {
                Add(int.TryParse(_text.AsSpan(first, Index - first), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                    ? PreprocessorValue.Of(number)
                    : throw Error("the number is too large", first, "a whole number is at most 2147483647; write a longer one as a text in quotes"));
                return;
            }

            if (CharAt(Index) == '.')
            {
                Index++;
                SkipDigits();
            }

            // The sign of an exponent stands between no two values
            if (CharAt(Index) is 'e' or 'E' && CharAt(Index + 1) is '+' or '-' && char.IsAsciiDigit(CharAt(Index + 2)))
            {
                Index += 2;
            }

            var rest = Index;
            Index = EndOfWord(rest);
            CheckWord(rest, Index);
            Add(PreprocessorValue.Of(names.ReplaceInExpression(statement.Slice(first, Index - first))));
        }

        /// <summary>
        ///     Reads a word: a function with its opening parenthesis, or a value.
        /// </summary>
        /// <returns>False for a function, whose arguments follow.</returns>
        private bool ReadWord()
        {
            var first = Index;
            Index = EndOfWord(first);
            var word = _text[first..Index];
            SkipSpaces(end == End.Argument);
            if (CharAt(Index) != '(')
            {
                if (Index < _text.Length && SignAt(Index).Sign == Sign.Name && _open.TryPeek(out var open) && open.Sign == Sign.Call && names.Variable(word) is not null)
                {
                    // PlantUML takes the value of the variable for the name, and leaves the argument out in silence
                    throw Error(
                        $"the argument '{DiagramDetector.Shorten(word)}' cannot be given by its name: '{DiagramDetector.Shorten(word)}' is a variable here",
                        first,
                        "give the argument by its place, or give the variable another name");
                }

                Add(word.AsSpan().ContainsAny('.', '[') ? ValueOfPath(first, word) : ValueOfWord(first, word));
                return true;
            }

            if (!names.IsFunction(word))
            {
                throw Error($"there is no function '{DiagramDetector.Shorten(word)}'", first, "declare it before this line, or put a text in quotes");
            }

            if (_named > 0)
            {
                // PlantUML hands the named arguments read so far to this function, and not to their own
                throw Error("a call cannot follow an argument with a name", first, "put the result of the call in a variable, and that behind the '='");
            }

            Open(new Operation(Sign.Call, first, word));
            return false;
        }

        /// <summary>
        ///     Gets the value of a word: that of its variable, or the word as a text.
        /// </summary>
        /// <param name="first">The index of the word.</param>
        /// <param name="word">The word.</param>
        /// <returns>The value.</returns>
        private PreprocessorValue ValueOfWord(int first, string word)
        {
            if (names.Variable(word) is { } value)
            {
                return value;
            }

            CheckWord(first, first + word.Length);
            return PreprocessorValue.Of(word);
        }

        /// <summary>
        ///     Gets the value of a word with a full stop or a bracket. As in PlantUML it is a text in which the names are
        ///     replaced, and the result is JSON when it can be read as such: <c>$o.n</c> is a JSON number, and so is the
        ///     text <c>"5"</c> that <c>$o.text</c> leads to.
        /// </summary>
        /// <param name="first">The index of the word.</param>
        /// <param name="word">The word.</param>
        /// <returns>The value.</returns>
        private PreprocessorValue ValueOfPath(int first, string word)
        {
            var slice = statement.Slice(first, word.Length);
            var index = word.AsSpan().IndexOfAny('.', '[');
            var root = index == 0 ? null : names.Variable(word[..index]);

            // A key is looked for one by one, which is quick beside the writing of a value of that length
            names.Charge(UnitsOfPath + ((root?.Length ?? 0) / JsonText.LengthOfSearch), statement.Locate(first));
            string text;
            if (root?.Json is null)
            {
                text = root is null ? names.ReplaceInExpression(slice) : $"{root}{names.ReplaceInExpression(slice.Slice(index, word.Length - index))}";
            }
            else
            {
                var found = JsonText.Follow(root.Json, slice, 0, ref index, names.ReplaceInExpression, isExpression: true);
                if (index == word.Length && found is JsonObject or JsonArray)
                {
                    return PreprocessorValue.Of(found);
                }

                // "##" divides a name from the text behind it
                index += word.AsSpan(index).StartsWith("##") ? 2 : 0;
                text = $"{(found is null ? null : PreprocessorValue.Of(found))}{names.ReplaceInExpression(slice.Slice(index, word.Length - index))}";
            }

            names.Charge(JsonText.UnitsOf(text), statement.Locate(first));
            if (JsonText.Read(text, statement.Locate(first)) is { } json)
            {
                return PreprocessorValue.Of(json);
            }

            names.Charge(JsonText.UnitsOfNoValue(text), statement.Locate(first));
            return PreprocessorValue.Of(text);
        }

        /// <summary>
        ///     Reads what stands behind a value: a sign, a comma, or a closing parenthesis.
        /// </summary>
        /// <returns>True when a value has to follow.</returns>
        private bool ReadSign()
        {
            if (_text[Index] == ')')
            {
                CloseSigns(0);
                if (_open.TryPeek(out var open))
                {
                    open.Arguments++;
                }

                CloseBracket();
                return false;
            }

            if (_text[Index] == ',')
            {
                CloseSigns(0);
                if (!_open.TryPeek(out var call) || call.Sign != Sign.Call)
                {
                    throw Error("a ',' stands only between the arguments of a call", Index, Signs);
                }

                call.Arguments++;
                Index++;
                return true;
            }

            var (sign, length) = SignAt(Index);
            if (sign == Sign.None)
            {
                if (_text[Index] is not ('"' or '\'' or '('))
                {
                    // A '[' is no wrong sign: a list begins there, or a path behind a name
                    var close = EndOfWord(Index);
                    var bracket = _text.IndexOf('[', Index, close - Index);
                    CheckWord(Index, bracket < 0 ? close : bracket);
                }

                throw Error($"two values stand side by side, without a sign before '{DiagramDetector.Shorten(_text[Index..])}'", Index, "join two texts with '+'; " + Signs);
            }

            if (sign == Sign.Name && !(_open.TryPeek(out var top) && top.Sign == Sign.Call))
            {
                throw Error("a '=' stands only behind the name of an argument", Index, "compare two values with '=='");
            }

            var operation = new Operation(sign, Index);
            CloseSigns(operation.Weight);
            _open.Push(operation);
            Index += length;
            return true;
        }

        /// <summary>
        ///     Opens a bracket or a call.
        /// </summary>
        /// <param name="bracket">The bracket.</param>
        private void Open(Operation bracket)
        {
            _open.Push(bracket);
            _brackets++;
            Index++;
        }

        /// <summary>
        ///     Closes the last open bracket or call, whose signs are closed already.
        /// </summary>
        private void CloseBracket()
        {
            if (!_open.TryPop(out var bracket))
            {
                throw Error("no '(' is open for this ')'", Index, "leave it out, or put a text in quotes");
            }

            if (bracket.Sign == Sign.Call)
            {
                _named -= bracket.NamedArguments;
                _steps.Add((null, bracket));
            }

            _brackets--;
            Index++;
        }

        /// <summary>
        ///     Takes the signs that wait, up to the last open bracket, whose second value is whole.
        /// </summary>
        /// <param name="weight">The weight of the sign that comes next, which leaves the lighter ones waiting; zero for all.</param>
        private void CloseSigns(int weight)
        {
            while (_open.TryPeek(out var operation) && operation.Weight > 0 && operation.Weight >= weight)
            {
                _open.Pop();
                _steps.Add((null, operation));
                if (operation.Sign == Sign.Name)
                {
                    if (weight > 0)
                    {
                        throw Error("this sign cannot follow the '=' of an argument", Index, "put the value of the argument in ( )");
                    }

                    _open.Peek().NamedArguments++;
                    _named++;
                }
            }
        }

        /// <summary>
        ///     Works out the signs and calls in the order of <see cref="_steps"/>.
        /// </summary>
        /// <returns>The value.</returns>
        private PreprocessorValue Run()
        {
            var values = new List<PreprocessorValue>();
            Dictionary<string, PreprocessorValue>? named = null;
            foreach (var (value, operation) in _steps)
            {
                if (operation is null)
                {
                    values.Add(value!);
                    continue;
                }

                Place = operation.Index;
                if (operation.Sign == Sign.Call)
                {
                    var count = operation.Arguments - operation.NamedArguments;
                    var arguments = values.GetRange(values.Count - count, count);
                    values.RemoveRange(values.Count - count, count);
                    values.Add(names.Call(
                        operation.Name!,
                        new CallArguments(arguments, named ?? (IReadOnlyDictionary<string, PreprocessorValue>)ReadOnlyDictionary<string, PreprocessorValue>.Empty),
                        statement.Locate(Place)));
                    named = null;
                    continue;
                }

                var (left, right) = (values[^2], values[^1]);
                values.RemoveRange(values.Count - 2, 2);
                if (operation.Sign != Sign.Name)
                {
                    values.Add(Combine(operation.Sign, left, right));
                }
                else if (!(named ??= new(RandomHash<string>.Comparer)).TryAdd(left.ToString(), right))
                {
                    throw Error($"the argument '{DiagramDetector.Shorten(left.ToString())}' is given twice", Place, "leave one of them out");
                }
            }

            return values[0];
        }

        /// <summary>
        ///     Works out one sign: with numbers when both values are numbers, else with their texts, which <c>+</c> and
        ///     <c>-</c> join, and <c>*</c> and <c>/</c> too, with the sign between them.
        /// </summary>
        /// <param name="sign">The sign.</param>
        /// <param name="left">The value before it.</param>
        /// <param name="right">The value behind it.</param>
        /// <returns>The value.</returns>
        private PreprocessorValue Combine(Sign sign, PreprocessorValue left, PreprocessorValue right)
        {
            if (sign is Sign.And or Sign.Or)
            {
                return PreprocessorValue.Of(sign == Sign.And ? left.IsTrue && right.IsTrue : left.IsTrue || right.IsTrue);
            }

            if (left.Number is { } a && right.Number is { } b)
            {
                return sign switch
                {
                    Sign.Plus => PreprocessorValue.Of(unchecked(a + b)),
                    Sign.Minus => PreprocessorValue.Of(unchecked(a - b)),
                    Sign.Times => PreprocessorValue.Of(unchecked(a * b)),
                    Sign.Divide when b == 0 => throw Error("a division by zero", Place, "check the value behind the '/' with !if first"),

                    // The smallest number by -1 is itself in Java, and an error in C#
                    Sign.Divide => PreprocessorValue.Of(b == -1 ? unchecked(-a) : a / b),
                    _ => PreprocessorValue.Of(Compare(sign, a.CompareTo(b))),
                };
            }

            names.Charge((long)left.Length + right.Length, statement.Locate(Place));
            return sign switch
            {
                Sign.Plus or Sign.Minus => PreprocessorValue.Of($"{left}{right}"),
                Sign.Times => PreprocessorValue.Of($"{left}*{right}"),
                Sign.Divide => PreprocessorValue.Of($"{left}/{right}"),
                _ => PreprocessorValue.Of(Compare(sign, string.CompareOrdinal(left.ToString(), right.ToString()))),
            };
        }

        /// <summary>
        ///     Decides a comparison.
        /// </summary>
        /// <param name="sign">The sign.</param>
        /// <param name="order">Below, at, or above zero as the left value is smaller, equal, or larger.</param>
        /// <returns>Whether it holds.</returns>
        private static bool Compare(Sign sign, int order) => sign switch
        {
            Sign.Equal => order == 0,
            Sign.NotEqual => order != 0,
            Sign.Less => order < 0,
            Sign.LessOrEqual => order <= 0,
            Sign.Greater => order > 0,
            _ => order >= 0,
        };

        /// <summary>
        ///     Adds a value.
        /// </summary>
        /// <param name="value">The value.</param>
        private void Add(PreprocessorValue value) => _steps.Add((value, null));

        /// <summary>
        ///     Refuses a word that is no name and is not in quotes.
        /// </summary>
        /// <param name="first">The index of its first character.</param>
        /// <param name="end">The index behind it.</param>
        /// <exception cref="PlantUmlException">Thrown at the first character that a word cannot have.</exception>
        private void CheckWord(int first, int end)
        {
            for (var i = first; i < end; i++)
            {
                if (!char.IsAsciiLetterOrDigit(_text[i]) && _text[i] is not ('.' or '$' or '_'))
                {
                    throw Error($"'{(Rune.TryGetRuneAt(_text, i, out var rune) ? rune : Rune.ReplacementChar)}' cannot stand in an expression", i, Signs);
                }
            }
        }

        /// <summary>
        ///     Checks whether the next character is the colon that ends the expression.
        /// </summary>
        /// <returns>True when it is.</returns>
        private bool IsLastColon() => end == End.Colon && CharAt(Index) == ':';

        /// <summary>
        ///     Finds the end of a word.
        /// </summary>
        /// <param name="index">The index to start at.</param>
        /// <returns>The index of the next blank, bracket, comma, or sign, or of the end.</returns>
        private int EndOfWord(int index)
        {
            while (!IsBreak(index))
            {
                index++;
            }

            return index;
        }

        /// <summary>
        ///     Checks whether a word ends at a character.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>True at a blank, a bracket, a comma, a sign, and the end. A tab and a quote do not end a word.</returns>
        private bool IsBreak(int index) =>
            index >= _text.Length || _text[index] is '(' or ')' or ',' || char.IsSeparator(_text[index]) || SignAt(index).Sign != Sign.None;

        /// <summary>
        ///     Reads the sign at a character.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>The sign and its length, or none.</returns>
        private (Sign Sign, int Length) SignAt(int index) => (_text[index], CharAt(index + 1)) switch
        {
            ('+', _) => (Sign.Plus, 1),
            ('-', _) => (Sign.Minus, 1),
            ('*', _) => (Sign.Times, 1),
            ('/', _) => (Sign.Divide, 1),
            ('=', '=') => (Sign.Equal, 2),
            ('=', _) => (Sign.Name, 1),
            ('!', '=') => (Sign.NotEqual, 2),
            ('<', '=') => (Sign.LessOrEqual, 2),
            ('<', _) => (Sign.Less, 1),
            ('>', '=') => (Sign.GreaterOrEqual, 2),
            ('>', _) => (Sign.Greater, 1),
            ('&', '&') => (Sign.And, 2),
            ('|', '|') => (Sign.Or, 2),
            _ => (Sign.None, 0),
        };

        /// <summary>
        ///     Gets a character.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>The character, or U+0000 behind the end.</returns>
        private char CharAt(int index) => index < _text.Length ? _text[index] : '\0';

        /// <summary>
        ///     Skips the digits.
        /// </summary>
        private void SkipDigits()
        {
            while (char.IsAsciiDigit(CharAt(Index)))
            {
                Index++;
            }
        }

        /// <summary>
        ///     Checks whether a character is a blank in Java, which knows U+001C to U+001F too, or in C#.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <returns>True when it is.</returns>
        private static bool IsBlank(char c) => char.IsWhiteSpace(c) || c is >= '\u001c' and <= '\u001f';

        /// <summary>
        ///     Skips the blanks.
        /// </summary>
        /// <param name="withTabs">Whether tabs and line ends are blanks too: PlantUML takes them so only in the arguments of a call that stands in a line, and before an expression.</param>
        private void SkipSpaces(bool withTabs)
        {
            while (Index < _text.Length && (char.IsSeparator(_text[Index]) || (withTabs && IsBlank(_text[Index]))))
            {
                Index++;
            }
        }

        /// <summary>
        ///     Creates the error of a value that is missing before the next character.
        /// </summary>
        /// <returns>The error.</returns>
        private PlantUmlException MissingValue() => Error(
            Index == _text.Length ? "a value is missing at the end" : $"a value is missing before '{DiagramDetector.Shorten(_text[Index..])}'",
            Index,
            Signs);

        /// <summary>
        ///     Creates an error.
        /// </summary>
        /// <param name="description">The description.</param>
        /// <param name="index">The index of the character that is wrong.</param>
        /// <param name="hint">The hint.</param>
        /// <returns>The error.</returns>
        private PlantUmlException Error(string description, int index, string hint) => SvekSyntax.Error(description, statement.Locate(index), hint);
    }
}
