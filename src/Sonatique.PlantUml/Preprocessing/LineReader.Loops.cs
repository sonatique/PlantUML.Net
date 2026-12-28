// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Repeats the lines of one kind of loop.
/// </summary>
/// <remarks>
///     A loop without a turn looks for its end only: loops of the other kind in it do not count. The loops that are open
///     belong to the reader, so a loop cannot end in another file. PlantUML would go back to a line of the wrong one.
/// </remarks>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
/// <param name="start">The kind of the lines that start a loop.</param>
/// <param name="end">The kind of the lines that end one.</param>
internal abstract class LoopReader(LineReader source, PreprocessorRun run, LineKind start, LineKind end) : UpperReader(source)
{
    /// <summary>The loops that are open, with the position of their first line and what starts the next turn.</summary>
    private readonly Stack<(SourceStatement Line, int Position, Func<bool> StartTurn)> _open = [];

    /// <inheritdoc/>
    public override SourceStatement? Peek()
    {
        for (; Source.Peek() is { } line; Source.Next())
        {
            // (this method is on the stack twice for each call that stands in a condition, so it has few locals)
            var kind = PreprocessorRun.KindOf(line.Text);
            if (kind == start)
            {
                Open(line);
            }
            else if (kind == end)
            {
                StartTurnOrClose(line);
            }
            else
            {
                return line;
            }
        }

        CheckEnd();
        return null;
    }

    /// <summary>
    ///     Starts the first turn of a loop, or passes over its lines.
    /// </summary>
    /// <param name="line">The line that starts it.</param>
    private void Open(SourceStatement line)
    {
        var startTurn = Begin(line);
        _open.Push((line, Source.Position, startTurn));
        if (!startTurn() && FindEnd())
        {
            _open.Pop();
        }
    }

    /// <summary>
    ///     Goes back to the start of the last loop, or closes it when it has no turn any more.
    /// </summary>
    /// <param name="line">The line that ends it.</param>
    private void StartTurnOrClose(SourceStatement line)
    {
        if (!_open.TryPeek(out var loop))
        {
            throw PreprocessorRun.NotOpen(line, WordOf(start));
        }

        if (loop.StartTurn())
        {
            Source.GoTo(loop.Position, line.Location);
        }
        else
        {
            _open.Pop();
        }
    }

    /// <summary>
    ///     Checks at the end of the lines that no loop is open.
    /// </summary>
    private void CheckEnd()
    {
        if (_open.TryPeek(out var last))
        {
            // The end can stand in an !if that hides it
            run.CheckConditions();
            throw PreprocessorRun.NotClosed(last.Line, WordOf(end));
        }
    }

    /// <summary>
    ///     Reads the line that starts a loop.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>What starts a turn, or gives false when there is none any more.</returns>
    protected abstract Func<bool> Begin(SourceStatement line);

    /// <summary>
    ///     Gets the word of a kind of line, as PlantUML writes it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The word.</returns>
    private static string WordOf(LineKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>
    ///     Goes from the first line of a loop to its last one.
    /// </summary>
    /// <returns>False when the lines end before.</returns>
    private bool FindEnd()
    {
        for (var level = 1; level > 0;)
        {
            Source.Next();
            if (Source.Peek() is not { } line)
            {
                return false;
            }

            var kind = PreprocessorRun.KindOf(line.Text);
            level += kind == start ? 1 : kind == end ? -1 : 0;
        }

        return true;
    }
}

/// <summary>
///     Repeats the lines of <c>!while condition</c> (PlantUML's <c>CodeIteratorWhile</c>).
/// </summary>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
internal sealed class WhileReader(LineReader source, PreprocessorRun run) : LoopReader(source, run, LineKind.While, LineKind.EndWhile)
{
    /// <summary>The run.</summary>
    private readonly PreprocessorRun _run = run;

    /// <inheritdoc/>
    protected override Func<bool> Begin(SourceStatement line) => () => _run.Holds(line);
}

/// <summary>
///     Repeats the lines of <c>!foreach $name in value</c> for the items of a list or the keys of an object (PlantUML's
///     <c>CodeIteratorForeach</c>).
/// </summary>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
internal sealed class ForeachReader(LineReader source, PreprocessorRun run) : LoopReader(source, run, LineKind.Foreach, LineKind.EndFor)
{
    /// <summary>The run.</summary>
    private readonly PreprocessorRun _run = run;

    /// <inheritdoc/>
    protected override Func<bool> Begin(SourceStatement line)
    {
        var (name, value) = _run.ReadForeach(line);
        var next = 0;
        return () =>
        {
            var item = value switch
            {
                JsonArray list when next < list.Items.Count => list.Items[next],
                JsonObject map when next < map.Members.Count => map.Members[next].Key,
                _ => null,
            };
            next++;
            if (item is not null)
            {
                _run.Set(name, () => PreprocessorValue.Of(item), VariableScope.Global, line.Location);
            }

            return item is not null;
        };
    }
}
