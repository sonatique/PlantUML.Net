using System.Text.Json;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Syntax;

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
    ///     Reads statements as a loop, a procedure or an included file makes them: several can have one place, and the lines
    ///     can go backwards.
    /// </summary>
    /// <param name="lines">The line table of the text or the file that has them, or null for a text.</param>
    /// <param name="statements">The statements, each with the line that all its characters come from.</param>
    /// <returns>The document.</returns>
    public static PlantUmlDocument ParseStatements(SourceLines? lines, params (int Line, string Text)[] statements)
    {
        lines ??= new SourceLines(new string('\n', 20));
        return ParseStatements([.. statements.Select(s => (lines, s.Line, s.Text))]);
    }

    /// <summary>
    ///     Reads statements of several texts: the diagram and its included files.
    /// </summary>
    /// <param name="statements">The statements, each with its line table and its line.</param>
    /// <returns>The document.</returns>
    public static PlantUmlDocument ParseStatements(params (SourceLines Lines, int Line, string Text)[] statements)
    {
        var made = statements.Select(s => new SourceStatement(s.Text, [.. Enumerable.Repeat(s.Lines.StartOf(s.Line - 1), s.Text.Length + 1)], s.Lines));
        return PlantUmlDocument.ParseBlock(new DiagramBlock("uml", new PlantUmlLocation(1, 1), [.. made]), [], PlantUmlLimits.Default, default);
    }

    /// <summary>
    ///     Does work on a thread with a small stack.
    /// </summary>
    /// <remarks>
    ///     The memory stands for the time, which a test on a busy machine cannot rely on. The token only ends a test that
    ///     would run for very long.
    /// </remarks>
    /// <param name="work">The work.</param>
    /// <param name="size">The size of the stack in bytes: 1 MB, which a caller has at least.</param>
    /// <returns>The error, or null, and the bytes that the work allocated.</returns>
    public static (Exception? Error, long Bytes) OnSmallStack(Action<CancellationToken> work, int size = 1 << 20)
    {
        (Exception? Error, long Bytes) result = default;
        var thread = new Thread(
            () =>
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                var error = Record.Exception(() => work(limit.Token));
                result = (error, GC.GetAllocatedBytesForCurrentThread());
            },
            size);
        thread.Start();
        thread.Join();
        return result;
    }
}
