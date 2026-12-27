using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Unit tests for the <c>ClassRenderer</c> unit: the sizes of the boxes, the header with its spot, stereotypes, and
///     generic box, the compartments with their icons, modifiers, and separators, and the object and map boxes, against
///     the constants of PlantUML's drawing.
/// </summary>
public class ClassRendererTests
{
    /// <summary>
    ///     Validates the box of a class without members: the header is the circle with its margins (26 by 32) beside
    ///     the name with a margin of 3, and the two empty compartments are 8 high each.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_EmptyClass_HasPlantUmlSize()
    {
        // Arrange
        var model = Parse("class Drawable");
        var text = new TextLayout();
        var nameWidth = text.Width("Drawable", new SceneFont("SansSerif", 14, false, false));

        // Act
        var image = Image(model, "Drawable");
        var items = image.Draw(10, 20);

        // Assert
        Assert.Equal(26 + nameWidth + 6, image.Width, 3);
        Assert.Equal(48, image.Height, 3);
        var box = Scene.BoundsOf([items.First(i => i.Role == "class")])!.Value;
        Assert.Equal((10.0, 20.0), (box.X, box.Y));
        var spot = Scene.BoundsOf([items.First(i => i.Role == "class-spot")])!.Value;
        Assert.Equal((15.0, 16.0, 22.0), (spot.X + 11 - 10, spot.Y + 11 - 20, spot.Width), new TupleComparer(0.01));
        Assert.Equal([52.0, 60.0], items.Where(i => i.Role == "class-separator").Select(i => Scene.BoundsOf([i])!.Value.Y));
    }

