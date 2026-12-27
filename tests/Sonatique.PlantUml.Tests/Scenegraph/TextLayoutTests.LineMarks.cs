using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <content>
///     The marks that functions put into a text: line ends (U+E100 to U+E103), a backslash (U+E110), and a tab (U+E111).
///     The drawings of <c>76-line-marks</c> and <c>52-line-marks</c> compare them with PlantUML.
/// </content>
public partial class TextLayoutTests
{
    /// <summary>
    ///     Validates that each mark of a line end breaks a line in every kind of text, also in the line of a block.
    /// </summary>
    /// <param name="mode">The markup of the text.</param>
    [Theory]
    [InlineData((int)TextMode.Full)]
    [InlineData((int)TextMode.NoUnderscores)]
    [InlineData((int)TextMode.Line)]
    [InlineData((int)TextMode.Body)]
    [InlineData((int)TextMode.MemberBody)]
    public void TextLayout_LineMarks_BreakTheLineInEveryMode(int mode)
    {
        foreach (var text in new[] { "a\uE100b", "a\uE101b", "a\uE102b", "a\uE103b" })
        {
            Assert.Equal("a\nb", CreateLayout().Layout(text, Font14, SkinColors.Black, mode: (TextMode)mode).Text);
            Assert.Equal("a\nb", CreateLayout().Layout(SourceStatement.JoinLines([text]), Font14, SkinColors.Black, mode: (TextMode)mode).Text);
        }
    }

    /// <summary>
    ///     Validates that the backslash of a function is drawn and starts no escape: of a line end, a tab, a backslash, a
    ///     tilde, or the bar of a cell.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The text as drawn.</param>
    [Theory]
    [InlineData("\uE110n", @"\n")]
    [InlineData("a\uE110tb", @"a\tb")]
    [InlineData("a\uE110\uE110nb", @"a\\nb")]
    [InlineData("a\\\uE110nb", @"a\\nb")]
    [InlineData("a\uE110\\nb", "a\\\nb")]
    [InlineData("a\uE110~**b", @"a\**b")]
    [InlineData("**a\uE110**nb", @"a\nb")]
    [InlineData("[[http://a.b c\uE110nd]]", @"c\nd")]
    [InlineData("<code>\n**\uE110n**\n</code>", @"**\n**")]
    public void TextLayout_BackslashMark_StartsNoEscape(string text, string expected)
    {
        Assert.Equal(expected, Block(text).Text);
        if (!text.Contains('\\'))
        {
            Assert.Equal(expected, Block(SourceStatement.JoinLines(text.Split('\n'))).Text);
        }
    }

    /// <summary>
    ///     Validates that a mark in a line of a block breaks the cell, or the line of a tree, and that one in a text of one
    ///     line breaks the line before it is read, as PlantUML does.
    /// </summary>
    [Fact]
    public void TextLayout_MarkInACell_BreaksTheCell()
    {
        // Act
        var table = Assert.Single(Block(SourceStatement.JoinLines(["|a\uE100b|c\uE110|d|"])).Lines);
        var tree = Block(SourceStatement.JoinLines(["|_ a\uE100b"]));

        // Assert
        var cells = table.Marks.OfType<SceneText>().Select(t => (Text: string.Concat(t.Runs.Select(r => r.Text)), t.X, t.Baseline)).ToList();
        Assert.Equal(["a", "b", "c\\", "d"], cells.Select(c => c.Text));
        Assert.Equal(cells[0].X, cells[1].X);
        Assert.Equal(cells[0].Baseline, cells[2].Baseline);
        Assert.Equal(17.609, cells[1].Baseline - cells[0].Baseline, 0.001);
        Assert.Equal(2, tree.Lines.Count);
        Assert.All(tree.Lines, line => Assert.Equal(3, line.Marks.Count));
        Assert.Equal("|a\nb|c|", Block("|a\uE100b|c|").Text);
    }

