using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Json;

/// <summary>
///     Tests of the table of a JSON value by itself; the shapes beside PlantUML's are in the reference tests.
/// </summary>
public class JsonTableTests
{
    /// <summary>The height of a row with one line of text of 14 pixels.</summary>
    private const double RowHeight = 21.609375;

    /// <summary>
    ///     Validates that a row line goes over the whole width, that only an object has one above its first row and a line
    ///     beside its keys, and that every item carries the id and its role.
    /// </summary>
    [Fact]
    public void Draw_ObjectWithAnArray_HasPlantUmlsLines()
    {
        // Arrange
        var table = Table(Object(("list", new JsonArray([Scalar("1"), Scalar("2")])), ("k", Scalar("v"))), minWidth: 200);

        // Act
        var items = table.Draw(10, 20);

        // Assert
        Assert.Equal((200, 3 * RowHeight), (table.Width, table.Height));
        Assert.All(items, i => Assert.Equal("J", i.Id));
        Assert.Equal(["json-key", "json-value", "json-value", "json-key", "json-value"], items.OfType<SceneText>().Select(t => t.Role));
        var lines = items.OfType<ScenePath>().Select(p => (p.Role, Box: Scene.BoundsOf([p])!.Value)).ToList();
        Assert.All(lines, l => Assert.Equal("json-separator", l.Role));
        var column = lines[0].Box;
        Assert.Equal((20, 0, 3 * RowHeight), (column.Y, column.Width, column.Height));
        Assert.Equal(
            [(10, 200, 0), (column.X, 210 - column.X, RowHeight), (10, 200, 2 * RowHeight)],
            lines.Skip(1).Select(l => (l.Box.X, l.Box.Width, l.Box.Y - 20)));
    }

    /// <summary>
    ///     Validates that an empty object and an empty array have no size, and take no more than the row of their key.
    /// </summary>
    [Fact]
    public void Table_EmptyObjectOrArray_HasNoSize()
    {
        foreach (var empty in new JsonValue[] { Object(), new JsonArray([]) })
        {
            var table = Table(empty);
            var inObject = Table(Object(("key", empty)));

            Assert.Equal((0, 0), (table.Width, table.Height));
            Assert.Empty(table.Draw(0, 0));
            Assert.Equal(RowHeight, inObject.Height);
            Assert.Equal(["key"], inObject.Draw(0, 0).OfType<SceneText>().Select(t => t.Text));
        }
    }

    /// <summary>
    ///     Validates that an empty text is as high as a line, that a line end of JSON stays in its line, which is no list
    ///     then, and that the two characters <c>\n</c> break the line.
    /// </summary>
    [Fact]
    public void Table_TextWithoutOrWithLineEnds_HasPlantUmlsLines()
    {
        Assert.Equal(["\u00A0"], Lines(string.Empty));
        Assert.Equal(["a b c"], Lines("a\nb\rc"));
        Assert.Equal(["* a * b"], Lines("* a\n* b"));
        Assert.Equal(["a", "b"], Lines("a\\nb"));

        static IEnumerable<string> Lines(string text) => Table(Scalar(text)).Draw(0, 0).OfType<SceneText>().Select(t => t.Text);
    }

    /// <summary>
    ///     Validates that the texts and the lines take the font and the colors of the style, also a rule in a cell.
    /// </summary>
    [Fact]
    public void Draw_Style_GivesTheFontAndTheColors()
    {
        // Arrange
        var (red, blue) = (new Rgba32(255, 0, 0, 255), new Rgba32(0, 0, 255, 255));
        var style = SkinTheme.Default[SkinElement.Json] with { FontColor = red, Line = blue, FontSize = 20, Italic = true };

        // Act
        var items = new JsonTable(Object(("k\\n----", Scalar("v\\n----"))), "J", style, 0, new TextLayout()).Draw(0, 0);

        // Assert
        Assert.All(items.OfType<SceneText>().SelectMany(t => t.Runs), r => Assert.Equal((red, 20.0, true), (r.Color, r.Font.Size, r.Font.Italic)));
        Assert.Equal(4, items.OfType<ScenePath>().Count());
        Assert.All(items.OfType<ScenePath>(), p => Assert.Equal(new SceneStroke(blue, 1), p.Stroke));
    }

    /// <summary>
    ///     Validates that markup that is not drawn is refused at the value that holds it.
    /// </summary>
    [Fact]
    public void Table_MarkupThatIsNotDrawn_IsRefusedAtTheValue()
    {
        var value = new JsonScalar("<img:a.png>", true, new PlantUmlLocation(7, 3));
        var ex = Assert.Throws<PlantUmlException>(() => Table(new JsonArray([value])));
        Assert.Equal((7, 3), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Measures a table in the default style.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="minWidth">The least width.</param>
    /// <returns>The table.</returns>
    private static JsonTable Table(JsonValue value, double minWidth = 0) =>
        new(value, "J", SkinTheme.Default[SkinElement.Json], minWidth, new TextLayout());

    /// <summary>
    ///     Creates a text without a place.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The value.</returns>
    private static JsonScalar Scalar(string text) => new(text, true, default);

    /// <summary>
    ///     Creates an object.
    /// </summary>
    /// <param name="members">The keys and values.</param>
    /// <returns>The value.</returns>
    private static JsonObject Object(params (string Key, JsonValue Value)[] members) => new([.. members.Select(m => (Scalar(m.Key), m.Value))]);
}
