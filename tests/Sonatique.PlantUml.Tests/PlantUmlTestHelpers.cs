using System.Text.Json;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Shared helpers of the PlantUML tests: a diagram that is not drawn and the comparison of scenes.
/// </summary>
internal static class PlantUmlTestHelpers
{
    /// <summary>A small legacy activity diagram, a known type that this version does not draw.</summary>
    public const string UnsupportedText = "@startuml\n(*) --> First\nFirst --> Second\n@enduml\n";

    /// <summary>
    ///     Writes a scene out in full, so that two scenes can be compared: records with lists compare by reference.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <returns>Every value of the scene.</returns>
    public static string Describe(Scene scene) =>
        JsonSerializer.Serialize(new { scene.ViewBox, scene.Background, scene.Scale, Items = scene.Items.Cast<object>() });
}
