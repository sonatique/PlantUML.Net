using System.Xml.Linq;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of <c>PreprocessorRun</c>, <c>RawLines</c> and <c>PreprocessorMemory</c> that the texts of PlantUML
///     (<see cref="PreprocessorReferenceTests"/>) do not cover: the places, the refusals, the limits, and what is drawn.
///     The marks in the comments, such as C9 or decision 6, only group the tests: the lists with them are not in the
///     repository.
/// </summary>
public partial class PreprocessorRunTests
{
    /// <summary>
    ///     Expands a text.
    /// </summary>
    /// <param name="text">The text, with or without <c>@startuml</c>.</param>
    /// <param name="limits">The limits, or null for the defaults.</param>
    /// <param name="include">The function that gives the files, or null for none.</param>
    /// <returns>The statements.</returns>
    private static IReadOnlyList<SourceStatement> Run(string text, PlantUmlLimits? limits = null, Func<string, string?>? include = null) =>
        Preprocessor.Run(text, limits ?? PlantUmlLimits.Default, CancellationToken.None, include).Block.Statements;

    /// <summary>
    ///     Gets the refusal of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="limits">The limits, or null for the defaults.</param>
    /// <param name="include">The function that gives the files, or null for none.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException Refused(string text, PlantUmlLimits? limits = null, Func<string, string?>? include = null) =>
        Assert.Throws<PlantUmlException>(() => Run(text, limits, include));

