using System.Xml.Linq;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System-level tests of the SVG of whole diagrams: the size, the shapes and text, the background, the title, the
///     strict policy and cancellation.
/// </summary>
public class PlantUmlSvgExportTests
{
    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>A small sequence diagram with a title.</summary>
    private const string Sequence = "@startuml\ntitle Login flow\nBrowser -> Server : GET /index\nServer --> Browser : 200 OK\n@enduml\n";

    private static XElement Root(string source) => XDocument.Parse(PlantUmlDiagram.ToSvg(source)).Root!;

    private static (int Width, int Height) Size(XElement root) => ((int)root.Attribute("width")!, (int)root.Attribute("height")!);

    /// <summary>
    ///     Validates that the picture has the natural size of the diagram, times its own scale, and holds its shapes, its
    ///     text and its title.
    /// </summary>
    [Fact]
    public void PlantUml_SvgExport_Sequence_HasItsSizeShapesAndText()
    {
        // Arrange
        var viewBox = PlantUmlDocument.Parse(Sequence).LayoutScene(null, CancellationToken.None).ViewBox;

        // Act
        var root = Root(Sequence);
        var twice = Root(Sequence.Replace("@startuml\n", "@startuml\nscale 2\n"));

        // Assert
        var (width, height) = ((int)Math.Ceiling(viewBox.Width - 1e-6), (int)Math.Ceiling(viewBox.Height - 1e-6));
        Assert.Equal((width, height), Size(root));
        Assert.Equal((2 * width, 2 * height), Size(twice));
        Assert.Equal($"0 0 {2 * width} {2 * height}", (string)twice.Attribute("viewBox")!);
        Assert.Equal("scale(2 2)", (string)twice.Element(Svg + "g")!.Attribute("transform")!);
        Assert.Equal("Login flow", root.Element(Svg + "title")!.Value);
        var items = root.Element(Svg + "g")!.Elements().ToList();
        Assert.Contains(items, e => e.Name == Svg + "path" && (string)e.Attribute("class")! == "plantuml-lifeline");
        Assert.Contains(items, e => e.Name == Svg + "path" && (string)e.Attribute("class")! == "plantuml-message");
        var texts = items.Where(e => e.Name == Svg + "text").Select(e => e.Value).ToList();
        Assert.Contains("GET /index", texts);
        Assert.Contains("200 OK", texts);
    }

    /// <summary>Validates that the first rectangle is the background of the diagram, and that a transparent one has none.</summary>
    [Fact]
    public void PlantUml_SvgExport_Background_IsTheDiagramsOwn()
    {
        var own = Root("@startuml\nskinparam backgroundColor #EEEEFF\nA -> B\n@enduml\n");
        var transparent = Root("@startuml\nskinparam backgroundColor transparent\nA -> B\n@enduml\n");

        Assert.Equal("#eeeeff", (string)own.Elements().First().Attribute("fill")!);
        Assert.Equal(Svg + "g", Assert.Single(transparent.Elements()).Name);
    }

    /// <summary>Validates that a type that is not drawn ends in the strict failure.</summary>
    [Fact]
    public void PlantUml_SvgExport_TypeNotDrawn_Throws()
    {
        var failure = Assert.Throws<PlantUmlUnsupportedFeatureException>(() => PlantUmlDiagram.ToSvg(PlantUmlTestHelpers.UnsupportedText));

        Assert.Equal(PlantUmlDiagnosticCodes.DiagramUnsupported, failure.Feature);
    }

    /// <summary>Validates that a canceled token stops the export.</summary>
    [Fact]
    public void PlantUml_SvgExport_CanceledToken_Stops()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() => PlantUmlDiagram.ToSvg(Sequence, canceled.Token));
    }

    /// <summary>Validates that the SVG is well-formed XML in the SVG namespace, with no declaration, the same every time.</summary>
    [Fact]
    public void PlantUml_SvgExport_WrittenSvg_IsWellFormedAndDeterministic()
    {
        var text = PlantUmlDiagram.ToSvg(Sequence);

        Assert.StartsWith("<svg ", text, StringComparison.Ordinal);
        Assert.Equal(Svg + "svg", XDocument.Parse(text).Root!.Name);
        Assert.Equal(text, PlantUmlDiagram.ToSvg(Sequence));
    }

    /// <summary>Validates that every diagram of the gallery is exported with paths and text.</summary>
    /// <param name="name">The file name of the diagram.</param>
    [Theory]
    [MemberData(nameof(PlantUmlGalleryTests.Diagrams), MemberType = typeof(PlantUmlGalleryTests))]
    public void PlantUml_SvgExport_Gallery_ExportsEveryDrawnType(string name)
    {
        var root = Root(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Gallery", name)));

        Assert.NotEmpty(root.Descendants(Svg + "path"));
        Assert.NotEmpty(root.Descendants(Svg + "text"));
    }
}
