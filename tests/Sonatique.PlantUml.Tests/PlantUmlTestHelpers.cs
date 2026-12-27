using System.Text.Json;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Shared helpers of the PlantUML tests: a diagram that is not drawn, the comparison of scenes, and work on a small stack.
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

    /// <summary>
    ///     Does work on a thread with a stack of 1 MB.
    /// </summary>
    /// <remarks>
    ///     The memory stands for the time, which a test on a busy machine cannot rely on. The token only ends a test that
    ///     would run for very long.
    /// </remarks>
    /// <param name="work">The work.</param>
    /// <returns>The error, or null, and the bytes that the work allocated.</returns>
    public static (Exception? Error, long Bytes) OnSmallStack(Action<CancellationToken> work)
    {
        (Exception? Error, long Bytes) result = default;
        var thread = new Thread(
            () =>
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                var error = Record.Exception(() => work(limit.Token));
                result = (error, GC.GetAllocatedBytesForCurrentThread());
            },
            1 << 20);
        thread.Start();
        thread.Join();
        return result;
    }
}
