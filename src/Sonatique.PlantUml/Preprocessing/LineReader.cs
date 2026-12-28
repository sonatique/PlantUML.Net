// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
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
    ///     Goes back to a line, as a loop does.
    /// </summary>
    /// <param name="position">A value of <see cref="Position"/>.</param>
    /// <param name="location">The place that a refusal gets.</param>
    /// <exception cref="PlantUmlException">Thrown when the loops went back too often, or the lines need too much work.</exception>
    public abstract void GoTo(int position, PlantUmlLocation location);
}

/// <summary>
///     The lowest reader, which gives the lines of a list (PlantUML's <c>CodeIteratorImpl</c>).
/// </summary>
/// <param name="lines">The lines.</param>
/// <param name="run">The run.</param>
internal sealed class ListReader(IReadOnlyList<SourceStatement> lines, PreprocessorRun run) : LineReader
{
    /// <summary>How often all loops of the lines together may go back, as in PlantUML.</summary>
    private const int MaxJumps = 999;

    /// <summary>The units of a line that is read again, on top of one for each character.</summary>
    private const long UnitsOfLine = 20;

    /// <summary>The index of the line that comes next.</summary>
    private int _index;

    /// <summary>How often the loops went back.</summary>
    private int _jumps;

    /// <summary>
    ///     Gets the units of a line that is read again: in the next turn of a loop, in a call, or by an include. Its blanks
    ///     count too, because they are copied with it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The units.</returns>
    public static long UnitsOf(SourceStatement line) => UnitsOfLine + line.WholeLength;

    /// <inheritdoc/>
    public override int Position => _index;

    /// <inheritdoc/>
    public override SourceStatement? Peek() => _index < lines.Count ? lines[_index] : null;

    /// <inheritdoc/>
    public override void Next() => _index++;

    /// <inheritdoc/>
    public override void GoTo(int position, PlantUmlLocation location)
    {
        if (++_jumps > MaxJumps)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the loops go back more than {MaxJumps} times"),
                location,
                "check that the condition of a '!while' stops being true; PlantUML has the same limit");
        }

        // The lines of the turn that ended stand for those of the next one, which are paid before they run
        var units = 0L;
        for (var i = position; i < _index; i++)
        {
            units += UnitsOf(lines[i]);
        }

        run.Charge(units, location);
        _index = position;
    }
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
    public override void GoTo(int position, PlantUmlLocation location) => Source.GoTo(position, location);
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
