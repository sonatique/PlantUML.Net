using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System integration tests for class and object diagrams: from text to a scene.
/// </summary>
public class PlantUmlClassIntegrationTests
{
    /// <summary>
    ///     Gets the names of the class fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> ClassFixtures() => PlantUmlReferenceShapeTests.FixturesOf("class");

    /// <summary>
    ///     Gets the names of the object fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> ObjectFixtures() => PlantUmlReferenceShapeTests.FixturesOf("object");

    /// <summary>
    ///     Validates that a class diagram is painted with PlantUML's default colors: a white background, light grey
    ///     classes, the green spot of a class, and the purple spot of an interface.
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_Class_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nclass Car\ninterface Drivable\nDrivable <|.. Car\n@enduml\n");

        // Act
        var scene = document.LayoutScene(cancellationToken: CancellationToken.None);

        // Assert
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "class" && p.Id == "Car").Fill);
        Assert.Equal(new Rgba32(0xAD, 0xD1, 0xB2, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "class-spot" && p.Id == "Car").Fill);
        Assert.Equal(new Rgba32(0xB4, 0xA7, 0xE5, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "class-spot" && p.Id == "Drivable").Fill);
    }

    /// <summary>
    ///     Validates that every original class fixture renders with the features it uses drawn: no unsupported feature,
    ///     no warning, a scene that is not empty.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(ClassFixtures))]
    public void PlantUml_Class_Fixtures_RenderWithoutReports(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", name + ".puml")));
        var (options, warnings, unsupported) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var scene = document.LayoutScene(options, CancellationToken.None);

        // Assert
        Assert.Equal("class", document.DiagramType);
        Assert.True(document.IsSupported);
        Assert.Empty(warnings);
        Assert.Empty(unsupported);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates that every original object fixture renders with the features it uses drawn, as an object diagram.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(ObjectFixtures))]
    public void PlantUml_Object_Fixtures_RenderWithoutReports(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "object", name + ".puml")));
        var (options, warnings, unsupported) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var scene = document.LayoutScene(options, CancellationToken.None);

        // Assert
        Assert.Equal("object", document.DiagramType);
        Assert.True(document.IsSupported);
        Assert.Empty(warnings);
        Assert.Empty(unsupported);
        Assert.True(scene.ViewBox.Width > 20 && scene.ViewBox.Height > 20);
    }

    /// <summary>
    ///     Validates the facts of class and object diagrams: entities, links (note links not counted), packages, and the
    ///     title.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Facts_CountEntitiesLinksAndPackages()
    {
        // Act
        var packages = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "09-packages.puml")));
        var notes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "10-notes.puml")));
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "13-page.puml")));
        var objects = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "object", "02-map.puml")));

        // Assert
        Assert.Equal((6, 4, 7), (packages.NodeCount, packages.EdgeCount, packages.SubgraphCount));
        Assert.Equal((2, 1, 0), (notes.NodeCount, notes.EdgeCount, notes.SubgraphCount));
        Assert.Equal("Billing model", page.Title);
        Assert.Equal((2, 1, 0), (objects.NodeCount, objects.EdgeCount, objects.SubgraphCount));
    }

    /// <summary>
    ///     Validates that two layouts of the same document give the same scene, and that the diagram's scale
    ///     is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "06-relations.puml"));
        var document = PlantUmlDocument.Parse(text);
        var scaled = PlantUmlDocument.Parse(text.Replace("@startuml\n", "@startuml\nscale 2\n", StringComparison.Ordinal));

        // Act
        var first = document.LayoutScene(cancellationToken: CancellationToken.None);
        var second = document.LayoutScene(cancellationToken: CancellationToken.None);
        var larger = scaled.LayoutScene(cancellationToken: CancellationToken.None);

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(first), PlantUmlTestHelpers.Describe(second));
        Assert.Equal((1.0, 2.0), (first.Scale, larger.Scale));
        Assert.Equal(first.ViewBox, larger.ViewBox);
    }

    /// <summary>
    ///     Validates that statements that are read but not drawn are reported at their lines with a stable code, drawn
    ///     without them, and fail in strict mode.
    /// </summary>
    [Fact]
    public void PlantUml_Class_UnsupportedStatements_AreReported()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nclass A\nclass B\nA }o-- B\nA \"r\" --> /role B\ntogether {\nclass C\n}\n@enduml\n");
        var (options, _, unsupported) = PlantUmlTestHelpers.Collecting();
        var (strict, _, _) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var scene = document.LayoutScene(options, CancellationToken.None);
        var ex = Assert.Throws<PlantUmlUnsupportedFeatureException>(() => document.LayoutScene(strict, CancellationToken.None));

        // Assert
        Assert.Equal([4, 5, 6], unsupported.Select(u => u.Location.Line));
        Assert.All(unsupported, u => Assert.Equal(PlantUmlDiagnosticCodes.StatementUnsupported, u.Feature));
        Assert.Equal(PlantUmlDiagnosticCodes.StatementUnsupported, ex.Feature);
        Assert.True(scene.ViewBox.Width > 20);
    }

    /// <summary>
    ///     Validates that a malformed class diagram fails with a located syntax error naming the line, the column, and a
    ///     hint, and that mixing an element of another diagram type is refused with the <c>allowmixing</c> hint.
    /// </summary>
    [Fact]
    public void PlantUml_Class_SyntaxErrors_AreLocated()
    {
        // Act
        var unclosed = Assert.Throws<PlantUmlSyntaxException>(() => PlantUmlDocument.Parse("@startuml\nclass A\nclass B {\n+ x : int\n@enduml\n"));
        var mixed = Assert.Throws<PlantUmlSyntaxException>(() => PlantUmlDocument.Parse("@startuml\nclass A\nactor B\n@enduml\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, unclosed.Code);
        Assert.Equal((3, 1), (unclosed.Location.Line, unclosed.Location.Column));
        Assert.Contains("}", unclosed.Hint, StringComparison.Ordinal);
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, mixed.Code);
        Assert.Equal(3, mixed.Location.Line);
        Assert.Contains("allowmixing", mixed.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a canceled render stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Render_ObservesCancellation()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "09-packages.puml")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(cancellationToken: source.Token));
    }

    /// <summary>
    ///     Validates that an object diagram draws its objects without spots and its map as a table of its entries.
    /// </summary>
    [Fact]
    public void PlantUml_Object_MapAndObject_AreDrawn()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "object", "02-map.puml")));

        // Act
        var scene = document.LayoutScene(cancellationToken: CancellationToken.None);
        var model = Assert.IsType<ClassModel>(document.Diagram);

        // Assert
        Assert.DoesNotContain(scene.Items, i => i.Role == "class-spot");
        Assert.Equal(["http", "https", "ssh"], scene.Items.OfType<SceneText>().Where(t => t.Role == "map-key").Select(t => string.Concat(t.Runs.Select(r => r.Text))));
        Assert.Equal(["80", "443", "22"], scene.Items.OfType<SceneText>().Where(t => t.Role == "map-value").Select(t => string.Concat(t.Runs.Select(r => r.Text))));
        Assert.Equal(ClassKind.Map, model.Entities.Single(e => e.Id == "Ports").Kind);
    }
}
