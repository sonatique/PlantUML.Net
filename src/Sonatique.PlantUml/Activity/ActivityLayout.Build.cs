// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Activity;

/// <content>
///     The composition of the instruction tree into tiles (PlantUML's <c>createFtile</c> methods and its chain of
///     tile factories).
/// </content>
internal sealed partial class ActivityLayout
{
    /// <summary>
    ///     Builds the tile of a list: its instructions stacked with the arrows between them.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="isRoot">Whether the list is the root of the diagram.</param>
    /// <returns>The tile.</returns>
    private Tile BuildList(ActivityList list, bool isRoot = false)
    {
        Tick();

        // A note written before the first instruction is a step of its own. PlantUML draws the first of several, none of
        // a list without an instruction, and none of a list without a swimlane when the diagram has several. A floating
        // note has no way out, so one more could only cut the flow
        Tile? result = null;
        var isCut = list.Notes.Any(n => n.Floating);
        foreach (var note in isCut ? list.Notes.Take(Math.Min(1, list.Items.Count)) : list.Notes)
        {
            var step = new NoteAloneTile(this, note, list.Lane ?? note.Lane);
            result = result is null ? step : Assembly(result, step);
        }

        if (list.Items.Count == 0 && result is null)
        {
            Tile empty = new EmptyTile(this, 0, 0, list.Lane);

            // As PlantUML does, the out link of an empty list decorates its in link
            return list.OutLink is { } link ? new DecoratedTile(empty, inLink: link) : empty;
        }

        for (var i = 0; i < list.Items.Count; i++)
        {
            var instruction = list.Items[i];
            var current = Build(instruction, isRoot && i == list.Items.Count - 1);
            if (!instruction.InLink.IsNone)
            {
                current = new DecoratedTile(current, inLink: instruction.InLink);
            }

            result = result is null ? current : Assembly(result, current);
        }

        return list.OutLink is { } outLink ? new DecoratedTile(result!, outLink: outLink) : result!;
    }

    /// <summary>
    ///     Builds the tile of one instruction.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <param name="isLastOfRoot">Whether it is the last instruction of the diagram.</param>
    /// <returns>The tile.</returns>
    private Tile Build(ActivityInstruction instruction, bool isLastOfRoot)
    {
        Tick();
        switch (instruction)
        {
            case ActivityAction action:
                // An action without text is as high as one with a blank
                var box = WithNotes(new BoxTile(this, action.Text.Length == 0 ? " " : action.Text, action.Colors, action.Lane, action.InLink, action.Location) { Shape = action.Shape }, action);
                return action.Killed ? new KilledTile(box) : box;
            case ActivityStart start:
                return WithNotes(new CircleTile(this, CircleKind.Start, start.Lane, start.InLink, start.Location), start);
            case ActivityStop stop:
                return WithNotes(new CircleTile(this, CircleKind.Stop, stop.Lane, stop.InLink, stop.Location), stop);
            case ActivityEnd end:
                return WithNotes(new CircleTile(this, CircleKind.End, end.Lane, end.InLink, end.Location), end);
            case ActivitySpot spot:
                var circle = WithNotes(new CircleTile(this, CircleKind.Spot, spot.Lane, spot.InLink, spot.Location) { Spot = spot.Text, SpotFill = spot.Fill }, spot);
                return spot.Killed ? new KilledTile(circle) : circle;
            case ActivityIf branches:
                return BuildIf(branches);
            case ActivityWhile loop:
                return BuildWhile(loop);
            case ActivityRepeat repeat:
                return BuildRepeat(repeat, isLastOfRoot);
            case ActivityFork fork:
                // As in PlantUML, a break in a block other than an if ends the flow without a line to the end of the loop
                var parallel = WithBreaks(() => BuildFork(fork)).Tile;
                return fork.Notes.Count > 0 ? NotesOf(parallel, fork.Notes, false) : parallel;
            case ActivitySplit split:
                return WithBreaks(() => BuildSplit(split)).Tile;
            case ActivityGroup group:
                return WithBreaks(() => BuildGroup(group)).Tile;
            case ActivitySwitch cases:
                return WithBreaks(() => BuildSwitch(cases)).Tile;
            case ActivityBreak exit:
                return BuildBreak(exit);
            case ActivityLabel label:
                return new PointTile(this, label.Lane, true) { Label = label.Name };
            case ActivityGoto jump:
                return new PointTile(this, jump.Lane, false) { Target = jump.Name };
            default:
                return BuildList((ActivityList)instruction);
        }
    }

    /// <summary>
    ///     Adds the notes of an instruction to its tile (PlantUML's <c>eventuallyAddNote</c>).
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="instruction">The instruction.</param>
    /// <returns>The tile with its notes.</returns>
    private static Tile WithNotes(Tile tile, ActivityInstruction instruction) =>
        instruction.Notes.Count == 0 ? tile : NotesOf(tile, instruction.Notes, true);