    /// <summary>
    ///     Validates that the lines that a mark breaks off a line of a block are items or headings as it is, and that they
    ///     are read anew in a text of one line. Marks at the end of a line of a block break nothing off.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="block">The lines as drawn in a block, each with its indent, if any, and <c>*</c> for bold.</param>
    /// <param name="single">The lines as drawn in a text of one line.</param>
    [Theory]
    [InlineData("* a\uE100* b", "a@12|* b@12", "a@12|b@12")]
    [InlineData("* a\uE100b", "a@12|b@12", "a@12|b")]
    [InlineData("= a\uE100b", "a*|b*", "a*|b")]
    [InlineData("a\uE100= b", "a|= b", "a|b*")]
    [InlineData("a\uE100\uE100b\uE100", "a| |b", "a| |b| ")]
    [InlineData("\uE100", "", " | ")]
    [InlineData("<<a\uE100b>>", "\u00ABa|b\u00BB", "<<a|b>>")]
    [InlineData("[[http://a.b c\uE100d]]", "[[http://a.b c|d]]", "[[http://a.b c|d]]")]
    [InlineData("* [[http://a.b c\uE100d]]", "[[http://a.b c@12|d]]@12", "[[http://a.b c@12|d]]@12")]
    [InlineData("* [[http://a.b c\uE101d]]", "[[http://a.b c@12|d]]@12", "[[http://a.b c@12|d]]")]
    public void TextLayout_MarkInABlock_KeepsTheKindOfItsLine(string text, string block, string single)
    {
        Assert.Equal(block, Lines(SourceStatement.JoinLines([text])));
        Assert.Equal(single, Lines(text));

        static string Lines(string text) => string.Join('|', Block(text).Lines.Select(line =>
            string.Concat(line.Runs.Select(r => r.Text)) + (line.Runs.Any(r => r.Font.Bold) ? "*" : "") + (line.Indent > 0 ? $"@{line.Indent}" : "")));
    }

    /// <summary>
    ///     Validates that a <c>%newline()</c> in the title of a rule makes one rule more, and the other marks a title of
    ///     more lines. In a note or a shape, where the rule starts a section, all of them do that. The lines of a title are
    ///     read as those of a text of one line.
    /// </summary>
    /// <param name="line">The rule.</param>
    /// <param name="full">The lines in a text without sections: each rule with its sign and its title, and <c>*</c> for bold.</param>
    /// <param name="body">The rule that starts a section, with the lines of its title.</param>
    [Theory]
    [InlineData("--a\uE100= b--", "-a|-b*", "-a/b*")]
    [InlineData("--a\uE100b\uE102= c--", "-a|-b/c*", "-a/b/c*")]
    [InlineData("--a\uE101= b--", "-a/b*", "-a/b*")]
    [InlineData("==a\uE103b==", "=a/b", "=a/b")]
    [InlineData("==\uE102==", "= / ", "= / ")]
    [InlineData("==\uE100\uE102\uE101==", "=|= / / ", "= / / / ")]
    [InlineData("==a\uE102\uE100==", "=a/ ", "=a/ / ")]
    [InlineData("--= [[http://a.b c\uE100d]]--", "-[[http://a.b c*|-d]]", "-[[http://a.b c*/d]]*")]
    [InlineData("==a\uE100==", "=a", "=a/ ")]
    [InlineData("..\uE100a..", ".|.a", ". /a")]
    [InlineData("--\uE100--", "", "- / ")]
    [InlineData("----\uE100----", "----|----", "---/--")]
    public void TextLayout_MarkInTheTitleOfARule_BreaksTheRuleOrItsTitle(string line, string full, string body)
    {
        Assert.Equal(full, Rules(TextMode.Full));
        Assert.Equal(body, Rules(TextMode.Body));

        string Rules(TextMode mode) => string.Join('|', CreateLayout().Layout(SourceStatement.JoinLines([line]), Font14, SkinColors.Black, mode: mode).Lines
            .Select(l => l.Rule is { } rule ? rule.Style + string.Join('/', rule.Title?.Lines.Select(Words) ?? []) : Words(l)));
        static string Words(TextLine line) => string.Concat(line.Runs.Select(r => r.Text)) + (line.Runs.Any(r => r.Font.Bold) ? "*" : "");
    }

