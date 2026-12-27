using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Description.DescriptionTestHelpers;

namespace Sonatique.PlantUml.Tests.Description;

/// <summary>
///     Unit tests for the <c>DescriptionModel</c> unit: the facts, the lowering for the Svek engine, and the layout.
/// </summary>
public class DescriptionModelTests
{
    /// <summary>
    ///     Validates the facts: leaf elements are nodes, containers subgraphs, and links that do not touch a note edges
    ///     (a hidden link counted).
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Facts_CountLeavesLinksAndContainers()
    {
        // Act
        var model = Parse("node N {\n[A]\nfolder F {\n[B]\n}\n}\n[A] --> [B]\n[A] -[hidden]- I\nnote \"n\" as Note\nNote .. A\ntitle Facts");

        // Assert
        Assert.Equal((3, 2, 2), (model.NodeCount, model.EdgeCount, model.SubgraphCount));
        Assert.Equal("Facts", model.Title);
    }

    /// <summary>
    ///     Validates the lowering: containers become clusters under their parents with their images, leaf elements
    ///     entities in the cluster of their container, and the links and notes keep the text order; a link may end at a
    ///     container.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Lower_ContainersBecomeClusters()
    {
        // Arrange
        var model = Parse("left to right direction\npackage P {\ncomponent K {\n[A]\n}\n}\n[A] --> I : uses\nnote on link : on uses\n[B] --> K\nnote right of B : b");

        // Act
        var diagram = model.Lower(Context());

        // Assert
        Assert.Equal(["P", "P.K"], diagram.Clusters.Select(c => c.Id));
        Assert.Same(diagram.Clusters[0], diagram.Clusters[1].Parent);
        Assert.IsType<SvekClusterImage>(diagram.Clusters[0].Image);
        Assert.IsType<DescriptionContainerImage>(diagram.Clusters[1].Image);
        Assert.Equal(["P.K.A", "I", "B"], diagram.Entities.Select(e => e.Id));
        Assert.Same(diagram.Clusters[1], diagram.Entities[0].Parent);
        Assert.Same(diagram.Clusters[1], diagram.Links[1].To);
        Assert.Equal("uses", diagram.Links[0].Label);
        Assert.Equal(["on uses", "b"], diagram.Notes.Select(n => n.Text));
        Assert.Same(diagram.Links[0], diagram.Notes[0].Link);
        Assert.Equal(SvekRankDir.LeftToRight, diagram.RankDir);
        diagram.Validate();
    }

    /// <summary>
    ///     Validates that a container that holds nothing is an element, which may have a note, and that one with only a
    ///     note on another element in it stays a container.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Lower_EmptyContainersAreElements()
    {
        // Arrange
        var model = Parse("[A] --> N\npackage P {\nnode N {\n}\n}\nnode N {\n}\npackage {\n}\nnote right of N : x\nfolder F {\nnote left of A : y\n}");

        // Act
        var diagram = model.Lower(Context());

        // Assert
        Assert.Equal((4, 1), (model.NodeCount, model.SubgraphCount));
        Assert.Equal(["F"], diagram.Clusters.Select(c => c.Id));
        Assert.Equal(["A", "N", "P", "group\n1"], diagram.Entities.Select(e => e.Id));
        Assert.Same(diagram.Entities[1], diagram.Notes[0].Target);
        Assert.DoesNotContain(diagram.Entities[3].Image.Draw(0, 0), i => i is SceneText);
        diagram.Validate();
    }

    /// <summary>
    ///     Validates that the layout keeps the elements of <c>together</c> blocks side by side, also of one in another
    ///     and with a container among them, and that the blocks draw nothing.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Layout_TogetherIsSideBySide()
    {
        // Arrange
        const string Links = "\nRoot --> A\nRoot --> B\nRoot --> C\nRoot --> D\nRoot --> E\nRoot --> F";
        var model = Parse("[Root]\n[B]\n[C]\ntogether {\n[A]\ntogether {\n[E]\nnode N {\n[F]\n}\n}\n}\n[D]" + Links);

        // Act
        var order = string.Concat(SvekLayout.Run(model.Lower(Context()), Context()).Entities.Where(e => e.Entity.Id != "Root").OrderBy(e => e.Box.X).Select(e => e.Entity.Id[^1]));
        var scene = model.Layout(Context());

        // Assert
        var block = order.Substring(new[] { 'A', 'E', 'F' }.Min(order.IndexOf), 3);
        Assert.Equal("AEF", string.Concat(block.Order()));
        Assert.Contains(block, new[] { "AEF", "AFE", "EFA", "FEA" });
        Assert.Equal(["N"], scene.Items.Where(i => i.Role == "cluster").Select(i => i.Id!).Distinct());
    }

