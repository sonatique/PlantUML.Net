using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.State.StateTestHelpers;

namespace Sonatique.PlantUml.Tests.State;

/// <summary>
///     Unit tests for the <c>StateModel</c> unit: the facts, the lowering for the Svek engine, and the layout.
/// </summary>
public class StateModelTests
{
    /// <summary>
    ///     Validates the facts: simple states and pseudo-states are nodes, composite states subgraphs, and transitions
    ///     that do not touch a note edges.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Facts_CountStatesTransitionsAndComposites()
    {
        // Act
        var model = Parse("[*] --> A\nstate A {\n[*] --> B\n}\nA --> C : go\nnote \"n\" as N\nN --> C\ntitle Machine");

        // Assert
        Assert.Equal((4, 3, 1), (model.NodeCount, model.EdgeCount, model.SubgraphCount));
        Assert.Equal("Machine", model.Title);
    }

    /// <summary>
    ///     Validates the lowering: simple elements become entities in the cluster of their composite state, composite
    ///     states clusters with their images, and the links and notes keep the text order.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Lower_CompositeStates_BecomeClusters()
    {
        // Arrange
        var model = Parse("left to right direction\n[*] --> A\nstate A {\nstate Inner {\nX --> Y\n}\n}\nnote right of X : x\nA --> B : go\nnote on link : on go");

        // Act
        var diagram = model.Lower(Context());

        // Assert
        Assert.Equal(["A", "A.Inner"], diagram.Clusters.Select(c => c.Id));
        Assert.Same(diagram.Clusters[0], diagram.Clusters[1].Parent);
        Assert.All(diagram.Clusters, c => Assert.IsType<StateCompositeImage>(c.Image));
        Assert.Equal([".start.", "A.Inner.X", "A.Inner.Y", "B"], diagram.Entities.Select(e => e.Id));
        Assert.Same(diagram.Clusters[1], diagram.Entities[1].Parent);
        Assert.Equal(["link#1", "link#2", "link#3"], diagram.Links.Select(l => l.Id));
        Assert.Equal("go", diagram.Links[2].Label);
        Assert.Equal(["x", "on go"], diagram.Notes.Select(n => n.Text));
        Assert.Same(diagram.Links[2], diagram.Notes[1].Link);
        Assert.Equal(SvekRankDir.LeftToRight, diagram.RankDir);
        diagram.Validate();
    }

    /// <summary>
    ///     Validates the lowering of concurrent regions: the composite state is a cluster with the arrangement of its
    ///     first separator and one cluster without an image per region, holding the region's elements.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Lower_ConcurrentRegions_BecomeRegionClusters()
    {
        // Arrange
        var model = Parse("state P {\n[*] --> L\n||\n[*] --> R\n}");

        // Act
        var diagram = model.Lower(Context());

        // Assert
        var composite = diagram.Clusters[0];
        Assert.Equal(ClusterConcurrency.SideBySide, composite.Concurrency);
        Assert.Equal(["P", "P\"region0", "P\"region1"], diagram.Clusters.Select(c => c.Id));
        Assert.All(diagram.Clusters.Skip(1), c => Assert.Same(composite, c.Parent));
        Assert.All(diagram.Clusters.Skip(1), c => Assert.Null(c.Image));
        Assert.Same(diagram.Clusters[2], diagram.Entities.Single(e => e.Id == "P.CONC1.R").Parent);
        Assert.Equal("P\"region1", StateModel.RegionClusterId(ElementOf(model, "P").Regions[1]));
        diagram.Validate();
    }

    /// <summary>
    ///     Validates that a composite state and a frame that hold nothing are elements, which may have a note, and are not
    ///     counted as subgraphs; and that one with only a note on another state in it stays a composite state.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Lower_EmptyCompositeStatesAreElements()
    {
        // Arrange
        var model = Parse("state A {\n}\nframe F {\n}\nstate C {\nnote left of A : x\n}\nnote right of A : y\nnote right of F : z");

        // Act
        var diagram = model.Lower(Context());

        // Assert
        Assert.Equal((2, 1), (model.NodeCount, model.SubgraphCount));
        Assert.Equal(["A", "F"], diagram.Entities.Select(e => e.Id));
        Assert.Equal(["C"], diagram.Clusters.Select(c => c.Id));
        Assert.Equal(["A", "A", "F"], diagram.Notes.Select(n => n.Target!.Id));
        diagram.Validate();
    }

