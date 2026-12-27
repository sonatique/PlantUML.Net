// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Gives the lines of a text one after the other (PlantUML's <c>CodeIterator</c>).
/// </summary>
/// <remarks>
///     The readers stand on top of each other. Each one looks at the lines of the one below it, carries out those that it
///     knows, and passes the others on. Their order decides what a text means: a reader sees only what those below it
///     leave. A chain is used by one run on one thread.
/// </remarks>
internal abstract class LineReader
{
    /// <summary>
    ///     Gets the position of the line that comes next, for <see cref="GoTo"/>.
    /// </summary>
    public abstract int Position { get; }

    /// <summary>
    ///     Gets the line that comes next. What stands before it for this reader is carried out first, once.
    /// </summary>
    /// <returns>The line, or null at the end.</returns>
    public abstract SourceStatement? Peek();

    /// <summary>
    ///     Passes over the line that comes next.
    /// </summary>
    public abstract void Next();

    /// <summary>
    ///     Goes back or forth to a line, as a loop does.
    /// </summary>
    /// <param name="position">A value of <see cref="Position"/>.</param>
    public abstract void GoTo(int position);
}

/// <summary>
///     The lowest reader, which gives the lines of a list (PlantUML's <c>CodeIteratorImpl</c>).
/// </summary>
/// <param name="lines">The lines.</param>
internal sealed class ListReader(IReadOnlyList<SourceStatement> lines) : LineReader
{
    /// <summary>The index of the line that comes next.</summary>
    private int _index;

    /// <inheritdoc/>
    public override int Position => _index;

    /// <inheritdoc/>
    public override SourceStatement? Peek() => _index < lines.Count ? lines[_index] : null;

    /// <inheritdoc/>
    public override void Next() => _index++;

    /// <inheritdoc/>
    public override void GoTo(int position) => _index = position;
}

/// <summary>
///     A reader on top of another one (PlantUML's <c>AbstractCodeIterator</c>).
/// </summary>
/// <param name="source">The reader below.</param>
internal abstract class UpperReader(LineReader source) : LineReader
{
    /// <summary>
    ///     Gets the reader below.
    /// </summary>
    protected LineReader Source { get; } = source;

    /// <inheritdoc/>
    public override int Position => Source.Position;

    /// <inheritdoc/>
    public override void Next() => Source.Next();

    /// <inheritdoc/>
    public override void GoTo(int position) => Source.GoTo(position);
}

/// <summary>
///     Carries out the assignments <c>!$name = value</c> (PlantUML's <c>CodeIteratorAffectation</c>).
/// </summary>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
internal sealed class AssignmentReader(LineReader source, PreprocessorRun run) : UpperReader(source)
{
    /// <inheritdoc/>
    public override SourceStatement? Peek()
    {
        while (Source.Peek() is { } line)
        {
            if (PreprocessorRun.KindOf(line.Text) != LineKind.Assignment)
            {
                return line;
            }

            // (a JSON value takes the lines after it from the reader below, and leaves the last one)
            run.Assign(line, Source);
            Source.Next();
        }

        return null;
    }
}