    /// <summary>
    ///     Validates that the title of a rule in a block is read as a text of one line, although a backslash stands as
    ///     written in the other lines of the block: <c>\n</c> breaks it, a doubled backslash is one, and <c>\t</c> is a tab,
    ///     which has no character here.
    /// </summary>
    /// <param name="title">The title as written.</param>
    /// <param name="expected">The lines of the title, and <c>*</c> for bold.</param>
    [Theory]
    [InlineData(@"a\n= b", "a/b*")]
    [InlineData(@"\na", " /a")]
    [InlineData(@"a\n", "a/ ")]
    [InlineData(@"a\lb\rc", "a/b/c")]
    [InlineData(@"a\\nb", @"a\nb")]
    [InlineData(@"a\\\nb", @"a\/b")]
    [InlineData(@"a\\b\c", @"a\b\c")]
    [InlineData(@"a\tb", "ab")]
    [InlineData(@"a\\tb", "ab")]
    [InlineData("a\\n\uE102b", "a/ /b")]
    [InlineData("a\uE110nb", @"a\nb")]
    public void TextLayout_BackslashInTheTitleOfARule_IsReadAsInALine(string title, string expected)
    {
        Assert.Equal(expected, Title(TextMode.Full));
        Assert.Equal(expected, Title(TextMode.Body));

        string Title(TextMode mode) => string.Join('/', Assert.Single(CreateLayout()
            .Layout(SourceStatement.JoinLines([$"--{title}--"]), Font14, SkinColors.Black, mode: mode).Lines).Rule!.Title!.Lines
            .Select(line => string.Concat(line.Runs.Select(r => r.Text)) + (line.Runs.Any(r => r.Font.Bold) ? "*" : "")));
    }

    /// <summary>
    ///     Validates that the title of a section stands at the side that the last mark with a side asks for, and the title of
    ///     another rule at the left.
    /// </summary>
    [Fact]
    public void TextLayout_MarkWithASideInTheTitleOfARule_SetsTheTitleOfASection()
    {
        Assert.Equal(TextAlign.Right, Side("--a\uE101b\uE102c--", TextMode.Body));
        Assert.Equal(TextAlign.Left, Side("--a\uE102b\uE101c--", TextMode.Body));
        Assert.Equal(TextAlign.Right, Side(@"--a\rb--", TextMode.Body));
        Assert.Null(Side("--a\uE100b--", TextMode.Body));
        Assert.Null(Side("--a\uE102b--", TextMode.Full));

        static TextAlign? Side(string line, TextMode mode) =>
            Assert.Single(CreateLayout().Layout(SourceStatement.JoinLines([line]), Font14, SkinColors.Black, mode: mode).Lines).Rule!.Title!.Natural;
    }

    /// <summary>
    ///     Validates that the marks other than <c>%newline()</c> break the line of a block inside its item, its number or its
    ///     leaf: PlantUML has one there too. At the end of a line they add nothing.
    /// </summary>
    /// <param name="source">The lines, with <c>%</c> for the mark.</param>
    /// <param name="expected">The lines as drawn, each with its mark: a number, <c>o</c> for a circle, <c>+</c> for a branch.</param>
    [Theory]
    [InlineData("* a%b\n* c", "oa|b|oc")]
    [InlineData("* a%%b", "oa| |b")]
    [InlineData("* a%", "oa")]
    [InlineData("# a%b\n# c", "1.a|b|2.c")]
    [InlineData("# a%b\uE100c%\n# d", "1.a|b|2.c|3.d")]
    [InlineData("|_a%b\n|_c", "+a|b|+c")]
    [InlineData("|_a%\uE100|_b", "+a|+b")]
    [InlineData("= a%b", "a|b")]
    [InlineData("a%b%", "a|b")]
    [InlineData("%", " ")]
    public void TextLayout_OtherLineMarkInABlock_BreaksTheLineInsideItsItem(string source, string expected)
    {
        foreach (var mark in "\uE101\uE102\uE103")
        {
            var lines = Block(SourceStatement.JoinLines(source.Replace('%', mark).Split('\n'))).Lines;
            Assert.Equal(expected, string.Join('|', lines.Select(line => MarkOf(line) + string.Concat(line.Runs.Select(r => r.Text)))));
            Assert.Single(lines.Select(line => line.Indent).Distinct());
        }

        static string MarkOf(TextLine line) => line.Marks switch { [] => "", [SceneText number] => number.Text, [_] => "o", _ => "+" };
    }

