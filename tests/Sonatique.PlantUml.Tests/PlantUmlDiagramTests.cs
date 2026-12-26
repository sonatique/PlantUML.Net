using System.Globalization;
using System.Xml.Linq;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of the public function: the same drawing wherever and however it is called.
/// </summary>
public class PlantUmlDiagramTests
{
    // The capital I: in Turkish its small letter is not i
    private const string Source = "@startuml\ntitle Ice\nskinparam BackgroundColor IVORY\nscale 1.5\nactor Ida\nIda -> Bob : 1.5 kg\nnote over Ida\none\ntwo\nend note\n@enduml";

    [Fact]
    public void ToSvg_WindowsLineEnds_SameDrawing() =>
        Assert.Equal(PlantUmlDiagram.ToSvg(Source), PlantUmlDiagram.ToSvg(Source.Replace("\n", "\r\n")));

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    [InlineData("tr-TR")]
    public void ToSvg_OtherLanguageOfTheComputer_SameDrawing(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var expected = PlantUmlDiagram.ToSvg(Source);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try { Assert.Equal(expected, PlantUmlDiagram.ToSvg(Source)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void ToSvg_ManyAtOnce_SameDrawingsAsOneByOne()
    {
        var sources = new[] { "Fixtures", "Gallery" }
            .SelectMany(folder => Directory.GetFiles(Path.Join(AppContext.BaseDirectory, folder), "*.puml", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal)
            .Select(File.ReadAllText)
            .ToArray();
        Assert.Equal(111, sources.Length);
        var oneByOne = sources.Select(source => PlantUmlDiagram.ToSvg(source)).ToArray();

        var atOnce = new string[sources.Length];
        Parallel.For(0, sources.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => atOnce[i] = PlantUmlDiagram.ToSvg(sources[i]));

        Assert.Equal(oneByOne, atOnce);
    }

    [Fact]
    public void ToSvg_FontOutsideTheTable_IsDrawnInTheSansFont() =>
        Assert.Contains("font-family=\"'Liberation Sans', Arial", PlantUmlDiagram.ToSvg("@startuml\nskinparam defaultFontName Montserrat\nA -> B\n@enduml"));

    [Fact]
    public void ToSvg_MarkupInText_IsTextAndNotMarkup()
    {
        var svg = PlantUmlDiagram.ToSvg("@startuml\ntitle </title><script>a()</script>\nA -> B : <a href=\"http://x.test\">&#60; \"q\"\nnote over A : <![CDATA[ ]]> <image href='y'/>\n@enduml");

        var elements = XDocument.Parse(svg).Descendants().ToList();
        Assert.All(elements, e => Assert.Contains(e.Name.LocalName, new[] { "svg", "title", "rect", "g", "path", "text", "tspan" }));
        Assert.DoesNotContain(elements.Attributes(), a => a.Name.LocalName is "href" or "src" || a.Name.LocalName.StartsWith("on", StringComparison.Ordinal));
        Assert.Contains("</title><script>a()</script>", elements.Single(e => e.Name.LocalName == "title").Value);
    }

    [Fact]
    public void ToSvg_SideOverTheLimit_IsRefused()
    {
        var failure = Assert.Throws<PlantUmlRenderException>(() => PlantUmlDiagram.ToSvg("@startuml\nscale 100\nA -> B\n@enduml"));

        Assert.Equal(PlantUmlDiagnosticCodes.RenderFailed, failure.Code);
        Assert.Contains("8192", failure.Message);
    }

    [Fact]
    public void ToSvg_NullSource_NamesTheParameter() =>
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(() => PlantUmlDiagram.ToSvg(null!)).ParamName);
}
