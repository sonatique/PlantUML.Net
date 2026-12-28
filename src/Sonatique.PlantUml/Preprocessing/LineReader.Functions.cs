// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Takes the declarations of functions and procedures out of the lines (PlantUML's
///     <c>CodeIteratorReturnFunction</c> and <c>CodeIteratorProcedure</c>).
/// </summary>
/// <remarks>
///     The reader stands below that of the conditions, so as in PlantUML a declaration counts also in a branch that does
///     not run, and the lines of a body are not looked at before the call.
/// </remarks>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
internal sealed class DeclarationReader(LineReader source, PreprocessorRun run) : UpperReader(source)
{
    /// <inheritdoc/>
    public override SourceStatement? Peek()
    {
        for (; Source.Peek() is { } line; Source.Next())
        {
            if (PreprocessorRun.KindOf(line.Text) is not (LineKind.Function or LineKind.Procedure))
            {
                return line;
            }

            // (it takes its body from the reader below, and leaves the last line)
            run.Declare(line, Source);
        }

        return null;
    }
}
