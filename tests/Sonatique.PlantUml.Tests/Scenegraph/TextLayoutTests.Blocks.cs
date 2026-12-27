using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <content>
///     The markup of whole lines: headings, rules, lists, trees and code. The pictures of PlantUML give the places; here
///     are the lines that only look like such a line, the modes, and what is refused.
/// </content>
public partial class TextLayoutTests
{
    /// <summary>
    ///     Validates the headings: larger and bold on three levels, and slanted below them.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="size">The size.</param>
    /// <param name="bold">Whether it is bold.</param>
    /// <param name="italic">Whether it is slanted.</param>
    /// <param name="expected">The text of the heading.</param>
    [Theory]
    [InlineData("= a", 18, true, false, "a")]
    [InlineData("== a", 16, true, false, "a")]
    [InlineData("=== a", 15, true, false, "a")]
    [InlineData("==== a", 14, false, true, "a")]
    [InlineData("====== a", 14, false, true, "a")]
    [InlineData("=a", 18, true, false, "a")]
    [InlineData("= a ==", 18, true, false, "a ==")]
    [InlineData("==", 18, true, false, "=")]
    public void PlantUmlTextLayout_Layout_Heading_HasItsFont(string text, double size, bool bold, bool italic, string expected)
    {
        var run = Assert.Single(Assert.Single(Block(text).Lines).Runs);
        Assert.Equal((expected, size, bold, italic), (run.Text, run.Font.Size, run.Font.Bold, run.Font.Italic));
    }

    /// <summary>
    ///     Validates that a mark in a heading enlarges its text once more, as in PlantUML, and a mark in that mark again.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The size of every run, and its text.</param>
    [Theory]
    [InlineData("= a **b** c", "18 a |22 b|18  c")]
    [InlineData("= **a**", "22 a")]
    [InlineData("=== a //b// c", "15 a |16 b|15  c")]
    [InlineData("= a <b>b</b> c", "18 a |22 b|18  c")]
    [InlineData("== <color:red>a</color> b", "18 a|16  b")]
    [InlineData("== <color:red>a b", "18 a b")]
    [InlineData("== a \"\"b\"\"", "16 a |18 b")]
    [InlineData("== <size:20>a **b** c</size> d", "22 a |24 b|22  c|16  d")]
    [InlineData("== <size:9>a</size>", "11 a")]
    [InlineData("= a **b //c __d__ e// f** g", "18 a |22 b |26 c |30 d|26  e|22  f|18  g")]
    [InlineData("==== a **b //c//** <size:20>d", "14 a |14 b |14 c|14  |20 d")]
    [InlineData("* a **b**", "14 a |14 b")]
    public void PlantUmlTextLayout_Layout_MarkInHeading_IsLargerAgain(string text, string expected) =>
        Assert.Equal(expected, string.Join('|', Assert.Single(Block(text).Lines).Runs.Select(r => $"{r.Font.Size} {r.Text}")));

    /// <summary>
    ///     Validates the rules: four characters that divide any text, a title between two pairs, and in the text of a shape
    ///     also two characters, or more than four, which have a title.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="full">The rule in a page text, with its title; null for no rule.</param>
    /// <param name="body">The rule in the text of a shape.</param>
    [Theory]
    [InlineData("----", "-", "-")]
    [InlineData("====", "=", "=")]
    [InlineData("....", ".", ".")]
    [InlineData("____", null, "_")]
    [InlineData("--", null, "-")]
    [InlineData("__", null, "_")]
    [InlineData("--a b--", "-a b", "-a b")]
    [InlineData("==a==", "=a", "=a")]
    [InlineData("..a..", ".a", ".a")]
    [InlineData("__a__", null, "_a")]
    [InlineData("--a-b--", null, "-a-b")]
    [InlineData("-----", null, "--")]
    [InlineData("=====", "=", "==")]
    [InlineData("...", null, null)]
    [InlineData("-- a", null, null)]
    [InlineData(" ----", null, null)]
    [InlineData("~----", null, null)]
    [InlineData("a ==b== c", null, null)]
    public void PlantUmlTextLayout_Layout_Rule_DependsOnThePlace(string text, string? full, string? body)
    {
        Assert.Equal(full, RuleOf(TextMode.Full));
        Assert.Equal(body, RuleOf(TextMode.Body));

        string? RuleOf(TextMode mode) =>
            Assert.Single(CreateLayout().Layout(text, Font14, SkinColors.Black, mode: mode).Lines).Rule is { } rule ? rule.Style + rule.Title?.Text : null;
    }