    /// <summary>
    ///     Validates that a composite state that holds nothing is a normal state, also after <c>hide empty
    ///     description</c>, which changes only a state without a block, as in PlantUML.
    /// </summary>
    /// <param name="setting">The statement before the states.</param>
    /// <param name="height">The expected height of the state without a block.</param>
    /// <param name="lines">The expected number of its lines.</param>
    [Theory]
    [InlineData("", 50, 1)]
    [InlineData("hide empty description\n", 40, 0)]
    public void PlantUmlStateModel_Layout_EmptyCompositeStateIsAState(string setting, double height, int lines)
    {
        // Act
        var items = Parse(setting + "state A {\n}\nstate B").Layout(Context()).Items;

        // Assert
        foreach (var (id, expected, count) in new[] { ("A", 50.0, 1), ("B", height, lines) })
        {
            var box = Scene.BoundsOf([items.Single(i => i.Role == "state" && i.Id == id)])!.Value;
            Assert.Equal((50, expected), (box.Width, box.Height));
            Assert.Equal(count, items.Count(i => i.Role == "state-separator" && i.Id == id));
        }
    }

    /// <summary>
    ///     Validates that a frame has the line of a state, a fill only from a skin parameter or its own colors, and no
    ///     line between its regions, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Layout_FrameHasTheLineOfAState()
    {
        // Arrange
        const string Body = "frame F {\nstate A\n--\nstate B\n}\nframe G #pink {\nstate C\n}";

        // Act
        var plain = Parse(Body).Layout(Context()).Items;
        var skinned = Parse("skinparam stateBackgroundColor lime\nskinparam stateBorderColor red\n" + Body).Layout(Context()).Items;

        // Assert
        static (Rgba32? Fill, Rgba32 Line, double Width) Outline(IReadOnlyList<SceneItem> items, string id)
        {
            var path = items.OfType<ScenePath>().First(p => p.Role == "cluster" && p.Id == id);
            return (path.Fill, path.Stroke!.Color, path.Stroke.Width);
        }

        var pink = new Rgba32(0xFF, 0xC0, 0xCB, 255);
        Assert.Equal((null, SkinTheme.LineColor, 0.5), Outline(plain, "F"));
        Assert.Equal((pink, SkinTheme.LineColor, 0.5), Outline(plain, "G"));
        Assert.Equal((new Rgba32(0, 0xFF, 0, 255), new Rgba32(0xFF, 0, 0, 255), 0.5), Outline(skinned, "F"));
        Assert.Equal((pink, new Rgba32(0xFF, 0, 0, 255), 0.5), Outline(skinned, "G"));
        Assert.DoesNotContain(plain, i => i.Role == "cluster-separator");
        Assert.Contains(plain, i => i is SceneText { Role: "cluster-title", Text: "F" });
    }

    /// <summary>
    ///     Validates that a transition between the inside and the outside of a composite state with concurrent regions is
    ///     drawn with its label, and that the state is then one box without separators, as in PlantUML.
    /// </summary>
    /// <param name="after">The statements after the composite state <c>Order</c>.</param>
    /// <param name="keyword">The keyword of the composite state.</param>
    [Theory]
    [InlineData("Order --> Idle : go")]
    [InlineData("Order --> Idle : go", "frame")]
    [InlineData("Idle --> Order : go\nnote on link : on go")]
    [InlineData("Idle --> Out : go")]
    [InlineData("Order --> N : go")]
    [InlineData("Order --> Order[H] : go")]
    [InlineData("Order --> Cash : go")]
    [InlineData("Shop --> Idle : go")]
    public void PlantUmlStateModel_Layout_TransitionIntoAConcurrentState_IsDrawnInOneBox(string after, string keyword = "state")
    {
        // Act
        var model = Parse($"state Shop {{\n{keyword} Order {{\nstate Idle\nstate Pay {{\nstate Cash\n}}\nnote \"memo\" as N\n--\nstate Done\n}}\n}}\n{after}");
        var items = model.Layout(Context()).Items;

        // Assert
        Assert.Contains(items, i => i.Role == "link");
        Assert.Contains(items, i => i is SceneText { Text: "go" });
        Assert.Equal(after.Contains("on go", StringComparison.Ordinal), items.Any(i => i is SceneText { Text: "on go" }));
        Assert.DoesNotContain(items, i => i.Role == "cluster-separator");
    }

