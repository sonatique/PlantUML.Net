using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System integration tests for activity diagrams: from text to a scene.
/// </summary>
public class PlantUmlActivityIntegrationTests
{
    /// <summary>
    ///     Gets the names of the activity fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> Fixtures() => PlantUmlReferenceLayoutTests.ActivityFixtures();

    /// <summary>
    ///     Validates that an activity diagram is painted with PlantUML's default colors: a white background, light
    ///     grey actions, and a dark start node.
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_Activity_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nstart\n:Open the file;\nstop\n@enduml\n");

        // Act
        var scene = document.LayoutScene(cancellationToken: CancellationToken.None);

        // Assert
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "activity").Fill);
        Assert.Equal(new Rgba32(0x22, 0x22, 0x22, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "start").Fill);
    }

    /// <summary>
    ///     Validates that every original fixture renders with the features it uses drawn: no unsupported feature, no
    ///     warning, a scene that is not empty.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void PlantUml_Activity_Fixtures_RenderWithoutReports(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", name + ".puml")));
        var (options, warnings, unsupported) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var scene = document.LayoutScene(options, CancellationToken.None);

        // Assert
        Assert.Equal("activity", document.DiagramType);
        Assert.True(document.IsSupported);
        Assert.Empty(warnings);
        Assert.Empty(unsupported);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates the facts of an activity diagram: nodes, arrows, groups and the title.
    /// </summary>
    [Fact]
    public void PlantUml_Activity_Facts_CountNodesArrowsAndGroups()
    {
        // Act
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", "16-page.puml")));
        var partition = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", "12-partition.puml")));

        // Assert
        Assert.Equal("Order handling", page.Title);
        Assert.Equal((3, 2, 0), (page.NodeCount, page.EdgeCount, page.SubgraphCount));
        Assert.Equal((5, 4, 2), (partition.NodeCount, partition.EdgeCount, partition.SubgraphCount));
    }

    /// <summary>
    ///     Validates that two layouts of the same document give the same scene, and that the diagram's scale
    ///     is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_Activity_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", "08-fork.puml"));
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
    ///     Validates that statements that are not drawn are reported at their lines, drawn without them, and fail in
    ///     strict mode.
    /// </summary>
    [Fact]
    public void PlantUml_Activity_UnsupportedStatements_AreReported()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nstart\n:one|\ngoto there\n:two;\nstop\n@enduml\n");
        var (options, _, unsupported) = PlantUmlTestHelpers.Collecting();
        var (strict, _, _) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var scene = document.LayoutScene(options, CancellationToken.None);
        var ex = Assert.Throws<PlantUmlUnsupportedFeatureException>(() => document.LayoutScene(strict, CancellationToken.None));

        // Assert
        Assert.Equal([3, 4], unsupported.Select(u => u.Location.Line));
        Assert.All(unsupported, u => Assert.Equal(PlantUmlDiagnosticCodes.StatementUnsupported, u.Feature));
        Assert.Equal(PlantUmlDiagnosticCodes.StatementUnsupported, ex.Feature);
        Assert.True(scene.ViewBox.Width > 20);
    }

    /// <summary>
    ///     Validates that a malformed diagram fails with a located syntax error naming the line, the column and a hint.
    /// </summary>
    [Fact]
    public void PlantUml_Activity_SyntaxError_IsLocated()
    {
        // Act
        var ex = Assert.Throws<PlantUmlSyntaxException>(() => PlantUmlDocument.Parse("@startuml\nstart\nif (x) then\n:a;\nstop\n@enduml\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal((3, 1), (ex.Location.Line, ex.Location.Column));
        Assert.Contains("endif", ex.Hint, StringComparison.Ordinal);
    }
}
