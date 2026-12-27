using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System integration tests for use case, component, and deployment diagrams: from text to a scene.
/// </summary>
public class PlantUmlDescriptionIntegrationTests
{
    /// <summary>
    ///     Gets the names of the component fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> ComponentFixtures() => PlantUmlReferenceShapeTests.FixturesOf("component");

    /// <summary>
    ///     Gets the names of the use case fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> UseCaseFixtures() => PlantUmlReferenceShapeTests.FixturesOf("usecase");

    /// <summary>
    ///     Gets the names of the deployment fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> DeploymentFixtures() => PlantUmlReferenceShapeTests.FixturesOf("deployment");

    /// <summary>
    ///     Validates that a use case diagram is painted with PlantUML's default colors: a white background, a light grey
    ///     actor head, and a light grey use case ellipse.
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_UseCase_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nactor Customer\nCustomer --> (Place Order)\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("usecase", document.DiagramType);
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "Customer").Fill);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "Place Order").Fill);
    }

    /// <summary>
    ///     Validates that every original use case fixture is drawn.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(UseCaseFixtures))]
    public void PlantUml_UseCase_Fixtures_AreDrawn(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", name + ".puml")));

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("usecase", document.DiagramType);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates the facts of use case diagrams: actors and use cases, links (note links not counted), boundaries,
    ///     and the title.
    /// </summary>
    [Fact]
    public void PlantUml_UseCase_Facts_CountElementsLinksAndContainers()
    {
        // Act
        var basic = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", "01-basic.puml")));
        var boundary = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", "03-boundary.puml")));
        var notes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", "06-notes.puml")));
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", "07-left-to-right-page.puml")));

        // Assert
        Assert.Equal((6, 5, 0), (basic.NodeCount, basic.EdgeCount, basic.SubgraphCount));
        Assert.Equal((7, 5, 3), (boundary.NodeCount, boundary.EdgeCount, boundary.SubgraphCount));
        Assert.Equal((3, 3, 0), (notes.NodeCount, notes.EdgeCount, notes.SubgraphCount));
        Assert.Equal((5, 4, 1), (page.NodeCount, page.EdgeCount, page.SubgraphCount));
        Assert.Equal("Use Case Page", page.Title);
    }

    /// <summary>
    ///     Validates that two layouts of the same use case document give the same scene, and that the diagram's scale
    ///     is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_UseCase_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", "03-boundary.puml"));
        var document = PlantUmlDocument.Parse(text);
        var scaled = PlantUmlDocument.Parse(text.Replace("@startuml\n", "@startuml\nscale 2\n", StringComparison.Ordinal));

        // Act
        var first = document.LayoutScene();
        var second = document.LayoutScene();
        var larger = scaled.LayoutScene();

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(first), PlantUmlTestHelpers.Describe(second));
        Assert.Equal((1.0, 2.0), (first.Scale, larger.Scale));
        Assert.Equal(first.ViewBox, larger.ViewBox);
    }

    /// <summary>
    ///     Validates that a use case diagram with a statement that is not drawn is refused at that statement.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    [Theory]
    [InlineData("actor A\nA --> /role (U)", 3)]
    [InlineData("actor A\nA --> (U)\nhide A*?", 4)]
    public void PlantUml_UseCase_UnsupportedStatement_IsRefused(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a malformed use case diagram fails with a located syntax error naming the line and a hint: an
    ///     actor that holds elements and a use case declared again as an actor (both refused by PlantUML), and a
    ///     statement of a class diagram.
    /// </summary>
    [Fact]
    public void PlantUml_UseCase_SyntaxErrors_AreLocated()
    {
        // Act
        var holder = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nusecase U\nactor A {\n(V)\n}\n@enduml\n"));
        var redefined = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\n(U) --> (V)\nactor U\n@enduml\n"));
        var mixing = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nusecase U\nclass C\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (holder.Code, holder.Line));
        Assert.False(string.IsNullOrEmpty(holder.Hint));
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (redefined.Code, redefined.Line));
        Assert.Contains("already defined", redefined.Message, StringComparison.Ordinal);
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (mixing.Code, mixing.Line));
        Assert.Contains("allowmixing", mixing.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a canceled render of a use case diagram stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUml_UseCase_Render_ObservesCancellation()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "usecase", "03-boundary.puml")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(cancellationToken: source.Token));
    }

    /// <summary>
    ///     Validates that the names only written in the links of a use case diagram are drawn as actors (a stick figure),
    ///     as PlantUML draws them, and that a use case in a boundary is found by its short name.
    /// </summary>
    [Fact]
    public void PlantUml_UseCase_BareNames_BecomeActors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nrectangle Shop {\nusecase Pay\n}\nCustomer --> Pay\n@enduml\n");

        // Act
        var scene = document.LayoutScene();
        var model = Assert.IsType<DescriptionModel>(document.Diagram);

        // Assert
        Assert.Equal(("Customer", "Shop.Pay"), (model.Links[0].From.Id, model.Links[0].To.Id));
        Assert.Equal(DescriptionSymbol.Actor, model.Elements.Single(e => e.Id == "Customer").Symbol);
        Assert.Equal(2, scene.Items.Count(i => i.Id == "Customer" && i is ScenePath));
        Assert.Contains(scene.Items, i => i.Role == "description" && i.Id == "Shop.Pay");
    }

    /// <summary>
    ///     Validates that a component diagram is painted with PlantUML's default colors: a white background, light grey
    ///     components, and light grey interface circles.
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_Component_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\n[Web Server] --> HTTP\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("component", document.DiagramType);
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "Web Server").Fill);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "HTTP").Fill);
    }

    /// <summary>
    ///     Validates that every original component fixture is drawn.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(ComponentFixtures))]
    public void PlantUml_Component_Fixtures_AreDrawn(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", name + ".puml")));

        // Act
        var scene = document.LayoutScene();

        // Assert (an actor makes a use case diagram)
        Assert.Equal(name == "09-lines-inside" ? "usecase" : "component", document.DiagramType);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates the facts of component diagrams: leaf elements, links (note links not counted), containers, and the
    ///     title.
    /// </summary>
    [Fact]
    public void PlantUml_Component_Facts_CountElementsLinksAndContainers()
    {
        // Act
        var basic = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", "01-basic.puml")));
        var containers = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", "03-containers.puml")));
        var notes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", "05-notes.puml")));
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", "08-page-skinparam.puml")));

        // Assert
        Assert.Equal((5, 4, 0), (basic.NodeCount, basic.EdgeCount, basic.SubgraphCount));
        Assert.Equal((7, 5, 9), (containers.NodeCount, containers.EdgeCount, containers.SubgraphCount));
        Assert.Equal((3, 2, 0), (notes.NodeCount, notes.EdgeCount, notes.SubgraphCount));
        Assert.Equal((4, 3, 1), (page.NodeCount, page.EdgeCount, page.SubgraphCount));
        Assert.Equal("Component Page", page.Title);
    }

    /// <summary>
    ///     Validates that two layouts of the same document give the same scene, and that the diagram's scale
    ///     is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_Component_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", "03-containers.puml"));
        var document = PlantUmlDocument.Parse(text);
        var scaled = PlantUmlDocument.Parse(text.Replace("@startuml\n", "@startuml\nscale 2\n", StringComparison.Ordinal));

        // Act
        var first = document.LayoutScene();
        var second = document.LayoutScene();
        var larger = scaled.LayoutScene();

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(first), PlantUmlTestHelpers.Describe(second));
        Assert.Equal((1.0, 2.0), (first.Scale, larger.Scale));
        Assert.Equal(first.ViewBox, larger.ViewBox);
    }

    /// <summary>
    ///     Validates that a stereotype of a link changes nothing, and that a sign in the middle and <c>norank</c> reach the
    ///     drawing: B and D are side by side.
    /// </summary>
    [Fact]
    public void PlantUml_Component_LinkParts_AreDrawn()
    {
        // Act
        var plain = PlantUmlDiagram.ToSvg("@startuml\n[A] --> [B]\n@enduml\n");
        var stereotyped = PlantUmlDiagram.ToSvg("@startuml\n[A] --> [B] <<uses>>\n@enduml\n");
        var scene = PlantUmlDocument.Parse("@startuml\n[A] --> [B]\n[B] -[norank]0)-{ [D]\n[A] -(0)- [D]\n@enduml\n").LayoutScene();

        // Assert
        Assert.Equal(plain, stereotyped);
        Assert.Equal(2 + 4, scene.Items.Count(i => i.Role == "link-middle"));
        double Top(string id) => Scene.BoundsOf(scene.Items.Where(i => i.Role == "description" && i.Id == id))!.Value.Y;
        Assert.Equal(Top("B"), Top("D"), 6);
    }

    /// <summary>
    ///     Validates that a component diagram with a statement that is not drawn is refused at that statement.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    [Theory]
    [InlineData("component N {\nport p\n}", 3)]
    [InlineData("A [q] --> [B]", 2)]
    [InlineData("[A]\narchimate #Business X <<business-role>>", 3)]
    public void PlantUml_Component_UnsupportedStatement_IsRefused(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a malformed component diagram fails with a located syntax error naming the line and a hint: a
    ///     statement of a class diagram (which PlantUML refuses without allowmixing), an element declared again with
    ///     another symbol (which PlantUML refuses as already defined), and an unclosed container.
    /// </summary>
    [Fact]
    public void PlantUml_Component_SyntaxErrors_AreLocated()
    {
        // Act
        var mixing = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\ncomponent A\nclass C\n@enduml\n"));
        var redefined = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\n[A] --> B\ncomponent B\n@enduml\n"));
        var unclosed = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\n[A]\nnode N {\n[B]\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (mixing.Code, mixing.Line));
        Assert.Contains("allowmixing", mixing.Hint, StringComparison.Ordinal);
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (redefined.Code, redefined.Line));
        Assert.Contains("already defined", redefined.Message, StringComparison.Ordinal);
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (unclosed.Code, unclosed.Line));
        Assert.Contains("}", unclosed.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a canceled render stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUml_Component_Render_ObservesCancellation()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "component", "03-containers.puml")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(cancellationToken: source.Token));
    }

    /// <summary>
    ///     Validates that the names of a component diagram resolve as PlantUML resolves them: a short name from outside
    ///     its container finds the element, and a name only written in links is an interface circle.
    /// </summary>
    [Fact]
    public void PlantUml_Component_Names_ResolveAsPlantUml()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nnode N {\ncomponent C\n}\n[C] --> D\n@enduml\n");

        // Act
        var scene = document.LayoutScene();
        var model = Assert.IsType<DescriptionModel>(document.Diagram);

        // Assert
        Assert.Equal(("N.C", "D"), (model.Links[0].From.Id, model.Links[0].To.Id));
        Assert.Equal(DescriptionSymbol.Interface, model.Elements.Single(e => e.Id == "D").Symbol);
        Assert.Contains(scene.Items, i => i.Role == "description" && i.Id == "N.C");
    }

    /// <summary>
    ///     Validates that a deployment diagram is painted with PlantUML's default colors: a white background and light
    ///     grey nodes, queues, and boundaries (the symbols the sequence diagrams fill grey-blue are light grey here).
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_Deployment_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nnode Server\nqueue Jobs\nboundary Edge\nServer --> Jobs\nEdge --> Server\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("deployment", document.DiagramType);
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "Server").Fill);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "Jobs").Fill);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "description" && p.Id == "Edge").Fill);
    }

    /// <summary>
    ///     Validates that every original deployment fixture is drawn.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(DeploymentFixtures))]
    public void PlantUml_Deployment_Fixtures_AreDrawn(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", name + ".puml")));

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("deployment", document.DiagramType);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates the facts of deployment diagrams: the leaf elements (notes not counted), the links, the containers,
    ///     and the title.
    /// </summary>
    [Fact]
    public void PlantUml_Deployment_Facts_CountElementsLinksAndContainers()
    {
        // Act
        var nodes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "01-nodes.puml")));
        var containers = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "03-containers.puml")));
        var notes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "05-notes-colors.puml")));
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "06-left-to-right.puml")));

        // Assert
        Assert.Equal((4, 3, 0), (nodes.NodeCount, nodes.EdgeCount, nodes.SubgraphCount));
        Assert.Equal((6, 3, 8), (containers.NodeCount, containers.EdgeCount, containers.SubgraphCount));
        Assert.Equal((10, 5, 1), (notes.NodeCount, notes.EdgeCount, notes.SubgraphCount));
        Assert.Equal((5, 4, 1), (page.NodeCount, page.EdgeCount, page.SubgraphCount));
        Assert.Equal("Deployment", page.Title);
    }

    /// <summary>
    ///     Validates that two layouts of the same deployment document give the same scene, and that the diagram's
    ///     scale is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_Deployment_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "03-containers.puml"));
        var document = PlantUmlDocument.Parse(text);
        var scaled = PlantUmlDocument.Parse(text.Replace("@startuml\n", "@startuml\nscale 2\n", StringComparison.Ordinal));

        // Act
        var first = document.LayoutScene();
        var second = document.LayoutScene();
        var larger = scaled.LayoutScene();

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(first), PlantUmlTestHelpers.Describe(second));
        Assert.Equal((1.0, 2.0), (first.Scale, larger.Scale));
        Assert.Equal(first.ViewBox, larger.ViewBox);
    }

    /// <summary>
    ///     Validates that a deployment diagram with a statement that is not drawn is refused at that statement.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    [Theory]
    [InlineData("node N\narchimate #Technology A <<technology-node>>", 3)]
    [InlineData("node N\nprocess P {\nport X\n}", 4)]
    public void PlantUml_Deployment_UnsupportedStatement_IsRefused(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a malformed deployment diagram fails with a located syntax error naming the line and a hint:
    ///     a person that holds elements (PlantUML refuses it too), an unclosed container, and a statement of a class
    ///     diagram.
    /// </summary>
    [Fact]
    public void PlantUml_Deployment_SyntaxErrors_AreLocated()
    {
        // Act
        var holder = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nnode N\nperson P {\nnode Q\n}\n@enduml\n"));
        var unclosed = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nnode N\nstack S {\nnode Q\n@enduml\n"));
        var mixing = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nnode N\nclass C\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (holder.Code, holder.Line));
        Assert.False(string.IsNullOrEmpty(holder.Hint));
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (unclosed.Code, unclosed.Line));
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (mixing.Code, mixing.Line));
        Assert.Contains("allowmixing", mixing.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a canceled render of a deployment diagram stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUml_Deployment_Render_ObservesCancellation()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "03-containers.puml")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(cancellationToken: source.Token));
    }

    /// <summary>
    ///     Validates that every deployment symbol has its own drawing: an outline for each element but a label (a hexagon
    ///     with the outline PlantUML's Graphviz pipeline draws), and a circle drawn as an interface.
    /// </summary>
    [Fact]
    public void PlantUml_Deployment_Symbols_HaveTheirOwnDrawing()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "deployment", "02-symbols.puml")));
        var circle = PlantUmlDocument.Parse("@startuml\nnode N\ncircle C\nN --> C\n@enduml\n");

        // Act
        var scene = document.LayoutScene();
        var circleScene = circle.LayoutScene();
        var model = Assert.IsType<DescriptionModel>(document.Diagram);

        // Assert
        var outlined = scene.Items.Where(i => i.Role == "description").Select(i => i.Id!).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(model.Elements.Where(e => e.Symbol != DescriptionSymbol.Label).Select(e => e.Id).Order(StringComparer.Ordinal), outlined);
        Assert.Contains(scene.Items, i => i is SceneText { Role: "description-name", Id: "Label" });
        var ring = circleScene.Items.OfType<ScenePath>().Single(p => p.Role == "description" && p.Id == "C");
        Assert.Equal(2 * DescriptionRenderer.InterfaceRadius, Scene.BoundsOf([ring])!.Value.Width, 3);
    }
}