    /// <summary>
    ///     Adds notes to a tile: one note with a pointer, or several stacked without (PlantUML's
    ///     <c>FtileWithNoteOpale.create</c>).
    /// </summary>
    /// <param name="tile">The tile.</param>
    /// <param name="notes">The notes.</param>
    /// <param name="withLink">Whether a single note points to the tile.</param>
    /// <param name="atTop">Whether the notes are at the top and not centered.</param>
    /// <returns>The tile with its notes.</returns>
    private static Tile NotesOf(Tile tile, IReadOnlyList<ActivityNote> notes, bool withLink, bool atTop = false) =>
        notes.Count > 1 ? new NotesTile(tile, notes, atTop) : new NoteTile(tile, notes[0], withLink, atTop);

    /// <summary>
    ///     Builds the tile of a group: its instructions in a frame.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <returns>The tile.</returns>
    private Tile BuildGroup(ActivityGroup group)
    {
        var inner = BuildList(group.Body);
        if (group.Notes.Count > 0)
        {
            // (PlantUML draws the last one alone)
            inner = new NotesTile(inner, group.Notes);
        }

        return new GroupTile(inner, group);
    }

    /// <summary>
    ///     Stacks two tiles with the arrow between them (PlantUML's <c>FtileFactoryDelegatorAssembly</c>): 35 pixels
    ///     apart plus the height of the arrow's label, the arrow drawn from the out point of the first to the in point
    ///     of the second, and the stack widened when the label reaches beyond it.
    /// </summary>
    /// <param name="tile1">The upper tile.</param>
    /// <param name="tile2">The lower tile.</param>
    /// <returns>The stack.</returns>
    private Tile Assembly(Tile tile1, Tile tile2)
    {
        var label = Label(tile2.InLink);
        var height = AssemblySpace + (label?.Height ?? 0);
        var spaced = new VerticalMarginTile(tile1, 0, height);
        var assembly = new AssemblyTile(this, spaced, tile2);
        if (!tile1.Geometry.HasOut)
        {
            return assembly;
        }

        var p1 = (X: assembly.Offset1.X + tile1.Geometry.Left, Y: assembly.Offset1.Y + tile1.Geometry.OutY);
        var p2 = (X: assembly.Offset2.X + tile2.Geometry.Left, Y: assembly.Offset2.Y + tile2.Geometry.InY);
        var link = Rainbow(tile2.InLink);
        Snake Create() => new(link, ArrowDirection.Down) { Label = label };
        var connection = new DelegateConnection(
            tile1,
            tile2,
            (canvas, x, y) => canvas.Add(Create().Add(x + p1.X, y + p1.Y).Add(x + p2.X, y + p2.Y)),
            (canvas, x, y, dx1, dx2) =>
            {
                var (x1, y1) = (x + p1.X + dx1, y + p1.Y);
                var (x2, y2) = (x + p2.X + dx2, y + p2.Y);
                var middle = (y1 + y2) / 2;
                canvas.Add(Create().Add(x1, y1).Add(x1, middle).Add(x2, middle).Add(x2, y2));
            });
        Tile result = new ConnectedTile(assembly, [connection]);
        if (label is not null)
        {
            var maxX = Create().Add(p1.X, p1.Y).Add(p2.X, p2.Y).MaxX();
            if (result.Geometry.Width < maxX)
            {
                result = new RightMarginTile(result, maxX);
            }
        }

        return result;
    }

    /// <summary>
    ///     Gets the label of the arrow into a branch: the label of its first arrow, or the branch's label (PlantUML's
    ///     <c>Branch.getDisplayPositive</c>).
    /// </summary>
    /// <param name="branch">The branch.</param>
    /// <param name="tile">The tile of the branch.</param>
    /// <param name="mode">The markup that the label has.</param>
    /// <returns>The label, or null.</returns>
    /// <exception cref="PlantUmlException">Thrown when both have a text.</exception>
    internal TextBlock? PositiveLabelOf(ActivityBranch branch, Tile tile, TextMode mode = TextMode.NoUnderscores)
    {
        var (own, first) = (branch.LabelPositive, tile.InLink);
        return string.IsNullOrWhiteSpace(first.Label) ? Label(own, mode)
            : string.IsNullOrWhiteSpace(own.Label) ? Label(first, mode)
            : throw NoRoomFor(first, own.Label);
    }

    /// <summary>
    ///     Gets the color of the arrow into a branch (PlantUML's <c>Branch.getInColor</c>).
    /// </summary>
    /// <param name="branch">The branch.</param>
    /// <param name="tile">The tile of the branch.</param>
    /// <returns>The arrow.</returns>
    internal ActivityLink BranchInColorOf(ActivityBranch branch, Tile tile)
    {
        if (branch.IsEmpty)
        {
            return Rainbow(tile.OutLink);
        }

        return branch.LabelPositive.HasRainbow ? Rainbow(branch.LabelPositive) : Rainbow(tile.InLink);
    }

    /// <summary>
    ///     Gets the color of the arrow out of a branch (PlantUML's <c>Branch.getOut</c>).
    /// </summary>
    /// <param name="branch">The branch.</param>
    /// <returns>The arrow.</returns>
    internal ActivityLink BranchOutOf(ActivityBranch branch) => Rainbow(branch.Special ?? branch.InLinkRendering);

    /// <summary>
    ///     Gets the fill of the diamonds of the theme.
    /// </summary>
    private Rgba32? DiamondFill => Theme[SkinElement.ActivityDiamond].Fill;
}
