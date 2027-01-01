using System.Xml.Linq;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <content>
///     The conditions and the loops.
/// </content>
public partial class PreprocessorRunTests
{
    /// <summary>
    ///     Validates that nothing in a branch that does not run is read, so that nothing in it is a mistake (C4, C5, I20).
    ///     PlantUML reads an <c>!ifdef</c> there, and the <c>!elseif</c> of an inner <c>!if</c>.
    /// </summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData("!theme x")]
    [InlineData("!include <x>")]
    [InlineData("!include x.puml")]
    [InlineData("A : %getenv(\"P\")")]
    [InlineData("!if garbage + )\n!endif")]
    [InlineData("!if garbage + )\n!elseif garbage + )\n!else\nx\n!endif")]
    [InlineData("!ifdef + )\n!endif")]
    [InlineData("!ifndef\n!endif")]
    [InlineData("!IF 1\n!endif")]
    [InlineData("!$a = {")]
    [InlineData("!define F(a")]
    [InlineData("!while 1")]
    [InlineData("!foreach")]
    [InlineData("!endwhile\n!endfor")]
    public void PreprocessorRun_FalseBranch_IsNotLookedAt(string line)
    {
        Assert.Equal(["A -> B"], Run($"!if 0\n{line}\n!endif\nA -> B").Select(s => s.Text));
        Assert.Equal(["A -> B"], Run($"!if 1\nA -> B\n!elseif garbage + )\n{line}\n!else\n{line}\n!endif").Select(s => s.Text));
    }

    /// <summary>
    ///     Validates that a block whose end is missing is refused at its start (C9, L9, decision 6): PlantUML loses the
    ///     rest of the text, or runs one turn. An <c>!if</c> whose open branch runs loses nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="words">The reason.</param>
    [Theory]
    [InlineData("A\n  !if 0\nB", 2, "the '!if' has no '!endif'")]
    [InlineData("!if 1\nA\n!else\nB", 1, "the '!if' has no '!endif'")]
    [InlineData("!if 1\n!ifdef X\nA", 2, "the '!ifdef' has no '!endif'")]
    [InlineData("!if 0\n!if 1\n!endif\nA", 1, "the '!if' has no '!endif'")]
    [InlineData("!if 1\n!if 0\n!if 1\nA", 2, "the '!if' has no '!endif'")]
    [InlineData("!ifndef X\n!elseif 1\n!endif\n!ifndef X\n!elseif 1\nA", 4, "the '!ifndef' has no '!endif'")]
    [InlineData("A\n!while 1\nB", 2, "the '!while' has no '!endwhile'")]
    [InlineData("A\n!while 0\nB", 2, "the '!while' has no '!endwhile'")]
    [InlineData("!while 0\n!while 0\n!endwhile\nB", 1, "the '!while' has no '!endwhile'")]
    [InlineData("A\n!foreach $i in [1]\nB", 2, "the '!foreach' has no '!endfor'")]
    [InlineData("A\n!foreach $i in []\nB", 2, "the '!foreach' has no '!endfor'")]
    [InlineData("!foreach $i in [1]\nB\n!endforeach", 1, "the '!foreach' has no '!endfor'")]
    [InlineData("!foreach $i in [1, 2]\n!if $i == 1\n!endfor\n!endif\nB", 1, "the '!foreach' has no '!endfor'")]
    [InlineData("!foreach $i in [1, 2]\n!if $i == 1\n!endfor\nB", 2, "the '!if' has no '!endif'")]
    [InlineData("!while 0\n!if 0\n!endwhile\nB", 2, "the '!if' has no '!endif'")]
    public void PreprocessorRun_BlockWithoutEnd_IsRefusedAtItsStart(string text, int line, string words)
    {
        var ex = Refused(text);
        Assert.Equal((line, words), (ex.Line, ex.Message));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that the end of an <c>!if</c> may be missing when its open branch runs (C9).
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("!if 1\nA -> B")]
    [InlineData("!if 0\n!else\nA -> B")]
    [InlineData("!if 0\n!elseif 1\n!ifndef X\nA -> B")]
    [InlineData("!foreach $i in [1, 2]\n!if 1\n!endfor\nA -> B")]
    public void PreprocessorRun_ConditionWithoutEnd_ThatRuns_IsDrawn(string text) => Assert.Equal("A -> B", Assert.Single(Run(text)).Text);

