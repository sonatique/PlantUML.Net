using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <content>
///     The tables, the icons, and the tags that align a line. The pictures of PlantUML give the places; here are the forms
///     that they do not hold.
/// </content>
public partial class TextLayoutTests
{
    /// <summary>The color white, which PlantUML takes for a color that it does not know.</summary>
    private static readonly Rgba32 White = new(255, 255, 255, 255);

    /// <summary>
    ///     Validates which lines are lines of a table.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="expected">Whether it is one.</param>
    [Theory]
    [InlineData("|a|", true)]
    [InlineData("||", true)]
    [InlineData("|= a | b |", true)]
    [InlineData("<#red>| a |", true)]
    [InlineData("<#red,blue>| a |", true)]
    [InlineData("<#red,#00FF00>|a|", true)]
    [InlineData("|", false)]
    [InlineData("|a", false)]
    [InlineData("a|", false)]
    [InlineData("a|b|", false)]
    [InlineData(" |a|", false)]
    [InlineData("|a| ", false)]
    [InlineData("<red>|a|", false)]
    [InlineData("<#red> |a|", false)]
    [InlineData("<b>|a|", false)]
    [InlineData("|a|\n", false)]
    [InlineData("", false)]
    public void PlantUmlTextLayout_IsTable_Lines_AreReadAsInPlantUml(string line, bool expected) => Assert.Equal(expected, TextLayout.IsTable(line));

    /// <summary>
    ///     Validates the cells: head cells, empty ones, line breaks, bars and backslashes as text, marks, and colors.
    /// </summary>
    /// <param name="text">The text of one table.</param>
    /// <param name="expected">The rows as written, each run as <c>text@left</c>, with a star for a bold one.</param>
    /// <param name="grid">The number of lines from left to right and from top to bottom.</param>
    [Theory]
    [InlineData("|a|b|", "a@0 b@1", "2x3")]
    [InlineData("|= a |b|", "a@0* b@1", "2x3")]
    [InlineData("|=a|=<#red>b|<#red>=c|", "a@0* b@1* =c@2", "2x4")]
    [InlineData("|= =a|", "=a@0*", "2x2")]
    [InlineData("|a|b|\n|c|", "a@0 b@1 / c@0", "3x3")]
    [InlineData("|a|\n|b|c|d|", "a@0 / b@0 c@1 d@2", "3x4")]
    [InlineData("|a||b|", "a@0 b@1", "2x3")]
    [InlineData("|a| |b|", "a@0 b@2", "2x4")]
    [InlineData("|a\\\\nb|c|", "a@0 c@1 / b@0", "2x3")]
    [InlineData("|a\\\\|b|c|", "a|b@0 c@1", "2x3")]
    [InlineData("|a\\\\\\\\nb|", "a\\nb@0", "2x2")]
    [InlineData("|**a**|//b//c|", "a@0* b@1 c@1", "2x3")]
    [InlineData("|_a|", "_a@0", "2x2")]
    [InlineData("|--|----|", "--@0 ----@1", "2x3")]
    [InlineData("|* a|= b|", "* a@0 b@1*", "2x3")]
    public void PlantUmlTextLayout_Layout_Table_HasItsCells(string text, string expected, string grid)
    {
        // Act
        var line = Assert.Single(Block(text).Lines);

        // Assert
        var strokes = line.Marks.OfType<ScenePath>().Where(p => p.Stroke is not null).Select(p => Scene.BoundsOf([p])!.Value).ToList();
        Assert.Equal(grid, $"{strokes.Count(b => b.Height == 0)}x{strokes.Count(b => b.Width == 0)}");
        var lefts = strokes.Where(b => b.Width == 0).Select(b => b.X).Order().ToList();
        var rows = line.Marks.OfType<SceneText>().GroupBy(t => t.Baseline).OrderBy(g => g.Key).Select(g => string.Join(' ', g.OrderBy(t => t.X)
            .SelectMany(t => t.Runs.Select(r => $"{r.Text.Trim()}@{lefts.FindLastIndex(x => x <= t.X)}{(r.Font.Bold ? "*" : "")}"))));
        Assert.Equal(expected, string.Join(" / ", rows));
    }

    /// <summary>
    ///     Validates the sizes: a column is as wide as its widest cell, a row as high as its highest one, with two pixels
    ///     above and below the table; and that a table is never wrapped.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Table_FitsItsCells()
    {
        var (narrow, wide, height) = (TextLayout.WidthOf("a", Font14), TextLayout.WidthOf("a long cell", Font14), Block("a").Height);
        var block = Block("|a|a long cell|\n|a long cell\\\\na|a|\nafter");
        Assert.True(narrow < wide);
        Assert.Equal((2 * wide, 3 * height), (block.Lines[0].Width, Math.Round(block.Lines[0].Height, 9)));
        Assert.Equal((2, 2), (block.Lines[0].Above, block.Lines[0].Below));
        Assert.Equal((4 * height) + 4, block.Height, 0.001);
        Assert.Equal(2 * wide, CreateLayout().Layout("|a|a long cell|\n|a long cell|", Font14, SkinColors.Black, wrapWidth: 20).Width);
    }

