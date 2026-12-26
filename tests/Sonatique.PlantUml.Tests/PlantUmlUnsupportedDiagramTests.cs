using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System tests for the diagram types that are recognized but not drawn: the empty, transparent scene, the report,
///     and strict mode.
/// </summary>
public class PlantUmlUnsupportedDiagramTests
{
    /// <summary>
    ///     Validates that a type that is not drawn gives an empty, transparent 20 by 20 scene and reports
    ///     <c>plantuml-diagram-unsupported</c> at the construct it was recognized by.
    /// </summary>
    [Fact]
    public void PlantUml_UnsupportedType_RendersEmptyPictureAndReports()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(PlantUmlTestHelpers.UnsupportedText);
        var (options, warnings, unsupported) = PlantUmlTestHelpers.Collecting();

        // Act
        var scene = document.LayoutScene(options, CancellationToken.None);

        // Assert
        Assert.Equal(new SceneRect(0, 0, 20, 20), scene.ViewBox);
        Assert.Null(scene.Background);
        Assert.Empty(scene.Items);
        Assert.Empty(warnings);
        var report = Assert.Single(unsupported);
        Assert.Equal((PlantUmlDiagnosticCodes.DiagramUnsupported, new PlantUmlLocation(null, 2, 1)), (report.Feature, report.Location));
        Assert.Contains("activity-legacy", report.Message, StringComparison.Ordinal);
        Assert.NotNull(report.Hint);
    }

    /// <summary>
    ///     Validates that strict mode throws for a type that is not drawn after delivering its report.
    /// </summary>
    [Fact]
    public void PlantUml_UnsupportedType_StrictThrows()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(PlantUmlTestHelpers.UnsupportedText);
        var (options, _, unsupported) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var ex = Assert.Throws<PlantUmlUnsupportedFeatureException>(() => document.LayoutScene(options, CancellationToken.None));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.DiagramUnsupported, ex.Feature);
        Assert.Single(unsupported);
    }
}
