using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <summary>
///     Unit tests for the <c>TextLayout</c> unit: the metrics of the Liberation fonts as PlantUML measures them, the line
///     breaks, the creole subset, wrapping and the markup that is refused.
/// </summary>
public class TextLayoutTests
{
    /// <summary>The default participant font of PlantUML.</summary>
    private static readonly SceneFont Font14 = new("SansSerif", 14, false, false);

    /// <summary>
    ///     Creates a text layout.
    /// </summary>
    /// <returns>The layout.</returns>
    private static TextLayout CreateLayout() => new();

    /// <summary>
    ///     Validates the early fidelity check: Liberation Sans measures "Alice" at 14 pixels as Java measures it with
    ///     Arial (the <c>textLength</c> of PlantUML's SVG is 30.345).
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Width_AliceAt14_MatchesPlantUml()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var alice = layout.Width("Alice", Font14);
        var hello = layout.Width("hello", Font14 with { Size = 13 });

        // Assert: the widths of PlantUML's own SVG of the same texts
        Assert.Equal(30.345, alice, 0.01);
        Assert.Equal(27.466, hello, 0.01);
    }

    /// <summary>
    ///     Validates the line metrics of Java's logical fonts: a line of 14 pixels is 17.609 high with a descent of 3.076.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_LineMetrics_FollowLogicalFont()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var (height, descent) = layout.LineMetrics(Font14);

        // Assert
        Assert.Equal(17.609, height, 0.001);
        Assert.Equal(3.076, descent, 0.001);
    }

    /// <summary>
    ///     Validates that <c>\n</c> and real line feeds break lines, an escaped backslash stays, and the block stacks the
    ///     lines.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_LineBreaks_StackLines()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var block = layout.Layout("one\\ntwo\nthree \\\\n", Font14, SkinColors.Black);

        // Assert
        Assert.Equal(["one", "two", "three \\n"], block.Lines.Select(l => string.Concat(l.Runs.Select(r => r.Text))));
        Assert.Equal(3 * 17.609, block.Height, 0.01);
        Assert.Equal(block.Lines.Max(l => l.Width), block.Width);
    }

    /// <summary>
    ///     Validates the creole subset: bold, italic, mono, underline, strike, color, size and font, and the escape.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_CreoleSubset_StylesRuns()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var runs = layout.Layout("a **b** //c// \"\"d\"\" __e__ --f-- <color:red>g</color> <size:20>h</size> <font:Serif>i</font> ~**j", Font14, SkinColors.Black)
            .Lines.Single().Runs.Where(r => r.Text.Trim().Length > 0).ToDictionary(r => r.Text.Trim());

        // Assert
        Assert.True(runs["b"].Font.Bold);
        Assert.True(runs["c"].Font.Italic);
        Assert.Equal("Monospaced", runs["d"].Font.Family);
        Assert.True(runs["e"].Underline);
        Assert.True(runs["f"].Strike);
        Assert.Equal(new Rgba32(255, 0, 0, 255), runs["g"].Color);
        Assert.Equal(20, runs["h"].Font.Size);
        Assert.Equal("Serif", runs["i"].Font.Family);
        Assert.Contains(runs.Keys, k => k.EndsWith("**j", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Validates that a dash pair without a closing pair, and a URL, are text.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_LoneMarkupCharacters_AreText()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var text = layout.Layout("a -- b http://x", Font14, SkinColors.Black).Text;

        // Assert
        Assert.Equal("a -- b http://x", text);
    }

    /// <summary>
    ///     Validates that a pair of markup characters is markup only when its closing pair follows in the same line, as in
    ///     PlantUML, and that every other pair is text. The slashes of an address are a pair as any other,
    ///     but not in a link in double brackets.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The runs in brackets, with <c>*</c> for bold, <c>/</c> italic, <c>m</c> mono, <c>_</c> underline and <c>-</c> strike before them.</param>
    [Theory]
    [InlineData("a = b ** c", "[a = b ** c]")]
    [InlineData("print(\"\")", "[print(\"\")]")]
    [InlineData("a __ b", "[a __ b]")]
    [InlineData("a ** b ** c", "[a ]*[ b ][ c]")]
    [InlineData("**b** **c** d ** e", "*[b][ ]*[c][ d ** e]")]
    [InlineData("****a**", "*[**a]")]
    [InlineData("***a*** b", "*[*a][* b]")]
    [InlineData("** a **", "*[ a ]")]
    [InlineData("*** a ** b", "*[* a ][ b]")]
    [InlineData("****", "[****]")]
    [InlineData("in ~5 ms ~ a~b ~~", "[in ~5 ms ~ a~b ~~]")]
    [InlineData("~\"~#~*~-~.~/~<~[~]~_", "[\"#*-./<[]_]")]
    [InlineData("**a~b** c", "*[a~b][ c]")]
    [InlineData("a\"\"\"\"b", "[a][b]")]
    [InlineData("\"\"\"a\"\"\" b", "m[\"a][\" b]")]
    [InlineData("**a //b \"\"c\"\" d// e** f", "*[a ]*/[b ]*/m[c]*/[ d]*[ e][ f]")]
    [InlineData("**a ~** b", "[**a ** b]")]
    [InlineData("**a ~** b** c", "*[a ** b][ c]")]
    [InlineData("**a\\nb** c", "[**a]|[b** c]")]
    [InlineData("a // b", "[a // b]")]
    [InlineData("a//b//c", "[a]/[b][c]")]
    [InlineData("// x //", "/[ x ]")]
    [InlineData("///", "[///]")]
    [InlineData("////", "[////]")]
    [InlineData("/////", "/[/]")]
    [InlineData("~//x//", "[//x//]")]
    [InlineData("//a ~// b// c", "/[a // b][ c]")]
    [InlineData("<i>a // b</i> c", "/[a // b][ c]")]
    [InlineData("//a\\nb", "[//a]|[b]")]
    [InlineData("see http://a.b/c", "[see http://a.b/c]")]
    [InlineData("a http:////b", "[a http:////b]")]
    [InlineData("http://a.b // c", "[http:]/[a.b ][ c]")]
    [InlineData("http://a.b http://c.d", "[http:]/[a.b http:][c.d]")]
    [InlineData("//see http://x.y// z", "/[see http:][x.y// z]")]
    [InlineData("**a //b** c// d", "*[a //b][ c// d]")]
    [InlineData("[[http://a.b A]] [[http://c.d B]] // c", "[[[http://a.b A]] [[http://c.d B]] // c]")]
    [InlineData("[[http://a.b{x} A//B]] //c//", "[[[http://a.b{x} A//B]] ]/[c]")]
    [InlineData("[[http://a.b **A**]] b", "[[[http://a.b ]*[A][]] b]")]
    [InlineData("[[<b>a</b>]]", "[[[]*[a][]]]")]
    [InlineData("//x [[http://a.b A]] y//", "/[x [[http:][a.b A]] y//]")]
    [InlineData("[[http://a.b A] http://c.d", "[[[http:]/[a.b A] http:][c.d]")]
    [InlineData("a //[[ // b", "[a ]/[[[ ][ b]")]
    [InlineData("[[http://a.b c~]] d", "[[[http://a.b c]] d]")]
    [InlineData("[[http://a.b c~]]] d // e", "[[[http://a.b c]]] d // e]")]
    [InlineData("[[a\"b//c]] //d", "[[[a\"b]/[c]] ][d]")]
    [InlineData("[[\"a//b\" c\"d]] // e", "[[[\"a//b\" c\"d]] // e]")]
    [InlineData("<b>x **y** z</b> w", "*[x ]*[y]*[ z][ w]")]
    [InlineData("<b>x ** y</b> w", "*[x ** y][ w]")]
    [InlineData("<s>a -- b</s> c", "-[a -- b][ c]")]
    [InlineData("**a <b>b** c", "*[a ]*[b][ c]")]
    [InlineData("**a <font:x**y>b", "*[a <font:x][y>b]")]
    public void PlantUmlTextLayout_Layout_Pairs_NeedTheirClosingPair(string text, string expected) => AssertRuns(text, expected);

    /// <summary>
    ///     Validates that a style tag with no text after it is text, as the type parameter in <c>List&lt;S&gt;</c>, and
    ///     that closing tags, tags with a value, and tags before another line work.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The runs, written as for the pairs.</param>
    [Theory]
    [InlineData("m : List<S>", "[m : List<S>]")]
    [InlineData("Stream<U>", "[Stream<U>]")]
    [InlineData("Box<I>", "[Box<I>]")]
    [InlineData("Box<B>", "[Box<B>]")]
    [InlineData("a<strike>", "[a<strike>]")]
    [InlineData("a<Del>", "[a<Del>]")]
    [InlineData("<b>", "[<b>]")]
    [InlineData("a<b><i>", "[a]*[<i>]")]
    [InlineData("a<b>b</b><i>", "[a]*[b][<i>]")]
    [InlineData("**List<S>** a", "*[List<S>][ a]")]
    [InlineData("[[http://a.b List<S>]] a", "[[[http://a.b List<S>]] a]")]
    [InlineData("a\\nList<S>", "[a]|[List<S>]")]
    [InlineData("List<S>\\n", "[List<S>]|")]
    [InlineData("a <b>b", "[a ]*[b]")]
    [InlineData("a<b> ", "[a]*[ ]")]
    [InlineData("<b>a</b>", "*[a]")]
    [InlineData("a</b>", "[a]")]
    [InlineData("a<color:red>", "[a]")]
    [InlineData("a<size:20>", "[a]")]
    [InlineData("a<font:Serif>", "[a]")]
    [InlineData("a<b>\\nb", "[a]|*[b]")]
    [InlineData("<b>\\na\\n</b>b", "|*[a]|[b]")]
    public void PlantUmlTextLayout_Layout_TagWithNothingAfterIt_IsText(string text, string expected) => AssertRuns(text, expected);

    private static void AssertRuns(string text, string expected)
    {
        // Act
        var block = CreateLayout().Layout(text, Font14, SkinColors.Black);

        // Assert
        Assert.Equal(expected, string.Join('|', block.Lines.Select(l => string.Concat(l.Runs.Select(Styled)))));

        static string Styled(SceneTextRun run) =>
            (run.Font.Bold ? "*" : "") + (run.Font.Italic ? "/" : "") + (run.Font.Family == "Monospaced" ? "m" : "") +
            (run.Underline ? "_" : "") + (run.Strike ? "-" : "") + "[" + run.Text + "]";
    }

    /// <summary>
    ///     Validates that the items of a list are refused on every level: stars at the start that no closing pair follows.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("* a")]
    [InlineData("* a **b**")]
    [InlineData("** a")]
    [InlineData("*** a")]
    public void PlantUmlTextLayout_Layout_List_IsRefused(string text)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => CreateLayout().Layout("x\n" + text, Font14, SkinColors.Black));

        // Assert
        Assert.Equal($"the creole markup '{text}' is not supported", ex.Message);
    }

    /// <summary>
    ///     Validates that a long image tag is refused as a short one is, with a short reason.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_LongImage_IsRefused()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => CreateLayout().Layout("see <img:" + new string('x', 200) + ".png>", Font14, SkinColors.Black));

        // Assert
        Assert.Equal("the creole markup '<img:" + new string('x', 52) + "...' is not supported", ex.Message);
    }

    /// <summary>
    ///     Validates that markup outside the subset is refused by name at the place of the text.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_UnsupportedMarkup_IsRefused()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => layout.Layout("see <img:x.png> and <$sprite>", Font14, SkinColors.Black, 0, new PlantUmlLocation(3, 1)));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.MarkupUnsupported, 3, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("the creole markup '<img:x.png>' is not supported", ex.Message);
    }

    /// <summary>
    ///     Validates that a line is wrapped at spaces to the wrapping width, and a word wider than the width stays whole.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Wrap_BreaksAtSpaces()
    {
        // Arrange
        var layout = CreateLayout();

        // Act
        var block = layout.Layout("one two three four", Font14, SkinColors.Black, wrapWidth: 60);
        var whole = layout.Layout("extraordinarily", Font14, SkinColors.Black, wrapWidth: 10);

        // Assert
        Assert.True(block.Lines.Count > 1);
        Assert.All(block.Lines, line => Assert.True(line.Width <= 60.001));
        Assert.Equal("one two three four", block.Text.Replace('\n', ' '));
        Assert.Single(whole.Lines);
    }

    /// <summary>
    ///     Validates the mapping of PlantUML's families to the Liberation ones.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_CssFamily_MapsToBundledFamilies()
    {
        // Arrange / Act / Assert
        Assert.Equal(FontKind.Sans, TextLayout.CssFamily("SansSerif"));
        Assert.Equal(FontKind.Sans, TextLayout.CssFamily("Arial"));
        Assert.Equal(FontKind.Sans, TextLayout.CssFamily("Unknown Font"));
        Assert.Equal(FontKind.Serif, TextLayout.CssFamily("Times"));
        Assert.Equal(FontKind.Mono, TextLayout.CssFamily("Courier"));
        Assert.Equal(FontKind.Mono, TextLayout.CssFamily("Monospaced"));
    }

    /// <summary>
    ///     Validates that a block is drawn with its baselines at the line top plus the line height minus the descent, and
    ///     its lines aligned.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Draw_PlacesBaselinesAndAlignment()
    {
        // Arrange
        var layout = CreateLayout();
        var block = layout.Layout("wide line\\nx", Font14, SkinColors.Black);

        // Act
        var lines = block.Draw(10, 20, TextAlign.Center, "label").ToList();

        // Assert
        Assert.Equal(20 + 17.609 - 3.076, lines[0].Baseline, 0.001);
        Assert.Equal(20 + (2 * 17.609) - 3.076, lines[1].Baseline, 0.001);
        Assert.Equal(10, lines[0].X, 0.001);
        Assert.Equal(10 + ((block.Width - lines[1].Box.Width) / 2), lines[1].X, 0.001);
    }
}