    /// <summary>
    ///     Validates the colors: of a row over the whole width, of a cell above it, and of the grid, which only the first
    ///     line gives. An unknown color is white.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_Table_HasItsColors()
    {
        // Act
        var marks = Block("<#red,#0000FF>|a|b|\n<#nocolor,#red>|c|<#red> d|").Lines.Single().Marks.OfType<ScenePath>().ToList();
        var boxes = marks.Where(p => p.Fill is not null).Select(p => (p.Fill, Scene.BoundsOf([p])!.Value)).ToList();
        var (width, height) = (TextLayout.WidthOf("a", Font14), Block("a").Height);

        // Assert
        Assert.All(marks.Where(p => p.Stroke is not null), p => Assert.Equal((Blue, 1.0), (p.Stroke!.Color, p.Stroke.Width)));
        Assert.Equal([Red, White, Red], boxes.Select(b => b.Fill!.Value));
        Assert.Equal([0, 0, width], boxes.Select(b => b.Value.X));
        Assert.Equal([0, height, height], boxes.Select(b => b.Value.Y));
        Assert.Equal(boxes[0].Value.Width, boxes[1].Value.Width);
        Assert.Equal(width + TextLayout.WidthOf(" d", Font14), boxes[0].Value.Width, 0.001);
    }

    /// <summary>
    ///     Validates the alignment of lines by a tag at their start. It goes on to the next lines, until a table or a tree.
    ///     PlantUML reads only the first tag, only in lowercase, and also at the start of a mark in the line.
    /// </summary>
    /// <param name="text">The text; the line above it is the widest.</param>
    /// <param name="expected">The lines: where each is, and its text.</param>
    [Theory]
    [InlineData("a", "Left a")]
    [InlineData("<r>a\nb", "Right a|Right b")]
    [InlineData("<right>a\n<l>b\nc", "Right a|Left b|Left c")]
    [InlineData("<c>a\n<center>b\n<left>c", "Center a|Center b|Left c")]
    [InlineData("<r><c>a", "Right <c>a")]
    [InlineData("a <r>b", "Left a <r>b")]
    [InlineData("<R>a", "Left <R>a")]
    [InlineData("**<r>a** b", "Right a b")]
    [InlineData("<b><c>a</b>", "Center a")]
    [InlineData("<r>a\n* b\n= c", "Right a|Right b|Right c")]
    [InlineData("<r>a\n|_ b\nc", "Right a|Left b|Left c")]
    [InlineData("<r>a\n<code>\nb\n</code>\nc", "Right a|Left b|Left c")]
    public void PlantUmlTextLayout_Draw_AlignTag_MovesTheLines(string text, string expected)
    {
        // Act
        var block = Block("the widest line of this text\n" + text);
        var texts = block.Draw(0, 0, TextAlign.Left, "a").OfType<SceneText>().Skip(1).ToList();

        // Assert
        Assert.Equal(expected, string.Join('|', texts.Select(t => $"{Place(t, 0, block.Width)} {t.Text}")));
    }

    /// <summary>
    ///     Validates the alignment in a cell: the only line of a cell goes to the right of the column, but not to its middle,
    ///     and the lines of a cell are aligned among themselves. A tag for the right can stand before another one.
    /// </summary>
    /// <param name="cell">The cell; the one above it is wider.</param>
    /// <param name="expected">The lines of the cell: where each is, and its text.</param>
    [Theory]
    [InlineData("a", "Left a")]
    [InlineData("<r>a", "Right a")]
    [InlineData("<right>a", "Right a")]
    [InlineData("<c>a", "Left a")]
    [InlineData("<r><c>a", "Left a")]
    [InlineData("<c><r>a", "Left <r>a")]
    public void PlantUmlTextLayout_Layout_AlignTagInACell_MovesItsLine(string cell, string expected)
    {
        var line = Assert.Single(Block($"|the widest cell of this table|\n|{cell}|").Lines);
        var text = line.Marks.OfType<SceneText>().Last();
        Assert.Equal(expected, $"{Place(text, 0, line.Width)} {text.Text}");
    }