    /// <summary>
    ///     Validates that the name of a composite state has its text color only when a line enters or leaves the state, as
    ///     in PlantUML, and that the frames in it have their stereotypes in every case and in every region.
    /// </summary>
    /// <param name="after">The statements after the composite state <c>Order</c>.</param>
    /// <param name="isGreen">Whether the name of the state has its text color.</param>
    [Theory]
    [InlineData("state Out", false)]
    [InlineData("Out --> Order", false)]
    [InlineData("Order --> Order", false)]
    [InlineData("Out --> Idle", true)]
    [InlineData("Order --> Idle", true)]
    [InlineData("note right of Idle : memo", true)]
    public void PlantUmlStateModel_Layout_CompositeStateWithFrames_KeepsTheirStereotypes(string after, bool isGreen)
    {
        // Act
        var model = Parse($"state Order #pink;text:green {{\nframe F <<a>> {{\nstate Idle\n}}\nframe G <<b>> {{\n}}\n--\nframe H <<c>> {{\nstate Done\n}}\n}}\n{after}");
        var texts = model.Layout(Context()).Items.OfType<SceneText>().ToList();

        // Assert
        Assert.Equal("\u00ABa\u00BB \u00ABb\u00BB \u00ABc\u00BB", string.Join(' ', texts.Where(t => t.Text.StartsWith('\u00AB')).Select(t => t.Text).Order(StringComparer.Ordinal)));
        Assert.Equal(isGreen, Assert.Single(texts, t => t.Text == "Order").Runs[0].Color == new Rgba32(0, 0x80, 0, 255));
        Assert.All(["F", "G", "H"], name => Assert.Single(texts, t => t.Text == name));
    }

    /// <summary>
    ///     Validates the texts of a frame, as in PlantUML: its stereotypes have the font of a state when it has members. A
    ///     later block that makes a state of it gives its name the font of a state; it is a frame with stereotypes only when
    ///     a line crosses its outline.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The name and the stereotypes with their color, size and style.</param>
    [Theory]
    [InlineData("frame F <<p>> {\nstate X\n}\nstate F <<q>> {\nL1 -> F\n}", "F 000000 14|«q» 000000 14 italic")]
    [InlineData("frame F <<p>> {\nstate X\n}\nO -> F.X\nstate F <<q>> {\nstate Y\n}", "F 000000 14|«q» 000000 14 italic")]
    [InlineData("frame F <<p>> {\nstate X\n}\nstate F <<q>> {\nstate Y\n}\nnote left of X : n", "F 000000 14|«q» 000000 14 italic")]
    [InlineData("frame F <<p>> {\nstate X\n}\nstate F <<q>> #pink;text:green {\nL1 -> F\n}", "F 008000 14|«q» 000000 14 italic")]
    [InlineData("skinparam stateFontColor red\nframe F <<p>> {\nstate X\n}\nstate F <<q>> {\nL1 -> F\n}", "F FF0000 14|«q» FF0000 14 italic")]
    [InlineData("frame F <<p>> {\nstate X\n}\nstate F <<q>> {\nstate Y\n}\nO -> F.X\nO -> F\nremove F.X\nremove F.Y", "F 000000 14|«q» 000000 14 italic")]
    [InlineData("frame F <<p>> {\nstate X\n}\nstate F <<q>> {\nstate Y\n}\nO -> F", "F 000000 14")]
    [InlineData("frame F <<p>> {\nstate X\n}\nstate F <<q>>", "F 000000 14 bold|«p» 000000 14 italic")]
    [InlineData("skinparam stateFontColor red\nstate S {\nframe F <<a>> {\nstate X\n}\n}", "F 000000 14 bold|«a» FF0000 14 italic")]
    [InlineData("skinparam stateFontSize 20\nframe F <<a>> {\nstate X\n}", "F 000000 14 bold|«a» 000000 20 italic")]
    [InlineData("skinparam stateFontStyle bold\nframe F <<a>> {\nstate X\n}", "F 000000 14 bold|«a» 000000 14 bold")]
    [InlineData("skinparam stateFontColor red\nframe F <<a>> {\n}", "F 000000 14|«a» 000000 14 italic")]
    [InlineData("skinparam stateFontColor automatic\nframe F <<a>> #navy;text:red {\nstate X\n}", "F FF0000 14 bold|«a» FFFFFF 14 italic")]
    public void PlantUmlStateModel_Layout_TextsOfAFrame_HaveTheFontOfPlantUml(string statements, string expected)
    {
        // Act
        var runs = Parse(statements).Layout(Context()).Items.OfType<SceneText>().Where(t => t.Text == "F" || t.Text[0] == '\u00AB').Select(t => t.Runs[0]);

        // Assert
        Assert.Equal(expected, string.Join('|', runs.Select(r => $"{r.Text} {r.Color.R:X2}{r.Color.G:X2}{r.Color.B:X2} {r.Font.Size}{(r.Font.Bold ? " bold" : "")}{(r.Font.Italic ? " italic" : "")}").Order(StringComparer.Ordinal)));
    }

