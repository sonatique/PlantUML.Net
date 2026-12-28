using System.Globalization;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of the reader of expressions. The expected values are those that PlantUML 1.2026.10 writes for the same
///     expression, but where a test says that it differs.
/// </summary>
public class ExpressionReaderTests
{
    /// <summary>The variables of the tests, each as its first assignment writes it.</summary>
    private static readonly Dictionary<string, PreprocessorValue> Variables = new()
    {
        ["$com"] = PreprocessorValue.Of(5),
        ["TWO"] = PreprocessorValue.Of("2"),
        ["k"] = PreprocessorValue.Of(7),
        ["$i"] = PreprocessorValue.Of(1),
        ["$j"] = PreprocessorValue.Of("l"),
        ["$o"] = Json("""{"n": 5, "a": {"b": "x"}, "l": [1, 2, 3], "t": true, "f": false, "z": null, "e": "", "text": "12", "com": 1, "5": 8, "k": 2, "7": 9, "d": 1, "d": 2}"""),
        ["$l"] = Json("""[10, [20, "z"], true]"""),
        ["$true"] = Json("true"),
    };

    /// <summary>
    ///     Validates the value of an expression.
    /// </summary>
    /// <param name="text">The expression.</param>
    /// <param name="expected">The text of its value.</param>
    [Theory]
    // Whole numbers
    [InlineData("010", "10")]
    [InlineData("-4", "-4")]
    [InlineData("2 * -3", "-6")]
    [InlineData("5 -3", "2")]
    [InlineData("5--3", "8")]
    [InlineData("2147483647 + 1", "-2147483648")]
    [InlineData("-2147483648 - 1", "2147483647")]
    [InlineData("65536 * 65536", "0")]
    // Signs between numbers
    [InlineData("10-3-2", "5")]
    [InlineData("7 / 2", "3")]
    [InlineData("-7 / 2", "-3")]
    [InlineData("2 + 3 * 4", "14")]
    [InlineData("8 / 2 * 3", "12")]
    // Signs between texts
    [InlineData("\"a\" + 1", "a1")]
    [InlineData("\"a\" - \"b\"", "ab")]
    [InlineData("\"a\" * 2", "a*2")]
    [InlineData("\"a\" / 3", "a/3")]
    [InlineData("1 + 2 + \"x\"", "3x")]
    [InlineData("\"x\" + 1 + 2", "x12")]
    [InlineData("\"x\" + 1 * 2", "x2")]
    // Comparisons
    [InlineData("\"10\" < 9", "1")]
    [InlineData("10 < 9", "0")]
    [InlineData("1 == \"1\"", "1")]
    [InlineData("1!=1", "0")]
    [InlineData("2 >= 2", "1")]
    [InlineData("3 > 2 > 1", "0")]
    [InlineData("\"\u00e9\" > \"z\"", "1")]
    [InlineData("\"\U0001F600\" > \"\uffee\"", "0")]
    [InlineData("\"I\" == \"\u0131\"", "0")]
    // And, or
    [InlineData("1 && 0 || 1", "1")]
    [InlineData("1 || 0 && 0", "1")]
    [InlineData("0 && 0 == 0", "0")]
    [InlineData("\"0\" && \"false\"", "1")]
    [InlineData("1 && \"\"", "0")]
    // Parentheses
    [InlineData("(1 + (2 * (3 - 1)))", "5")]
    [InlineData("(5)-3", "2")]
    // Texts in quotes
    [InlineData("\"a\\nb\"", "a\\nb")]
    [InlineData("\"$com\"", "$com")]
    [InlineData("'say \"x\"'", "say \"x\"")]
    [InlineData("\"it's\"", "it's")]
    [InlineData("\"\"", "")]
    // Words without quotes
    [InlineData("nope", "nope")]
    [InlineData("$nope", "$nope")]
    [InlineData("$com", "5")]
    [InlineData("com", "5")]
    [InlineData("$k", "7")]
    [InlineData("TWO * 3", "2*3")]
    [InlineData("TWO > 1", "1")]
    [InlineData("\"nope\" == nope", "1")]
    // Words with a full stop, in which a name counts only as it was first written
    [InlineData("foo.bar", "foo.bar")]
    [InlineData("foo.com", "foo.com")]
    [InlineData("foo.$com", "foo.5")]
    [InlineData("foo.k", "foo.7")]
    [InlineData("com.x", "5.x")]
    [InlineData("a:$com.x", "a:5.x")]
    [InlineData(".5", ".5")]
    // Calls
    [InlineData("%strlen(\"abc\") * 2", "6")]
    [InlineData("$g($g(2)) + 1", "23")]
    [InlineData("1 + $g(2) * 3", "37")]
    [InlineData("$h( )", "h")]
    [InlineData("$set(5) + $i", "6")]
    [InlineData("$f (1)", "f(1,7)")]
    [InlineData("$f(1 + 1, (2) * 3)", "f(2,6)")]
    [InlineData("$f(\"a,b)\", 'c')", "f(a,b),c)")]
    [InlineData("$f(1, $b=1 + 2)", "f(1,3)")]
    [InlineData("$f(1, $b=(1 == 1))", "f(1,1)")]
    [InlineData("$f($g($a=5), 2)", "f(15,2)")]
    [InlineData("$f(1, $b=$g(2))", "f(1,12)")]
    [InlineData("$f(1, \"$b\"=2)", "f(1,2)")]
    [InlineData("%size([1])", "1")]
    [InlineData("%size({\"a\":[1]})", "1")]
    [InlineData("%size($o.l)", "3")]
    // JSON values
    [InlineData("{\"a\": [1, 2]}", "{\"a\":[1,2]}")]
    [InlineData("[ ]", "[]")]
    [InlineData("{\"a\": \"$com\"}", "{\"a\":\"$com\"}")]
    [InlineData("$o[$j]", "[1,2,3]")]
    [InlineData("$o[$j][0]", "1")]
    [InlineData("$o[a].b", "x")]
    [InlineData("$o.l[$i]", "2")]
    [InlineData("$l[$i][1]", "z")]
    [InlineData("o.n", "5")]
    [InlineData("$o[com]", "1")]
    [InlineData("$o[$com]", "8")]
    [InlineData("$o[k]", "9")]
    [InlineData("$o.d", "2")]
    [InlineData("$o.none", "")]
    [InlineData("$o.a.b:x", "x:x")]
    [InlineData("$o.a.b##$i", "x1")]
    [InlineData("$o.n + 1", "51")]
    [InlineData("$o.n > 4", "1")]
    [InlineData("$o.n > 10", "1")]
    [InlineData("$l == [10]", "0")]
    [InlineData("\"<\" + $true", "<true")]
    public void ExpressionReader_Read_GivesTheValueOfPlantUml(string text, string expected) =>
        Assert.Equal(expected, Read(text).ToString());

