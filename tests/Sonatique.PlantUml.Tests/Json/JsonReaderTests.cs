using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Json;

/// <summary>
///     Tests of the reader of JSON: the values, the block of a statement, the refusals with their places, and the
///     limits.
/// </summary>
public class JsonReaderTests
{
    /// <summary>
    ///     Validates that a value is read as written, with the escapes of its texts undone.
    /// </summary>
    /// <param name="json">The JSON.</param>
    /// <param name="expected">The value in the notation of <see cref="Describe"/>.</param>
    [Theory]
    [InlineData("null", "null")]
    [InlineData("true", "true")]
    [InlineData("\"true\"", "'true'")]
    [InlineData("-0", "-0")]
    [InlineData("0.50", "0.50")]
    [InlineData("1E+3", "1E+3")]
    [InlineData("123456789012345678901234567890", "123456789012345678901234567890")]
    [InlineData("\"\"", "''")]
    [InlineData("\"a, [b] {c}: d\"", "'a, [b] {c}: d'")]
    [InlineData("\"\\\"\\\\\\/\\b\\f\\n\\r\\t\"", "'\"\\/\b\f\n\r\t'")]
    [InlineData("\"caf\\u00e9 \\uD83D\\uDE00\"", "'caf\u00e9 \U0001F600'")]
    [InlineData("\"\\\\n\"", "'\\n'")]
    [InlineData("[]", "[]")]
    [InlineData("{}", "{}")]
    [InlineData("[ 1 ,\t[ ] , { } ]", "[1,[],{}]")]
    [InlineData("{\"a\":{\"b\":[null,\"x\"]},\"a\":2}", "{'a':{'b':[null,'x']},'a':2}")]
    public void Read_Value_IsAsWritten(string json, string expected)
    {
        var index = 0;
        Assert.Equal(expected, Describe(JsonReader.Read(Statements(json), ref index, PlantUmlLimits.Default)));
        Assert.Equal(0, index);
    }

    /// <summary>
    ///     Validates that a value may go over several statements, and that the index ends on the last of them.
    /// </summary>
    [Fact]
    public void Read_SeveralLines_EndsOnTheLastLineOfTheValue()
    {
        var index = 1;
        var value = JsonReader.Read(Statements("first\n{\n\"a\"\n: [1,\n\n2]\n}\nlast"), ref index, PlantUmlLimits.Default);

        Assert.Equal("{'a':[1,2]}", Describe(value));
        Assert.Equal(6, index);
    }

    /// <summary>
    ///     Validates that the braces of a block hold the members of an object or one whole value, up to the brace alone
    ///     on its line, whatever the line ends are.
    /// </summary>
    /// <param name="content">The lines between the braces.</param>
    /// <param name="expected">The value.</param>
    [Theory]
    [InlineData("", "{}")]
    [InlineData("\"a\": 1,\n\"b\": {\n\"c\": \"}\"\n}\n", "{'a':1,'b':{'c':'}'}}")]
    [InlineData("\"a\"\n:\n1\n", "{'a':1}")]
    [InlineData("[1,\n2]\n", "[1,2]")]
    [InlineData("{\"a\": 1}\n", "{'a':1}")]
    [InlineData("{\n}\n", "{}")]
    [InlineData("\"text\"\n", "'text'")]
    [InlineData("12\n", "12")]
    [InlineData("\"one\ntwo\"\n", "'onetwo'")]
    [InlineData("' a comment\n\"a\": /' another '/\n/' and one '/ 1\n", "{'a':1}")]
    public void ReadBlock_MembersOrOneValue_EndsAtTheClosingBrace(string content, string expected)
    {
        foreach (var text in new[] { $"json J {{\n{content}}}\nlast", $"json J {{\n{content}}}\nlast".ReplaceLineEndings("\r\n") })
        {
            var index = 0;
            var statements = Statements(text);
            Assert.Equal(expected, Describe(JsonReader.ReadBlock(statements, ref index, PlantUmlLimits.Default)));
            Assert.Equal(("}", "last"), (statements[index].Text, statements[index + 1].Text));
        }
    }