    /// <summary>
    ///     Validates that a composite state with concurrent regions is one box without separators when a note outside is on
    ///     something in it, as in PlantUML, and keeps them when the note is on the state itself or in it; the note is drawn
    ///     once.
    /// </summary>
    /// <param name="inside">The note in the first region of the composite state <c>Order</c>.</param>
    /// <param name="after">The note after the composite state.</param>
    /// <param name="separators">The number of separators.</param>
    [Theory]
    [InlineData("", "note right of Idle : memo", 0)]
    [InlineData("", "note right of Pay : memo", 0)]
    [InlineData("", "note right of Cash : memo", 0)]
    [InlineData("", "note right of N : memo", 0)]
    [InlineData("note right of Idle : memo", "", 1)]
    [InlineData("note right of Pay : memo", "", 1)]
    [InlineData("", "note right of Order : memo", 1)]
    public void PlantUmlStateModel_Layout_NoteIntoAConcurrentState_IsDrawnInOneBox(string inside, string after, int separators)
    {
        // Act
        var items = Parse($"state Order {{\nstate Idle\nstate Pay {{\nstate Cash\n}}\nnote \"free\" as N\n{inside}\n--\nstate Done\n}}\n{after}").Layout(Context()).Items;

        // Assert
        Assert.Equal(separators, items.Count(i => i.Role == "cluster-separator"));
        Assert.Single(items, i => i is SceneText { Text: "memo" });
    }

    /// <summary>
    ///     Validates that a composite state keeps its text color when the line of a note outside enters it, and loses it
    ///     when the note is on the state itself, as in PlantUML.
    /// </summary>
    /// <param name="after">The statements after the composite state <c>Order</c>.</param>
    /// <param name="isGreen">Whether the name of the state has its text color.</param>
    [Theory]
    [InlineData("note right of F : memo", true)]
    [InlineData("note right of Order : memo", false)]
    [InlineData("note \"memo\" as N\nN --> Idle", true)]
    [InlineData("note \"memo\" as N\nN --> Order", false)]
    [InlineData("note right of Order : memo\nnote right : second", false)]
    public void PlantUmlStateModel_Layout_NoteIntoACompositeState_KeepsItsTextColor(string after, bool isGreen)
    {
        // Act
        var texts = Parse($"state Order #pink;text:green {{\nframe F {{\nstate Idle\n}}\n}}\n{after}").Layout(Context()).Items.OfType<SceneText>();

        // Assert
        Assert.Equal(isGreen, Assert.Single(texts, t => t.Text == "Order").Runs[0].Color == new Rgba32(0, 0x80, 0, 255));
    }

    /// <summary>
    ///     Validates that the line of a note that stands outside a composite state with concurrent regions crosses it like a
    ///     transition, as in PlantUML, and that of a note inside does not.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="separators">The number of separators.</param>
    [Theory]
    [InlineData("state Order {\nstate Idle\n--\nstate Done\n}\nnote left of Order.Idle : memo", 0)]
    [InlineData("state Order {\nstate Idle\nnote left of Idle : memo\n--\nstate Done\n}", 1)]
    public void PlantUmlStateModel_Layout_NoteAtAConcurrentState_IsLikeATransition(string body, int separators)
    {
        // Act
        var items = Parse(body).Layout(Context()).Items;

        // Assert
        Assert.Contains(items, i => i is SceneText { Text: "memo" });
        Assert.Equal(separators, items.Count(i => i.Role == "cluster-separator"));
    }

    /// <summary>
    ///     Validates that the only transition of a note is drawn with its label, not as the pointer of the note, when its
    ///     other end is a composite state that a transition enters, as in PlantUML.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("state Order {\nnote \"memo\" as N\n}\nN --> Order : go")]
    [InlineData("state Order {\nnote \"memo\" as N\nstate Idle\n[*] --> Idle\n--\nstate Done\n}\nN --> Order : go")]
    public void PlantUmlStateModel_Layout_NoteLinkedToTheStateAroundIt_KeepsTheLabel(string body)
    {
        // Act
        var items = Parse(body).Layout(Context()).Items;

        // Assert
        Assert.Contains(items, i => i.Role == "link");
        Assert.Contains(items, i => i is SceneText { Text: "go" });
    }

    /// <summary>
    ///     Validates that a composite state keeps the separators of its regions beside transitions that do not cross its
    ///     outline: its own, one to itself, and those inside it.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Layout_TransitionBesideAConcurrentState_KeepsTheSeparators()
    {
        // Act
        var items = Parse("state Order {\nstate Idle\nIdle --> Idle : in\n--\nstate Done\n}\nOrder --> Order : self\nOrder --> Out : go").Layout(Context()).Items;

        // Assert
        Assert.Equal(3, items.Count(i => i.Role == "link"));
        Assert.Single(items, i => i.Role == "cluster-separator");
    }