    /// <summary>
    ///     Validates which kind of value an expression has: only a number counts as one in a sum.
    /// </summary>
    [Fact]
    public void ExpressionReader_Read_KindOfAValue_IsThatOfPlantUml()
    {
        Assert.Equal(5, Read("$com").Number);
        Assert.Equal(1, Read("\"a\" == 'a'").Number);
        Assert.Null(Read("\"5\"").Number);
        Assert.Equal((null, "5"), (Read("$o.n").Number, Assert.IsType<JsonScalar>(Read("$o.n").Json).Text));

        // A text in a JSON value is read again
        Assert.False(Assert.IsType<JsonScalar>(Read("$o.text").Json).IsString);
        Assert.IsType<JsonArray>(Read("$o.l").Json);
        Assert.Null(Read("$o.a.b").Json);
        Assert.Null(Read("foo.bar").Json);
    }

    /// <summary>
    ///     Validates that a word that begins with a digit is one text, where PlantUML loses its first digits, and that a
    ///     full stop behind a number stays.
    /// </summary>
    /// <param name="text">The expression.</param>
    /// <param name="expected">The text of its value.</param>
    [Theory]
    [InlineData("1.5", "1.5")]
    [InlineData("-1.5", "-1.5")]
    [InlineData("1e3", "1e3")]
    [InlineData("2e-3", "2e-3")]
    [InlineData("1.5E+3", "1.5E+3")]
    [InlineData("2e - 3", "2e3")]
    [InlineData("3rd", "3rd")]
    [InlineData("1.$com", "1.5")]
    [InlineData("$com. + 1", "5.1")]
    public void ExpressionReader_Read_WhatPlantUmlLoses_Stays(string text, string expected)
    {
        var value = Read(text);
        Assert.Equal((expected, null, null), (value.ToString(), value.Number, value.Json));
    }