    /// <summary>
    ///     Validates that the end of a block that did not begin is refused there (C8, L6, L9).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="words">The reason.</param>
    [Theory]
    [InlineData("A\n  !endif", 2, "no '!if' is open for this '!endif'")]
    [InlineData("A\n!else", 2, "no '!if' is open for this '!else'")]
    [InlineData("A\n!elseif garbage + )", 2, "no '!if' is open for this '!elseif'")]
    [InlineData("A\n!endwhile", 2, "no '!while' is open for this '!endwhile'")]
    [InlineData("A\n!endfor", 2, "no '!foreach' is open for this '!endfor'")]
    [InlineData("!while 0\n!endfor\n!endwhile\n!foreach $i in []\n!endwhile\n!endfor", 5, "no '!while' is open for this '!endwhile'")]
    [InlineData("!while 0\n!endfor\n!endwhile\n!ENDFOR", 4, "no '!foreach' is open for this '!ENDFOR'")]
    [InlineData("!$i = 0\n!if 1\n!while $i < 2\n!$i = $i + 1\n!endif\n!endwhile", 5, "no '!if' is open for this '!endif'")]
    public void PreprocessorRun_EndWithoutBeginning_IsRefused(string text, int line, string words)
    {
        var ex = Refused(text);
        Assert.Equal((line, words), (ex.Line, ex.Message));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates each refusal of a line that begins or goes on with a block: the place and the reason.
    /// </summary>
    /// <param name="text">The line, behind two lines with variables.</param>
    /// <param name="column">The column.</param>
    /// <param name="words">Words of the reason.</param>
    [Theory]
    [InlineData("!if", 4, "the expression is missing")]
    [InlineData("!if 1 A -> B", 7, "two values stand side by side")] // C7
    [InlineData("!if garbage + )", 15, "a value is missing before ')'")]
    [InlineData("!IF 1", 1, "'!IF' is not written in small letters")] // R7
    [InlineData("!Ifdef X", 1, "'!Ifdef' is not written in small letters")]
    [InlineData("!ifnDef X", 1, "'!ifnDef' is not written in small letters")]
    [InlineData("!ifdef", 7, "a name is missing at the end")] // C2
    [InlineData("!ifdef a &", 11, "a name is missing at the end")]
    [InlineData("!ifdef a + b", 10, "'&' or '|' is missing before '+ b'")]
    [InlineData("!ifdef a b", 10, "'&' or '|' is missing before 'b'")]
    [InlineData("!ifdef (a | b))", 15, "'&' or '|' is missing before ')'")]
    [InlineData("!ifdef a !b", 10, "'&' or '|' is missing before '!b'")]
    [InlineData("!ifdef a | | | b", 14, "a name is missing before '| b'")]
    [InlineData("!ifdef ()", 9, "a name is missing before ')'")]
    [InlineData("!ifdef %upper", 8, "a name is missing before '%upper'")]
    [InlineData("!ifdef $\U0001F600", 9, "'&' or '|' is missing before '\U0001F600'")]
    [InlineData("!ifndef", 8, "the '!ifndef' has no name")] // C3
    [InlineData("!ifndef (a)", 9, "the '!ifndef' has no name")]
    [InlineData("!ifndef 5", 9, "the '!ifndef' has no name")]
    [InlineData("!while", 7, "the expression is missing")]
    [InlineData("!While 0", 1, "'!While' is not written in small letters")]
    [InlineData("!while 0 x", 10, "two values stand side by side")]
    [InlineData("!foreach", 9, "the '!foreach' has no name")]
    [InlineData("!FOREACH $i in []", 1, "'!FOREACH' is not written in small letters")]
    [InlineData("!foreach [1]", 10, "the '!foreach' has no name")]
    [InlineData("!foreach $i", 12, "the '!foreach' has no 'in' behind its name")]
    [InlineData("!foreach $i of $o", 13, "the '!foreach' has no 'in' behind its name")]
    [InlineData("!foreach $i IN [1]", 13, "the '!foreach' has no 'in' behind its name")]
    [InlineData("!foreach in [1]", 13, "the '!foreach' has no 'in' behind its name")]
    [InlineData("!foreach $i in", 15, "the expression is missing")]
    [InlineData("!foreach $i in [1] x", 20, "'x' cannot follow the JSON value")]
    [InlineData("!foreach $i in [1, x]", 20, "a value is missing before 'x]'")]
    [InlineData("!foreach $i in $o x", 19, "two values stand side by side")]
    [InlineData("!foreach $i in $o[0]", 16, "'1' is no list and no object")]
    public void PreprocessorRun_StartOfABlock_WithAMistake_IsRefused(string text, int column, string words)
    {
        var ex = Refused($"!$a = 5\n!$o = [1, 2]\n{text}\nx\n!endif\n!endwhile\n!endfor");
        Assert.Contains(words, ex.Message, StringComparison.Ordinal);
        Assert.Equal((3, column), (ex.Line, ex.Column));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that a path without its last name is refused in an expression, where it would choose another branch than
    ///     in PlantUML, which takes it as an empty text or fails. In a line of text the full stop ends a sentence.
    /// </summary>
    /// <param name="text">The line, behind a line with a variable.</param>
    /// <param name="column">The column, or zero when the line stays.</param>
    [Theory]
    [InlineData("!if $o.\nA\n!endif", 7)]
    [InlineData("!while $o.a. == 5\n!endwhile", 12)]
    [InlineData("!foreach $i in $o.b.\n!endfor", 20)]
    [InlineData("!$x = lib.$o. + 1", 13)]
    [InlineData("A %strlen($o.) x", 13)]
    [InlineData("$o.a. x", 0)]
    [InlineData("!define D $o.a. x\nD", 0)]
    [InlineData("!log $o. x\n$o.a. x", 0)]
    public void PreprocessorRun_FullStopWithoutAMember_IsRefusedInAnExpression(string text, int column)
    {
        text = $"!$o = {{\"a\": 5, \"b\": {{}}}}\n{text}";
        if (column == 0)
        {
            Assert.Equal("5. x", Assert.Single(Run(text)).Text);
            return;
        }

        var ex = Refused(text);
        Assert.Equal((2, column, "the name of a member is missing behind this full stop"), (ex.Line, ex.Column, ex.Message));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates the refusal of an <c>!elseif</c>, which is read only when no branch before it was true.
    /// </summary>
    [Fact]
    public void PreprocessorRun_ElseIf_IsReadWhenItsTurnComes()
    {
        var ex = Refused("!if 0\n!elseif 1 2\n!endif");
        Assert.Equal((2, 11), (ex.Line, ex.Column));
        Assert.Equal((2, "'!ELSEIF' is not written in small letters"), (Refused("!if 0\n!ELSEIF 1\n!endif") is var e ? e.Line : 0, e.Message));
        Assert.Empty(Run("!if 1\n!ELSEIF 1 2\n!endif"));
    }

    /// <summary>
    ///     Validates that a no-break space or a tab between the parts of a condition is a blank, as beside the parts of
    ///     the other directives. PlantUML breaks there.
    /// </summary>
    /// <param name="condition">The condition.</param>
    [Theory]
    [InlineData("X\t&\tX")]
    [InlineData("\u00a0X\u00a0| Y")]
    public void PreprocessorRun_IfDef_KnowsAllBlanks(string condition) =>
        Assert.Equal("A", Assert.Single(Run($"!define X\n!ifdef {condition}\nA\n!endif")).Text);

    /// <summary>
    ///     Validates conditions whose parts all count: the name before a parenthesis, the <c>!</c> before one, and the first
    ///     of three names.
    /// </summary>
    /// <param name="condition">The condition; only FLAG is defined.</param>
    /// <param name="expected">Whether it holds.</param>
    [Theory]
    [InlineData("NOPE & (FLAG)", false)]
    [InlineData("!(FLAG)", false)]
    [InlineData("FLAG | NOPE | NOPE", true)]
    public void PreprocessorRun_IfDef_CountsAllParts(string condition, bool expected) =>
        Assert.Equal(expected ? 1 : 0, Run($"!define FLAG\n!ifdef {condition}\nA\n!endif").Count);

    /// <summary>
    ///     Validates the number of turns (L5): PlantUML counts how often the loops of a text go back, all together.
    /// </summary>
    /// <param name="turns">The turns of each loop, one after the other.</param>
    /// <param name="refusedAt">The line of the refusal, or zero.</param>
    [Theory]
    [InlineData(new[] { 1000 }, 0)]
    [InlineData(new[] { 1001 }, 3)]
    [InlineData(new[] { 500, 501 }, 0)]
    [InlineData(new[] { 600, 600 }, 7)]
    public void PreprocessorRun_Turns_AreCountedAsInPlantUml(int[] turns, int refusedAt)
    {
        var whiles = string.Join('\n', turns.Select(n => $"!while $i{n} < {n}\n!$i{n} = $i{n} + 1\n!endwhile\nA $i{n}"));
        var lists = string.Join('\n', turns.Select(n => $"!foreach $i in [{string.Join(',', Enumerable.Range(1, n))}]\n\n!endfor\nA $i"));
        var starts = string.Concat(turns.Distinct().Select(n => $"!$i{n} = 0\n"));

        // (the first lines give the counters their values)
        Check(starts + whiles, turns.Distinct().Count());
        Check(lists, 0);

        void Check(string text, int before)
        {
            // Two loops with one counter would be one loop
            text = turns is [600, 600] && before > 0 ? text.Replace("A $i600\n", "!$i600 = 0\n", StringComparison.Ordinal) : text;
            if (refusedAt == 0)
            {
                Assert.Equal(turns.Select(n => $"A {n}"), Run(text).Select(s => s.Text).Where(t => t.Length > 0));
                return;
            }

            var ex = Refused(text);
            Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, refusedAt + before, 1), (ex.Code, ex.Line, ex.Column));
            Assert.Equal("the loops go back more than 999 times", ex.Message);
        }
    }

    /// <summary>
    ///     Validates that loops inside each other are counted together, and that an endless one ends (L5).
    /// </summary>
    [Fact]
    public void PreprocessorRun_TurnsOfNestedLoops_AreCountedTogether()
    {
        var list = $"[{string.Join(',', Enumerable.Range(1, 35))}]";
        Assert.Equal(3, Refused($"!foreach $i in {list}\n!foreach $k in {list}\n!endfor\n!endfor").Line);
        Assert.Equal(2, Refused("!while 1\n!endwhile").Line);
        Assert.Empty(Run("!$i = 0\n!while $i < 31\n!$i = $i + 1\n!foreach $k in [1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30]\n!endfor\n!endwhile"));
    }

    /// <summary>
    ///     Validates that a refusal in a loop has the line of the body, whatever the turn (E3), and one of a condition that
    ///     fails in a later turn the place in the condition.
    /// </summary>
    [Fact]
    public void PreprocessorRun_RefusalInALoop_HasTheLineOfTheBody()
    {
        var ex = Refused("!foreach $i in [1, 2]\nA -> B : $i\n  !assert $i == 1 : \"no \" + $i\n!endfor");
        Assert.Equal((3, 3, "the '!assert' does not hold: no 2"), (ex.Line, ex.Column, ex.Message));
        ex = Refused("!$i = 2\n!while 6 / $i > 0\n!$i = $i - 1\n!endwhile");
        Assert.Equal((2, 10, "a division by zero"), (ex.Line, ex.Column, ex.Message));
        ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\n!foreach $i in [\"A -> B\", \"nope\"]\n  $i\n!endfor\n@enduml"));
        Assert.Equal((4, 3, "'nope' is not a statement of a sequence diagram"), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that the reason names the JSON value when its lines, taken up to a bracket that never comes, go on in
    ///     a loop until a limit is reached. A mistake that they run into before is the reason itself.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column.</param>
    /// <param name="words">Words of the reason.</param>
    [Theory]
    [InlineData("!$i = 0\n!while $i < 2\n!$l = [\"a\",x b\"]\n!$i = $i + 1\n!endwhile", 3, 12, "a value is missing before 'x b")]
    [InlineData("!while 1\n!$l = [1,\n!$i = 1\n!endwhile", 2, 7, "the JSON value that starts here is still open, and the loops go back more than 999 times (line 4)")]
    [InlineData("!$o = {\"a\": 1\n!$n = 0\n!while $n < 3\nA $n\n!$n = $n + 1\n!endwhile", 1, 7, "the JSON value that starts here is still open, and the loops go back more than 999 times (line 6)")]
    [InlineData("!$l = [1,\n!if 1 / 0\n!endif\n2]", 2, 7, "a division by zero")]
    [InlineData("!$l = [1,\n  2", 2, 4, "is missing at the end")]
    [InlineData("!$l = [1 2,\n!endif", 2, 1, "no '!if' is open for this '!endif'")]
    [InlineData("!$l = [1,\n!while 1\n2,\n!endwhile\n3]", 1, 7, "the JSON value that starts here is still open, and the loops go back more than 999 times (line 4)")]
    [InlineData("!while 1\n!$l = [\"a\",x b\"]\n#\n!endwhile", 2, 12, "a value is missing before 'x b")]
    [InlineData("!$l = [1,\n!while 1\n#\n!endwhile", 1, 7, "the JSON value that starts here is still open, and its lines are longer than the limit of 200000 characters before preprocessing")]
    [InlineData("!$l = [1,\n!endif", 2, 1, "no '!if' is open for this '!endif'")]
    public void PreprocessorRun_JsonValueWithoutEnd_InALoop_IsTheReason(string text, int line, int column, string words)
    {
        // (# stands for many lines)
        var ex = Refused(text.Replace("#", string.Join('\n', Enumerable.Repeat(new string('1', 1_900), 100)), StringComparison.Ordinal));
        Assert.Contains(words, ex.Message, StringComparison.Ordinal);
        Assert.Equal((line, column), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that the open conditions belong to the variables that the lines see: an <c>!if</c> of a file goes on
    ///     behind its <c>!include</c>, and one of a procedure ends with the call (C10). A loop belongs to its lines.
    /// </summary>
    [Fact]
    public void PreprocessorRun_Condition_GoesOnInOtherLinesWithTheSameMemory()
    {
        var run = new PreprocessorRun(PlantUmlLimits.Default, new LayoutWork(), CancellationToken.None);
        var memory = new PreprocessorMemory();
        run.Execute(Lines("!if 0\n!assert 0"), memory);
        var inner = new PreprocessorMemory();
        run.Execute(Lines("!$a = 2"), inner);
        Assert.Equal("2", inner.Get("$a")!.ToString());
        run.Execute(Lines("!assert 0\n!endif\n!$a = 1"), memory);
        Assert.Equal("1", memory.Get("$a")!.ToString());
        Assert.Equal((1, "no '!if' is open for this '!endif'"), Refusal("!endif", memory));
        run.Execute(Lines("!if 0"), memory);
        Assert.Equal((1, "no '!if' is open for this '!endif'"), Refusal("!endif", new PreprocessorMemory()));
        run.Execute(Lines("!endif"), memory);
        Assert.Equal((2, "the '!while' has no '!endwhile'"), Refusal("A\n!while 1", memory));
        Assert.Equal((1, "no '!while' is open for this '!endwhile'"), Refusal("!endwhile", memory));

        (int, string) Refusal(string text, PreprocessorMemory memory) =>
            Assert.Throws<PlantUmlException>(() => run.Execute(Lines(text), memory)) is var e ? (e.Line, e.Message) : default;

        static List<SourceStatement> Lines(string text)
        {
            var lines = new SourceLines(text);
            return RawLines.Read(lines, 0, lines.Count, joinsLines: true);
        }
    }

    /// <summary>
    ///     Validates that a line that a loop repeats is a statement each time: two nested diagrams, two messages, and the
    ///     same class twice.
    /// </summary>
    [Fact]
    public void PreprocessorRun_LineOfALoop_IsDrawnInEachTurn()
    {
        var svg = PlantUmlDiagram.ToSvg("@startuml\n!foreach $i in [\"one\", \"two\"]\nA -> B : same\nnote over A\n{{\nX -> Y : $i\n}}\nend note\n!endfor\n@enduml");
        var texts = XDocument.Parse(svg).Descendants().Where(e => e.Name.LocalName == "text").Select(e => e.Value).ToList();
        Assert.Equal([2, 1, 1], new[] { "same", "one", "two" }.Select(t => texts.Count(v => v == t)));
        svg = PlantUmlDiagram.ToSvg("@startuml\n!foreach $i in [1, 2]\nclass Same {\nfield$i\n}\n!endfor\n@enduml");
        Assert.Contains("field2", svg, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the limit for the values of <c>!define</c> looks at the values that are there: one that is
    ///     replaced in each turn, or taken away, does not add up.
    /// </summary>
    /// <param name="line">The line behind the <c>!define</c>.</param>
    [Theory]
    [InlineData("")]
    [InlineData("!undef X")]
    public void PreprocessorRun_DefineInALoop_CountsOnce(string line) =>
        Assert.Equal("A 100", Run($"!$i = 0\n!while $i < 100\n!$i = $i + 1\n!define X $i{new string('x', 2_000)}\n{line}\n!endwhile\nA $i")[^1].Text);

    /// <summary>
    ///     Validates that the lines of a turn are charged when the loop goes back, before they are read again, and that a
    ///     text without a loop costs nothing.
    /// </summary>
    [Fact]
    public void PreprocessorRun_Turn_IsChargedBeforeItRuns()
    {
        var body = string.Concat(Enumerable.Repeat($"!if 0\n{new string('x', 100)}\n!endif\n", 20));
        Assert.Equal(0, Work("A\n!undef $x\nB", null));
        var (two, three) = (Work($"!foreach $i in [1,2]\n{body}!endfor", null), Work($"!foreach $i in [1,2,3]\n{body}!endfor", null));
        Assert.InRange(three - two, 2_000, 20_000);

        // Refused at the end of the second turn, when the third one would be too much
        var ex = Refused($"!foreach $i in [1,2,3]\n{body}!endfor", new PlantUmlLimits { MaxLayoutWork = two + 1_000 });
        Assert.Equal((62, "the text needs too much work to expand"), (ex.Line, ex.Message));

        static long Work(string text, PlantUmlLimits? limits) => Preprocessor.Run(text, limits ?? PlantUmlLimits.Default, CancellationToken.None).Work.Used;
    }

    /// <summary>
    ///     Validates that a program with much work ends on a small stack, with little memory: with a result, or refused by a
    ///     limit.
    /// </summary>
    /// <param name="name">The name of the text.</param>
    /// <param name="isDrawn">Whether it has a result.</param>
    [Theory]
    [InlineData("long body", true)]
    [InlineData("long hidden body", true)]
    [InlineData("hidden empty lines", false)]
    [InlineData("empty lines", false)]
    [InlineData("empty values", false)]
    [InlineData("nested loops", false)]
    [InlineData("doubling", false)]
    [InlineData("long list", false)]
    [InlineData("list of lists", false)]
    [InlineData("endless value", false)]
    [InlineData("false branch", true)]
    [InlineData("nested true", true)]
    [InlineData("nested false", true)]
    [InlineData("nested skipped", true)]
    [InlineData("else", true)]
    [InlineData("parentheses", true)]
    [InlineData("nots", true)]
    [InlineData("long names", false)]
    public void PreprocessorRun_MuchWork_EndsOnASmallStack(string name, bool isDrawn)
    {
        const string Start = "!$i = 0\n!while $i < 1000\n!$i = $i + 1\n";
        var text = name switch
        {
            "long body" => $"{Start}{Repeat("!$x = $i\n", 1_000)}!endwhile",
            "long hidden body" => $"{Start}!if 0\n{Repeat("x\n", 1_000)}!endif\n!endwhile",
            "hidden empty lines" => $"{Start}!if 0\n{Repeat("\n", 60_000)}!endif\n!endwhile",
            "empty lines" => $"{Start}{Repeat("\n", 150_000)}!endwhile",
            "empty values" => $"!$x = \"\"\n{Start}{Repeat("$x\n", 1_000)}!endwhile",
            "nested loops" => $"{Repeat("!foreach $i in [1,2]\n", 5_000)}{Repeat("!endfor\n", 5_000)}",
            "doubling" => $"!$t = \"ab\"\n{Start}!$t = $t + $t\n!endwhile",
            "long list" => $"!foreach $i in [{Repeat("1,", 90_000)}1]\n!endfor",
            "list of lists" => $"!$l = [{Repeat("[1,2,3],", 5_000)}1]\n{Start}!foreach $k in $l\n!$t = $k + $l\n!endfor\n!endwhile",
            "endless value" => $"!$l = [1,\n!while 1\n{Repeat($"\"{new string('x', 1_900)}\",\n", 100)}!endwhile",
            "false branch" => $"!if 0\n{Repeat("x\n", 90_000)}!endif",
            "nested true" => $"{Repeat("!if 1\n", 15_000)}{Repeat("!endif\n", 15_000)}",
            "nested false" => $"{Repeat("!if 0\n", 15_000)}{Repeat("!endif\n", 15_000)}",
            "nested skipped" => $"{Repeat("!while 0\n", 10_000)}{Repeat("!endwhile\n", 10_000)}",
            "else" => $"!if 0\n{Repeat("!else\n", 30_000)}!endif",
            "parentheses" => $"!ifdef {new string('(', 90_000)}X{new string(')', 90_000)}\n!endif",
            "nots" => $"!ifdef {new string('!', 180_000)}X\n!endif",
            _ => $"{Start}!ifdef {Repeat("a|", 90_000)}a\n!endif\n!endwhile",
        };

        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(text, PlantUmlLimits.Default, token));

        Assert.Equal(isDrawn ? null : PlantUmlDiagnosticCodes.LimitExceeded, error is null ? null : Assert.IsType<PlantUmlException>(error).Code);
        // (all that was allocated, most of it for one line only)
        Assert.InRange(bytes, 0, 600_000_000);

        static string Repeat(string part, int count) => string.Concat(Enumerable.Repeat(part, count));
    }

    /// <summary>
    ///     Validates that a canceled call ends in a loop.
    /// </summary>
    [Fact]
    public void PreprocessorRun_CanceledInALoop_Ends()
    {
        using var source = new CancellationTokenSource();
        var run = new PreprocessorRun(PlantUmlLimits.Default, new LayoutWork(), source.Token);
        var lines = new SourceLines("!while 1\n!if 0\n!endif\n!endwhile");
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => run.Execute(RawLines.Read(lines, 0, lines.Count, joinsLines: true), new PreprocessorMemory()));
    }
}
