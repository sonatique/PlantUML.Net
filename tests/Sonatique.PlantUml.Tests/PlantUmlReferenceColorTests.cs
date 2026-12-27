using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Reference color tests: the looks of the shapes (fill, line color, line width and dashes) and the colors of the
///     words in our drawing of a fixture are those of PlantUML's picture in <c>Fixtures/reference</c>.
/// </summary>
/// <remarks>
///     The looks are compared for the whole picture, each once, so nothing depends on how the shapes are cut into paths
///     or on where they are.
/// </remarks>
public class PlantUmlReferenceColorTests
{
    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     Validates that a picture with colors holds the looks and the word colors of PlantUML's picture, and no others.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [InlineData("class", "22-colors")]
    [InlineData("class", "23-stereotypes")]
    [InlineData("state", "20-colors")]
    [InlineData("state", "21-stereotypes")]
    [InlineData("component", "21-colors")]
    [InlineData("component", "22-stereotypes")]
    [InlineData("sequence", "41-note-colors")]
    [InlineData("sequence", "42-stereotypes")]
    [InlineData("activity", "23-text-blocks")]
    [InlineData("activity", "24-text-sizes")]
    [InlineData("activity", "30-colors")]
    [InlineData("activity", "31-action-shapes")]
    [InlineData("activity", "40-tests-of-several-lines")]
    [InlineData("activity", "41-arrow-texts")]
    [InlineData("activity", "42-lists")]
    [InlineData("activity", "43-colored-parts")]
    [InlineData("activity", "44-frames")]
    [InlineData("activity", "45-two-notes")]
    [InlineData("activity", "46-wide-lane-titles")]
    [InlineData("class", "02-kinds")]
    [InlineData("class", "15-text-blocks")]
    [InlineData("class", "20-names-in-links")]
    [InlineData("class", "40-json")]
    [InlineData("object", "05-trees")]
    [InlineData("object", "06-table")]
    [InlineData("object", "20-json")]
    [InlineData("state", "08-notes")]
    [InlineData("component", "05-notes")]
    [InlineData("component", "08-page-skinparam")]
    [InlineData("component", "09-lines-inside")]
    [InlineData("deployment", "30-action-and-process")]
    [InlineData("deployment", "31-archimate")]
    [InlineData("sequence", "02-participants")]
    [InlineData("sequence", "08-arrows")]
    [InlineData("sequence", "11-all-shapes")]
    [InlineData("sequence", "18-arrow-heads")]
    [InlineData("sequence", "24-tables")]
    [InlineData("sequence", "25-icons")]
    [InlineData("sequence", "26-marks")]
    [InlineData("sequence", "27-addresses")]
    [InlineData("sequence", "45-rich-texts")]
    [InlineData("sequence", "46-heads-and-names")]
    [InlineData("sequence", "59-group-colors")]
    [InlineData("sequence", "65-stereotypes-and-references")]
    [InlineData("sequence", "66-addresses-in-blocks")]
    [InlineData("sequence", "67-rich-blocks")]
    [InlineData("sequence", "68-participant-block-and-all")]
    [InlineData("sequence", "69-page-texts-and-boxes")]
    [InlineData("sequence", "70-boxes-and-rows")]
    [InlineData("sequence", "71-comments-in-blocks")]
    public void PlantUml_ReferenceColors_MatchPlantUml(string type, string name)
    {
        // Arrange
        var golden = PlantUmlReferenceMarkTests.LoadGolden(type, name);
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", type, name + ".puml"));

        // Act
        var scene = PlantUmlDocument.Parse(text).LayoutScene();

        // Assert (PlantUML outlines the fill of a section with its own color, which the frame hides)
        var sections = scene.Items.OfType<ScenePath>().Where(p => p.Role == "group-fill").Select(p => Hex(p.Fill)).ToList();
        var looks = golden.Descendants().Where(e => e.Name.Namespace == Svg && e.Name.LocalName is "rect" or "ellipse" or "polygon" or "path" or "line").Select(LookOf)
            .Select(look => sections.Contains(look[..6]) && look == $"{look[..6]} {look[..6]} 1" ? look[..6] + " none" : look).Where(IsSeen).ToList();
        var ours = scene.Items.OfType<ScenePath>().Select(LookOf).Where(IsSeen).ToList();
        Assert.Empty(looks.Except(ours));
        Assert.Empty(ours.Except(looks));
        var words = golden.Descendants(Svg + "text").SelectMany(t => Words(t.Value, Hex((string?)t.Attribute("fill")))).ToList();
        var ourWords = scene.Items.OfType<SceneText>().Where(t => t.Role != "connector-text").SelectMany(t => t.Runs).Where(r => r.Font is not { Family: "Monospaced", Size: 17, Bold: true }).SelectMany(r => Words(r.Text, Hex(r.Color))).ToList();
        Assert.Empty(words.Except(ourWords));
        Assert.Empty(ourWords.Except(words));
    }

    // (the letter of a spot is a black shape in PlantUML's picture, and a text in ours)
    private static bool IsSeen(string look) => look is not ("none none" or "000000 none");

    private static IEnumerable<string> Words(string text, string color) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => w + " " + color);

    private static string LookOf(ScenePath path) =>
        Hex(path.Fill) + " " + (path.Stroke is { Color.A: > 0 } s ? Look(Hex(s.Color), s.Width, s.Dash) : "none");

    private static string LookOf(XElement shape)
    {
        var style = ((string?)shape.Attribute("style") ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split(':'))
            .ToDictionary(p => p[0].Trim(), p => p[1].Trim(), StringComparer.Ordinal);
        var stroke = Hex(style.GetValueOrDefault("stroke"));
        return Hex((string?)shape.Attribute("fill")) + " " + (stroke == "none"
            ? stroke
            : Look(stroke, Number(style.GetValueOrDefault("stroke-width", "1")), style.GetValueOrDefault("stroke-dasharray")?.Split(',').Select(Number).ToList()));
    }

    private static string Look(string color, double width, IReadOnlyList<double>? dash) =>
        string.Create(CultureInfo.InvariantCulture, $"{color} {width}{(dash is null ? string.Empty : " " + string.Join(',', dash))}");

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    private static string Hex(Rgba32? color) => color is { A: > 0 } c ? $"{c.R:X2}{c.G:X2}{c.B:X2}" : "none";

    private static string Hex(string? color) => color is null or "none" || color.EndsWith("00", StringComparison.Ordinal) && color.Length == 9
        ? "none"
        : color.Length == 4 ? string.Concat(color[1..].Select(c => new string(c, 2))).ToUpperInvariant() : color[1..].ToUpperInvariant();
}
