using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <summary>
///     Unit tests of <c>SceneSvgWriter</c>: the SVG that each kind of scene item becomes (paths with their fills, strokes,
///     and dashes; text lines of styled runs; the bars of underlined and struck runs), the document around them (size, view
///     box, background, placement, title), the font-family chains, and its failures.
/// </summary>
public class SceneSvgWriterTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static readonly Rgba32 Red = new(255, 0, 0, 255);

    private static readonly Rgba32 Black = new(0, 0, 0, 255);

    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    private static Scene SceneOf(params SceneItem[] items) => new(new SceneRect(0, 0, 100, 50), items);

    private static XElement Write(Scene scene, string? title = null) =>
        XDocument.Parse(SceneSvgWriter.Write(scene, title, CancellationToken.None), LoadOptions.PreserveWhitespace).Root!;

    private static List<XElement> Items(Scene scene) => [.. Write(scene).Element(Svg + "g")!.Elements()];

    private static string? At(XElement element, string name) => (string?)element.Attribute(name);

    private static float Number(XElement element, string name) => float.Parse(At(element, name)!, CultureInfo.InvariantCulture);

    private static SceneText Line(double x, double baseline, params SceneTextRun[] runs) =>
        new(x, baseline, runs, new SceneRect(x, baseline - 14, runs.Sum(r => r.Width), 17)) { Role = "label" };

    [Fact]
    public void Write_FilledAndStrokedPath_IsAPathWithPaints()
    {
        var path = Assert.Single(Items(SceneOf(new ScenePath(SceneShapes.Rect(10, 5, 30, 20)) { Role = "participant head", Fill = Red, Stroke = new SceneStroke(Blue, 1.5) })));

        Assert.Equal(Svg + "path", path.Name);
        Assert.Equal("#ff0000", At(path, "fill"));
        Assert.Equal("#0000ff", At(path, "stroke"));
        Assert.Equal("1.5", At(path, "stroke-width"));
        Assert.Equal("10", At(path, "stroke-miterlimit"));
        Assert.Null(At(path, "stroke-dasharray"));
        Assert.Equal("M10 5 L40 5 L40 25 L10 25 Z", At(path, "d"));
        Assert.Equal("plantuml-participant-head", At(path, "class"));
    }

    [Fact]
    public void Write_StrokeOnlyFillOnlyAndDash_AreWrittenAsPaints()
    {
        var items = Items(SceneOf(
            new ScenePath(SceneShapes.Line(0, 10, 50, 10)) { Role = "lifeline", Stroke = new SceneStroke(Black, 0.5) { Dash = [5, 3] } },
            new ScenePath(SceneShapes.Polygon((0, 0), (10, 0), (5, 8))) { Role = "arrow", Fill = new Rgba32(0, 0, 0, 128) }));

        Assert.Equal("none", At(items[0], "fill"));
        Assert.Equal("5 3", At(items[0], "stroke-dasharray"));
        Assert.Equal("#00000080", At(items[1], "fill"));
        Assert.Null(At(items[1], "stroke"));
    }

    [Fact]
    public void Write_PathThatDoesNotStartWithAMove_StartsAtTheOrigin()
    {
        var path = Assert.Single(Items(SceneOf(new ScenePath([SceneSegment.Cubic(1, 2, 3, 4, 5, 6)]) { Role = "a", Fill = Red })));

        Assert.Equal("M0 0 C1 2 3 4 5 6", At(path, "d"));
    }

    [Fact]
    public void Write_ItemsThatDrawNothing_AreNotWritten()
    {
        var transparent = new Rgba32(0, 0, 0, 0);
        var items = Items(SceneOf(
            new ScenePath(SceneShapes.Rect(0, 0, 10, 10)) { Role = "a", Fill = transparent, Stroke = new SceneStroke(transparent, 2) },
            new ScenePath(SceneShapes.Rect(0, 0, 10, 10)) { Role = "b", Stroke = new SceneStroke(Black, 0) },
            new ScenePath([]) { Role = "c", Fill = Red },
            new ScenePath(SceneShapes.Rect(double.NaN, 0, 10, 10)) { Role = "d", Fill = Red },
            new ScenePath(SceneShapes.Rect(0, 0, 40_000, 10)) { Role = "e", Fill = Red },
            Line(double.PositiveInfinity, 20, new SceneTextRun("x", new SceneFont("SansSerif", 12, false, false), Black, 7)),
            new ScenePath(SceneShapes.Rect(0, 0, 10, 10)) { Role = "f", Fill = Red }));

        Assert.Equal("plantuml-f", At(Assert.Single(items), "class"));
    }

    [Fact]
    public void Write_TooFineDash_IsSolid()
    {
        var path = Assert.Single(Items(SceneOf(new ScenePath(SceneShapes.Line(0, 10, 50, 10)) { Role = "line", Stroke = new SceneStroke(Black, 1) { Dash = [0.05, 0.05] } })));

        Assert.Null(At(path, "stroke-dasharray"));
    }

    [Fact]
    public void Write_ScaledScene_KeepsSceneUnitsUnderOneTransform()
    {
        var scene = new Scene(
            new SceneRect(-2, 4, 40, 20),
            [new ScenePath(SceneShapes.Line(0, 10, 40, 10)) { Role = "line", Stroke = new SceneStroke(Black, 2) { Dash = [5, 3] } }])
        { Scale = 2.5 };

        var root = Write(scene);

        var group = root.Element(Svg + "g")!;
        Assert.Equal("matrix(2.5 0 0 2.5 5 -10)", At(group, "transform"));
        Assert.Equal("5 3", At(group.Elements().Single(), "stroke-dasharray"));
        Assert.Equal("2", At(group.Elements().Single(), "stroke-width"));
    }

    [Fact]
    public void Write_Title_ReplacesWhatXmlCannotCarry()
    {
        var root = Write(SceneOf(), "a\u0001b\ud800c");

        Assert.Equal("a\ufffdb\ufffdc", root.Element(Svg + "title")!.Value);
    }

    [Fact]
    public void Write_SingleRunLine_IsTextAtTheBaseline()
    {
        var font = new SceneFont("SansSerif", 14, true, true);

        var text = Assert.Single(Items(SceneOf(Line(12.5, 30.25, new SceneTextRun("Hello  world", font, Blue, 70)))));

        Assert.Equal(Svg + "text", text.Name);
        Assert.Empty(text.Elements());
        Assert.Equal("Hello  world", text.Value);
        Assert.Equal(("12.5", "30.25"), (At(text, "x"), At(text, "y")));
        Assert.Equal("preserve", (string?)text.Attribute(XNamespace.Xml + "space"));
        Assert.Equal("#0000ff", At(text, "fill"));
        Assert.Equal(("14", "700", "italic"), (At(text, "font-size"), At(text, "font-weight"), At(text, "font-style")));
        Assert.Equal("plantuml-label", At(text, "class"));
    }

    [Fact]
    public void Write_MultiRunLine_IsTspansAtMeasuredStarts()
    {
        var plain = new SceneFont("SansSerif", 14, false, false);
        var bold = new SceneFont("Monospaced", 14, true, false);

        var text = Assert.Single(Items(SceneOf(Line(10, 20, new SceneTextRun("one ", plain, Black, 25.5), new SceneTextRun("two", bold, Red, 24), new SceneTextRun(" three", plain, Blue, 40)))));

        var spans = text.Elements(Svg + "tspan").ToList();
        Assert.Equal(["one ", "two", " three"], spans.Select(s => s.Value));
        Assert.Equal(["10", "35.5", "59.5"], spans.Select(s => At(s, "x")));
        Assert.All(spans, s => Assert.Equal("20", At(s, "y")));
        Assert.Equal(["#000000", "#ff0000", "#0000ff"], spans.Select(s => At(s, "fill")));
        Assert.Equal("'Liberation Mono', 'Courier New', Courier, monospace", At(spans[1], "font-family"));
        Assert.Equal("700", At(spans[1], "font-weight"));
        Assert.Null(At(text, "fill"));
        Assert.Equal("preserve", (string?)text.Attribute(XNamespace.Xml + "space"));
    }

    [Fact]
    public void Write_UnderlineStrikeAndInvisibleRun_AreBarsAndAnAdvance()
    {
        var font = new SceneFont("SansSerif", 20, false, false);

        var items = Items(SceneOf(Line(
            5,
            30,
            new SceneTextRun("ghost", font, new Rgba32(0, 0, 0, 0), 40),
            new SceneTextRun("under", font, Black, 50) { Underline = true, Strike = true })));

        // The text starts after the invisible run's advance
        Assert.Equal("under", items[0].Value);
        Assert.Equal("45", At(items[0], "x"));

        // The underline is 0.1 of the size below the baseline, the strike 0.3 above, each 0.07 of the size thick
        var (underline, strike) = (items[1], items[2]);
        Assert.Equal(("45", "50"), (At(underline, "x"), At(underline, "width")));
        Assert.Equal(30 + 2 - 0.7f, Number(underline, "y"), 3);
        Assert.Equal(1.4f, Number(underline, "height"), 3);
        Assert.Equal(30 - 6 - 0.7f, Number(strike, "y"), 3);
        Assert.Equal("#000000", At(underline, "fill"));
    }

    [Theory]
    [InlineData("SansSerif", "'Liberation Sans', Arial, Helvetica, sans-serif")]
    [InlineData("Arial", "'Liberation Sans', Arial, Helvetica, sans-serif")]
    [InlineData("Unknown Font", "'Liberation Sans', Arial, Helvetica, sans-serif")]
    [InlineData("Serif", "'Liberation Serif', 'Times New Roman', Times, serif")]
    [InlineData("Times New Roman", "'Liberation Serif', 'Times New Roman', Times, serif")]
    [InlineData("Monospaced", "'Liberation Mono', 'Courier New', Courier, monospace")]
    [InlineData("Courier", "'Liberation Mono', 'Courier New', Courier, monospace")]
    public void Write_Families_AreTheMeasuredFontThenEquivalentsThenAGeneric(string family, string written)
    {
        var text = Assert.Single(Items(SceneOf(Line(0, 20, new SceneTextRun("x", new SceneFont(family, 12, false, false), Black, 7)))));

        Assert.Equal(written, At(text, "font-family"));
    }

    [Fact]
    public void Write_Document_HasSizeBackgroundAndTitle()
    {
        var scene = SceneOf(new ScenePath(SceneShapes.Rect(0, 0, 10, 10)) { Role = "box", Fill = Red });

        var plain = Write(scene, "  ");
        var colored = Write(scene with { Background = Blue }, "The title");
        var transparent = Write(scene with { Background = new Rgba32(1, 2, 3, 0) });

        Assert.Equal(("100", "50", "0 0 100 50"), (At(plain, "width"), At(plain, "height"), At(plain, "viewBox")));
        Assert.Null(plain.Element(Svg + "title"));
        Assert.Null(plain.Element(Svg + "g")!.Attribute("transform"));
        Assert.Equal([Svg + "title", Svg + "rect", Svg + "g"], colored.Elements().Select(e => e.Name));
        var background = colored.Element(Svg + "rect")!;
        Assert.Equal(("100", "50", "#0000ff"), (At(background, "width"), At(background, "height"), At(background, "fill")));
        Assert.Null(At(background, "x"));
        Assert.Equal(Svg + "g", Assert.Single(transparent.Elements()).Name);
    }

    [Fact]
    public void Write_TextThatLooksLikeMarkup_IsEscaped()
    {
        var font = new SceneFont("SansSerif", 14, false, false);
        var scene = SceneOf(Line(30, 28, new SceneTextRun("a & b <script>", font, Black, 52), new SceneTextRun(" ]]>", font, Blue, 25)));

        var text = SceneSvgWriter.Write(scene, "a & <b>", CancellationToken.None);

        Assert.DoesNotContain("<script", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<style", text, StringComparison.Ordinal);
        var root = XDocument.Parse(text).Root!;
        Assert.Equal("a & <b>", root.Element(Svg + "title")!.Value);
        Assert.Equal("a & b <script> ]]>", root.Element(Svg + "g")!.Value);
    }

    [Fact]
    public void Write_CharacterXmlCannotCarry_IsReplaced()
    {
        var font = new SceneFont("SansSerif", 14, false, false);

        var items = Items(SceneOf(
            Line(0, 20, new SceneTextRun("a\u0001b\ud800c", font, Black, 40)),
            Line(0, 40, new SceneTextRun("\ud83d\ude00", font, Black, 20))));

        Assert.Equal("a\ufffdb\ufffdc", items[0].Value);
        Assert.Equal("\ud83d\ude00", items[1].Value);
    }

    [Theory]
    [InlineData(double.NaN, 10, 1, "no finite size")]
    [InlineData(10, double.PositiveInfinity, 1, "no finite size")]
    [InlineData(8193, 10, 1, "8192")]
    [InlineData(10, 5000, 2, "8192")]
    [InlineData(10, 10, 0.001, "8192")]
    public void Write_SizeThatCannotBeDrawn_IsRefused(double width, double height, double scale, string said)
    {
        var scene = new Scene(new SceneRect(0, 0, width, height), []) { Scale = scale };

        var failure = Assert.Throws<PlantUmlRenderException>(() => Write(scene));

        Assert.Equal(PlantUmlDiagnosticCodes.RenderFailed, failure.Code);
        Assert.Contains(said, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_LargestSide_IsDrawn() =>
        Assert.Equal("8192", At(Write(new Scene(new SceneRect(0, 0, 8192.0000001, 1), [])), "width"));

    [Fact]
    public void Write_UnknownItemAndCanceledToken_Fail()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        var failure = Assert.Throws<PlantUmlRenderException>(() => Write(SceneOf(new UnknownItem { Role = "mystery" })));

        Assert.Equal(PlantUmlDiagnosticCodes.RenderFailed, failure.Code);
        Assert.Contains(nameof(UnknownItem), failure.Message, StringComparison.Ordinal);
        Assert.Throws<OperationCanceledException>(() => SceneSvgWriter.Write(SceneOf(), null, canceled.Token));
    }

    private sealed record UnknownItem : SceneItem;
}