    /// <summary>
    ///     Validates that a mark stays what it is in a line of a block, which can be one of a nested diagram, and that all
    ///     four break a cell, a heading and code in the same way.
    /// </summary>
    /// <param name="mark">The mark.</param>
    [Theory]
    [InlineData('\uE101')]
    [InlineData('\uE102')]
    [InlineData('\uE103')]
    public void TextLayout_LineMarkInABlock_IsKeptAndRead(char mark)
    {
        Assert.Equal([$"a{mark}b"], TextLayout.SplitLines(SourceStatement.JoinLines([$"a{mark}b"]), out _));
        foreach (var line in new[] { "= a\uE100b", "a\uE100", "|a\uE100b|c|", "<<a\uE100b>>", "<code>\na\uE100b" })
        {
            Assert.Equal(Places(line), Places(line.Replace('\uE100', mark)));
        }

        static IEnumerable<string> Places(string text) => Block(SourceStatement.JoinLines(text.Split('\n')))
            .Draw(0, 0, TextAlign.Left, "a").Select(i => (i as SceneText)?.Text + Scene.BoundsOf([i]));
    }

    /// <summary>
    ///     Validates that a mark is one character for the limit of a label, also in a block.
    /// </summary>
    [Fact]
    public void TextLayout_MarkInABlock_IsOneCharacterOfTheLimit() =>
        Assert.Equal(4, SourceStatement.LengthOf(SourceStatement.JoinLines(["a\uE100\\b"])));

    /// <summary>
    ///     Validates that the items of a numbered list that a mark makes have numbers of their own.
    /// </summary>
    [Fact]
    public void TextLayout_MarkInANumberedItem_CountsOn()
    {
        var lines = Block(SourceStatement.JoinLines(["# a\uE100b", "# c"])).Lines;
        Assert.Equal(["1.", "2.", "3."], lines.Select(line => Assert.IsType<SceneText>(Assert.Single(line.Marks)).Text));
    }

    /// <summary>
    ///     Validates that the mark of a tab is as wide as a tab, and that code gives it no width, as a tab.
    /// </summary>
    [Fact]
    public void TextLayout_TabMark_IsATab()
    {
        Assert.Equal(Block("a\\tb").Width, Block("a\uE111b").Width);
        Assert.Equal("ab", Block("a\uE111b").Text);
        Assert.Equal(Block("<code>\na\tb\n</code>").Width, Block("<code>\na\uE111b\n</code>").Width);
    }

    /// <summary>
    ///     Validates that two of the marks set the lines to a side, as <c>\l</c> and <c>\r</c>, but not those of a block.
    /// </summary>
    [Fact]
    public void TextLayout_LineMarkWithASide_SetsTheLines()
    {
        Assert.Equal(TextAlign.Right, Block("a long line\uE102b").Natural);
        Assert.Equal(TextAlign.Left, Block("a\uE102b\uE101c").Natural);
        Assert.Null(Block("a\uE100b\uE103c").Natural);
        Assert.Null(Block(SourceStatement.JoinLines(["a long line\uE102b"])).Natural);
    }

    /// <summary>
    ///     Validates that a mark that is written by its number is not drawn either, and that it breaks no line, as a line
    ///     feed. The other characters of the private area are drawn as before.
    /// </summary>
    [Fact]
    public void TextLayout_MarkByItsNumber_IsNotDrawn()
    {
        Assert.Equal("a b c d e", Block("a<U+E100>b<U+E101>c<U+E102>d&#57603;e").Text);
        Assert.Equal("a\\nb", Block("a<U+E110>nb<U+E111>").Text);
        Assert.Equal("a\uE104\uE112\U0001E100b", Block("a\uE104<U+E112><U+1E100>b").Text);
    }
}
