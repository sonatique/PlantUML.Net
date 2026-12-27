using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <content>
///     The notes of the graph diagrams: every note has PlantUML's texts, size and colors, it points at something when
///     PlantUML's does, and the notes at a frame or at another note have PlantUML's line instead.
/// </content>
public partial class PlantUmlReferenceShapeTests
{
    /// <summary>
    ///     Gets the fixtures of the graph kinds.
    /// </summary>
    /// <returns>The type folders and the names.</returns>
    public static TheoryData<string, string> NoteFixtures()
    {
        var data = new TheoryData<string, string>();
        foreach (var type in new[] { "class", "object", "state", "usecase", "component", "deployment" })
        {
            foreach (string name in FixturesOf(type))
            {
                data.Add(type, name);
            }
        }

        return data;
    }

    /// <summary>
    ///     Validates that the notes of a fixture are PlantUML's, also the lines between a note and a frame or another note.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(NoteFixtures))]
    public void PlantUml_Graph_ReferenceNotes_MatchPlantUml(string type, string name)
    {
        // Arrange
        var golden = PlantUmlReferenceMarkTests.LoadGolden(type, name);
        var expected = GoldenNotes(golden).OrderBy(n => n.Look, StringComparer.Ordinal).ToList();
        var ties = Ties(golden).ToList();
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", type, name + ".puml"));

        // Act
        var scene = PlantUmlDocument.Parse(text).LayoutScene();
        var notes = DrawnNotes(scene).OrderBy(n => n.Look, StringComparer.Ordinal).ToList();
        var lines = scene.Items.OfType<ScenePath>().Where(p => p.Role == "link" && p.Id!.StartsWith('~')).ToList();

        // Assert
        Assert.Equal(expected.Select(n => n.Look), notes.Select(n => n.Look));
        Assert.All(expected.Zip(notes), pair =>
        {
            AssertSize(pair.First.Width, pair.Second.Width, pair.First.Look + " width");
            AssertSize(pair.First.Height, pair.Second.Height, pair.First.Look + " height");
        });
        Assert.Equal(ties.Count, lines.Count);
        Assert.All(ties.Zip(lines), pair => AssertLink(pair.First, scene, pair.Second.Id!));
    }

    /// <summary>
    ///     Gets the golden lines between a note without a name and a frame or another note. PlantUML names such a note
    ///     itself (<c>GMN12</c>).
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <returns>The groups of the lines.</returns>
    private static IEnumerable<XElement> Ties(XDocument golden)
    {
        var unnamed = golden.Descendants(Svg + "g")
            .Where(g => ((string?)g.Attribute("data-qualified-name"))?.Split('.')[^1].StartsWith("GMN", StringComparison.Ordinal) == true)
            .Select(g => (string?)g.Attribute("id"))
            .ToHashSet(StringComparer.Ordinal);
        return Groups(golden, "link").Where(l => unnamed.Contains((string?)l.Attribute("data-entity-1")) || unnamed.Contains((string?)l.Attribute("data-entity-2")));
    }

    /// <summary>
    ///     Gets the notes of a golden: an outline, the fold as wide as it is high after it, and the texts inside it, also
    ///     between icons, up to the outline of the next note. The outline of a note with a pointer has arcs of no size.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <returns>The look and the size, without the pointer, of every note.</returns>
    private static IEnumerable<(string Look, double Width, double Height)> GoldenNotes(XDocument golden)
    {
        foreach (var fold in golden.Descendants(Svg + "path").Where(IsFold))
        {
            var outline = fold.ElementsBeforeSelf().Last();
            var corner = PathPoints((string)fold.Attribute("d")!);
            var points = PathPoints((string)outline.Attribute("d")!);
            var (right, top) = (corner.Max(p => p.X), corner.Min(p => p.Y));
            var pointer = ((string)outline.Attribute("d")!).Contains('A', StringComparison.Ordinal);

            // (the tip of a pointer is no corner)
            var left = pointer ? points.Where(p => points.Count(q => q == p) > 1).Min(p => p.X) : points.Min(p => p.X);
            var bottom = pointer ? points.Where(p => points.Count(q => q == p) > 1).Max(p => p.Y) : points.Max(p => p.Y);
            var texts = fold.ElementsAfterSelf().TakeWhile(e => e.Name.LocalName != "g" && !(e.ElementsAfterSelf().FirstOrDefault() is { Name.LocalName: "path" } next && IsFold(next)))
                .Where(e => e.Name.LocalName == "text" && Number(e, "x") >= left && Number(e, "x") <= right && Number(e, "y") >= top && Number(e, "y") <= bottom)
                .Select(e => e.Value).Where(t => !string.IsNullOrWhiteSpace(t));
            yield return (LookOf(texts, Color((string)outline.Attribute("fill")!), Color(StyleOf(outline, "stroke")!), pointer), right - left, bottom - top);
        }
    }

    /// <summary>
    ///     Gets the notes of a scene as <see cref="GoldenNotes"/> does.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <returns>The look and the size of every note.</returns>
    private static IEnumerable<(string Look, double Width, double Height)> DrawnNotes(Scene scene)
    {
        foreach (var note in scene.Items.Where(i => i.Role.StartsWith("note", StringComparison.Ordinal)).GroupBy(i => i.Id))
        {
            var outline = note.OfType<ScenePath>().First();
            var corners = outline.Segments.Where(s => s.Kind != SceneSegmentKind.Close).ToList();
            var fold = Bounds(note.OfType<ScenePath>().ElementAt(1));
            var pointer = corners.Count > 5;

            // (the first corner is the top left one, and a bottom corner is as far left or right as the note)
            var (left, top) = (corners[0].X, corners[0].Y);
            var bottom = corners.Where(c => c.X == left || c.X == fold.Right).Max(c => c.Y);
            yield return (LookOf(Texts(note).Select(TextOf), outline.Fill!.Value, outline.Stroke!.Color, pointer), fold.Right - left, bottom - top);
        }
    }

    /// <summary>
    ///     Decides whether a path is the fold of a note: the closed triangle after the outline of the same color.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>True when it is.</returns>
    private static bool IsFold(XElement path)
    {
        var points = PathPoints((string)path.Attribute("d")!);
        return points.Count == 4 && points[0] == points[3] && points[1].X == points[0].X && points[2].Y == points[1].Y
            && path.ElementsBeforeSelf().LastOrDefault() is { Name.LocalName: "path" } outline && (string?)outline.Attribute("fill") == (string?)path.Attribute("fill");
    }

    /// <summary>
    ///     Writes what is compared of a note.
    /// </summary>
    /// <param name="texts">Its texts.</param>
    /// <param name="fill">Its background.</param>
    /// <param name="line">The color of its outline.</param>
    /// <param name="pointer">Whether it has a pointer.</param>
    /// <returns>The look.</returns>
    private static string LookOf(IEnumerable<string> texts, Rgba32 fill, Rgba32 line, bool pointer) =>
        $"'{string.Join(" | ", texts.Order(StringComparer.Ordinal))}' {fill} {line}{(pointer ? " with a pointer" : string.Empty)}";
}