    /// <summary>
    ///     Validates the size and the place of an icon: its box is one wider at both sides, and as high as eight twelfths of
    ///     the text; the scale counts, and an icon in a small text is smaller.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="factor">The factor from the unit of the icon to pixels.</param>
    [Theory]
    [InlineData("<&star>", 14 / 12.0)]
    [InlineData("<&star*2>", 28 / 12.0)]
    [InlineData("<&star{scale=0.5}>", 7 / 12.0)]
    [InlineData("<&star,scale=2,color=red>", 28 / 12.0)]
    [InlineData("<size:24><&star></size>", 2)]
    [InlineData("<&star*0>", 0)]
    public void PlantUmlTextLayout_Layout_Icon_HasItsSize(string text, double factor)
    {
        var line = Assert.Single(Block(text).Lines);
        var paths = line.Marks.OfType<ScenePath>().ToList();
        Assert.Equal([false, true], paths.Select(p => p.Fill is not null));
        var (box, shape) = (Scene.BoundsOf([paths[0]])!.Value, Scene.BoundsOf([paths[1]])!.Value);
        Assert.Equal((Math.Round((8 * factor) + 2, 6), Math.Round(8 * factor, 6)), (Math.Round(box.Width, 6), Math.Round(box.Height, 6)));
        Assert.Equal((Math.Round(box.X + 1, 6), Math.Round(box.Right - 1, 6)), (Math.Round(shape.X, 6), Math.Round(shape.Right, 6)));
        Assert.Equal((8 * factor) + 2, line.Width, 0.001);
    }

    /// <summary>
    ///     Validates the color of an icon: the one before its name, then the one after it, then the color of the text. In the
    ///     label of an address it is always blue. An icon that PlantUML does not know is not drawn.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The colors of the icons.</param>
    [Theory]
    [InlineData("a <&star> <color:red><&star></color>", "black red")]
    [InlineData("<#red&star> <&star,color=red> <&star{color:red}> <&star,color red}>", "red red red red")]
    [InlineData("<#blue&star,color=red>", "blue")]
    [InlineData("<&star,color=nocolor>", "white")]
    [InlineData("[[http://a.b <&star> x]] [[http://a.b <#red&star>]]", "blue blue")]
    [InlineData("a <&nothing> <&Star> b", "")]
    public void PlantUmlTextLayout_Layout_Icon_HasItsColor(string text, string expected)
    {
        var names = new Dictionary<Rgba32, string> { [SkinColors.Black] = "black", [Red] = "red", [Blue] = "blue", [White] = "white" };
        var line = Assert.Single(Block(text).Lines);
        Assert.Equal(expected, string.Join(' ', line.Marks.OfType<ScenePath>().Where(p => p.Fill is not null).Select(p => names[p.Fill!.Value])));
    }

    /// <summary>
    ///     Validates that an icon is wrapped with the word that it stands at.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_WrappedIcon_KeepsItsWord()
    {
        var block = CreateLayout().Layout("one two <&star>three four", Font14, SkinColors.Black, wrapWidth: 62);
        Assert.Equal("one two|three|four", block.Text.Replace('\n', '|'));
        Assert.Equal([0, 2, 0], block.Lines.Select(l => l.Marks.Count));
    }

    /// <summary>
    ///     Validates that a text with a largest width ignores the tags that align a line, as in PlantUML, also when it is not
    ///     broken.
    /// </summary>
    [Fact]
    public void PlantUmlTextLayout_Layout_WrapWidth_IgnoresAlignment()
    {
        const string Text = "<c>one two three\\n<r>four";
        var block = CreateLayout().Layout(Text, Font14, SkinColors.Black, wrapWidth: 62);
        Assert.Equal("one two|three|four", block.Text.Replace('\n', '|'));
        Assert.All(block.Lines, line => Assert.Null(line.Align));
        Assert.Equal([TextAlign.Center, TextAlign.Right], Block(Text).Lines.Select(l => l.Align));
    }

    /// <summary>
    ///     Validates that a line without anything to draw is a blank, as in PlantUML. The mark of a list needs none.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The text of the line.</param>
    /// <param name="wrapWidth">The largest width.</param>
    [Theory]
    [InlineData("<&nothing>", " ", 0)]
    [InlineData("<c>", " ", 0)]
    [InlineData("<&nothing>", " ", 50)]
    [InlineData("* <&nothing>", "", 0)]
    public void PlantUmlTextLayout_Layout_NothingToDraw_IsABlank(string text, string expected, double wrapWidth)
    {
        var line = Assert.Single(CreateLayout().Layout(text, Font14, SkinColors.Black, wrapWidth).Lines);
        Assert.Equal(expected, string.Concat(line.Runs.Select(r => r.Text)));
    }

    private static string Place(SceneText text, double left, double right)
    {
        var (before, after) = (text.X - text.Blanks.Sum(r => r.Width) - left, right - text.X - text.Runs.Sum(r => r.Width));
        return Math.Abs(after) < 0.001 ? "Right" : Math.Abs(before - after) < 0.001 ? "Center" : before < 30 ? "Left" : before.ToString(CultureInfo.InvariantCulture);
    }
}
