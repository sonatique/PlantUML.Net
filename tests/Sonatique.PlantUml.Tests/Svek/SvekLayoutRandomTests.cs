using System.Text;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Tests.Description;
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
    /// <param name="framed">Whether some classes are in a frame or a package.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlantUmlSvekLayout_Run_RandomQualifiers_HideNoEnd(bool framed)
    {
        for (var seed = 0; seed < 400; seed++)
        {
            // Arrange
            var text = Qualified(seed, framed);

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
    ///     keeps room: no label of theirs is on an entity or far from its line, no line goes back into its own entity, no
    ///     two of them lie on each other, and not more of their lines go through an entity than in the same diagrams with a
    ///     rank. At most one label of twenty is nearer to another line, by more than a pixel.
    /// </summary>
    /// <param name="direction">The direction line, or none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("left to right direction\n")]
    public void PlantUmlSvekLayout_Run_RandomLinksWithoutRank_AreAsReadableAsOthers(string direction)
    {
        // Arrange
        var (free, ranked, labels) = (new int[2], new int[2], 0);
        for (var seed = 0; seed < 300; seed++)
        {
            // Act
            var placement = PlaceText(Labeled(seed, direction, "-[norank]->"));
            Count(placement, free);
            labels += placement.Links.Count(l => l.Label is not null);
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

        Assert.True(20 * free[0] <= labels, $"{free[0]} of {labels} labels are nearer to another line");
        Assert.True(free[1] <= ranked[1], $"{free[1]} lines go through an entity, {ranked[1]} with a rank");
    }

    /// <summary>
    ///     Validates that packages and frames are in the way of a link without a rank (<c>norank</c>) like entities: its
    ///     label is on no border and no title, and neither its label nor its line is on a package that holds none of its ends
    ///     more often than those of the links with a rank, for which dagre keeps room.
    /// </summary>
    /// <param name="direction">The direction line, or none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("left to right direction\n")]
    public void PlantUmlSvekLayout_Run_RandomLinksWithoutRank_KeepClearOfFrames(string direction)
    {
        // Arrange
        var (free, ranked) = (new int[3], new int[3]);

        // Act
        for (var seed = 0; seed < 120; seed++)
        {
            CountFrames(PlaceText(Framed(seed, direction, "-[norank]->")), free);
            CountFrames(PlaceText(Framed(seed, direction, "-->")), ranked);
        }

        // Assert
        Assert.True(free[0] <= ranked[0], $"{free[0]} labels are on a border or a title, {ranked[0]} with a rank");
        Assert.True(free[1] <= ranked[1], $"{free[1]} labels are on another package, {ranked[1]} with a rank");
        Assert.True(free[2] <= 3 * ranked[2], $"{free[2]} lines go through another package, {ranked[2]} with a rank");
    }

    /// <summary>
    ///     Validates the space between two linked containers side by side, each with others nested in it: it is what dagre
    ///     leaves, or <see cref="SvekLayout.EdgeSep"/> at least where the paddings of one of them do not fit in.
    /// </summary>
    /// <param name="kinds">The kinds of the containers, from the outside.</param>
    /// <param name="left">How deep the first one is nested.</param>
    /// <param name="right">How deep the second one is nested.</param>
    /// <param name="space">The expected space.</param>
    /// <param name="nodeSep">The value of <c>skinparam nodesep</c>, or 0 for none.</param>
    [Theory]
    [InlineData("package", 1, 1, 23)]
    [InlineData("package", 2, 2, 11)]
    [InlineData("package", 3, 3, 10)]
    [InlineData("package", 1, 5, 20)]
    [InlineData("package", 6, 6, 10)]
    [InlineData("package", 2, 2, 10, 22)]
    [InlineData("package", 2, 2, 4, 28)]
    [InlineData("package", 3, 3, 4, 40)]
    [InlineData("node", 1, 1, 15)]
    [InlineData("node", 1, 2, 16.25)]
    [InlineData("node", 2, 2, 10)]
    [InlineData("node", 3, 3, 10)]
    [InlineData("node package", 2, 2, 3)]
    [InlineData("folder", 2, 2, 11)]
    [InlineData("frame", 2, 2, 11)]
    [InlineData("rectangle", 2, 2, 11)]
    [InlineData("database", 2, 2, 11)]
    [InlineData("cloud", 2, 2, 11)]
    [InlineData("queue", 2, 2, 11)]
    [InlineData("storage", 2, 2, 11)]
    [InlineData("card", 2, 2, 11)]
    [InlineData("artifact", 2, 2, 11)]
    [InlineData("file", 2, 2, 11)]
    [InlineData("stack", 2, 2, 11)]
    [InlineData("hexagon", 2, 2, 11)]
    [InlineData("component", 2, 2, 11)]
    public void PlantUmlSvekLayout_Run_NestedClusters_StayApart(string kinds, int left, int right, double space, int nodeSep = 0)
    {
        // Arrange
        var kind = kinds.Split(' ');
        string Nested(string name, int depth) =>
            string.Concat(Enumerable.Range(0, depth).Select(i => $"{kind[i % kind.Length]} {name}{i} {{\n")) + $"class {name}\n" + string.Concat(Enumerable.Repeat("}\n", depth));
        var text = (nodeSep == 0 ? string.Empty : $"skinparam nodesep {nodeSep}\n") + Nested("A", left) + Nested("B", right) + "A -> B\n@enduml\n";

        // Act
        var down = PlaceText("@startuml\n" + text).Clusters.Where(c => c.Cluster.Parent is null).Select(c => c.Box).OrderBy(b => b.X).ToList();
        var across = PlaceText("@startuml\nleft to right direction\n" + text).Clusters.Where(c => c.Cluster.Parent is null).Select(c => c.Box).OrderBy(b => b.Y).ToList();

        // Assert
        Assert.Equal(space, down[1].X - down[0].Right, 6);
        Assert.Equal(space, across[1].Y - across[0].Bottom, 6);
    }

    /// <summary>
    ///     Validates the space between two nested containers with ports, one below the other from left to right: the names
    ///     of the ports, which stand out of the row of ports there, have their room too.
    /// </summary>
    /// <param name="kind">The kind of the containers.</param>
    /// <param name="depth">How deep they are nested.</param>
    /// <param name="name">The name of the ports.</param>
    /// <param name="space">The expected space.</param>
    [Theory]
    [InlineData("component", 1, "port", 9)]
    [InlineData("component", 2, "port", 10)]
    [InlineData("component", 2, "port\\nof two", 10)]
    [InlineData("component", 4, "port", 10)]
    [InlineData("node", 2, "port", 13)]
    public void PlantUmlSvekLayout_Run_NestedClustersWithPorts_StayApart(string kind, int depth, string name, double space)
    {
        // Arrange
        string Nested(string id) =>
            string.Concat(Enumerable.Range(0, depth).Select(i => $"{kind} {id}{i} {{\n")) + $"portin \"{name}\" as {id}x\nportin \"{name}\" as {id}y\n" + string.Concat(Enumerable.Repeat("}\n", depth));
        var text = "left to right direction\n" + Nested("A") + Nested("B") + "[C]\nC --> Ax\nC --> By\n";

        // Act
        var boxes = Place(DescriptionTestHelpers.Parse(text).Lower(Context())).Clusters.Where(c => c.Cluster.Parent is null).Select(c => c.Box).OrderBy(b => b.Y).ToList();

        // Assert
        Assert.Equal(space, boxes[1].Y - boxes[0].Bottom, 1);
    }

    /// <summary>
    ///     Validates that a container with ports has its room beside one that is nested deeper, where neither needs more
    ///     space beside its like.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_PortsBesideDeeperCluster_StayApart()
    {
        // Arrange
        const string Text = "left to right direction\nnode A {\ncomponent B {\n[a]\n}\n}\nnode D {\nportin \"port\" as d\nportin \"port\" as e\n}\n[C]\nC --> a\nC --> d\n";

        // Act
        var boxes = Place(DescriptionTestHelpers.Parse(Text).Lower(Context())).Clusters.Where(c => c.Cluster.Parent is null).Select(c => c.Box).OrderBy(b => b.Y).ToList();

        // Assert
        Assert.Equal(10, boxes[1].Y - boxes[0].Bottom, 1);
    }

    /// <summary>
    ///     Validates that no container with ports lies on another one, or on an element or a name of a port that is not its
    ///     own, however deep they are nested. In each of these diagrams one did when the room did not depend on the depth,
    ///     and from left to right also when it did not count the names.
    /// </summary>
    /// <param name="direction">The direction line, or none.</param>
    /// <param name="seeds">The numbers of the diagrams.</param>
    [Theory]
    [InlineData("", 9, 27, 126, 186, 286, 333, 356, 467)]
    [InlineData("left to right direction\n", 42, 49, 230, 238, 254, 337, 447, 457)]
    public void PlantUmlSvekLayout_Run_RandomNestedPorts_StayApart(string direction, params int[] seeds)
    {
        foreach (var seed in seeds)
        {
            // Act
            var placement = Place(DescriptionTestHelpers.Parse(NestedPorts(seed, direction)).Lower(Context()));

            // Assert
            AssertApart(placement, seed);
        }
    }

    /// <summary>
    ///     Validates that no container lies on another one or on a class that it does not hold, however deep they are nested.
    /// </summary>
    /// <param name="direction">The direction line, or none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("left to right direction\n")]
    public void PlantUmlSvekLayout_Run_RandomNestedPackages_StayApart(string direction)
    {
        for (var seed = 0; seed < 60; seed++)
        {
            // Act
            var placement = PlaceText(NestedPackages(seed, direction));

            // Assert
            AssertApart(placement, seed);
        }
    }

    /// <summary>
    ///     Asserts that no container lies on another one, or on an element or a name beside one that it does not hold.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <param name="seed">The number of the diagram.</param>
    private static void AssertApart(SvekPlacement placement, int seed)
    {
        static bool Holds(SvekCluster cluster, SvekNode node) => node.Parent is { } parent && (parent == cluster || Holds(cluster, parent));
        var boxes = placement.Clusters.Select(c => (Node: (SvekNode)c.Cluster, c.Box))
            .Concat(placement.Entities.SelectMany(e => new[] { (Node: (SvekNode)e.Entity, e.Box), (e.Entity, e.Name ?? e.Box) })).ToList();
        foreach (var (cluster, box) in placement.Clusters.Select(c => (c.Cluster, c.Box)))
        {
            var on = boxes.FirstOrDefault(b => b.Node != cluster && !Holds(cluster, b.Node) && !(b.Node is SvekCluster outer && Holds(outer, cluster)) && Overlap(b.Box, box)).Node;
            Assert.True(on is null, $"{seed}: {cluster.Id} lies on {on?.Id}");
        }
    }

    /// <summary>
    ///     Counts the labels that are on a border or a title of a package, the labels that are on a package that holds no
    ///     end of their link, and the lines that go through such a package.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <param name="counts">The three counts.</param>
    private static void CountFrames(SvekPlacement placement, int[] counts)
    {
        static bool Holds(SvekCluster cluster, SvekNode node) => node.Parent is { } parent && (parent == cluster || Holds(cluster, parent));
        foreach (var link in placement.Links.Where(l => l.Label is not null))
        {
            var (label, points) = (link.Label!.Box, Points(link));
            foreach (var (cluster, box) in placement.Clusters.Select(c => (c.Cluster, c.Box)))
            {
                var inner = new SceneRect(box.X, box.Y + cluster.Image!.HeaderHeight, box.Width, box.Height - cluster.Image.HeaderHeight);
                counts[0] += Overlap(box, label) && !(label.X >= inner.X && label.Right <= inner.Right && label.Y >= inner.Y && label.Bottom <= inner.Bottom) ? 1 : 0;
                if (!Holds(cluster, link.Link.From) && !Holds(cluster, link.Link.To))
                {
                    counts[1] += Overlap(box, label) ? 1 : 0;
                    counts[2] += points.Exists(p => p.X > box.X && p.X < box.Right && p.Y > box.Y && p.Y < box.Bottom) ? 1 : 0;
                }
            }
        }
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
                counts[0] += curves.Where((_, i) => i != k).Any(c => Gap(c, label.Box) < Gap(curves[k], label.Box) - 1) ? 1 : 0;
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
    /// <param name="framed">Whether some classes are in a frame or a package.</param>
    /// <returns>The text.</returns>
    private static string Qualified(int seed, bool framed)
    {
        var random = new Random(seed);
        string Pick(params string[] values) => values[random.Next(values.Length)];
        var text = new StringBuilder("@startuml\n").Append(random.Next(3) == 0 ? "left to right direction\n" : string.Empty);
        var count = random.Next(2, 7);
        for (var k = 0; k < count; k++)
        {
            var frame = framed ? random.Next(4) : 0;
            text.Append(frame == 0 ? string.Empty : $"{(frame == 1 ? "node" : "package")} F{frame} {{\n");
            text.Append(random.Next(5) == 0 ? $"object C{k}\n" : $"class C{k}{Members(random)}\n");
            if (random.Next(4) == 0)
            {
                text.Append($"note {Pick("left", "right", "top", "bottom")} of C{k}\n{string.Concat(Enumerable.Repeat("line\n", random.Next(1, 6)))}end note\n");
            }

            text.Append(frame == 0 ? string.Empty : "}\n");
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
    ///     Writes a tree of classes in packages and frames, with links that have a label between any two of them.
    /// </summary>
    /// <param name="seed">The number of the diagram.</param>
    /// <param name="direction">The direction line, or none.</param>
    /// <param name="arrow">The arrow of the links with a label.</param>
    /// <returns>The text.</returns>
    private static string Framed(int seed, string direction, string arrow)
    {
        var random = new Random(seed);
        var count = random.Next(4, 10);
        var classes = Enumerable.Range(0, count).Select(k => (Text: $"class C{k}{Members(random)}\n", Frame: random.Next(4))).ToList();
        var frames = classes.GroupBy(c => c.Frame).OrderBy(g => g.Key)
            .Select(g => g.Key == 0 ? string.Concat(g.Select(c => c.Text)) : $"{(g.Key == 1 ? "node" : "package")} F{g.Key} {{\n{string.Concat(g.Select(c => c.Text))}}}\n").ToList();
        var tree = Enumerable.Range(1, count - 1).Select(k => $"C{random.Next(k)} {(random.Next(4) == 0 ? "->" : "-->")} C{k}\n").ToList();
        string End(int k) => classes[k].Frame > 0 && random.Next(5) == 0 ? $"F{classes[k].Frame}" : $"C{k}";
        var links = Enumerable.Range(0, random.Next(1, 5)).Select(_ => (From: random.Next(count), Step: random.Next(1, count))).Select((l, k) => $"{End(l.From)} {arrow} {End((l.From + l.Step) % count)} : label {k}\n").ToList();
        return "@startuml\n" + direction + string.Concat(frames.Concat(tree).Concat(links)) + "@enduml\n";
    }

    /// <summary>
    ///     Writes packages, nodes, or both side by side, each with up to four others nested in it and a class in the
    ///     innermost, with links between any two classes.
    /// </summary>
    /// <param name="seed">The number of the diagram.</param>
    /// <param name="direction">The direction line, or none.</param>
    /// <returns>The text.</returns>
    private static string NestedPackages(int seed, string direction)
    {
        var random = new Random(seed);
        var (text, count, most, nodes) = (new StringBuilder("@startuml\n" + direction), 0, random.Next(2, 6), random.Next(3));
        for (var i = random.Next(2, 7); i > 0; i--)
        {
            var depth = random.Next(1, most + 1);
            for (var level = 0; level < depth; level++)
            {
                text.Append($"{(random.Next(2) < nodes ? "node" : "package")} P{i}{level} {{\n");
                if (level == depth - 1 || random.Next(3) == 0)
                {
                    text.Append($"class C{count++}\n");
                }
            }

            text.Append(string.Concat(Enumerable.Repeat("}\n", depth)));
        }

        for (var i = 0; i < count; i++)
        {
            text.Append($"C{random.Next(count)} {(random.Next(2) == 0 ? "->" : "-->")} C{random.Next(count)}\n");
        }

        return text.Append("@enduml\n").ToString();
    }

    /// <summary>
    ///     Writes components and nodes side by side, each with up to three others nested in it, with ports and elements in
    ///     any of them, and with links between any two.
    /// </summary>
    /// <param name="seed">The number of the diagram.</param>
    /// <param name="direction">The direction line, or none.</param>
    /// <returns>The text.</returns>
    private static string NestedPorts(int seed, string direction)
    {
        var random = new Random(seed);
        var (text, count) = (new StringBuilder(direction), 0);
        for (var i = random.Next(2, 6); i > 0; i--)
        {
            var depth = random.Next(1, 4);
            for (var level = 0; level < depth; level++)
            {
                text.Append($"{(random.Next(3) == 0 ? "node" : "component")} P{i}{level} {{\n");
                for (var k = level == depth - 1 ? random.Next(1, 5) : random.Next(3) / 2; k > 0; k--)
                {
                    text.Append($"{(random.Next(4) switch { 0 => "rectangle", 1 => "portout", _ => "portin" })} \"name{(random.Next(3) == 0 ? "\\nmore" : string.Empty)}\" as e{count++}\n");
                }
            }

            text.Append(string.Concat(Enumerable.Repeat("}\n", depth)));
        }

        for (var i = 0; i < count; i++)
        {
            text.Append($"e{random.Next(count)} {(random.Next(2) == 0 ? "->" : "-->")} e{random.Next(count)}\n");
        }

        return text.ToString();
    }

    /// <summary>
    ///     Writes the members of a class, or none.
    /// </summary>
    /// <param name="random">The source of the choices.</param>
    /// <returns>The body.</returns>
    private static string Members(Random random) =>
        random.Next(3) == 0 ? string.Empty : " {\n" + string.Concat(Enumerable.Range(0, random.Next(1, 4)).Select(k => $"+member{k}{(random.Next(2) == 0 ? string.Empty : " : a long type")}\n")) + "}";
}
