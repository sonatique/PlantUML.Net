using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Compares the marks of all texts of all test diagrams with PlantUML's drawings: the font, the color, the underline,
///     the strike and the wave, and the color of the box behind a text.
/// </summary>
public class PlantUmlReferenceMarkTests
{
    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     Gets the test diagrams of all kinds as type and name pairs.
    /// </summary>
    /// <returns>The pairs.</returns>
    public static TheoryData<string, string> Fixtures()
    {
        var data = new TheoryData<string, string>();
        var root = Path.Join(AppContext.BaseDirectory, "Fixtures", "reference");
        foreach (var file in Directory.GetFiles(root, "*.svg", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(Path.GetDirectoryName(file)!), Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>
    ///     Validates that the drawing has PlantUML's texts, each with PlantUML's marks. The color of a wave is not
    ///     compared: PlantUML writes it in its bitmaps only.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The name of the diagram.</param>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void PlantUml_ReferenceTexts_HaveTheMarksOfPlantUml(string type, string name)
    {
        // Arrange
        var golden = LoadGolden(type, name);
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", type, name + ".puml")));
        var expected = golden.Descendants(Svg + "text").Where(t => t.Value.Trim().Length > 0).Select(MarksOf);

        // Act: PlantUML draws the letter of a connector and of a class as a shape
        var actual = PlantUmlReferenceShapeTests.Texts(document.LayoutScene().Items)
            .Where(t => t.Role is not ("connector-text" or "class-spot-text"))
            .Select(t => MarksOf(t.Runs[0]));

        // Assert
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Loads a drawing of PlantUML with its marks in one place: the texts of links stand as the other ones, and the
    ///     colored lines under and in a text, and the color of the box behind it, are attributes of the text.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The name of the diagram.</param>
    /// <returns>The drawing.</returns>
    internal static XDocument LoadGolden(string type, string name)
    {
        var golden = XDocument.Load(Path.Join(AppContext.BaseDirectory, "Fixtures", "reference", type, name + ".svg"));
        foreach (var link in golden.Descendants(Svg + "a").ToList())
        {
            link.ReplaceWith(link.Nodes());
        }

        foreach (var text in golden.Descendants(Svg + "text").ToList())
        {
            while (text.ElementsAfterSelf().FirstOrDefault() is { } line && line.Name == Svg + "line" && (string?)line.Attribute("x1") == (string?)text.Attribute("x"))
            {
                var above = (Number(text, "y") - Number(line, "y1")) / Number(text, "font-size");
                var mark = Math.Abs(above - 0.25) < 0.01 ? "strike" : Math.Abs(above + (1 / 14.0)) < 0.01 ? "underline" : null;
                if (mark is null)
                {
                    break;
                }

                text.SetAttributeValue(mark, ((string)line.Attribute("style")!).Split([':', ';'])[1]);
                line.Remove();
            }

            if ((string?)text.Attribute("filter") is { } filter)
            {
                var box = golden.Descendants(Svg + "filter").Single(f => filter == $"url(#{(string)f.Attribute("id")!})");
                text.SetAttributeValue("box", (string)box.Element(Svg + "feFlood")!.Attribute("flood-color")!);
            }
        }

        return golden;
    }

    private static string MarksOf(XElement text)
    {
        var color = (string)text.Attribute("fill")!;
        var decoration = (string?)text.Attribute("text-decoration") ?? string.Empty;
        return Describe(
            text.Value.Trim().Replace('\u00A0', ' '),
            Number(text, "font-size"),
            (string?)text.Attribute("font-weight") == "700",
            (string?)text.Attribute("font-style") == "italic",
            color,
            (string?)text.Attribute("underline") ?? (decoration.Replace("wavy underline", string.Empty, StringComparison.Ordinal).Contains("underline", StringComparison.Ordinal) ? color : null),
            (string?)text.Attribute("strike") ?? (decoration.Contains("line-through", StringComparison.Ordinal) ? color : null),
            decoration.Contains("wavy", StringComparison.Ordinal),
            (string?)text.Attribute("box"));
    }

    private static string MarksOf(SceneTextRun run)
    {
        static string Hex(Rgba32 color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        var color = Hex(run.MarkColor ?? run.Color);
        return Describe(
            run.Text,
            run.Font.Size,
            run.Font.Bold,
            run.Font.Italic,
            Hex(run.Color),
            run.Underline ? color : null,
            run.Strike ? color : null,
            run.Wave,
            run.Background is { } background ? Hex(background) : null);
    }

    private static string Describe(string text, double size, bool bold, bool italic, string color, string? underline, string? strike, bool wave, string? box)
    {
        static string? Long(string? color) => color is { Length: 4 } ? string.Concat("#", string.Concat(color.Skip(1).Select(c => new string(c, 2)))) : color;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{text} | {size}{(bold ? " bold" : "")}{(italic ? " italic" : "")} {Long(color)} under {Long(underline)} strike {Long(strike)} box {Long(box)}{(wave ? " wave" : "")}");
    }

    private static double Number(XElement element, string name) => double.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
}