    /// <summary>
    ///     Validates that a mistake is refused at the character that is wrong. PlantUML fails on each of them, or loses a
    ///     part of the expression.
    /// </summary>
    /// <param name="text">The expression.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="word">A part of the reason.</param>
    [Theory]
    [InlineData("", 1, "missing")]
    [InlineData("  ", 3, "missing")]
    // Numbers
    [InlineData("1 / 0", 3, "division by zero")]
    [InlineData("99999999999", 1, "too large")]
    [InlineData("1 + 2147483648", 5, "too large")]
    [InlineData("-(3)", 1, "'-'")]
    [InlineData("5 -- 3", 4, "'-'")]
    // Brackets
    [InlineData("(1 + 2", 1, "not closed")]
    [InlineData("1 + $f(1, (2)", 5, "'$f' is not closed")]
    [InlineData("1)", 2, "no '('")]
    [InlineData("()", 2, "a value is missing")]
    // Signs
    [InlineData("1 | 2", 3, "'|'")]
    [InlineData("!$com", 1, "'!'")]
    [InlineData("a:b", 2, "':'")]
    [InlineData("\u00e9", 1, "'\u00e9'")]
    [InlineData("a\U0001F600", 2, "'\U0001F600'")]
    [InlineData("5\t+ 3", 2, "'\t'")]
    [InlineData("50%", 3, "'%'")]
    [InlineData("1 +", 4, "a value is missing at the end")]
    [InlineData("* 2", 1, "a value is missing before '* 2'")]
    [InlineData("1 =< 2", 3, "'='")]
    [InlineData("$com = 2", 6, "'='")]
    // Two values, of which PlantUML loses the first
    [InlineData("5 6", 3, "without a sign")]
    [InlineData("\"x\" y", 5, "without a sign")]
    [InlineData("(1)(2)", 4, "without a sign")]
    [InlineData("1, 2", 2, "','")]
    [InlineData("(1, 2)", 3, "','")]
    // Texts
    [InlineData("1 + \"abc", 5, "not closed")]
    // Calls
    [InlineData("1 + nope(1)", 5, "no function 'nope'")]
    [InlineData("!%not(1)", 1, "no function '!%not'")]
    [InlineData("$f(1,)", 6, "a value is missing")]
    [InlineData("$f(,1)", 4, "a value is missing")]
    // Named arguments whose values PlantUML mixes up, or does not use
    [InlineData("$f(1, $k=2)", 7, "'$k' is a variable here")]
    [InlineData("$f(1, com = 2)", 7, "'com' is a variable here")]
    [InlineData("$f($a=1, $b=$g(2))", 13, "a call cannot follow")]
    [InlineData("$f(1, $b=1 == 1)", 12, "'='")]
    [InlineData("$f(1, $b=2, $b=3)", 15, "twice")]
    // JSON
    [InlineData("{\"a\": $com}", 7, "a value is missing")]
    [InlineData("[1] + 2", 5, "cannot follow")]
    [InlineData("[tr", 2, "a value is missing before 'tr'")]
    [InlineData("$l[5]", 3, "'[5]' leads nowhere")]
    [InlineData("$l[x]", 3, "'[x]' leads nowhere")]
    [InlineData("$l[-1]", 3, "not closed")]
    [InlineData("$o.l[$i + 1]", 5, "not closed")]
    [InlineData("$o[none]", 3, "'[none]' leads nowhere")]
    [InlineData("1 + $o.n.x", 9, "'.x' leads nowhere")]
    [InlineData("$o.none.x", 8, "'.x' leads nowhere")]
    [InlineData("$l.x", 3, "'.x' leads nowhere")]
    [InlineData("\"\" + $true.x", 6, "'true' cannot stand alone")]
    [InlineData("$o.a.[b] == \"x\"", 5, "the name of a member is missing")]
    [InlineData("$l.[0] == 10", 3, "the name of a member is missing")]
    [InlineData("1 + x$o.a.[b]", 10, "the name of a member is missing")]
    [InlineData("$o..n == 5", 3, "the name of a member is missing")]
    [InlineData("$o.a.b..", 7, "the name of a member is missing")]
    [InlineData("$o.", 3, "the name of a member is missing behind this full stop")]
    [InlineData("$o. /2", 3, "the name of a member is missing")]
    [InlineData("$o.a.b.", 7, "the name of a member is missing")]
    [InlineData("1 + $l[0].+1", 10, "the name of a member is missing")]
    [InlineData("$f($l.)", 6, "the name of a member is missing")]
    [InlineData("lib.$o. + 1", 7, "the name of a member is missing")]
    public void ExpressionReader_Read_Mistake_IsRefusedAtItsPlace(string text, int column, string word)
    {
        var error = Assert.Throws<PlantUmlException>(() => Read(text));

        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 1, column), (error.Code, error.Line, error.Column));
        Assert.Contains(word, error.Message, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(error.Hint));
    }

    /// <summary>
    ///     Validates that the smallest number divided by -1 wraps as in Java. In C# it is an error.
    /// </summary>
    [Fact]
    public void ExpressionReader_Read_SmallestNumberByMinusOne_Wraps()
    {
        Assert.Equal(int.MinValue, Read("-2147483648 / -1").Number);
        Assert.Equal(int.MinValue, Read("-2147483648 * -1").Number);
    }

    /// <summary>
    ///     Validates that numbers are read, written, and compared in one way, whatever the culture is.
    /// </summary>
    [Fact]
    public void ExpressionReader_Read_OtherCulture_ChangesNothing()
    {
        var culture = new CultureInfo("tr-TR") { NumberFormat = { NegativeSign = "~", NumberGroupSeparator = "0" } };
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            Assert.Equal("-3x", Read("(2 - 5) + \"x\"").ToString());
            Assert.Equal(-6, Read("2 * -3").Number);
            Assert.Equal("1", Read("\"I\" < \"i\"").ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates that an argument ends before its comma or its closing parenthesis, and that tabs are blanks there.
    /// </summary>
    [Fact]
    public void ExpressionReader_ReadArgument_EndsAtTheCommaOrTheParenthesis()
    {
        var statement = Statement("$p( $f(1, 2) +\t(3),$o.l[$i],'),' ) x");
        var reader = new ExpressionReader(new ExpressionTestNames(Variables));
        var index = 3;
        var values = new List<string>();
        while (statement.Text[index] != ')')
        {
            index++;
            values.Add(reader.ReadArgument(statement, ref index).ToString());
        }

        Assert.Equal(["f(1,2)3", "2", "),"], values);
        Assert.Equal(" x", statement.Text[(index + 1)..]);
    }

    /// <summary>
    ///     Validates that an argument that is missing, or whose call has no end, is refused at its place. A list cannot be
    ///     written out as an argument, because its comma ends the argument.
    /// </summary>
    /// <param name="text">The argument and what follows it.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="word">A part of the reason.</param>
    [Theory]
    [InlineData(")", 1, "missing")]
    [InlineData("1 + 2", 6, "')' of the call")]
    [InlineData("(1, 2)", 3, "','")]
    [InlineData("%size([1, 2]))", 12, "']'")]
    public void ExpressionReader_ReadArgument_Mistake_IsRefusedAtItsPlace(string text, int column, string word)
    {
        var index = 0;
        var error = Assert.Throws<PlantUmlException>(() => new ExpressionReader(new ExpressionTestNames(Variables)).ReadArgument(Statement(text), ref index));

        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, column), (error.Code, error.Column));
        Assert.Contains(word, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the condition of an <c>!assert</c> ends before its colon. As in PlantUML, a colon in a text in
    ///     quotes or inside a word does not end it.
    /// </summary>
    /// <param name="text">The condition and what follows it.</param>
    /// <param name="expected">The text of its value.</param>
    /// <param name="end">The index behind it.</param>
    [Theory]
    [InlineData("$com == 5 : \"t\"", "1", 10)]
    [InlineData("$com == 6:\"t\"", "0", 9)]
    [InlineData("\"a:b\" == \"a\":x", "0", 12)]
    [InlineData("$f(\"a:b\") : 1", "f(a:b,7)", 10)]
    [InlineData("[1] : \"t\"", "[1]", 4)]
    [InlineData("$o.a.b:x", "x:x", 8)]
    [InlineData("1 + 2", "3", 5)]
    public void ExpressionReader_ReadToColon_EndsAtTheColon(string text, string expected, int end)
    {
        var index = 0;
        var value = new ExpressionReader(new ExpressionTestNames(Variables)).ReadToColon(Statement(text), ref index);
        Assert.Equal((expected, end), (value.ToString(), index));
    }

    /// <summary>
    ///     Validates that a condition without a value, or with a colon where none can stand, is refused.
    /// </summary>
    /// <param name="text">The condition and what follows it.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="word">A part of the reason.</param>
    [Theory]
    [InlineData(": \"t\"", 1, "missing")]
    [InlineData("1 + : \"t\"", 5, "a value is missing")]
    [InlineData("(1 : 2)", 1, "not closed")]
    [InlineData("$com:\"t\"", 5, "':'")]
    public void ExpressionReader_ReadToColon_Mistake_IsRefusedAtItsPlace(string text, int column, string word)
    {
        var index = 0;
        var error = Assert.Throws<PlantUmlException>(() => new ExpressionReader(new ExpressionTestNames(Variables)).ReadToColon(Statement(text), ref index));

        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, column), (error.Code, error.Column));
        Assert.Contains(word, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a refusal has the place in the text of the diagram, in a statement of two lines and in one
    ///     with an inserted value, where the places are not those of the statement.
    /// </summary>
    /// <param name="source">The text of the diagram.</param>
    /// <param name="text">The statement.</param>
    /// <param name="origins">The index in the text of the diagram for each character, and for the end.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    [Theory]
    [InlineData("1 + \\\n  1 / 0", "1 +   1 / 0", new[] { 0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13 }, 2, 5)]
    [InlineData("1 + \\\n  $l[7]", "1 +   $l[7]", new[] { 0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13 }, 2, 5)]
    [InlineData("\nV + 1 / 0", "\"ab\" + 1 / 0", new[] { 1, 1, 1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, 2, 7)]
    [InlineData("\n1 + V", "1 + [1 2]", new[] { 1, 2, 3, 4, 5, 5, 5, 5, 5, 6 }, 2, 5)]
    public void ExpressionReader_Read_OtherOrigins_GiveThePlaceInTheText(string source, string text, int[] origins, int line, int column)
    {
        var index = 0;
        var error = Assert.Throws<PlantUmlException>(() =>
            new ExpressionReader(new ExpressionTestNames(Variables)).Read(new SourceStatement(text, origins, new SourceLines(source)), ref index));

        Assert.Equal((line, column), (error.Line, error.Column));
    }

    /// <summary>
    ///     Validates that after the refusal of a JSON value the index tells whether the value may go on in the next line:
    ///     it is the end then, and the place of the mistake else.
    /// </summary>
    /// <param name="text">The start of the value.</param>
    /// <param name="expected">The index.</param>
    [Theory]
    [InlineData("{", 1)]
    [InlineData("{\"a\": [1, ", 10)]
    [InlineData("{\"a\": \"x", 8)]
    [InlineData("[tr", 3)]
    [InlineData("[\"\\u00", 6)]
    [InlineData("[\"\\", 3)]
    [InlineData("[tx", 1)]
    [InlineData("[\"\\u0x", 2)]
    [InlineData("{\"a\" 1", 5)]
    [InlineData("[1] x", 4)]
    public void ExpressionReader_Read_JsonWithoutItsEnd_LeavesTheIndexAtTheMistake(string text, int expected)
    {
        var index = 0;
        Assert.Throws<PlantUmlException>(() => new ExpressionReader(new ExpressionTestNames(Variables)).Read(Statement(text), ref index));
        Assert.Equal(expected, index);
    }

    /// <summary>
    ///     Validates that many brackets inside each other end with a value or a refusal, on a stack of 1 MB.
    /// </summary>
    [Fact]
    public void ExpressionReader_Read_FiftyThousandParentheses_EndOnASmallStack()
    {
        const int Count = 50_000;
        string Many(string text) => string.Concat(Enumerable.Repeat(text, Count));
        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(_ =>
        {
            Assert.Equal(1, Read(Many("(") + "1" + Many(")")).Number);
            Assert.Equal(Count * 10, Read(Many("$g(") + "0" + Many(")")).Number);
            Assert.Equal(1, Assert.Throws<PlantUmlException>(() => Read("1" + Many(")"))).Line);
            Assert.Equal(Count, Assert.Throws<PlantUmlException>(() => Read(Many("("))).Column - 1);
            foreach (var text in new[] { Many("["), Many("{\"a\":"), "$l" + Many("["), Many("$l["), "x." + Many("$l[") })
            {
                Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, Assert.Throws<PlantUmlException>(() => Read(text)).Code);
            }
        });

        Assert.Null(error);
        Assert.InRange(bytes, 0, 300_000_000);
    }

    /// <summary>
    ///     Validates that a JSON value is charged by its characters, and a text that only could be one by its length.
    /// </summary>
    [Fact]
    public void ExpressionReader_Read_Json_IsChargedByItsLength()
    {
        var names = new ExpressionTestNames(new Dictionary<string, PreprocessorValue> { ["$a"] = PreprocessorValue.Of(new string('a', 30_000)) });
        var index = 0;
        _ = new ExpressionReader(names).Read(Statement($"[{string.Join(',', Enumerable.Repeat('1', 5_000))}]"), ref index);
        Assert.InRange(names.Charged, 80_000, 81_000);

        index = 0;
        var before = names.Charged;
        _ = new ExpressionReader(names).Read(Statement("$a.x"), ref index);
        Assert.InRange(names.Charged - before, 31_000, 33_000);
    }

    /// <summary>
    ///     Validates that a value that is too long is refused at the sign that makes it, and that the work of joining long
    ///     texts is charged.
    /// </summary>
    [Fact]
    public void ExpressionReader_Read_LongValue_IsRefusedWhereItIsMade()
    {
        var names = new ExpressionTestNames(new Dictionary<string, PreprocessorValue> { ["$a"] = PreprocessorValue.Of(new string('a', 30_000)) });
        var index = 0;
        Assert.Equal(30_001, new ExpressionReader(names).Read(Statement("$a + 1"), ref index).Length);
        Assert.InRange(names.Charged, 30_001, 31_000);

        index = 0;
        var error = Assert.Throws<PlantUmlException>(() => new ExpressionReader(names).Read(Statement("$a + $a"), ref index));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 1, 4), (error.Code, error.Line, error.Column));
    }

    /// <summary>
    ///     Reads a whole statement as an expression.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    private static PreprocessorValue Read(string text)
    {
        var index = 0;
        var value = new ExpressionReader(new ExpressionTestNames(Variables)).Read(Statement(text), ref index);
        Assert.Equal(text.Length, index);
        return value;
    }

    /// <summary>
    ///     Creates the statement of a text of one line.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The statement.</returns>
    private static SourceStatement Statement(string text) => new(text, [.. Enumerable.Range(0, text.Length + 1)], new SourceLines(text));

    /// <summary>
    ///     Reads a JSON value.
    /// </summary>
    /// <param name="text">The JSON.</param>
    /// <returns>The value.</returns>
    private static PreprocessorValue Json(string text) => PreprocessorValue.Of(JsonText.Read(text, default)!);
}