    /// <summary>
    ///     Validates that a word behind a <c>!</c> that is no directive is a text in a note, and a mistake outside one
    ///     (R13).
    /// </summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData("!important")]
    [InlineData("! if 0")]
    [InlineData("!endforeach")]
    public void PreprocessorRun_UnknownDirective_InANote_IsText(string line)
    {
        var note = PlantUmlDiagram.ToSvg($"@startuml\nA -> B\nnote over A\n{line}\nend note\n@enduml");
        Assert.Contains(line, XDocument.Parse(note).Descendants().Select(e => e.Value.Replace('\u00a0', ' ')));
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\nA -> B\n  {line}\n@enduml"));
        Assert.Equal((3, 3, $"'{line}' is not a sequence diagram statement"), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that a full stop behind a member ends its name, where PlantUML fails (J5, decision 6).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The line.</param>
    [Theory]
    [InlineData("see $o.a. Then", "see x. Then")]
    [InlineData("$l[0].", "5.")]
    [InlineData("$o.a.", "x.")]
    [InlineData("$o.c.", "{\"b\":2}.")]
    public void PreprocessorRun_NameInAMember_EndsAtAFullStop(string text, string expected) =>
        Assert.Equal(expected, Assert.Single(Run($"!$o = {{\"a\": \"x\", \"c\": {{\"b\": 2}}}}\n!$l = [5]\n{text}")).Text);

    /// <summary>
    ///     Validates that what a function makes is no call for the diagram in a text, nor for a text of one line (R16).
    /// </summary>
    /// <param name="body">The lines.</param>
    [Theory]
    [InlineData("note over A\n{{\nC -> D : %percent()upper(\"k\")\n}}\nend note")]
    [InlineData("note over A\n{{\nC -> D : %percent()upper(\"k\") \\\n\n}}\nend note")]
    [InlineData("A -> B : %percent()upper(\"k\")")]
    [InlineData(@"A -> B : x\n{{\nC -> D : %percent()upper(""k"")\n}}")]
    public void PreprocessorRun_ExpandedText_IsNotExpandedAgain(string body) =>
        Assert.Contains("%upper(\"k\")</text>", PlantUmlDiagram.ToSvg($"@startuml\nA -> B\n{body}\n@enduml").Replace("&quot;", "\"", StringComparison.Ordinal), StringComparison.Ordinal);

    /// <summary>
    ///     Validates that a diagram in a text of one line has no pause and no <c>!exit</c>, and that a comment there must
    ///     end: what stands behind them would be lost without a word (R16, decision 6).
    /// </summary>
    /// <param name="line">The line of the diagram in the text.</param>
    /// <param name="message">The reason.</param>
    [Theory]
    [InlineData("!exit", "'!exit' is not a sequence diagram statement")]
    [InlineData("$x", "'!exit' is not a sequence diagram statement")]
    [InlineData("@pause", "'@pause' is not a statement of a sequence diagram")]
    [InlineData("/' note", "the comment that starts here with /' has no end")]
    public void PreprocessorRun_DiagramInALine_LosesNothing(string line, string message)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n!$x = \"!exit\"\nA -> B : x\\n{{{{\\nC -> D : hi\\n{line}\\nC -> D : two\\n}}}}\n@enduml"));
        Assert.Equal((3, message), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a function cannot make the mark of a diagram in a text.
    /// </summary>
    [Fact]
    public void PreprocessorRun_MarkOfANestedDiagram_FromAFunction_IsNoMark()
    {
        const string Line = "A -> B : {{%chr(65007)0%chr(65007)";
        Assert.Equal("A -> B : {{\uFFFD0\uFFFD", Assert.Single(Run(Line)).Text);
        Assert.Contains("{{\uFFFD0\uFFFD", PlantUmlDiagram.ToSvg($"@startuml\n{Line}\n@enduml"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a carriage return from a function is a blank, as PlantUML shows it in a class or a note.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The lines.</param>
    [Theory]
    [InlineData("a%chr(13)b", "a b")]
    [InlineData("a%chr(13)%chr(10)b", "a", "b")]
    [InlineData("%chr(13)", "")]
    [InlineData("!$t = \"a\" + %chr(13)\n$t$t", "a a")]
    public void PreprocessorRun_CarriageReturn_IsABlank(string text, params string[] expected) =>
        Assert.Equal(expected, Run(text).Select(s => s.Text));

    /// <summary>
    ///     Validates that a character that a function makes ends in a drawing of good XML.
    /// </summary>
    /// <param name="character">The character.</param>
    [Theory]
    [InlineData("%chr(0)")]
    [InlineData("%chr(8)")]
    [InlineData("%chr(13)")]
    [InlineData("%chr(55357)")]
    [InlineData("%chr(56832)")]
    [InlineData("%chr(65535)")]
    [InlineData("]]%chr(62)")]
    public void PreprocessorRun_OddCharacter_LeavesGoodXml(string character)
    {
        var svg = PlantUmlDiagram.ToSvg($"@startuml\ntitle t{character}t\nparticipant \"p{character}p\" as P\nP -> B : a{character}b\nnote over P\nn{character}n\nend note\n@enduml");
        Assert.NotEmpty(XDocument.Parse(svg).Root!.Elements());
    }

    /// <summary>
    ///     Validates what a pause, <c>!exit</c> and a header leave out (R9 to R11): a tag counts when it starts its line as
    ///     it is written, where PlantUML joins the lines first, and a header without an end, or behind another line, is none.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The lines.</param>
    [Theory]
    [InlineData("a\n!exit\nb\n@unpause\nc", "a", "c")]
    [InlineData("a\n/' c '/ !exit\nb", "a", "!exit", "b")]
    [InlineData("!exit x\nb", "!exit x", "b")]
    [InlineData("---\na", "---", "a")]
    [InlineData("\n---\na\n---", "", "---", "a", "---")]
    [InlineData("---\n@pause\n---\nb", "---")]
    [InlineData("' c\n---\na\n---", "---", "a", "---")]
    [InlineData("---\na\n---/' c '/\nb", "---", "a", "---", "b")]
    [InlineData("a\n/'/\nb", "a", "", "b")]
    [InlineData("a\n/' c '/ @pause\nb", "a", "@pause", "b")]
    [InlineData("/'''a'''/@pauselines\nb", "@pauselines", "b")]
    [InlineData("a\n@pause \\/' c '/\n@unpause\nb", "a", "b")]
    [InlineData("a\n\u00a0@pause\n!exit\u00a0\nb", "a", "@pause", "!exit", "b")]
    [InlineData("a\n\u001c@pause\nb\n\u001f@unpause\nc\n\u001d!exit\u001e\nd", "a", "c")]
    [InlineData("a\n@pause\nx \\\n @unpause\nb", "a", "b")]
    [InlineData("a\n' b \\\n@pause\nc", "a")]
    [InlineData("a\n@pause\n/' x\n@unpause\nb\n/' y '/\nc", "a", "b", "c")]
    [InlineData("@startuml\na\n@pause\n/' x\n@unpause\nb\n@enduml", "a", "b")]
    [InlineData("@startuml\n@pause\n@unpause\n/' x\n@enduml\n'/\nb\n@enduml", "b")]
    [InlineData("@startuml\n/' x\n@pause\n'/\n/' y\n@enduml\n'/\nb\n@enduml", "b")]
    [InlineData("@pause\n' @unpause\n@startuml\nb\n@enduml\n@pause\n' @unpause", "b")]
    [InlineData("a\n@pause\n@append ' x\n' @a /' c '/ y /'''m'''/ z\n@unpause\nb", "a", "y  z", "b")]
    [InlineData("a\n@pause\n@append x \\\n' c\ny\n@unpause\nb", "a", "x y", "b")]
    [InlineData("a\n@pause\n@append x \\\n@unpause\ny", "a", "x @unpause")]
    [InlineData("a\n@pause\n@append b \\\n' c", "a", "b")]
    [InlineData("a \\\n@pause\nb", "a @pause", "b")]
    [InlineData("a \\\n' c\n@pause\nb", "a")]
    [InlineData("a \\\nb \\/' c '/\nd \\/' c '/\ne", "a b d e")]
    [InlineData("a\n!exit \\\n' c\nx\nb", "a", "!exit", "x", "b")]
    [InlineData("a\n!ex\\\nit\nb", "a", "!exit", "b")]
    [InlineData("a\nb \\", "a", "b \\")]
    [InlineData("a\n!exit \nb", "a")]
    [InlineData("a\n@pause\n\\append x\n@unpause", "a", "x")]
    public void PreprocessorRun_WhatIsLeftOut_IsThatOfPlantUml(string text, params string[] expected) =>
        Assert.Equal(expected, Run(text).Select(s => s.Text));

    /// <summary>
    ///     Validates that the marks of functions such as <c>%newline()</c> are shown in the title of the drawing and in a
    ///     message as an author writes them.
    /// </summary>
    [Fact]
    public void PreprocessorRun_LineMark_IsNeverInTheTitleOrAMessage()
    {
        Assert.Contains(@"<title>a\nb</title>", PlantUmlDiagram.ToSvg("@startuml\ntitle a%newline()b\nA -> B\n@enduml"), StringComparison.Ordinal);
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\nnope a%newline()b\n@enduml"));
        Assert.Equal((3, 1, @"'nope a\nb' is not a statement of a sequence diagram"), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that a refusal names the place in the author's text: behind a replaced name, behind a joined line, and
    ///     in a line of a JSON value (E4).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    [Theory]
    [InlineData("!$a = \"a long value\"\nA -> B : $a $a %upper()", 2, 16)]
    [InlineData("A -> B : \\\n x %upper()", 2, 4)]
    [InlineData("!$a = 1 \\\n  + 2 \\\n  + * 3", 3, 5)]
    [InlineData("!$o = {\n  \"a\": 1,\n    \"b\": nope x\n}", 3, 10)]
    [InlineData("!$o = [1,\n' a comment\n  2, /' and one '/\n 3 4]", 4, 4)]
    [InlineData("!$o = {\"a\": 1}\n!$k = \"a\"\nA -> B : $o[$k].b", 3, 16)]
    [InlineData("!$o = [1,\n  2", 2, 4)]
    [InlineData("a\n@pause\n @append /' c\n@unpause", 3, 10)]
    [InlineData("a\n@pause\n' @append b %upper()\n@unpause", 3, 13)]
    [InlineData("a\n@pause\n@append b \\\n /' c\n@unpause\nd '/", 4, 2)]
    [InlineData("a \\\n@pause\n /' b\n@unpause\nc", 3, 2)]
    [InlineData("!define X a \\\n %upper()", 2, 2)]
    public void PreprocessorRun_Refusal_NamesTheColumn(string text, int line, int column)
    {
        var ex = Refused(text);
        Assert.Equal((line, column), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates each refusal of a line: the place, which is never line 0, and the reason.
    /// </summary>
    /// <param name="text">The line, behind two lines with variables.</param>
    /// <param name="column">The column, or a negative one in the line below.</param>
    /// <param name="words">Words of the reason.</param>
    [Theory]
    [InlineData("!local $b = 1", 1, "needs a function or a procedure around it")] // V1
    [InlineData("!LOCAL $b = 1", 1, "needs a function or a procedure around it")] // R7
    [InlineData("!$a-b = 1", 4, "'-' cannot stand in a name")]
    [InlineData("!$b = ", 7, "the expression is missing")]
    [InlineData("!$b = 5 6", 9, "two values stand side by side")] // D6
    [InlineData("!$b = 5 $o[$k]", 9, "two values stand side by side")]
    [InlineData("!$b = 5 [1]", 9, "two values stand side by side, without a sign before '[1]'")]
    [InlineData("!$b = 5 ]", 9, "']' cannot stand in an expression")]
    [InlineData("!$b = 5 $o|[$k]", 11, "'|' cannot stand in an expression")]
    [InlineData("!$b = 3 ' c", 9, "two values stand side by side")] // R3
    [InlineData("!undef", 7, "the '!undef' has no name")] // V10
    [InlineData("!undef 5", 8, "the '!undef' has no name")]
    [InlineData("!define -x 5", 9, "the '!define' has no name")] // M1
    [InlineData("!option", 8, "the '!option' has no name")] // D4
    [InlineData("!option 5", 9, "the '!option' has no name")]
    [InlineData("!DEFINE X 1", 1, "'!DEFINE' is not written in small letters")] // R7
    [InlineData("!Undef $a", 1, "'!Undef' is not written in small letters")]
    [InlineData("!LOG x", 1, "'!LOG' is not written in small letters")]
    [InlineData("!Assert 1", 1, "'!Assert' is not written in small letters")]
    [InlineData("!Dump_Memory", 1, "'!Dump_Memory' is not written in small letters")]
    [InlineData("!OPTION x", 1, "'!OPTION' is not written in small letters")]
    [InlineData("!assert $a == 1 : \"text \" + 3", 1, "the '!assert' does not hold: text 3")] // D3
    [InlineData("!assert 0", 1, "the '!assert' does not hold")]
    [InlineData("!assert", 8, "the expression is missing")]
    [InlineData("!assert 0 : \"a", 13, "the text is not closed")]
    [InlineData("!log a %upper()", 8, "'%upper' takes 1 argument, and not 0")] // D1
    [InlineData("A -> B : %upper(\"a\"", 20, "the ')' of the call is missing")]
    [InlineData("A -> B : $o.x", 12, "'.x' leads nowhere")] // J9
    [InlineData("A -> B : $o[9]", 12, "'[9]' leads nowhere")]
    [InlineData("!$b = [1,\n\n2]", -1, "an empty line stands in a JSON value")] // J2
    [InlineData("!$b = [1,\n  \n2]", -3, "an empty line stands in a JSON value")]
    [InlineData("!$b = {\"a\":\nA -> B", -1, "a value is missing before 'A -> B")]
    [InlineData("!$b = [1, 2]]", 13, "']' cannot follow the JSON value")]
    [InlineData("@pause\n' @unpause", -3, "an '@unpause' has to start its line")] // R10
    [InlineData("@pause\n  * @unpause", -5, "an '@unpause' has to start its line")]
    [InlineData("!exit\n<b>\\unpause", -4, "an '@unpause' has to start its line")]
    [InlineData("@pause\nx @unpause", -3, "an '@unpause' has to start its line")]
    [InlineData("!theme plain", 1, "'!theme' is not supported")]
    [InlineData("!include x.puml", 1, "'!include' is refused: a diagram reads no file")]
    [InlineData("!import x", 1, "'!import' is refused: a diagram reads no file")]
    public void PreprocessorRun_Refusal_HasAPlaceAndAReason(string text, int column, string words)
    {
        var ex = Refused($"!$a = 5\n!$o = [1, 2]\n{text}\nlast");
        Assert.Contains(words, ex.Message, StringComparison.Ordinal);
        Assert.Equal(column < 0 ? (4, -column) : (3, column), (ex.Line, ex.Column));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that the lines behind a value that a line feed divides have the place of the name that brought it, and
    ///     that a line that joins two keeps the place of each character.
    /// </summary>
    [Fact]
    public void PreprocessorRun_DividedLine_HasThePlaceOfTheName()
    {
        var lines = Run("!$t = \"a\" + %chr(10) + \" b\"\n  x $t y\nend");
        Assert.Equal([("  ", "x a"), (" ", "b y"), ("", "end")], lines.Select(s => (s.Indent, s.Text)));
        Assert.Equal([new(2, 3), new(2, 5), new(3, 1)], lines.Select(s => s.Location));
        Assert.Equal(new PlantUmlLocation(2, 8), lines[1].Locate(2));
    }

    /// <summary>
    ///     Validates the blanks of a line without a text: an empty value leaves those around its name, a line of blanks
    ///     alone has its own, and one that is no plain blank stays in the line.
    /// </summary>
    [Fact]
    public void PreprocessorRun_LineOfBlanks_KeepsTheirNumber()
    {
        var lines = Run("!$x = \"\"\n$x\n  $x\n    \n$x \u00a0 $x");
        Assert.Equal([(0, ""), (2, ""), (4, ""), (3, " \u00a0 ")], lines.Select(s => (s.Blanks, s.Trail)));
        Assert.All(lines, s => Assert.Equal(string.Empty, s.Text));
        Assert.Equal(2, lines[1].WithIndex(1).Blanks);
    }

    /// <summary>
    ///     Validates that the lines of a JSON value are joined with the blanks before them (J2).
    /// </summary>
    [Fact]
    public void PreprocessorRun_JsonLines_KeepTheirBlanks() => Assert.Equal("a  b", Assert.Single(Run("!$o = [\"a\n  b\"]\n$o[0]")).Text);

    /// <summary>
    ///     Validates that a word of the scope is a name when no other name follows it.
    /// </summary>
    [Fact]
    public void PreprocessorRun_VariableNamedLocal_HasAValue() => Assert.Equal("5 x", Assert.Single(Run("!local = 5\nlocal x")).Text);

    /// <summary>
    ///     Validates that <c>%breakline()</c> divides a line in which more diagrams close than open.
    /// </summary>
    [Fact]
    public void PreprocessorRun_BreaklineBehindAClosedDiagram_DividesTheLine() =>
        Assert.Equal(["a }} b", "c"], Run("a }} b%breakline()c").Select(s => s.Text));

    /// <summary>
    ///     Validates that a number that is not whole is a text, and that one with its sign is read as before (decision 6).
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("1.5")]
    [InlineData("1e3")]
    [InlineData("+5")]
    [InlineData("-.5")]
    [InlineData("-3")]
    public void PreprocessorRun_Number_IsDrawnAsWritten(string value) => Assert.Equal(value, Assert.Single(Run($"!$n = {value}\n$n")).Text);

    /// <summary>
    ///     Validates that a name knows its first spelling in a line, and both in an expression (V9).
    /// </summary>
    [Fact]
    public void PreprocessorMemory_Name_HasOneValueForBothSpellings()
    {
        var memory = new PreprocessorMemory();
        memory.Set("$b", PreprocessorValue.Of("5"), VariableScope.None);
        memory.Set("b", PreprocessorValue.Of("6"), VariableScope.Global);
        Assert.Equal(["6", "6", "6", null], new[] { memory.Get("b"), memory.Get("$b"), memory.GetAsWritten("$b"), memory.GetAsWritten("b") }.Select(v => v?.ToString()));
        Assert.True(memory.Remove("b"));
        Assert.False(memory.Remove("$b"));
        Assert.True(memory.IsEmpty);
    }

    /// <summary>
    ///     Validates that the work of the reading counts for the drawing: together they need as much as the one and the
    ///     other.
    /// </summary>
    [Fact]
    public void PreprocessorRun_WorkOfReading_CountsForTheDrawing()
    {
        const string Diagram = "A -> B : 6\n@enduml";
        var text = $"@startuml\n!$x = 1 + 2 + 3\n{Diagram.Replace("6", "$x", StringComparison.Ordinal)}";
        var reading = Preprocessor.Run(text, PlantUmlLimits.Default, CancellationToken.None).Work.Used;
        Assert.InRange(reading, 1, 1_000);
        Assert.Equal(reading + LeastWork($"@startuml\n{Diagram}"), LeastWork(text));

        static long LeastWork(string text)
        {
            var (low, high) = (1L, 100_000L);
            while (low < high)
            {
                var limits = new PlantUmlLimits { MaxLayoutWork = (low + high) / 2 };
                if (Record.Exception(() => PlantUmlDocument.Parse(text, limits).LayoutPages()) is null)
                {
                    high = limits.MaxLayoutWork;
                }
                else
                {
                    low = limits.MaxLayoutWork + 1;
                }
            }

            return low;
        }
    }

    /// <summary>
    ///     Validates that the work is charged before the memory is taken, and that a value stops at its limit.
    /// </summary>
    /// <param name="line">The line, in which <c>#</c> stands for the name of a long value 1,000 times.</param>
    /// <param name="work">The largest work.</param>
    /// <param name="place">The place of the refusal.</param>
    /// <param name="words">Words of the reason.</param>
    [Theory]
    [InlineData("!$b = x.#", 50_000_000, "2:11", "a value is longer than the limit of 50000 characters")]
    [InlineData("!log #", 50_000_000, "2:8", "a value is longer than the limit of 50000 characters")]
    [InlineData("!define B #", 50_000_000, "2:11", "the values of the '!define' lines are together longer than the limit of 50000 characters")]
    [InlineData("x #", 50_000_000, "0:0", "the diagram is longer than the limit of 50000 characters after preprocessing")]
    [InlineData("x $a", 31_000, "2:3", "the text needs too much work to expand")]
    [InlineData("!$b = $a + $a", 31_000, "2:", "the text needs too much work to expand")]
    public void PreprocessorRun_LongValues_AreRefusedBeforeTheyTakeMemory(string line, long work, string place, string words)
    {
        var text = $"!$a = \"{new string('x', 30_000)}\"\n{line.Replace("#", string.Concat(Enumerable.Repeat("$a", 1_000)), StringComparison.Ordinal)}";
        var before = GC.GetAllocatedBytesForCurrentThread();
        var ex = Refused(text, new PlantUmlLimits { MaxLayoutWork = work });
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 5_000_000);
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, words), (ex.Code, ex.Message));
        Assert.StartsWith(place, $"{ex.Line}:{ex.Column}", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a variable without a name stands nowhere, as in PlantUML. (It stood between all signs without end,
    ///     until the limit of the whole diagram, which has no place.)
    /// </summary>
    [Fact]
    public void PreprocessorRun_VariableWithoutAName_StandsNowhere() =>
        Assert.Equal(@"A : $ 5 \n $b", Assert.Single(Run("!$x = %set_variable_value(\"\", 7)\nA : $ 5 \\n $b")).Text);

    /// <summary>
    ///     Validates that a line feed for each character of a value counts, though its lines are empty.
    /// </summary>
    [Fact]
    public void PreprocessorRun_ManyEmptyLines_AreRefused()
    {
        var text = $"!$n = %chr(10)\n!$t = {string.Join(" + ", Enumerable.Repeat("$n", 90))} + \".\"\n$t";
        Assert.Equal(91, Run(text).Count);
        Assert.Contains("longer than the limit of 170 characters after", Refused($"{text}\n$t", new PlantUmlLimits { MaxTextSize = 170 }).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that what takes time counts as work, also where it makes no text: a hostile text could repeat it.
    /// </summary>
    /// <param name="setup">The line before.</param>
    /// <param name="cheap">A line.</param>
    /// <param name="dear">The line with 1,000 units of work more.</param>
    /// <param name="much">What each <c>#</c> stands for, 1,000 times, and each <c>|</c> in one line.</param>
    [Theory]
    [InlineData("!$o = {\"a\": \"#\", \"b\": 1}", "$o.b", "$o.b $o.b $o.b", "32 letters are in this short text")]
    [InlineData("!$e = \"\"", "x", "#", "$e")]
    [InlineData("!$o = {\"a\": 1, \"#\": 1}", "$o[a]", "$o[#]$o[#]", "k")]
    [InlineData("a", "!$o = [|1]", "!$o = [#1]", "\n1,")]
    public void PreprocessorRun_WorkWithoutAText_Counts(string setup, string cheap, string dear, string much)
    {
        Assert.InRange(Work(dear) - Work(cheap), 1_000, 10_000);

        long Work(string line)
        {
            var text = string.Concat(Enumerable.Repeat(much, 1_000));
            line = $"{setup}\n{line}".Replace("|", text.Replace("\n", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
            return Preprocessor.Run(line.Replace("#", text, StringComparison.Ordinal), PlantUmlLimits.Default, CancellationToken.None).Work.Used;
        }
    }

    /// <summary>
    ///     Validates that a canceled call ends, also in the middle of a line.
    /// </summary>
    [Fact]
    public void PreprocessorRun_Canceled_Ends()
    {
        var canceled = new CancellationToken(canceled: true);
        Assert.Throws<OperationCanceledException>(() => Preprocessor.Run("!$a = 1", PlantUmlLimits.Default, canceled));
        Assert.Throws<OperationCanceledException>(() => new PreprocessorRun(PlantUmlLimits.Default, new LayoutWork(), canceled).Charge(1, default));
    }
}