    /// <summary>
    ///     Validates the layout: the scene draws every element with its role, the separators of the concurrent regions,
    ///     the page texts, the diagram's scale, and the same scene twice.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Layout_DrawsTheScene()
    {
        // Arrange
        var model = Parse("scale 2\ntitle T\n[*] --> A\nstate A {\n[*] --> B\n--\n[*] --> C\n}\nA --> [*] : done");

        // Act
        var first = model.Layout(Context());
        var second = model.Layout(Context());

        // Assert
        Assert.Equal(2, first.Scale);
        Assert.Equal(3, first.Items.Count(i => i.Role == "state-start"));
        Assert.Equal(2, first.Items.Count(i => i.Role == "state-end"));
        Assert.Contains(first.Items, i => i.Role == "cluster-separator" && i.Id == "A");
        Assert.Contains(first.Items, i => i is SceneText { Role: "cluster-title", Text: "A" });
        Assert.Contains(first.Items, i => i is SceneText { Role: "link-label", Text: "done" });
        Assert.Contains(first.Items, i => i is SceneText { Role: "title", Text: "T" });
        Assert.Equal(first.ViewBox, second.ViewBox);
        Assert.Equal(first.Items.Count, second.Items.Count);
    }

    /// <summary>
    ///     Validates that a canceled layout stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Lower_ObservesCancellation()
    {
        // Arrange
        var model = Parse("state A {\nstate B\n}");
        using var source = new CancellationTokenSource();
        source.Cancel();
        var context = new DiagramRenderContext(PlantUmlLimits.Default, new TextLayout(), source.Token);

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => model.Lower(context));
    }

    /// <summary>
    ///     Validates the points and pins: those of the first region stand with their middle on the border of their state,
    ///     also when no transition crosses it, the transitions end at them, and those of a later region stand inside it
    ///     with their name below. The regions keep their separator.
    /// </summary>
    /// <param name="transition">A transition from outside.</param>
    [Theory]
    [InlineData("Out --> p")]
    [InlineData("state Out")]
    [InlineData("Out --> A")]
    public void PlantUmlStateModel_Layout_PointsAndPins_StandOnTheBorder(string transition)
    {
        // Arrange
        var model = Parse($"state A {{\nstate p <<entryPoint>>\nstate q <<expansionOutput>>\nstate B\np --> B\nB --> q\n--\nstate r <<inputPin>>\nstate C\nr --> C\n}}\n{transition}");

        // Act
        var placement = SvekLayout.Run(model.Lower(Context()), Context());
        var items = model.Layout(Context()).Items;

        // Assert
        var cluster = placement.Clusters.Single(c => c.Cluster.Id == "A").Box;
        PlacedEntity Of(string id) => placement.Entities.Single(e => e.Entity.Id == id);
        var (p, q, r) = (Of("A.p"), Of("A.q"), Of("A.CONC1.r"));
        Assert.Equal((cluster.Y, cluster.Bottom), (p.Box.Y + 6, q.Box.Y + 6));
        Assert.Equal((48, 12), (q.Box.Width, q.Box.Height));
        Assert.Contains(placement.Links, l => l.Route[^1].Y == q.Box.Y);
        Assert.True(r.Box.Y > cluster.Y && r.Box.Bottom < cluster.Bottom && r.Name!.Value.Y >= r.Box.Bottom, $"{r.Box} in {cluster}");
        Assert.Contains(items, i => i.Role == "state-separator");
        Assert.Equal(["p", "q", "r"], items.OfType<SceneText>().Where(t => t.Role == "border-name").Select(t => t.Text).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Validates that the ids the model makes up (of the notes without an alias and of the regions) never take the
    ///     id of a state or of a floating note, whatever names the diagram uses.
    /// </summary>
    [Fact]
    public void PlantUmlStateModel_Lower_GeneratedIds_NeverCollide()
    {
        // Arrange
        var model = Parse("state \"note#1\"\nstate \"A#region1\"\nnote \"x\" as \"note#2\"\nstate A {\nstate X\n--\nstate Y\nnote left of Y : z\n}\nnote right of A.X : y");

        // Act
        var diagram = model.Lower(Context());
        var scene = model.Layout(Context());

        // Assert
        var ids = diagram.Entities.Select(e => e.Id).Concat(diagram.Clusters.Select(c => c.Id)).Concat(diagram.Notes.Select(n => n.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(scene.Items, i => i.Role == "state" && i.Id == "A#region1");
    }
}