    /// <summary>
    ///     Validates that a rule goes across the box that holds the text, and across the text where no box is given.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Draw_Rule_GoesAcrossTheBox()
    {
        // Arrange
        var block = Block("some text\n====");

        // Act
        var own = block.Draw(10, 0, TextAlign.Left, "a").OfType<ScenePath>().ToList();
        var box = block.Draw(10, 0, TextAlign.Left, "a", 200, new SceneStroke(SkinColors.White, 3), 6).OfType<ScenePath>().ToList();

        // Assert: two lines, two pixels from each other
        Assert.Equal([(10, 10 + block.Width), (10, 10 + block.Width)], own.Select(p => (p.Segments[0].X, p.Segments[1].X)));
        Assert.Equal([(4, 204), (4, 204)], box.Select(p => (p.Segments[0].X, p.Segments[1].X)));
        Assert.Equal(2, own[1].Segments[0].Y - own[0].Segments[0].Y, 0.001);
        Assert.Equal((SkinColors.Black, SkinColors.White), (own[0].Stroke!.Color, box[0].Stroke!.Color));
        Assert.All(own.Concat(box), p => Assert.Equal(("a", 1), (p.Role, p.Stroke!.Width)));
    }

    /// <summary>
    ///     Validates that a text that only looks like a mark is drawn as written.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("C#")]
    [InlineData("C++ --x")]
    [InlineData("a * b")]
    [InlineData("a # b")]
    [InlineData("List<S>")]
    [InlineData("x | y")]
    [InlineData("| a")]
    [InlineData("|a")]
    [InlineData("a |_ b")]
    [InlineData("a = b")]
    [InlineData("a == b")]
    [InlineData("[[ a")]
    [InlineData("1 -- 2")]
    [InlineData("a ** b")]
    [InlineData("#")]
    [InlineData("=")]
    [InlineData("*")]
    [InlineData("**")]
    [InlineData("-")]
    [InlineData("*a*b")]
    [InlineData("</code>")]
    [InlineData("<code>x</code>")]
    public void PlantUmlTextLayout_Layout_LooksLikeAMark_IsText(string text)
    {
        var line = Assert.Single(Block(text).Lines);
        Assert.Equal(text, string.Concat(line.Runs.Select(r => r.Text)));
        Assert.All(line.Runs, run => Assert.Equal((Font14, false, false), (run.Font, run.Underline, run.Strike)));
        Assert.Empty(line.Marks);
        Assert.Equal(0, line.Indent);
    }

    /// <summary>
    ///     Validates that a tilde before a mark of a line makes it text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The text drawn.</param>
    [Theory]
    [InlineData("~* a", "* a")]
    [InlineData("~# a", "# a")]
    [InlineData(" * a", " * a")]
    [InlineData(" = a", " = a")]
    public void PlantUmlTextLayout_Layout_EscapedMark_IsText(string text, string expected) => Assert.Equal((expected, 0), Items(text));

    /// <summary>
    ///     Validates which lines with stars are items: the stars before a blank, or before a text without other stars than
    ///     those of bold parts.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The text of the item.</param>
    /// <param name="indent">The space before it; zero for no item.</param>
    [Theory]
    [InlineData("* a", "a", 12)]
    [InlineData("*a", "a", 12)]
    [InlineData("* a **b**", "a b", 12)]
    [InlineData("* a * b", "a * b", 12)]
    [InlineData("**a", "a", 16)]
    [InlineData("** a", "a", 16)]
    [InlineData("** a **", "a **", 16)]
    [InlineData("*** a", "a", 24)]
    [InlineData("*** a ** b", "a ** b", 24)]
    [InlineData("***a **b** c", "a b c", 24)]
    [InlineData("**a** b", "a b", 0)]
    [InlineData("***a*** b", "*a* b", 0)]
    public void PlantUmlTextLayout_Layout_Stars_AreItems(string text, string expected, double indent) => Assert.Equal((expected, indent), Items(text));

    /// <summary>
    ///     Validates the numbers of a list: they go on after a deeper level, and start again on a deeper one.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Numbers_GoOnOnTheirLevel()
    {
        // Act
        var block = Block("# a\n## b\n## c\n# d\ntext\n* e\n# f\n## g\n### h");

        // Assert
        Assert.Equal(["1.", "1.", "2.", "2.", "3.", "1.", "1."], block.Lines.SelectMany(l => l.Marks).OfType<SceneText>().Select(t => t.Text));
        Assert.Equal("a|b|c|d|text|e|f|g|h", block.Text.Replace('\n', '|'));
    }

    /// <summary>
    ///     Validates that members and labels of links have no lists, and that two underscores are text in them; headings and
    ///     rules are the same.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_NoUnderscores_KeepsThem()
    {
        // Act
        var block = CreateLayout().Layout("__init__(self)\n* a\n# b\n**c**\n= d\n----", Font14, SkinColors.Black, mode: TextMode.NoUnderscores);

        // Assert
        Assert.Equal("__init__(self)|* a|# b|c|d|", block.Text.Replace('\n', '|'));
        Assert.All(block.Lines, l => Assert.Empty(l.Marks));
        Assert.DoesNotContain(block.Lines.SelectMany(l => l.Runs), r => r.Underline);
        Assert.Equal((true, 18), (block.Lines[4].Runs[0].Font.Bold, block.Lines[4].Runs[0].Font.Size));
        Assert.Equal('-', block.Lines[5].Rule?.Style);
    }

