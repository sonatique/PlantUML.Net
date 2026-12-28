// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Takes the declarations of macros with parameters out of the lines (PlantUML's <c>CodeIteratorLegacyDefine</c>).
/// </summary>
/// <remarks>
///     The reader stands above that of the conditions, so a macro in a branch that does not run is not declared. As in
///     PlantUML the lines of a <c>!definelong</c> are those below the conditions, which are carried out at the call only.
/// </remarks>
/// <param name="source">The reader below.</param>
/// <param name="bodies">The reader that gives the lines of the macros. It stands at the same line.</param>
/// <param name="run">The run.</param>
internal sealed class MacroReader(LineReader source, LineReader bodies, PreprocessorRun run) : UpperReader(source)
{
    /// <inheritdoc/>
    public override SourceStatement? Peek()
    {
        for (; Source.Peek() is { } line; Source.Next())
        {
            if (PreprocessorRun.KindOf(line.Text) is not (LineKind.Macro or LineKind.LongMacro))
            {
                return line;
            }

            run.Declare(line, bodies);
        }

        return null;
    }
}
