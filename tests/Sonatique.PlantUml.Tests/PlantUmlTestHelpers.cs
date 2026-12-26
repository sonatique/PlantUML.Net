using System.Text.Json;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Shared helpers of the PlantUML tests: report collection and the comparison of scenes.
/// </summary>
internal static class PlantUmlTestHelpers
{
    /// <summary>A small legacy activity diagram, a known type that this version does not draw.</summary>
    public const string UnsupportedText = "@startuml\n(*) --> First\nFirst --> Second\n@enduml\n";

    /// <summary>
    ///     Creates render options that collect every report.
    /// </summary>
    /// <param name="strict">Whether the first unsupported feature throws.</param>
    /// <returns>The options and the lists the reports go to.</returns>
    public static (PlantUmlRenderOptions Options, List<PlantUmlDiagnostic> Warnings, List<PlantUmlUnsupportedFeature> Unsupported) Collecting(bool strict = false)
    {
        var warnings = new List<PlantUmlDiagnostic>();
        var unsupported = new List<PlantUmlUnsupportedFeature>();
        var options = new PlantUmlRenderOptions
        {
            WarningHandler = warnings.Add,
            UnsupportedFeatureHandler = unsupported.Add,
            ThrowOnUnsupportedFeature = strict,
        };
        return (options, warnings, unsupported);
    }

    /// <summary>
    ///     Writes a scene out in full, so that two scenes can be compared: records with lists compare by reference.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <returns>Every value of the scene.</returns>
    public static string Describe(Scene scene) =>
        JsonSerializer.Serialize(new { scene.ViewBox, scene.Background, scene.Scale, Items = scene.Items.Cast<object>() });
}
