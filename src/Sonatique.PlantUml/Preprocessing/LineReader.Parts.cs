// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Keeps the lines between <c>!startsub</c> and <c>!endsub</c> as a part, and gives them without the two marks
///     (PlantUML's <c>CodeIteratorSub</c>).
/// </summary>
/// <remarks>
///     The reader stands below all others that look at directives, so as in PlantUML a part counts also in a branch that
///     does not run and in the body of a procedure. PlantUML ends the text at a part without lines; here it goes on.
/// </remarks>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
internal sealed class PartReader(LineReader source, PreprocessorRun run) : UpperReader(source)
{
    /// <summary>The lines of the last part.</summary>
    private IReadOnlyList<SourceStatement> _part = [];

    /// <summary>The index of the line of the part that comes next; behind the last one, the reader below goes on.</summary>
    private int _index;

    /// <summary>Gets a value indicating whether the next line is one of a part.</summary>
    private bool IsInPart => _index < _part.Count;

    /// <inheritdoc/>
    public override int Position => IsInPart ? -1 : Source.Position;

    /// <inheritdoc/>
    public override SourceStatement? Peek()
    {
        while (!IsInPart)
        {
            if (Source.Peek() is not { } line || PreprocessorRun.KindOf(line.Text) != LineKind.StartPart)
            {
                return Source.Peek();
            }

            // (it leaves the reader below at the !endsub)
            (_part, _index) = (run.ReadPart(line, Source), 0);
            Source.Next();
        }

        return _part[_index];
    }

    /// <inheritdoc/>
    public override void Next()
    {
        if (IsInPart)
        {
            _index++;
        }
        else
        {
            Source.Next();
        }
    }

    /// <inheritdoc/>
    public override void GoTo(int position, PlantUmlLocation location)
    {
        if (IsInPart || position < 0)
        {
            // PlantUML leaves out the further turns, or never ends
            throw SvekSyntax.Error(
                "a loop cannot go back in a '!startsub' part, or into one",
                location,
                "put the '!startsub' and the '!endsub' into the loop, or write the lines of the loop outside the part");
        }

        Source.GoTo(position, location);
    }
}
