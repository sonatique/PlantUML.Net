using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests.Scenegraph;

public class FontWidthsTests
{
    [Theory]
    [InlineData("the fan runs", false, false, 14, 73.938)]
    [InlineData("Door states", true, false, 14, 77.021)]
    [InlineData("«room»", false, true, 12, 40.688)]
    public void Of_KnownText_IsPlantUmlsLength(string text, bool bold, bool italic, double size, double expected) =>
        Assert.Equal(expected, FontWidths.Of(text, FontKind.Sans, bold, italic, size), 0.001);

    [Fact]
    public void Of_EveryTextOfTheReferencePictures_IsPlantUmlsLength()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Fixtures", "reference");
        var count = 0;
        var wrong = new List<string>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.svg", SearchOption.AllDirectories))
        {
            foreach (var element in XDocument.Load(file, LoadOptions.PreserveWhitespace).Descendants()
                         .Where(e => e.Name.LocalName == "text" && e.Attribute("textLength") is not null))
            {
                count++;
                var expected = Number(element, "textLength");
                var width = FontWidths.Of(
                    element.Value,
                    (string?)element.Attribute("font-family") is "monospace" or "courier" ? FontKind.Mono : FontKind.Sans,
                    (string?)element.Attribute("font-weight") == "700",
                    (string?)element.Attribute("font-style") == "italic",
                    Number(element, "font-size"));
                if (Math.Abs(width - expected) > 0.001)
                {
                    wrong.Add($"{Path.GetFileName(file)}: '{element.Value}' is {width}, not {expected}");
                }
            }
        }

        Assert.Equal(1650, count);
        Assert.Empty(wrong);
    }

    // The pictures are nearly all in the sans font, so these check that the other faces are not mixed up
    [Theory]
    [InlineData((int)FontKind.Serif, false, false, 'W', 1933)]
    [InlineData((int)FontKind.Serif, true, false, 'W', 2048)]
    [InlineData((int)FontKind.Serif, false, true, 'W', 1706)]
    [InlineData((int)FontKind.Serif, true, true, 'W', 1821)]
    [InlineData((int)FontKind.Mono, false, false, 'a', 1229)]
    public void Of_SerifAndMono_UseTheirOwnFace(int kind, bool bold, bool italic, char text, int units) =>
        Assert.Equal(units / 2048.0 * 10, FontWidths.Of(text.ToString(), (FontKind)kind, bold, italic, 10));

    [Theory]
    [InlineData("中", 1)]
    [InlineData("⏳", 1)]
    [InlineData("😀", 1)]
    [InlineData("❤\uFE0F", 1)]
    [InlineData("👩\u200D💻", 1)]
    [InlineData("👍🏽", 1)]
    [InlineData("🇫🇷", 1)]
    [InlineData("🇫🇷🇩🇪", 2)]
    public void Of_CharacterOutsideTheTable_IsOneEm(string text, double ems) =>
        Assert.Equal(ems * 10, FontWidths.Of(text, FontKind.Sans, false, false, 10), 0.001);

    // A joiner also shapes Latin, Indic and Arabic letters, which all stay visible
    [Theory]
    [InlineData("a\u200Db", "ab")]
    [InlineData("\u0915\u200D\u0937", "\u0915\u0937")] // Devanagari, outside the table
    public void Of_LetterAfterAJoiner_KeepsItsWidth(string joined, string plain) =>
        Assert.Equal(Sans(plain), Sans(joined));

    [Theory]
    [InlineData("e\u0301")] // a mark of the table, without a width
    [InlineData("e\u20E3")] // a mark outside the table
    public void Of_CombiningMark_CountsNothing(string text) => Assert.Equal(Sans("e"), Sans(text));

    [Fact] // U+0F40, Tibetan
    public void Of_OtherUnknownCharacter_IsTheAverage() =>
        Assert.Equal(1187 / 2048.0 * 10, FontWidths.Of("\u0F40", FontKind.Sans, false, false, 10), 0.001);

    [Fact] // a tab has no glyph: it takes the width of the empty box
    public void Of_ControlCharacterWithoutGlyph_IsTheEmptyBox() =>
        Assert.Equal(1536 / 2048.0 * 10, FontWidths.Of("\t", FontKind.Sans, false, false, 10));

    [Fact]
    public void Metrics_OfEachKind_AreInEms()
    {
        Assert.Equal((1854 / 2048.0, 434 / 2048.0, 67 / 2048.0), FontWidths.Metrics(FontKind.Sans));
        Assert.Equal((1825 / 2048.0, 443 / 2048.0, 87 / 2048.0), FontWidths.Metrics(FontKind.Serif));
        Assert.Equal((1705 / 2048.0, 615 / 2048.0, 0.0), FontWidths.Metrics(FontKind.Mono));
    }

    private static double Sans(string text) => FontWidths.Of(text, FontKind.Sans, false, false, 10);

    private static double Number(XElement element, string name) =>
        double.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
}