    /// <summary>
    ///     Validates that the ids the parser generates (of the notes without an alias and of the containers without a
    ///     name) never take the id of an element, even of one whose name in brackets holds a quote.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Lower_GeneratedIds_NeverCollide()
    {
        // Arrange
        var model = Parse("[note\"1]\n[B]\nnote left of B : x\nrectangle {\n[C]\n}\n[group\"1]\n(group 1)");

        // Act
        var diagram = model.Lower(Context());

        // Assert
        var ids = diagram.Entities.Select(e => e.Id).Concat(diagram.Clusters.Select(c => c.Id)).Concat(diagram.Notes.Select(n => n.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        diagram.Validate();
    }

    /// <summary>
    ///     Validates the ports: each stands with its middle on the border of its container, also when a <c>together</c>
    ///     block declares it, a link ends at its square, a square has its own colors but not its own text color, and a
    ///     name of two lines is beside it.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Layout_Ports_StandOnTheBorder()
    {
        // Arrange
        var model = Parse("skinparam componentStyle rectangle\ncomponent C {\ntogether {\nport a #line:green;back:yellow;text:red\n[x]\n}\nportout \"two\\nlines\" as b\n}\n[y] --> a\nx --> b\nnote left of b : memo");

        // Act
        var placement = SvekLayout.Run(model.Lower(Context()), Context());
        var items = model.Layout(Context()).Items;

        // Assert
        var cluster = Assert.Single(placement.Clusters).Box;
        var (a, b) = (placement.Entities.Single(e => e.Entity.Id == "C.a"), placement.Entities.Single(e => e.Entity.Id == "C.b"));
        Assert.Equal((cluster.Y, cluster.Bottom), (a.Box.Y + 6, b.Box.Y + 6));
        Assert.Equal((a.Box.Y, b.Box.Y), (placement.Links[0].Route[^1].Y, placement.Links[1].Route[^1].Y));
        Assert.True(a.Name!.Value.Bottom <= a.Box.Y && b.Name!.Value.Y >= b.Box.Bottom);
        var square = Assert.Single(items.OfType<ScenePath>(), i => i.Id == "C.a");
        Assert.Equal((new Rgba32(255, 255, 0, 255), new Rgba32(0, 0x80, 0, 255), 1.5), (square.Fill, square.Stroke!.Color, square.Stroke.Width));
        Assert.Equal(["a", "two", "lines"], items.OfType<SceneText>().Where(t => t.Role == "border-name").Select(TextOf));
        Assert.Equal(SkinTheme.Black, items.OfType<SceneText>().First(t => t.Role == "border-name").Runs[0].Color);
        Assert.Contains(items, i => i is SceneText { Role: "note-text", Text: "memo" });
    }

    /// <summary>
    ///     Validates that the lowering stops at a canceled token.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Lower_ObservesCancellation()
    {
        // Arrange
        var model = Parse("node N {\n[A]\n}\n[A] --> [B]");
        using var source = new CancellationTokenSource();
        source.Cancel();
        var context = Context() with { CancellationToken = source.Token };

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => model.Lower(context));
    }

    /// <summary>
    ///     Validates the layout: the scene draws every element, container, note, and link with its role, the page texts
    ///     around them, over the theme's background, at the diagram's scale.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionModel_Layout_DrawsTheScene()
    {
        // Arrange
        var model = Parse("title Shop\nscale 2\nnode Server {\n[Web]\n}\n[Web] --> HTTP : serves\nnote left of Web : front");

        // Act
        var scene = model.Layout(Context());

        // Assert
        Assert.Contains(scene.Items, i => i.Role == "description" && i.Id == "Server.Web");
        Assert.Contains(scene.Items, i => i.Role == "description" && i.Id == "HTTP");
        Assert.Contains(scene.Items, i => i.Role == "cluster" && i.Id == "Server");
        Assert.Contains(scene.Items, i => i is SceneText { Role: "note-text", Text: "front" });
        Assert.Contains(scene.Items, i => i is SceneText { Role: "link-label", Text: "serves" });
        Assert.Contains(scene.Items, i => i is SceneText { Role: "title", Text: "Shop" });
        Assert.Equal(2, scene.Scale);
        Assert.Equal(model.Theme.Background, scene.Background);
    }
}