    /// <summary>
    ///     Validates the spot of every kind: its character, its color, and the italic name of an abstract class and an
    ///     interface.
    /// </summary>
    /// <param name="keyword">The declaration keyword.</param>
    /// <param name="character">The expected character.</param>
    /// <param name="rgb">The expected color.</param>
    /// <param name="italic">Whether the name is italic.</param>
    [Theory]
    [InlineData("class", "C", 0xADD1B2, false)]
    [InlineData("abstract", "A", 0xA9DCDF, true)]
    [InlineData("interface", "I", 0xB4A7E5, true)]
    [InlineData("enum", "E", 0xEB937F, false)]
    [InlineData("annotation", "@", 0xE3664A, false)]
    [InlineData("entity", "E", 0xADD1B2, false)]
    [InlineData("exception", "X", 0xD94321, false)]
    [InlineData("metaclass", "M", 0xCCCCCC, false)]
    [InlineData("stereotype", "S", 0xFF77FF, false)]
    [InlineData("dataclass", "D", 0x7E57C2, false)]
    [InlineData("record", "R", 0xFF8F00, false)]
    [InlineData("struct", "S", 0xF1F1F1, false)]
    [InlineData("protocol", "P", 0xF1F1F1, false)]
    public void PlantUmlClassRenderer_Spot_HasTheKindsCharacterAndColor(string keyword, string character, int rgb, bool italic)
    {
        // Act
        var items = Draw(Parse($"{keyword} K"), "K");

        // Assert
        var spot = items.OfType<ScenePath>().Single(p => p.Role == "class-spot");
        Assert.Equal(new Rgba32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255), spot.Fill);
        Assert.Equal((new Rgba32(0x18, 0x18, 0x18, 255), 1.0), (spot.Stroke!.Color, spot.Stroke.Width));
        var letter = items.OfType<SceneText>().Single(t => t.Role == "class-spot-text");
        Assert.Equal((character, "Monospaced", 17.0, true), (letter.Text, letter.Runs[0].Font.Family, letter.Runs[0].Font.Size, letter.Runs[0].Font.Bold));
        Assert.Equal(italic, items.OfType<SceneText>().Single(t => t.Role == "class-name").Runs[0].Font.Italic);
    }

    /// <summary>
    ///     Validates the header parts: the stereotypes in guillemets in italic 12 above the name, the generic box dashed
    ///     and white over the top-right corner, a spot written in a stereotype, and a hidden circle.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_Header_DrawsStereotypesGenericAndSpot()
    {
        // Arrange
        var model = Parse("class Box<T> << (G,#FF9900) widget >>\nclass Plain\nhide Plain circle");

        // Act
        var items = Draw(model, "Box");
        var plain = Draw(model, "Plain");

        // Assert
        var stereotype = items.OfType<SceneText>().Single(t => t.Role == "class-stereotype");
        Assert.Equal(("\u00ABwidget\u00BB", 12.0, true), (stereotype.Text, stereotype.Runs[0].Font.Size, stereotype.Runs[0].Font.Italic));
        Assert.True(stereotype.Baseline < items.OfType<SceneText>().Single(t => t.Role == "class-name").Baseline);
        var generic = items.OfType<ScenePath>().Single(p => p.Role == "class-generic");
        var box = Scene.BoundsOf([items.First(i => i.Role == "class")])!.Value;
        var genericBox = Scene.BoundsOf([generic])!.Value;
        Assert.Equal((box.Right + 4 - 1, box.Y - 3), (genericBox.Right, genericBox.Y), new TupleComparer(0.01));
        Assert.Equal(SkinColors.White, generic.Fill);
        Assert.Equal([2.0, 2.0], generic.Stroke!.Dash!);
        Assert.Equal("T", items.OfType<SceneText>().Single(t => t.Role == "class-generic-text").Text);
        Assert.Equal(("G", new Rgba32(0xFF, 0x99, 0x00, 255)), (items.OfType<SceneText>().Single(t => t.Role == "class-spot-text").Text, items.OfType<ScenePath>().Single(p => p.Role == "class-spot").Fill!.Value));
        Assert.DoesNotContain(plain, i => i.Role is "class-spot" or "class-spot-text");
    }

    /// <summary>
    ///     Validates the member compartments: the visibility icons (shape, hollow for a field, filled for a method, in
    ///     the colors of the skin), the icon column of 14, the underlined static member, and the italic abstract one.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_Members_DrawIconsAndModifiers()
    {
        // Arrange
        var model = Parse("class W {\n- a : int\n# b : int\n~ c : int\n+ d : int\n- e()\n+ {static} f()\n{abstract} g()\n* h : int\n}");

        // Act
        var items = Draw(model, "W");

        // Assert
        var icons = items.OfType<ScenePath>().Where(p => p.Role == "class-icon").ToList();
        Assert.Equal(
            [0xC82930, 0xB38D22, 0x1963A0, 0x038048, 0x000000, 0xC82930, 0x038048],
            icons.Select(p => (p.Stroke!.Color.R << 16) | (p.Stroke.Color.G << 8) | p.Stroke.Color.B));
        Assert.All(icons.Take(4), i => Assert.Null(i.Fill));
        Assert.Equal(new Rgba32(0xF2, 0x4D, 0x5C, 255), icons[5].Fill);
        Assert.Equal(new Rgba32(0x84, 0xBE, 0x84, 255), icons[6].Fill);
        var members = items.OfType<SceneText>().Where(t => t.Role == "class-member").ToList();
        var box = Scene.BoundsOf([items.First(i => i.Role == "class")])!.Value;
        Assert.All(members, m => Assert.Equal(box.X + 6 + 14, m.X, 3));
        Assert.Equal(SkinColors.Black, icons[4].Fill);
        Assert.True(members.Single(m => m.Text == "f()").Runs[0].Underline);
        Assert.True(members.Single(m => m.Text == "g()").Runs[0].Font.Italic);
    }

    /// <summary>
    ///     Validates that the members are as high as their texts, as in PlantUML: a visibility icon that is higher moves
    ///     only the members below it.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_LowMember_HasTheHeightOfItsText()
    {
        var items = Draw(Parse("class C {\n+ <&star>\n~ <&star*2>\n+ <&star>()\n}"), "C");
        var box = Scene.BoundsOf([items.First(i => i.Role == "class")])!.Value;
        var lines = items.OfType<ScenePath>().Where(p => p.Role == "class-separator").Select(p => p.Segments[0].Y - box.Y);
        Assert.Equal([32, 68], lines.Select(y => Math.Round(y, 2)));
        Assert.Equal(93.61, box.Height, 2);
    }

    /// <summary>
    ///     Validates that <c>skinparam classAttributeIconSize 0</c> writes the visibility characters instead of icons.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_IconSizeZero_WritesTheCharacters()
    {
        // Act
        var items = Draw(Parse("skinparam classAttributeIconSize 0\nclass W {\n- a : int\n+ b()\n}"), "W");

        // Assert
        Assert.DoesNotContain(items, i => i.Role == "class-icon");
        Assert.Equal(["-a : int", "+b()"], items.OfType<SceneText>().Where(t => t.Role == "class-member").Select(t => t.Text));
    }

    /// <summary>
    ///     Validates the separators: a solid line of 1 for <c>--</c>, a dotted line for <c>..</c>, a double line for
    ///     <c>==</c>, a thin line for <c>__</c>, and a title centered between two halves of the line.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_Separators_DrawTheirLinesAndTitles()
    {
        // Act
        var items = Draw(Parse("class T {\na\n--\nb\n.. dotted ..\nc\n==\nd\n__ thin __\n}"), "T");

        // Assert
        var lines = items.OfType<ScenePath>().Where(p => p.Role == "class-separator").ToList();
        Assert.Equal([0.5, 1, 1, 1, 1, 1, 0.5, 0.5], lines.Select(l => l.Stroke!.Width));
        Assert.Equal([1.0, 2.0], lines[2].Stroke!.Dash!);
        Assert.Equal(Scene.BoundsOf([lines[4]])!.Value.Y + 2, Scene.BoundsOf([lines[5]])!.Value.Y, 3);
        Assert.Equal(["dotted", "thin"], items.OfType<SceneText>().Where(t => t.Role == "class-separator-title").Select(t => t.Text));
    }

    /// <summary>
    ///     Validates the look of circles and diamonds: the skin parameters of interfaces color a circle and its name, not
    ///     the box of an interface, the ones of activity diamonds color a diamond, and <c>hide stereotype</c> hides the
    ///     text above a circle.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_CircleAndDiamond_TakeTheirSkin()
    {
        // Act
        var model = Parse(
            "skinparam interfaceBackgroundColor red\nskinparam interfaceFontColor blue\nskinparam activityDiamondBackgroundColor lime\n" +
            "hide stereotype\ncircle A <<s>>\n<> D\ninterface I");
        var circle = Draw(model, "A");
        var diamond = Assert.IsType<ScenePath>(Assert.Single(Draw(model, "D")));
        var box = Draw(model, "I").OfType<ScenePath>().First();

        // Assert
        Assert.Equal(new Rgba32(255, 0, 0, 255), Assert.Single(circle.OfType<ScenePath>()).Fill);
        var name = Assert.Single(circle.OfType<SceneText>());
        Assert.Equal(("A", new Rgba32(0, 0, 255, 255)), (TextOf(name), name.Runs[0].Color));
        Assert.Equal(new Rgba32(0, 255, 0, 255), diamond.Fill);
        Assert.Equal(SkinTheme.CommonBackground, box.Fill);
        Assert.Equal((24d, 24d), (Image(model, "D").Width, Image(model, "D").Height));
    }

    /// <summary>
    ///     Validates a table in a body: it is a block of its own without a line above it, 10 from the sides and with 5 below
    ///     it, but it is a member when something stands before it. A static one is underlined.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_Table_IsABlockOrAMember()
    {
        // Act
        var block = Draw(Parse("class T {\n|a|b|\n|c|\n}"), "T");
        var indented = Draw(Parse("class T {\nx\n  |a|\n|b|\ny\n}"), "T");
        var member = Draw(Parse("class T {\n{static} |a|\n}"), "T");

        // Assert
        var (box, lines) = (Scene.BoundsOf([block.First(i => i.Role == "class")])!.Value, block.OfType<ScenePath>().Where(p => p.Role == "class-member").Select(p => Scene.BoundsOf([p])!.Value).ToList());
        Assert.Equal((3, 3), (lines.Count(l => l.Height == 0), lines.Count(l => l.Width == 0)));
        Assert.Equal((10, 7), (lines.Min(l => l.X), Math.Round(box.Bottom - lines.Max(l => l.Bottom), 3)));
        Assert.Single(block, i => i.Role == "class-separator");
        Assert.Equal(["x", "a", "b", "y"], indented.OfType<SceneText>().Where(t => t.Role == "class-member").OrderBy(t => t.Baseline).Select(t => t.Text));
        Assert.True(member.OfType<SceneText>().Single(t => t.Role == "class-member").Runs.Single().Underline);
    }

    /// <summary>
    ///     Validates an object: its centered name with a padding of 2, its fields below a line 6 from the side, and the
    ///     16 pixels of an object without fields.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_Object_DrawsNameAndFields()
    {
        // Arrange
        var model = Parse("object user {\n  name = \"Dummy\"\n  id = 123\n}\nobject group");
        var text = new TextLayout();
        var font = new SceneFont("SansSerif", 14, false, false);
        var (height, _) = text.LineMetrics(font);

        // Act
        var user = Image(model, "user");
        var group = Image(model, "group");
        var items = user.Draw(0, 0);

        // Assert
        Assert.Equal((text.Width("name = \"Dummy\"", font) + 12, height + 4 + (2 * height) + 8), (user.Width, user.Height), new TupleComparer(0.01));
        Assert.Equal((text.Width("group", font) + 14, height + 4 + 16), (group.Width, group.Height), new TupleComparer(0.01));
        var name = items.OfType<SceneText>().Single(t => t.Role == "class-name");
        Assert.Equal((user.Width - name.Box.Width) / 2, name.X, 3);
        Assert.Equal([6.0, 6.0], items.OfType<SceneText>().Where(t => t.Role == "class-member").Select(t => t.X));
        Assert.DoesNotContain(items, i => i.Role == "class-spot");
    }

    /// <summary>
    ///     Validates a map: a row per entry, the keys centered in their column, the values 5 from theirs, and lines one
    ///     pixel wide.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_Map_DrawsATableOfEntries()
    {
        // Arrange
        var model = Parse("map Capital {\n  UK => London\n  USA => Washington\n}");
        var text = new TextLayout();
        var font = new SceneFont("SansSerif", 14, false, false);
        var columnA = text.Width("USA", font) + 10;

        // Act
        var image = Image(model, "Capital");
        var items = image.Draw(0, 0);

        // Assert
        Assert.Equal(columnA + text.Width("Washington", font) + 10, image.Width, 3);
        var keys = items.OfType<SceneText>().Where(t => t.Role == "map-key").ToList();
        Assert.Equal((columnA - keys[0].Box.Width) / 2, keys[0].X, 3);
        Assert.All(items.OfType<SceneText>().Where(t => t.Role == "map-value"), v => Assert.Equal(columnA + 5, v.X, 3));
        Assert.Equal(4, items.Count(i => i.Role == "map-separator"));
        Assert.All(items.OfType<ScenePath>().Where(p => p.Role == "map-separator"), p => Assert.Equal(1, p.Stroke!.Width));
    }

    /// <summary>
    ///     Validates the font of the members in the skin (<c>classAttribute</c>): PlantUML gives it to the name and the
    ///     stereotypes of a class too, and not to the letter of the spot, nor to an object.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_AttributeFont_IsTheFontOfTheWholeClass()
    {
        // Arrange
        var maroon = new Rgba32(0x80, 0, 0, 255);
        var model = Parse("skinparam class {\nAttributeFontColor maroon\nAttributeFontSize 20\n}\nclass A <<s>> {\nf\n}\nobject O <<s>> {\na = 1\n}");

        // Act
        var box = Draw(model, "A").OfType<SceneText>().ToLookup(t => t.Role == "class-spot-text");
        var other = Draw(model, "O").OfType<SceneText>().ToList();

        // Assert
        Assert.Equal(["class-stereotype", "class-name", "class-member"], box[false].Select(t => t.Role));
        Assert.All(box[false], t => Assert.Equal((maroon, 20.0), (t.Runs[0].Color, t.Runs[0].Font.Size)));
        Assert.Equal(SkinTheme.Black, Assert.Single(box[true]).Runs[0].Color);
        Assert.Equal(3, other.Count);
        Assert.All(other, t => Assert.Equal(SkinTheme.Black, t.Runs[0].Color));
    }

    /// <summary>
    ///     Validates the text color <c>automatic</c> in a class: the fill of the box decides it, and for the generic
    ///     parameters and the letter of the spot the fill of their own.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_AutomaticFontColor_IsSeenOnTheFill()
    {
        // Act
        var texts = Draw(Parse("skinparam defaultFontColor automatic\nclass A<T> <<s>> #navy {\nf\n}"), "A").OfType<SceneText>().ToLookup(t => t.Runs[0].Color, t => t.Role);

        // Assert
        Assert.Equal(["class-member", "class-name", "class-stereotype"], texts[SkinTheme.White].Order(StringComparer.Ordinal));
        Assert.Equal(["class-generic-text", "class-spot-text"], texts[SkinTheme.Black].Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Validates that the parameters of maps and of objects do not change the other one.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_MapAndObject_HaveTheirOwnParameters()
    {
        // Arrange
        var model = Parse("skinparam mapBackgroundColor yellow\nskinparam objectAttributeFontSize 20\nobject O {\na = 1\n}\nmap M {\nk => v\n}");

        // Act
        var (o, m) = (Draw(model, "O"), Draw(model, "M"));

        // Assert
        Assert.Equal((SkinTheme.CommonBackground, new Rgba32(255, 255, 0, 255)), (((ScenePath)o[0]).Fill, ((ScenePath)m[0]).Fill));
        Assert.All(o.OfType<SceneText>(), t => Assert.Equal(20, t.Runs[0].Font.Size));
        Assert.All(m.OfType<SceneText>(), t => Assert.Equal(14, t.Runs[0].Font.Size));
    }

    /// <summary>
    ///     Validates that the stereotypes of a JSON box have the font of those of an object, and that no other parameter
    ///     of objects, maps, or classes changes the box.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_JsonStereotype_HasTheFontOfObjects()
    {
        // Arrange
        var others = string.Concat(new[] { "object", "map", "class" }.Select(n => $"skinparam {n} {{\nBackgroundColor yellow\nFontColor blue\nFontSize 20\n}}\n"));
        var model = Parse(others + "skinparam classStereotypeFontSize 30\nskinparam objectStereotypeFontSize 18\njson J <<s>> {\n\"k\": 1\n}");

        // Act
        var items = Draw(model, "J");

        // Assert
        Assert.Equal(SkinTheme.CommonBackground, ((ScenePath)items[0]).Fill);
        Assert.Equal([18, 14, 14, 14], items.OfType<SceneText>().Select(t => t.Runs[0].Font.Size));
    }

    /// <summary>
    ///     Validates that a tree among the members stays black in a class with a text color.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_TextColor_LeavesTheTreeBlack()
    {
        // Act
        var texts = Draw(Parse("class A #text:blue {\nfield\n--\n|_ leaf\n}"), "A").OfType<SceneText>().ToList();

        // Assert
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), texts.Single(t => TextOf(t) == "field").Runs[0].Color);
        Assert.Equal(SkinTheme.Black, texts.Single(t => TextOf(t) == "leaf").Runs[0].Color);
    }

    /// <summary>
    ///     Validates the colors of a map and a JSON box: the title has the color of the header, and the outline has that of
    ///     the line.
    /// </summary>
    /// <param name="statement">The statement.</param>
    [Theory]
    [InlineData("map M #back:lime;header:red;line:blue {\nk => v\n}")]
    [InlineData("json M #back:lime;header:red;line:blue {\n\"k\": 1\n}")]
    public void PlantUmlClassRenderer_MapAndJson_HaveTheColorOfTheHeader(string statement)
    {
        // Act
        var items = Image(Parse(statement), "M").Draw(0, 0);

        // Assert
        var (box, header) = (items.OfType<ScenePath>().First(), items.OfType<ScenePath>().Single(p => p.Fill == new Rgba32(255, 0, 0, 255)));
        Assert.Equal((new Rgba32(0, 255, 0, 255), new Rgba32(0, 0, 255, 255)), (box.Fill!.Value, box.Stroke!.Color));
        Assert.True(items.ToList().IndexOf(header) < items.ToList().FindIndex(i => i is SceneText));
    }

    /// <summary>
    ///     Validates the line of a package without members: a parameter of packages changes it, also when it gives the
    ///     value that a package with members has already.
    /// </summary>
    /// <param name="parameter">The skin parameter.</param>
    /// <param name="line">The expected color.</param>
    /// <param name="width">The expected width.</param>
    [Theory]
    [InlineData("packageBorderColor #181818", "181818", 0.5)]
    [InlineData("packageBorderColor black", "000000", 0.5)]
    [InlineData("packageBorderThickness 1.5", "181818", 1.5)]
    public void PlantUmlClassRenderer_EmptyPackage_TakesTheLineOfItsParameter(string parameter, string line, double width)
    {
        // Act
        var stroke = Parse($"skinparam {parameter}\npackage p {{\n}}").Layout(Context()).Items.OfType<ScenePath>().First().Stroke!;

        // Assert
        Assert.Equal((line, width), ($"{stroke.Color.R:X2}{stroke.Color.G:X2}{stroke.Color.B:X2}", stroke.Width));
    }

    /// <summary>
    ///     Validates that the symbol <c>collections</c> is two boxes around the members of a package, the back one 4 to the
    ///     right and below, and that its name is not written.
    /// </summary>
    [Fact]
    public void PlantUmlClassRenderer_CollectionsPackage_IsTwoBoxes()
    {
        // Act
        var items = Parse("package p <<collections>> {\nclass A\n}").Layout(Context()).Items;

        // Assert
        var boxes = items.OfType<ScenePath>().Where(i => i.Role == "cluster").Select(i => Scene.BoundsOf([i])!.Value).ToList();
        Assert.Equal(2, boxes.Count);
        Assert.Equal((4, 4, boxes[1].Width, boxes[1].Height), (boxes[0].X - boxes[1].X, boxes[0].Y - boxes[1].Y, boxes[0].Width, boxes[0].Height));
        Assert.Equal(["p", "A"], items.OfType<SceneText>().Where(t => t.Text != "C").Select(t => t.Text));
    }

    /// <summary>
    ///     Compares tuples of numbers within a tolerance.
    /// </summary>
    /// <param name="tolerance">The tolerance.</param>
    private sealed class TupleComparer(double tolerance) : IEqualityComparer<(double, double)>, IEqualityComparer<(double, double, double)>
    {
        /// <inheritdoc/>
        public bool Equals((double, double) x, (double, double) y) => Math.Abs(x.Item1 - y.Item1) <= tolerance && Math.Abs(x.Item2 - y.Item2) <= tolerance;

        /// <inheritdoc/>
        public bool Equals((double, double, double) x, (double, double, double) y) =>
            Equals((x.Item1, x.Item2), (y.Item1, y.Item2)) && Math.Abs(x.Item3 - y.Item3) <= tolerance;

        /// <inheritdoc/>
        public int GetHashCode((double, double) obj) => 0;

        /// <inheritdoc/>
        public int GetHashCode((double, double, double) obj) => 0;
    }
}