    /// <summary>
    ///     Validates a tree: two blanks or a tab are one level, and a branch goes up to the line above it on its level or on
    ///     the level before.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Tree_HasBranches()
    {
        // Act
        var block = Block("|_ a\n  |_ b\n\t\t|_ **c**\n  |_ d\nend");

        // Assert
        Assert.Equal(" a| b| c| d|end", block.Text.Replace('\n', '|'));
        Assert.Equal([18, 26, 34, 26, 0], block.Lines.Select(l => l.Indent));
        var tops = block.Lines.SkipLast(1).Select(l => ((ScenePath)l.Marks[2]).Segments[0].Y / 17.609).ToList();
        Assert.Equal([0, -0.5, -0.5, -1.5], tops.Select(y => Math.Round(y, 3)));
    }

    /// <summary>
    ///     Validates that nothing is read inside <c>&lt;code&gt;</c>, which goes on to the end without its closing line.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The lines.</param>
    [Theory]
    [InlineData("a\n<code>\n**b**\n  * c\n----\n</code>\n**d**", "a|**b**|  * c|----|d")]
    [InlineData("<code>\n= a\n<b>", "= a|<b>")]
    [InlineData("<code>\n</code>", "")]
    [InlineData("<code>\n<img:x>\n|= a |\n</code>", "<img:x>||= a |")]
    public void PlantUmlTextLayout_Layout_Code_IsAsWritten(string text, string expected) =>
        Assert.Equal(expected, Block(text).Text.Replace('\n', '|'));

    /// <summary>
    ///     Validates that the blanks at the start of a line stay, and that a tab, written as one or as <c>\t</c>, goes to the
    ///     next multiple of eight blanks.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="x">Where the last run starts, in blanks.</param>
    [Theory]
    [InlineData("  a", 2)]
    [InlineData("\ta", 8)]
    [InlineData("\\ta", 8)]
    [InlineData("\t\ta", 16)]
    [InlineData("  \ta", 8)]
    [InlineData("  \t  a", 10)]
    [InlineData("         \ta", 16)]
    public void PlantUmlTextLayout_Draw_BlanksAndTabs_MoveTheText(string text, double x)
    {
        var layout = CreateLayout();
        var drawn = Assert.IsType<SceneText>(Assert.Single(layout.Layout(text, Font14, SkinColors.Black).Draw(0, 0, TextAlign.Left, "a")));
        Assert.Equal(("a", x * layout.Width(" ", Font14)), (drawn.Text, Math.Round(drawn.X, 6)), ((string, double) a, (string, double) b) => a.Item1 == b.Item1 && Math.Abs(a.Item2 - b.Item2) < 1e-5);
    }

    /// <summary>
    ///     Validates that <c>\r</c> and <c>\l</c> set all the lines of a text to one side, but not in the text of a shape.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_BreakWithASide_SetsTheLines()
    {
        Assert.Equal(TextAlign.Right, Block("a long line\\rb").Natural);
        Assert.Equal(TextAlign.Left, Block("a\\rb\\lc").Natural);
        Assert.Null(Block("a\\nb").Natural);
        Assert.Null(CreateLayout().Layout("a\\rb", Font14, SkinColors.Black, mode: TextMode.Body).Natural);

        var block = Block("a long line\\rb");
        var last = block.Draw(0, 0, TextAlign.Left, "a").OfType<SceneText>().Last();
        Assert.Equal(block.Width, last.X + last.Box.Width, 0.001);
    }

    /// <summary>
    ///     Validates what is refused in the lines, in the title of a rule and in the cells of a table: a picture.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="markup">The markup that the reason names.</param>
    [Theory]
    [InlineData("a\n|= b |= <img:x> |", "<img:x>")]
    [InlineData("| a |<#red> b\\n<qrcode:x> |", "<qrcode:x>")]
    [InlineData("--|<:smile:>|--", "<:smile:>")]
    [InlineData("==<img:x>==", "<img:x>")]
    [InlineData("* <img:x>", "<img:x>")]
    [InlineData("|_ <img:x>", "<img:x>")]
    [InlineData("= <$x>", "<$x>")]
    public void PlantUmlTextLayout_Layout_PictureInALine_IsRefused(string text, string markup)
    {
        foreach (var mode in new[] { TextMode.Full, TextMode.Body })
        {
            var refused = Assert.Throws<PlantUmlException>(() => CreateLayout().Layout(text, Font14, SkinColors.Black, 0, new PlantUmlLocation(4, 2), mode));
            Assert.Equal((4, 2, $"the creole markup '{markup}' is not supported"), (refused.Line, refused.Column, refused.Message));
        }
    }