    /// <summary>
    ///     Validates that what is not JSON is refused at its line and column.
    /// </summary>
    /// <param name="json">The JSON.</param>
    /// <param name="line">The line of the error.</param>
    /// <param name="column">The column of the error.</param>
    /// <param name="message">The start of the message.</param>
    [Theory]
    [InlineData("[1, 2,]", 2, 7, "a value is missing before ']'")]
    [InlineData("{\"a\": 1,\n}", 3, 1, "a key in double quotes is missing before '}'")]
    [InlineData("{a: 1}", 2, 2, "a key in double quotes is missing before 'a: 1}'")]
    [InlineData("{\"a\" 1}", 2, 6, "':' is missing before '1}'")]
    [InlineData("{\"a\": 1 \"b\": 2}", 2, 9, "',' or '}' is missing before")]
    [InlineData("[1 2]", 2, 4, "',' or ']' is missing before")]
    [InlineData("[1,\n2", 3, 2, "',' or ']' is missing at the end")]
    [InlineData("\"open", 2, 1, "the text is not closed")]
    [InlineData("[1,\n\"open, 2]\nlast", 3, 1, "the text is not closed")]
    [InlineData("True", 2, 1, "a value is missing before 'True'")]
    [InlineData("nul", 2, 1, "a value is missing before 'nul'")]
    [InlineData("+1", 2, 1, "a value is missing before '+1'")]
    [InlineData(".5", 2, 1, "a value is missing before '.5'")]
    [InlineData("[1.]", 2, 4, "a digit is missing before ']'")]
    [InlineData("[-]", 2, 3, "a digit is missing before ']'")]
    [InlineData("1e", 2, 3, "a digit is missing at the end")]
    [InlineData("007", 2, 2, "'07' cannot follow the JSON value")]
    [InlineData("[1]  x", 2, 6, "'x' cannot follow the JSON value")]
    [InlineData("\"a\\x\"", 2, 3, "the backslash starts no escape of JSON")]
    [InlineData("\"\\u00zz\"", 2, 2, "the backslash starts no escape of JSON")]
    [InlineData("\"a\tb\"", 2, 3, "a control character cannot stand in a JSON text")]
    public void Read_NotJson_IsRefusedAtItsPlace(string json, int line, int column, string message)
    {
        var index = 0;
        var ex = Assert.Throws<PlantUmlException>(() => JsonReader.Read(Statements(json), ref index, PlantUmlLimits.Default));

        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, column), (ex.Code, ex.Line, ex.Column));
        Assert.StartsWith(message, ex.Message, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(ex.Hint));
    }

    /// <summary>
    ///     Validates that a block without its end is refused at the statement that opened it, that nothing may stand
    ///     beside the brace that closes it, and that a text without its closing quote and a key without quotes are named
    ///     at their own place.
    /// </summary>
    /// <param name="text">The block.</param>
    /// <param name="line">The line of the error.</param>
    /// <param name="column">The column of the error.</param>
    /// <param name="message">The message.</param>
    [Theory]
    [InlineData("json J {", 2, 1, "the json block is not closed")]
    [InlineData("json J {\n\"a\": 1", 2, 1, "the json block is not closed")]
    [InlineData("json J {\n\"a\": 1,\n\"b\": \"x\n}\nclass B", 4, 6, "the text is not closed")]
    [InlineData("json J {\n\"a\": {\n\"b\": 1\n}", 2, 1, "the json block is not closed")]
    [InlineData("json J {\n\"a\": 1 }", 3, 8, "the '}' that closes the block must stand alone on its line")]
    [InlineData("json J {\n[1]\n} x", 4, 1, "the '}' that closes the block must stand alone on its line")]
    [InlineData("json J {\n[1]\n[2]\n}", 4, 1, "'}' is missing before '[2]'")]
    [InlineData("json J {\n12", 2, 1, "the json block is not closed")]
    [InlineData("json J {\na: 1\n}", 3, 1, "a key in double quotes is missing before 'a: 1'")]
    [InlineData("json J {\n1: 2\n}", 3, 1, "a key in double quotes is missing before '1: 2'")]
    [InlineData("json J {\n  true: 1\n}", 3, 3, "a key in double quotes is missing before 'true: 1'")]
    [InlineData("json J {\nnullable: 1\n}", 3, 1, "a key in double quotes is missing before 'nullable: 1'")]
    [InlineData("json J {\n\"a\" 1\n}", 3, 5, "':' is missing before '1'")]
    public void ReadBlock_WithoutItsEnd_IsRefused(string text, int line, int column, string message)
    {
        var index = 0;
        var ex = Assert.Throws<PlantUmlException>(() => JsonReader.ReadBlock(Statements(text), ref index, PlantUmlLimits.Default));

        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, column, message), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that values nested deeper than the limit, and a text longer than the limit, are refused at their
    ///     place, and that the limit itself is allowed.
    /// </summary>
    [Fact]
    public void Read_OverALimit_IsRefusedAtItsPlace()
    {
        var limits = new PlantUmlLimits { MaxNestingDepth = 3, MaxLabelLength = 5 };
        JsonValue Read(string json)
        {
            var index = 0;
            return JsonReader.Read(Statements(json), ref index, limits);
        }

        Assert.Equal("[[[1,'12345']]]", Describe(Read("[[[1, \"12345\"]]]")));
        var deep = Assert.Throws<PlantUmlException>(() => Read("[[[1, {}]]]"));
        var text = Assert.Throws<PlantUmlException>(() => Read("[1, \"123456\"]"));
        var key = Assert.Throws<PlantUmlException>(() => Read("{\"123456\": 1}"));
        var number = Assert.Throws<PlantUmlException>(() => Read("[123456]"));

        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 7), (deep.Code, deep.Column));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 5), (text.Code, text.Column));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 2), (key.Code, key.Column));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 2), (number.Code, number.Column));
    }

    /// <summary>
    ///     Gets the statements of a text, which starts in line 2.
    /// </summary>
    /// <param name="text">The lines.</param>
    /// <returns>The statements.</returns>
    private static IReadOnlyList<SourceStatement> Statements(string text) =>
        Preprocessor.Run($"@startuml\n{text}\n@enduml", PlantUmlLimits.Default, CancellationToken.None).Block.Statements;

    /// <summary>
    ///     Writes a value in a short form: texts in single quotes, the rest as in JSON.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    private static string Describe(JsonValue value) => value switch
    {
        JsonObject o => "{" + string.Join(',', o.Members.Select(m => $"{Describe(m.Key)}:{Describe(m.Value)}")) + "}",
        JsonArray a => "[" + string.Join(',', a.Items.Select(Describe)) + "]",
        JsonScalar { IsString: true } s => $"'{s.Text}'",
        _ => ((JsonScalar)value).Text,
    };
}
