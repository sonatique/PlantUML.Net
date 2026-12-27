// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Json;

/// <summary>
///     Reads JSON (RFC 8259) from the statements of a diagram and refuses what is not JSON at its line and column.
/// </summary>
/// <remarks>
///     <para>
///         The statements are read as one text without line ends, as PlantUML joins them: a text or a number may go on
///         in the next line. The comments and the variables of the preprocessor are gone already.
///     </para>
///     <para>
///         A value of the preprocessor itself (<see cref="ReadToEnd"/>) is read with two rules of PlantUML's own reader
///         that a table does not have: a comment <c>//</c> before a key or after the value of a key, up to the end of its
///         line, and texts of any length, as the limit of a value counts there.
///     </para>
///     <para>
///         The length of a text is bounded by <see cref="PlantUmlLimits.MaxLabelLength"/>, and the values inside each
///         other by <see cref="PlantUmlLimits.MaxNestingDepth"/>, which also bounds the recursion. An instance reads one
///         value on one thread; the static methods are thread-safe.
///     </para>
/// </remarks>
internal sealed class JsonReader
{
    /// <summary>The statements.</summary>
    private readonly IReadOnlyList<SourceStatement> _statements;

    /// <summary>The limits of the call.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>The statement that opened the block, or null outside a block.</summary>
    private readonly SourceStatement? _opener;

    /// <summary>Whether a value of the preprocessor is read, and no table.</summary>
    private readonly bool _isPreprocessor;

    /// <summary>Whether a character was looked for behind the end.</summary>
    private bool _isEndSeen;

    /// <summary>The place of the next character: the index of its statement, and its index in the statement.</summary>
    private (int Statement, int Column) _next;

    /// <summary>The place after the character taken last.</summary>
    private (int Statement, int Column) _end;

    /// <summary>
    ///     Initializes a reader of a table.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="first">The index of the statement to start at.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="opener">The statement that opened the block, or null outside a block.</param>
    private JsonReader(IReadOnlyList<SourceStatement> statements, int first, PlantUmlLimits limits, SourceStatement? opener = null)
    {
        ArgumentNullException.ThrowIfNull(statements);
        ArgumentNullException.ThrowIfNull(limits);
        (_statements, _limits, _opener, _next) = (statements, limits, opener, (first, 0));
    }

    /// <summary>
    ///     Initializes a reader of a value of the preprocessor.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="column">The index of the character to start at.</param>
    /// <param name="limits">The limits.</param>
    private JsonReader(SourceStatement statement, int column, PlantUmlLimits limits)
        : this([statement], 0, limits)
    {
        (_isPreprocessor, _next) = (true, (0, column));
    }