    /// <summary>
    ///     Validates that an item is wrapped beside its mark.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_WrappedItem_KeepsItsIndent()
    {
        var block = CreateLayout().Layout("* one two three four", Font14, SkinColors.Black, wrapWidth: 60);
        Assert.True(block.Lines.Count > 1);
        Assert.All(block.Lines, l => Assert.Equal((12, true), (l.Indent, l.Width <= 60.001)));
        Assert.Single(block.Lines.SelectMany(l => l.Marks));
    }

    /// <summary>The deepest and the largest texts: far more than the limit of a text lets through.</summary>
    public static TheoryData<string, int> LargeTexts() => new()
    {
        { new string('*', 1_000) + " a", 1 },
        { new string('#', 1_000) + " a", 1 },
        { new string('=', 1_000) + " a", 1 },
        { "= " + string.Concat(Enumerable.Repeat("<b>a", 1_000)), 1 },
        { string.Join('\n', Enumerable.Range(1, 1_000).Select(i => new string('*', i) + " a")), 1_000 },
        { string.Join('\n', Enumerable.Range(1, 1_000).Select(i => new string('#', i) + " a")), 1_000 },
        { string.Join('\n', Enumerable.Range(0, 1_000).Select(i => new string('\t', i) + "|_ a")), 1_000 },
        { string.Join('\n', Enumerable.Range(0, 1_000).Select(i => new string(' ', 2 * i) + (i == 0 ? "" : "|_ a"))), 1_000 },
        { string.Join('\n', Enumerable.Repeat("--a--\n* b\n|_ c\n= d", 5_000)), 20_000 },
        { "<code>\n" + string.Join('\n', Enumerable.Repeat("<code>", 20_000)), 20_000 },
        { string.Concat(Enumerable.Repeat("--==..", 5_000)) + string.Concat(Enumerable.Repeat("..==--", 5_000)), 1 },
        { string.Concat(Enumerable.Repeat("**a** ", 5_000)), 1 },
        { "* " + string.Concat(Enumerable.Repeat("\t", 5_000)), 1 },
        { string.Concat(Enumerable.Repeat("<w><back:red><sup>a</sup><plain>", 2_000)) + "a", 1 },
        { string.Concat(Enumerable.Repeat("[[http://a b\\nc]] ", 3_000)), 1 },
        { string.Concat(Enumerable.Repeat("[[ <img: <math &# << ", 3_000)), 1 },
        { string.Concat(Enumerable.Repeat("| a ", 20_000)) + "|", 1 },
        { string.Join('\n', Enumerable.Repeat("|", 20_000).Select(bar => bar + "a|")), 1 },
        { string.Join('\n', Enumerable.Repeat(string.Concat(Enumerable.Repeat("|<#red> a", 320)) + "|", 320)), 1 },
        { new string('|', 20_000) + "a|", 1 },
        { "|" + string.Concat(Enumerable.Repeat("a\\\\n", 20_000)) + "|", 1 },
        { string.Concat(Enumerable.Repeat("<&cog>", 10_000)), 1 },
        { "<l>" + string.Concat(Enumerable.Repeat("<b><r>", 1_000)) + "a", 1 },
    };

    /// <summary>
    ///     Validates that a deep list or tree and a large text are laid out and drawn on an ordinary stack.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="lines">The number of lines.</param>
    [Theory]
    [MemberData(nameof(LargeTexts))]
    public void PlantUmlTextLayout_Layout_LargeTexts_FitAnOrdinaryStack(string text, int lines)
    {
        foreach (var mode in new[] { TextMode.Full, TextMode.Body })
        {
            var count = 0;
            Exception? error = null;
            var thread = new Thread(
                () => error = Record.Exception(() =>
                {
                    var block = CreateLayout().Layout(text, Font14, SkinColors.Black, mode: mode);
                    count = block.Draw(0, 0, TextAlign.Center, "a").Any() ? block.Lines.Count : 0;
                }),
                1024 * 1024);
            thread.Start();
            thread.Join();
            Assert.Null(error);
            Assert.Equal(lines, count);
        }
    }

    private static TextBlock Block(string text) => CreateLayout().Layout(text, Font14, SkinColors.Black);

    private static (string Text, double Indent) Items(string text)
    {
        var line = Assert.Single(Block(text).Lines);
        Assert.Equal(line.Indent > 0 ? 1 : 0, line.Marks.Count);
        return (string.Concat(line.Runs.Select(r => r.Text)), line.Indent);
    }
}
