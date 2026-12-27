// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     An <c>!if</c>, <c>!ifdef</c> or <c>!ifndef</c> whose <c>!endif</c> did not come yet (PlantUML's
///     <c>ExecutionContextIf</c>).
/// </summary>
/// <param name="line">Its line.</param>
/// <param name="isRunning">Whether its first branch runs.</param>
/// <param name="isDone">Whether no later branch can run any more: one did, or the block stands in a branch that does not run.</param>
internal sealed class OpenCondition(SourceStatement line, bool isRunning, bool isDone)
{
    /// <summary>
    ///     Gets the line of the <c>!if</c>.
    /// </summary>
    public SourceStatement Line { get; } = line;

    /// <summary>
    ///     Gets or sets a value indicating whether the branch that is open runs.
    /// </summary>
    public bool IsRunning { get; set; } = isRunning;

    /// <summary>
    ///     Gets or sets a value indicating whether no later branch can run any more. As in PlantUML an <c>!else</c> does not
    ///     count, so that a second one runs too.
    /// </summary>
    public bool IsDone { get; set; } = isDone;
}

/// <summary>
///     Leaves out the branches that do not run (PlantUML's <c>CodeIteratorIf</c>).
/// </summary>
/// <remarks>
///     In a branch that does not run, only the blocks are counted. PlantUML works out an <c>!ifdef</c> there, and the
///     <c>!elseif</c> of an inner <c>!if</c>, and fails when it cannot.
/// </remarks>
/// <param name="source">The reader below.</param>
/// <param name="run">The run.</param>
/// <param name="open">The conditions that are open, the last one on top.</param>
internal sealed class ConditionReader(LineReader source, PreprocessorRun run, Stack<OpenCondition> open) : UpperReader(source)
{
    /// <inheritdoc/>
    public override SourceStatement? Peek()
    {
        for (; Source.Peek() is { } line; Source.Next())
        {
            var isHidden = open.TryPeek(out var condition) && !condition.IsRunning;
            var kind = PreprocessorRun.KindOf(line.Text);
            if (kind == LineKind.If)
            {
                var holds = !isHidden && run.Holds(line);
                open.Push(new OpenCondition(line, holds, isHidden || holds));
            }
            else if (kind is LineKind.ElseIf or LineKind.Else or LineKind.EndIf)
            {
                if (condition is null)
                {
                    throw PreprocessorRun.NotOpen(line, "if");
                }

                if (kind == LineKind.EndIf)
                {
                    open.Pop();
                    continue;
                }

                condition.IsRunning = !condition.IsDone && (kind == LineKind.Else || run.Holds(line));
                condition.IsDone |= condition.IsRunning && kind == LineKind.ElseIf;
            }
            else if (!isHidden)
            {
                return line;
            }
        }

        return null;
    }
}