    /// <summary>
    ///     Reads the value of the preprocessor that fills the rest of a statement.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">
    ///     The index of the character to start at; advanced to the end, or to the character that is wrong. When the
    ///     value may go on in the next line, also inside a word or an escape, it is the end of the statement.
    /// </param>
    /// <param name="limits">The limits of the call.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown when the rest is not one value, or its values nest too deep.</exception>
    public static JsonValue ReadToEnd(SourceStatement statement, ref int index, PlantUmlLimits limits)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var reader = new JsonReader(statement, index, limits);
        try
        {
            var value = reader.ReadValue(0);
            return reader.SkipSpaces() is null ? value : throw CannotFollow(statement, reader._next.Column);
        }
        finally
        {
            index = reader._isEndSeen ? statement.Text.Length : reader._next.Column;
        }
    }

    /// <summary>
    ///     Reads the value that starts at the start of a statement.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="index">The index of the statement; advanced to the statement that the value ends in.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no value, something follows it in its last statement, or a limit is exceeded.</exception>
    public static JsonValue Read(IReadOnlyList<SourceStatement> statements, ref int index, PlantUmlLimits limits)
    {
        var reader = new JsonReader(statements, index, limits);
        var value = reader.ReadValue(0);
        index = reader._end.Statement;
        var last = statements[index];
        var rest = last.Text.AsSpan(reader._end.Column).TrimStart();
        if (rest.Length > 0)
        {
            throw CannotFollow(last, last.Text.Length - rest.Length);
        }

        return value;
    }

    /// <summary>
    ///     Creates the error of something behind a value.
    /// </summary>
    /// <param name="statement">The statement that the value ends in.</param>
    /// <param name="index">The index of the first character behind the value.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException CannotFollow(SourceStatement statement, int index) => SvekSyntax.Error(
        $"'{DiagramDetector.Shorten(statement.Text[index..])}' cannot follow the JSON value",
        statement.Locate(index),
        "write one value: an object { }, an array [ ], a text in double quotes, a number, true, false, or null");

    /// <summary>
    ///     Reads the lines of a block: the members of an object, or one whole value, for which PlantUML passes over the
    ///     braces of the block. The brace that closes the block stands alone on its line.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="index">The index of the statement that ends with the opening brace; advanced to the closing brace.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown when the block is not closed or does not hold JSON, or a limit is exceeded.</exception>
    public static JsonValue ReadBlock(IReadOnlyList<SourceStatement> statements, ref int index, PlantUmlLimits limits)
    {
        var reader = new JsonReader(statements, index + 1, limits, statements[index]);
        var value = reader.ReadBlockContent();
        index = reader._end.Statement;
        if (statements[index].Text != "}")
        {
            throw SvekSyntax.Error(
                "the '}' that closes the block must stand alone on its line",
                statements[index].Locate(reader._end.Column - 1),
                "write the '}' on the next line");
        }

        return value;
    }

    /// <summary>
    ///     Reads what the braces of a block hold, and the closing brace.
    /// </summary>
    /// <returns>The value.</returns>
    private JsonValue ReadBlockContent()
    {
        var first = SkipSpaces();
        var start = _next;
        var value = first is '{' or '[' or '"' or '-' or (>= '0' and <= '9') ? ReadValue(0) : ReadWord();
        if (value is null || (value is JsonScalar && SkipSpaces() is not (null or '}')))
        {
            // Not one whole value: ReadMembers reads it, or says what is missing
            _next = start;
            return ReadMembers(0);
        }

        if (SkipSpaces() != '}')
        {
            throw Missing("'}'");
        }

        Take();
        return value;
    }

    /// <summary>
    ///     Reads a value.
    /// </summary>
    /// <param name="depth">The number of objects and arrays around it.</param>
    /// <returns>The value.</returns>
    private JsonValue ReadValue(int depth)
    {
        var c = SkipSpaces();
        switch (c)
        {
            case '{' or '[':
                if (depth >= _limits.MaxNestingDepth)
                {
                    throw new PlantUmlException(
                        PlantUmlDiagnosticCodes.LimitExceeded,
                        string.Create(CultureInfo.InvariantCulture, $"the JSON values nest more than {_limits.MaxNestingDepth} deep"),
                        Location,
                        "nest fewer values, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
                }

                Take();
                return c == '{' ? ReadMembers(depth) : ReadItems(depth);
            case '"':
                return ReadString();
            case '-' or (>= '0' and <= '9'):
                return ReadNumber();
            default:
                return ReadWord() ?? throw Missing("a value");
        }
    }

    /// <summary>
    ///     Reads the members of an object and its closing brace.
    /// </summary>
    /// <param name="depth">The number of objects and arrays around the object.</param>
    /// <returns>The object.</returns>
    private JsonObject ReadMembers(int depth)
    {
        var members = new List<(JsonScalar Key, JsonValue Value)>();
        if (SkipSpaces() == '}')
        {
            Take();
            return new JsonObject(members);
        }

        do
        {
            SkipComment();
            if (SkipSpaces() != '"')
            {
                throw Missing("a key in double quotes");
            }

            var key = ReadString();
            if (SkipSpaces() != ':')
            {
                throw Missing("':'");
            }

            Take();
            members.Add((key, ReadValue(depth + 1)));
            SkipComment();
        }
        while (ReadComma('}'));

        return new JsonObject(members);
    }

    /// <summary>
    ///     Reads the values of an array and its closing bracket.
    /// </summary>
    /// <param name="depth">The number of objects and arrays around the array.</param>
    /// <returns>The array.</returns>
    private JsonArray ReadItems(int depth)
    {
        var items = new List<JsonValue>();
        if (SkipSpaces() == ']')
        {
            Take();
            return new JsonArray(items);
        }

        do
        {
            items.Add(ReadValue(depth + 1));
        }
        while (ReadComma(']'));

        return new JsonArray(items);
    }

    /// <summary>
    ///     Reads what follows a value inside an object or an array: a comma, or the end.
    /// </summary>
    /// <param name="close">The bracket that ends the object or the array.</param>
    /// <returns>True after a comma.</returns>
    private bool ReadComma(char close)
    {
        var c = SkipSpaces();
        if (c != ',' && c != close)
        {
            throw Missing($"',' or '{close}'");
        }

        Take();
        return c == ',';
    }

    /// <summary>
    ///     Reads a text in double quotes and undoes its escapes.
    /// </summary>
    /// <returns>The text.</returns>
    private JsonScalar ReadString()
    {
        var location = Location;
        var text = new StringBuilder();
        Take();
        while (Peek() is var c && c != '"')
        {
            if (c is null)
            {
                throw SvekSyntax.Error("the text is not closed", location, "close it with '\"'");
            }

            if (c < ' ')
            {
                throw Error("a control character cannot stand in a JSON text", "write a tab as \\t");
            }

            text.Append(c == '\\' ? ReadEscape() : Take());
        }

        Take();
        return Scalar(text, true, location);
    }

    /// <summary>
    ///     Reads an escape: a backslash and a character, or <c>\u</c> and four hexadecimal digits.
    /// </summary>
    /// <returns>The character it stands for (one half of a pair for a character beyond U+FFFF).</returns>
    private char ReadEscape()
    {
        var start = _next;
        Take();
        switch (Peek())
        {
            case '"' or '\\' or '/':
                return Take();
            case 'b':
                Take();
                return '\b';
            case 'f':
                Take();
                return '\f';
            case 'n':
                Take();
                return '\n';
            case 'r':
                Take();
                return '\r';
            case 't':
                Take();
                return '\t';
            case 'u':
                Take();
                var code = 0;
                var digits = 0;
                while (digits < 4 && Peek() is { } digit && char.IsAsciiHexDigit(digit))
                {
                    code = (code << 4) | Convert.ToInt32(Take().ToString(), 16);
                    digits++;
                }

                if (digits == 4)
                {
                    return (char)code;
                }

                break;
        }

        _next = start;
        throw Error("the backslash starts no escape of JSON", "write \\\\ for a backslash, and \\u and four hexadecimal digits for a character");
    }

    /// <summary>
    ///     Reads a number.
    /// </summary>
    /// <returns>The number as written.</returns>
    private JsonScalar ReadNumber()
    {
        var location = Location;
        var text = new StringBuilder();
        if (Peek() == '-')
        {
            text.Append(Take());
        }

        // No digit follows a zero at the start
        if (Peek() == '0')
        {
            text.Append(Take());
        }
        else
        {
            ReadDigits(text);
        }

        if (Peek() == '.')
        {
            text.Append(Take());
            ReadDigits(text);
        }

        if (Peek() is 'e' or 'E')
        {
            text.Append(Take());
            if (Peek() is '+' or '-')
            {
                text.Append(Take());
            }

            ReadDigits(text);
        }

        return Scalar(text, false, location);
    }

    /// <summary>
    ///     Creates a single value of a length within the limit.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="isString">Whether it was written in quotes.</param>
    /// <param name="location">The location.</param>
    /// <returns>The value.</returns>
    private JsonScalar Scalar(StringBuilder text, bool isString, PlantUmlLocation location)
    {
        var value = new JsonScalar(text.ToString(), isString, _isPreprocessor ? default : location);
        if (!_isPreprocessor)
        {
            SvekSyntax.CheckLabel(value.Text, location, _limits);
        }

        return value;
    }

    /// <summary>
    ///     Reads the digits of a number, at least one.
    /// </summary>
    /// <param name="text">The number so far; receives the digits.</param>
    private void ReadDigits(StringBuilder text)
    {
        if (Peek() is not (>= '0' and <= '9'))
        {
            throw Missing("a digit");
        }

        while (Peek() is >= '0' and <= '9')
        {
            text.Append(Take());
        }
    }

    /// <summary>
    ///     Reads <c>true</c>, <c>false</c>, or <c>null</c>.
    /// </summary>
    /// <returns>The word, or null when none of them comes next.</returns>
    private JsonScalar? ReadWord()
    {
        var start = _next;
        var location = Location;
        foreach (var word in new[] { "true", "false", "null" })
        {
            _next = start;
            if (word.All(c => Peek() == c && Take() == c))
            {
                return Scalar(new StringBuilder(word), false, location);
            }
        }

        _next = start;
        return null;
    }

    /// <summary>Gets the location of the next character (at the end, of the end of the last statement).</summary>
    private PlantUmlLocation Location => _next.Statement < _statements.Count
        ? _statements[_next.Statement].Locate(_next.Column)
        : _statements[^1].Locate(_statements[^1].Text.Length);

    /// <summary>
    ///     Gets the next character, which may be in a later statement.
    /// </summary>
    /// <returns>The character, or null at the end of the statements.</returns>
    private char? Peek()
    {
        while (_next.Statement < _statements.Count && _next.Column >= _statements[_next.Statement].Text.Length)
        {
            _next = (_next.Statement + 1, 0);
        }

        if (_next.Statement < _statements.Count)
        {
            return _statements[_next.Statement].Text[_next.Column];
        }

        _isEndSeen = true;
        return null;
    }

    /// <summary>
    ///     Takes the next character, which <see cref="Peek"/> has found.
    /// </summary>
    /// <returns>The character.</returns>
    private char Take()
    {
        var c = _statements[_next.Statement].Text[_next.Column];
        _next.Column++;
        _end = _next;
        return c;
    }

    /// <summary>
    ///     Skips the blanks, tabs, line ends, and ends of statements.
    /// </summary>
    /// <returns>The next character, or null at the end.</returns>
    private char? SkipSpaces()
    {
        while (Peek() is ' ' or '\t' or '\n' or '\r')
        {
            _next.Column++;
        }

        return Peek();
    }

    /// <summary>
    ///     Skips one comment, <c>//</c> and the rest of its line, in a value of the preprocessor.
    /// </summary>
    private void SkipComment()
    {
        if (_isPreprocessor && SkipSpaces() == '/' && _statements[0].Text.AsSpan(_next.Column).StartsWith("//"))
        {
            while (Peek() is not (null or '\n' or '\r'))
            {
                _next.Column++;
            }
        }
    }

    /// <summary>
    ///     Creates the error of something that must come next and does not.
    /// </summary>
    /// <param name="what">What must come next.</param>
    /// <returns>The error.</returns>
    private PlantUmlException Missing(string what)
    {
        var atEnd = Peek() is null;
        if (atEnd && _opener is not null)
        {
            return SvekSyntax.Error("the json block is not closed", _opener.Location, "close it with '}' alone on its line");
        }

        var place = atEnd ? "at the end" : $"before '{DiagramDetector.Shorten(_statements[_next.Statement].Text[_next.Column..])}'";
        return Error($"{what} is missing {place}", "write the JSON as in { \"key\": \"text\", \"list\": [1, true, null] }");
    }

    /// <summary>
    ///     Creates an error at the next character.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The error.</returns>
    private PlantUmlException Error(string description, string hint) => SvekSyntax.Error(description, Location, hint);
}
