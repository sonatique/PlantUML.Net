using System.Text;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Tests of <see cref="SvekLayout"/> over random class diagrams (each made from its number, so that a failure can be
///     drawn again): what a reader needs of every link, wherever its ends are.
/// </summary>
public class SvekLayoutRandomTests
{
    /// <summary>
    ///     Validates that the box of a qualifier hides nothing of its link: neither the line nor the shapes at its ends go
    ///     into a box, beside a note, beside a taller class, in both directions, in packages.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_RandomQualifiers_HideNoEnd()
    {
        for (var seed = 0; seed < 400; seed++)
        {
            // Arrange
            var text = Qualified(seed);

            // Act
            var placement = PlaceText(text);

            // Assert
            foreach (var link in placement.Links.Where(l => l.Drawn && l.Route.Count > 1))
            {
                Assert.True(HiddenEnd(link) is null, $"{seed}: {HiddenEnd(link)} of {link.Link.Id}\n{text}");
            }
        }
    }

    /// <summary>
    ///     Validates that the links without a rank (<c>norank</c>) are as easy to read as those with one, for which dagre
    ///     keeps room: in the same diagrams no label of theirs is on an entity or far from its line, no line goes back into
    ///     its own entity, no two of them lie on each other, and not more of their labels are nearer to another line, or of
    ///     their lines go through an entity.
    /// </summary>
    /// <param name="direction">The direction line, or none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("left to right direction\n")]
    public void PlantUmlSvekLayout_Run_RandomLinksWithoutRank_AreAsReadableAsOthers(string direction)
    {
        // Arrange
        var (free, ranked) = (new int[2], new int[2]);
        for (var seed = 0; seed < 300; seed++)
        {
            // Act
            var placement = PlaceText(Labeled(seed, direction, "-[norank]->"));
            Count(placement, free);
            Count(PlaceText(Labeled(seed, direction, "-->")), ranked);

            // Assert
            var links = placement.Links.Where(l => l.Link.NoRank).ToList();
            var curves = links.Select(Points).ToList();
            for (var k = 0; k < links.Count; k++)
            {
                var label = links[k].Label!.Box;
                Assert.True(Gap(curves[k], label) < 20, $"{seed}: the label of {links[k].Link.Id} is {Gap(curves[k], label)} from its line");
                Assert.DoesNotContain(placement.Entities, e => Overlap(e.Box, label));
                var ends = placement.Entities.Where(e => e.Entity == links[k].Link.From || e.Entity == links[k].Link.To).Select(e => e.Box).ToList();
                Assert.True(!curves[k].Exists(p => ends.Exists(b => p.X > b.X + 1 && p.X < b.Right - 1 && p.Y > b.Y + 1 && p.Y < b.Bottom - 1)), $"{seed}: {links[k].Link.Id} goes into its own entity");
                Assert.DoesNotContain(curves.Take(k), c => c.Concat(curves[k]).All(p => Gap(c, new SceneRect(p.X, p.Y, 0, 0)) + Gap(curves[k], new SceneRect(p.X, p.Y, 0, 0)) < 3));
            }
        }

        Assert.True(free[0] <= ranked[0], $"{free[0]} labels are nearer to another line, {ranked[0]} with a rank");
        Assert.True(free[1] <= ranked[1], $"{free[1]} lines go through an entity, {ranked[1]} with a rank");
    }

    /// <summary>
    ///     Counts the labels that are nearer to the line of another link than to their own, and the lines that go through
    ///     another entity.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <param name="counts">The two counts.</param>
    private static void Count(SvekPlacement placement, int[] counts)
    {
        var curves = placement.Links.Select(Points).ToList();
        for (var k = 0; k < curves.Count; k++)
        {
            var link = placement.Links[k];
            if (link.Label is { } label)
            {
                counts[0] += curves.Where((_, i) => i != k).Any(c => Gap(c, label.Box) < Gap(curves[k], label.Box) - 1e-6) ? 1 : 0;
                counts[1] += placement.Entities.Where(e => e.Entity != link.Link.From && e.Entity != link.Link.To)
                    .Any(e => curves[k].Exists(p => p.X > e.Box.X && p.X < e.Box.Right && p.Y > e.Box.Y && p.Y < e.Box.Bottom)) ? 1 : 0;
            }
        }
    }

    /// <summary>
    ///     Gets points along the line of a link, some pixels apart.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>The points.</returns>
    private static List<SvekPoint> Points(PlacedLink link) => link.Route.Count > 2
        ? SvekGeometry.Flatten(link.Route, 32)
        : [.. Enumerable.Range(0, 65).Select(k => k / 64.0).Select(t => new SvekPoint(link.Route[0].X + (t * (link.Route[1].X - link.Route[0].X)), link.Route[0].Y + (t * (link.Route[1].Y - link.Route[0].Y))))];

    /// <summary>
    ///     Gets the distance between the points of a curve and a box.
    /// </summary>
    /// <param name="curve">The points.</param>
    /// <param name="box">The box.</param>
    /// <returns>The distance.</returns>
    private static double Gap(List<SvekPoint> curve, SceneRect box) => curve.Min(p =>
        Math.Sqrt(Math.Pow(Math.Max(0, Math.Max(box.X - p.X, p.X - box.Right)), 2) + Math.Pow(Math.Max(0, Math.Max(box.Y - p.Y, p.Y - box.Bottom)), 2)));

    /// <summary>
    ///     Finds what of a link goes into the box of one of its qualifiers.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>The role of the shape, or null.</returns>
    internal static string? HiddenEnd(PlacedLink link)
    {
        var boxes = new[] { link.TailQualifier, link.HeadQualifier }.OfType<PlacedLabel>()
            .Select(q => new SceneRect(q.Box.X + 1, q.Box.Y + 1, q.Box.Width - 2, q.Box.Height - 2)).ToList();
        bool Inside(double x, double y) => boxes.Any(b => x > b.X && x < b.Right && y > b.Y && y < b.Bottom);
        if (Points(link).Any(p => Inside(p.X, p.Y)))
        {
            return "the line";
        }

        return SvekRenderer.DrawLink(link, SkinTheme.Default, 0, 0).OfType<ScenePath>()
            .FirstOrDefault(p => p.Role is "link-tail" or "link-head" && p.Segments.Any(s => s.Kind != SceneSegmentKind.Close && Inside(s.X, s.Y)))?.Role;
    }

    /// <summary>
    ///     Lays out a class diagram.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The placement.</returns>
    private static SvekPlacement PlaceText(string text)
    {
        var context = Context();
        return SvekLayout.Run(((ClassModel)PlantUmlDocument.Parse(text).Diagram).Lower(context), context);
    }

    /// <summary>
    ///     Writes a diagram of classes, objects and notes with qualifiers at links of every kind.
    /// </summary>
    /// <param name="seed">The number of the diagram.</param>
    /// <returns>The text.</returns>
    private static string Qualified(int seed)
    {
        var random = new Random(seed);
        string Pick(params string[] values) => values[random.Next(values.Length)];
        var text = new StringBuilder("@startuml\n").Append(random.Next(3) == 0 ? "left to right direction\n" : string.Empty);
        var count = random.Next(2, 7);
        for (var k = 0; k < count; k++)
        {
            text.Append(random.Next(5) == 0 ? $"object C{k}\n" : $"class C{k}{Members(random)}\n");
            if (random.Next(4) == 0)
            {
                text.Append($"note {Pick("left", "right", "top", "bottom")} of C{k}\n{string.Concat(Enumerable.Repeat("line\n", random.Next(1, 6)))}end note\n");
            }
        }

        string Key() => random.Next(2) == 0 ? string.Empty : $"[{Pick("k", "key", "a long key", "x\\ny")}] ";
        for (var k = count + random.Next(4); k > 0; k--)
        {
            text.Append($"C{random.Next(count)} {Key()}{Pick("*-->", "<|--|>", "-->", "o->", "<|-", "-up->", "-left->", "-[norank]->", "--")} {Key()}C{random.Next(count)}{(random.Next(4) == 0 ? " : label" : string.Empty)}\n");
        }

        return text.Append("@enduml\n").ToString();
    }

    /// <summary>
    ///     Writes a tree of classes, with links that have a label between any two of them.
    /// </summary>
    /// <param name="seed">The number of the diagram.</param>
    /// <param name="direction">The direction line, or none.</param>
    /// <param name="arrow">The arrow of the links with a label.</param>
    /// <returns>The text.</returns>
    private static string Labeled(int seed, string direction, string arrow)
    {
        var random = new Random(seed);
        var count = random.Next(3, 9);
        var classes = Enumerable.Range(0, count).Select(k => $"class C{k}{Members(random)}\n").ToList();
        var tree = Enumerable.Range(1, count - 1).Select(k => $"C{random.Next(k)} {(random.Next(4) == 0 ? "->" : "-->")} C{k}\n").ToList();
        var links = Enumerable.Range(0, random.Next(1, 5)).Select(_ => (From: random.Next(count), Step: random.Next(1, count))).Select((l, k) => $"C{l.From} {arrow} C{(l.From + l.Step) % count} : label {k}\n").ToList();
        return "@startuml\n" + direction + string.Concat(classes.Concat(tree).Concat(links)) + "@enduml\n";
    }

    /// <summary>
    ///     Writes the members of a class, or none.
    /// </summary>
    /// <param name="random">The source of the choices.</param>
    /// <returns>The body.</returns>
    private static string Members(Random random) =>
        random.Next(3) == 0 ? string.Empty : " {\n" + string.Concat(Enumerable.Range(0, random.Next(1, 4)).Select(k => $"+member{k}{(random.Next(2) == 0 ? string.Empty : " : a long type")}\n")) + "}";
}
