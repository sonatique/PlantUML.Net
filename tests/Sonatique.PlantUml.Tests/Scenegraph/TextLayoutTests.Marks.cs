using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <content>
///     The marks and the addresses inside a line: waves, boxes, colored lines, raised and lowered text, fonts, gaps,
///     characters by their number, and the marks that are refused.
/// </content>
public partial class TextLayoutTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);

    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    /// <summary>
    ///     Validates the marks without a color, and what is no mark and is drawn as written.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The runs, written as for the pairs.</param>
    [Theory]
    [InlineData("a ~~b~~ c", "[a ]~[b][ c]")]
    [InlineData("<w>a</w> <W>b</W>", "~[a][ <W>b</W>]")]
    [InlineData("**a <plain>b</plain>** c", "*[a ][b][ c]")]
    [InlineData("<strike>a</s> <DEL>b</strike>", "-[a][ ]-[b]")]
    [InlineData("<<x>> y <<<z>>> <<>>", "[\u00ABx\u00BB y <\u00ABz\u00BB> <<>>]")]
    [InlineData("**<<x>>** <<**y**>>", "*[\u00ABx\u00BB][ \u00AB]*[y][\u00BB]")]
    [InlineData("a<space:20>b", "[a][][b]")]
    [InlineData("a<space:x>b <space:-1>", "[a<space:x>b <space:-1>]")]
    [InlineData("a <SUB>b</SUB> <sub></sub> <sup>c", "[a <SUB>b</SUB> <sub></sub> <sup>c]")]
    [InlineData("<math>a <latex></latex> <qrcode> <img> <back", "[<math>a <latex></latex> <qrcode> <img> <back]")]
    [InlineData("<u:#f00>a</u>", "[<u:#f00>a</u>]")]
    [InlineData("<size:0>a <size:501>b <size:1.5>c", "[<size:0>a <size:501>b <size:1.5>c]")]
    [InlineData("C# a * b List<S>", "[C# a * b List<S>]")]
    [InlineData("x | y 1 -- 2", "[x | y 1 -- 2]")]
    [InlineData("[[", "[[[]")]
    [InlineData("a [[ b", "[a [[ b]")]
    [InlineData("a [[http://x b", "[a [[http://x b]")]
    public void PlantUmlTextLayout_Layout_Marks_AreReadAsInPlantUml(string text, string expected) => AssertRuns(text, expected);

    /// <summary>
    ///     Validates the characters that are written by their number, which are never a part of a mark. A line feed among
    ///     them makes no line.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The text as drawn.</param>
    [Theory]
    [InlineData("&#8734; <U+221E> <U+1F600>", "\u221E \u221E \U0001F600")]
    [InlineData("&#42;&#42;x&#42;&#42;", "**x**")]
    [InlineData("&~#65;", "A")]
    [InlineData("&#; &#x41; &#0; &#55296; &#1114112; &#99999999; &#65 &amp;", "&#; &#x41; &#0; &#55296; &#1114112; &#99999999; &#65 &amp;")]
    [InlineData("<U+41> <u+0041> <U+D800> <U+004G> <U+0041", "<U+41> <u+0041> <U+D800> <U+004G> <U+0041")]
    [InlineData("a&#10;b&#13;c", "a b c")]
    public void PlantUmlTextLayout_Layout_CharacterByNumber_IsDrawn(string text, string expected) =>
        Assert.Equal(expected, Assert.Single(Assert.Single(Block(text).Lines).Runs).Text);

    /// <summary>
    ///     Validates the colors of the marks: the lines and the box of a text share one, an unknown word is white, and
    ///     a font tag sets the color of the text.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_ColoredMarks_ShareOneColor()
    {
        // Act
        var runs = Block("<u:red>a<s:#0000FF>b</s></u><w:nocolor>c</w><back:red>d<u>e</u></back><font color=\"red\" size='20'>f</font><font color=red size=20>g</font><color:nocolor>h</color>")
            .Lines.Single().Runs.ToDictionary(r => r.Text);

        // Assert
        Assert.Equal((true, false, Red, null), (runs["a"].Underline, runs["a"].Strike, runs["a"].MarkColor, runs["a"].Background));
        Assert.Equal((true, true, Blue), (runs["b"].Underline, runs["b"].Strike, runs["b"].MarkColor));
        Assert.Equal((true, new Rgba32(255, 255, 255, 255), SkinColors.Black), (runs["c"].Wave, runs["c"].MarkColor, runs["c"].Color));
        Assert.Equal((Red, false), (runs["d"].Background, runs["d"].Underline));
        Assert.Equal((Red, true), (runs["e"].Background, runs["e"].Underline));
        Assert.Equal((SkinColors.Black, 14.0), (runs["f"].Color, runs["f"].Font.Size));
        Assert.Equal((Red, 20.0), (runs["g"].Color, runs["g"].Font.Size));
        Assert.Equal(SkinColors.Black, runs["h"].Color);
    }

    /// <summary>
    ///     Validates the addresses: the label, or the address without one, is blue and underlined, in the font of the text
    ///     around it, and an address with a tip only draws nothing.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Address_IsItsLabelInBlue()
    {
        // Act
        var runs = Block("**a [[http://b.c d]]** <color:red>[[http://e.f{tip}]]</color> [[{tip}]]").Lines.Single().Runs;

        // Assert
        Assert.Equal(["a ", "d", " ", "http://e.f", " "], runs.Select(r => r.Text));
        Assert.All([runs[1], runs[3]], r => Assert.Equal((Blue, true), (r.Color, r.Underline)));
        Assert.Equal((true, false), (runs[1].Font.Bold, runs[3].Font.Bold));
    }

    /// <summary>
    ///     Validates that a line break in the label of an address makes a label of two lines, that the text goes on after
    ///     it on the last one, and that no other backslash in an address is read.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_AddressWithLineBreak_IsAStack()
    {
        // Act
        var line = Assert.Single(Block("a[[http://b.c longer\\nd]]e").Lines);
        var drawn = Block("a[[http://b.c longer\\nd]]e").Draw(0, 0, TextAlign.Left, "a").OfType<SceneText>().Single();

        // Assert
        Assert.Equal(2 * 17.609, line.Height, 0.001);
        var (runs, x) = (new List<(string Text, double X, double Rise)>(), 0.0);
        foreach (var run in drawn.Runs)
        {
            runs.Add((run.Text, Math.Round(x, 3), Math.Round(run.Rise, 3)));
            x += run.Width;
        }

        var (a, longer) = (TextLayout.WidthOf("a", Font14), TextLayout.WidthOf("longer", Font14));
        Assert.Equal(
            [("a", 0, 0), ("longer", Math.Round(a, 3), 17.609), ("d", Math.Round(a, 3), 0), ("e", Math.Round(a + longer, 3), 0)],
            runs.Where(r => r.Text.Length > 0));
        Assert.Equal("a [[ b\\nc|d", Block("a [[ b\\nc\nd").Text.Replace('\n', '|'));
    }

    /// <summary>
    ///     Validates that the bottoms of the texts of a line are on one level, not their baselines, that a raised text is
    ///     six higher and a lowered one three lower in a font that is three smaller, and that the line holds them all.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_RunsOfDifferentSize_StandOnTheirBottoms()
    {
        // Act
        var large = Block("a<size:28>b</size>").Lines.Single();
        var raised = Block("a<sup>b</sup><sub>c</sub>").Lines.Single();

        // Assert: the descent of 14 pixels is 3.076, and of 11 pixels 2.417
        Assert.Equal((0, 3.076), (large.Runs[0].Rise, Math.Round(large.Runs[1].Rise, 3)));
        Assert.Equal((35.219, 3.076), (Math.Round(large.Height, 3), Math.Round(large.Descent, 3)));
        Assert.Equal([14, 11, 11], raised.Runs.Select(r => r.Font.Size));
        Assert.Equal([0, 6 - 0.659, -3 - 0.659], raised.Runs.Select(r => Math.Round(r.Rise, 3)));
        Assert.Equal((22.836, 6.076), (Math.Round(raised.Height, 3), Math.Round(raised.Descent, 3)));
    }

    /// <summary>
    ///     Validates what is refused, with the reason: pictures, formulas, an icon whose scale is no number or far too
    ///     large, a box without one color, and an unknown color in a font tag, with both of which PlantUML fails.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="markup">The markup that the reason names.</param>
    [Theory]
    [InlineData("a <img:x.png> b", "<img:x.png>")]
    [InlineData("a <img x.png>", "<img x.png>")]
    [InlineData("a <img:http://b.c/d.png{scale=2}>", "<img:http://b.c/d.png{scale=2}>")]
    [InlineData("a <qrcode:b c> d", "<qrcode:b c>")]
    [InlineData("**a <math>x^2</math>** b", "<math>x^2</math>")]
    [InlineData("a <latex>\\frac{1}{2}</latex>", "<latex>\\frac{1}{2}</latex>")]
    [InlineData("<latex>\n\\frac{1}{2}\n</latex>", "<latex>")]
    [InlineData("a <back>b</back>", "<back>")]
    [InlineData("a <back:red|blue>b</back>", "<back:red|blue>")]
    [InlineData("a <font color=nocolor>b</font>", "<font color=nocolor>")]
    [InlineData("a [[http://b.c <img:d.png>]]", "<img:d.png>")]
    [InlineData("a [[http://b.c <$d>]]", "<$d>")]
    [InlineData("a <:smile:> b", "<:smile:>")]
    [InlineData("a <:1f600:> b", "<:1f600:>")]
    [InlineData("a <#red:heart:> b", "<#red:heart:>")]
    [InlineData("a [[http://b.c d <:smile:>]]", "<:smile:>")]
    [InlineData("a <&star*1.2.3> b", "<&star*1.2.3>")]
    [InlineData("a <&star{scale=999999}> b", "<&star{scale=999999}>")]
    [InlineData("a <&star*.> b", "<&star*.>")]
    [InlineData("a <#red$b{scale=2,color=blue}> c", "<#red$b{scale=2,color=blue}>")]
    public void PlantUmlTextLayout_Layout_MarkThatIsNotDrawn_IsRefused(string text, string markup)
    {
        var refused = Assert.Throws<PlantUmlException>(() => CreateLayout().Layout(text, Font14, SkinColors.Black, 0, new PlantUmlLocation(4, 2)));
        Assert.Equal((4, 2, $"the creole markup '{markup}' is not supported"), (refused.Line, refused.Column, refused.Message));
    }

    /// <summary>
    ///     Validates that a text that only starts as the tag of a sprite or an icon is drawn as written.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("a <$b and c> d")]
    [InlineData("a <&b & c> d")]
    [InlineData("if a <$5, b >$6")]
    [InlineData("a <&b*> <& c> <$> <&>")]
    [InlineData("a <: b :> <::> <:-)> <#red> std::vector<int>")]
    public void PlantUmlTextLayout_Layout_NoTagOfAPicture_IsText(string text) => Assert.Equal(text, Block(text).Text);

    /// <summary>
    ///     Validates that a noncharacter of the source, which stands for an escaped character while the marks are read, is
    ///     drawn as the replacement character and not as another one.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Noncharacters_AreReplaced() =>
        Assert.Equal("a\uFFFDb\uFFFD*", Block("a\uFDD0b\uFDDA~*").Text);

    /// <summary>
    ///     Validates wrapping with marks: a gap and a label of two lines hold on to the words beside them, and the blanks
    ///     between two words of a line stay, but not where the line is broken.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The lines.</param>
    [Theory]
    [InlineData("one two<space:30>three four", "one|twothree|four")]
    [InlineData("one [[http://a.b two\\nthree]]four five", "one|twothreefour|five")]
    [InlineData("  a  b   cccccc  dddd", "  a  b|cccccc|dddd")]
    [InlineData("**one two** three", "one two|three")]
    public void PlantUmlTextLayout_Layout_WrappedMarks_KeepTheirWords(string text, string expected) =>
        Assert.Equal(expected, CreateLayout().Layout(text, Font14, SkinColors.Black, wrapWidth: 62).Text.Replace('\n', '|'));

    /// <summary>
    ///     Validates that the lines of a block are drawn with their backslashes, in an address and outside one.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_JoinedLines_KeepTheirBackslashes()
    {
        var text = SourceStatement.JoinLines(["a\\nb [[http://c\\nd e]] f\\ng", "[[ h\\ni", "j\\nk"]);
        Assert.Equal("a\\nb e f\\ng|[[ h\\ni|j\\nk", Block(text).Text.Replace('\n', '|'));
    }
}
