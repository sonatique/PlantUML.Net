// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Activity;

/// <content>
///     The switches (PlantUML's <c>FtileFactoryDelegatorSwitch</c>) and the lines of a <c>break</c>.
/// </content>
internal sealed partial class ActivityLayout
{
    /// <summary>The breaks built so far that belong to the innermost loop, in PlantUML's order.</summary>
    private List<PointTile> _breaks = [];

    /// <summary>The swimlane of the innermost loop, or null.</summary>
    private ActivityLane? _loopLane;

    /// <summary>
    ///     Builds a tile and gives the breaks in it that no loop inside it has taken.
    /// </summary>
    /// <param name="build">Builds the tile.</param>
    /// <param name="loopLane">The swimlane of the loop that takes the breaks, or null when there is none.</param>
    /// <returns>The tile and the breaks.</returns>
    private (Tile Tile, List<PointTile> Breaks) WithBreaks(Func<Tile> build, ActivityLane? loopLane = null)
    {
        var outer = (_breaks, _loopLane);
        (_breaks, _loopLane) = ([], loopLane);
        var result = (build(), _breaks);
        (_breaks, _loopLane) = outer;
        return result;
    }

    /// <summary>
    ///     Builds the tile of a <c>break</c>.
    /// </summary>
    /// <param name="exit">The instruction.</param>
    /// <returns>The tile.</returns>
    private PointTile BuildBreak(ActivityBreak exit)
    {
        var tile = new PointTile(this, exit.Lane, false) { Room = _loopLane is null || _loopLane == exit.Lane ? 0 : HexagonHalfSize / 2 };
        _breaks.Add(tile);
        return tile;
    }

    /// <summary>
    ///     Builds the tile of a switch.
    /// </summary>
    /// <param name="block">The switch.</param>
    /// <returns>The tile.</returns>
    /// <exception cref="PlantUmlException">Thrown when the text of an arrow has no arrow to stand at.</exception>
    private Tile BuildSwitch(ActivitySwitch block)
    {
        var test = block.Test.Trim().Length == 0 ? TextBlock.Empty : Text(block.Test, SkinElement.ActivityDiamond, block.Location);

        // With one case, PlantUML gives both diamonds the color of endswitch
        var fill = block.Color ?? DiamondFill;
        var diamond1 = new HexagonTile(this, test, block.Cases[0].Color ?? fill, block.Lane);
        var diamond2 = new HexagonTile(this, TextBlock.Empty, block.EndColor ?? fill, block.Lane);
        var cases = new List<CaseTile>();
        foreach (var branch in block.Cases)
        {
            var tile = BranchTile(branch);
            cases.Add(new CaseTile(tile, PositiveLabelOf(branch, tile), Label(branch.Special ?? ActivityLink.None)));
        }

        var result = SwitchTile.Create(this, block, cases, diamond1, diamond2);
        return block.Notes.Count == 0 ? result : NotesOf(result, block.Notes, true, true);
    }

    /// <summary>
    ///     Creates the exception of a text that PlantUML loses, as it draws no arrow for it.
    /// </summary>
    /// <param name="link">The arrow with the text.</param>
    /// <param name="hint">What to do, or null for the usual cure.</param>
    /// <returns>The exception.</returns>
    internal static PlantUmlException NoArrowFor(ActivityLink link, string? hint = null) =>
        new(
            PlantUmlDiagnosticCodes.StatementUnsupported,
            $"no arrow is drawn for the text '{DiagramDetector.Shorten(link.Label!)}'",
            link.Location,
            hint ?? (link.Label!.Contains('\n', StringComparison.Ordinal)
                ? "the text goes on to the first line that ends with a semicolon; end it there, or remove it"
                : "remove the text, or write it in an action or in a note"));

    /// <summary>
    ///     Creates the exception of an arrow with two texts. PlantUML draws the second and loses the first.
    /// </summary>
    /// <param name="link">The arrow with the second text.</param>
    /// <param name="first">The first text.</param>
    /// <returns>The exception.</returns>
    internal static PlantUmlException NoRoomFor(ActivityLink link, string first) =>
        new(
            PlantUmlDiagnosticCodes.StatementUnsupported,
            $"an arrow has room for one text: '{DiagramDetector.Shorten(link.Label!)}' comes after '{DiagramDetector.Shorten(first)}'",
            link.Location,
            "remove one of the two texts");
}

/// <summary>
///     A point of the flow that draws nothing: a <c>break</c>, a <c>label</c> or a <c>goto</c> (PlantUML's
///     <c>FtileBreak</c>, <c>FtileLabel</c> and <c>FtileGoto</c>).
/// </summary>
/// <param name="layout">The layout.</param>
/// <param name="lane">The swimlane.</param>
/// <param name="hasOut">Whether the flow goes on after it.</param>
internal sealed class PointTile(ActivityLayout layout, ActivityLane? lane, bool hasOut) : Tile(layout)
{
    /// <summary>
    ///     Gets the name of a label, or null.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    ///     Gets the label that a goto names, or null.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    ///     Gets the empty height below the point, which keeps the line of a break in another swimlane than its loop away
    ///     from the line of the other branch, and inside its swimlane.
    /// </summary>
    public double Room { get; init; }

    /// <summary>
    ///     Gets the place where the tile was drawn last. A loop draws the line of a break after its body, so the line
    ///     starts here.
    /// </summary>
    public (double X, double Y) Place { get; private set; }

    /// <inheritdoc/>
    public override ActivityLane? LaneIn => lane;

    /// <inheritdoc/>
    public override void Draw(TileCanvas canvas, double x, double y)
    {
        Place = (x, y);
        if (Room > 0)
        {
            canvas.Empty(x, y, 1, Room);
        }
    }

    /// <inheritdoc/>
    protected override TileGeometry ComputeGeometry() => new(0, Room, 0, 0, hasOut ? 0 : double.NaN);
}

/// <summary>
///     The tile of a case with room for the text of the arrow into it and of the arrow out of it (PlantUML's
///     <c>FtileDecorateInLabel</c> and <c>FtileDecorateOutLabel</c>).
/// </summary>
/// <param name="inner">The instructions of the case.</param>
/// <param name="textIn">The text of the arrow into the case, or null.</param>
/// <param name="textOut">The text of the arrow out of the case, or null.</param>
internal sealed class CaseTile(Tile inner, TextBlock? textIn, TextBlock? textOut) : DecoratedTile(inner)
{
    /// <summary>
    ///     Gets the text of the arrow into the case, or null.
    /// </summary>
    public TextBlock? TextIn { get; } = textIn;

    /// <summary>
    ///     Gets the text of the arrow out of the case, or null.
    /// </summary>
    public TextBlock? TextOut { get; } = textOut;

    /// <inheritdoc/>
    public override void Draw(TileCanvas canvas, double x, double y) => Inner.Draw(canvas, x, y + (TextIn?.Height ?? 0));

    /// <inheritdoc/>
    protected override TileGeometry ComputeGeometry()
    {
        var geometry = Inner.Geometry.IncVertically(TextIn?.Height ?? 0, TextOut?.Height ?? 0);
        return geometry with { Width = Math.Max(geometry.Width, geometry.Left + Math.Max(TextIn?.Width ?? 0, TextOut?.Width ?? 0)) };
    }
}

/// <summary>
///     A switch: a hexagon with its cases side by side below it and a diamond that joins them (PlantUML's
///     <c>FtileSwitchWithOneLink</c> and <c>FtileSwitchWithManyLinks</c>).
/// </summary>
internal sealed class SwitchTile : Tile
{
    /// <summary>The space between two cases.</summary>
    private const double Separation = 20;

    /// <summary>The space at each side of a hexagon that is wider than the cases between the first and the last.</summary>
    private const double SideSpace = 15;

    /// <summary>The space that PlantUML adds below the cases.</summary>
    private const double BottomSpace = 110;

    /// <summary>How far beside a diamond a case has an arrow of its own.</summary>
    private const double Beside = 10;

    /// <summary>The switch.</summary>
    private readonly ActivitySwitch _block;

    /// <summary>The cases.</summary>
    private readonly List<CaseTile> _cases;

    /// <summary>The hexagon with the test.</summary>
    private readonly HexagonTile _diamond1;

    /// <summary>The diamond that joins the cases.</summary>
    private readonly HexagonTile _diamond2;

    /// <summary>The left of every case.</summary>
    private readonly double[] _lefts;

    /// <summary>The top of the cases.</summary>
    private readonly double _top;

    /// <summary>Whether the hexagon is wider than the cases between the first and the last.</summary>
    private readonly bool _isWide;

    /// <summary>
    ///     Initializes the tile.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="block">The switch.</param>
    /// <param name="cases">The cases.</param>
    /// <param name="diamond1">The hexagon with the test.</param>
    /// <param name="diamond2">The diamond that joins the cases.</param>
    private SwitchTile(ActivityLayout layout, ActivitySwitch block, List<CaseTile> cases, HexagonTile diamond1, HexagonTile diamond2)
        : base(layout)
    {
        (_block, _cases, _diamond1, _diamond2) = (block, cases, diamond1, diamond2);
        var (first, last) = (cases[0].Geometry, cases[^1].Geometry);
        var between = cases.Skip(1).SkipLast(1).Sum(c => c.Geometry.Width);
        var free = diamond1.Geometry.Width - (first.Width - first.Left) - last.Left;
        _isWide = free > between;
        _lefts = new double[cases.Count];
        for (var i = 1; i < cases.Count; i++)
        {
            _lefts[i] = _lefts[i - 1] + cases[i - 1].Geometry.Width + (_isWide ? (free - between) / (cases.Count - 1) : Separation);
        }

        if (_isWide)
        {
            _lefts[^1] = first.Width + free + (2 * SideSpace);
        }

        var gap = cases.Count == 1 ? Separation : Math.Max(10, cases.Max(c => c.TextIn?.Height ?? 0)) + (_isWide ? diamond1.Geometry.Height / 2 : 0) + 10;
        _top = diamond1.Geometry.Height + gap;
    }

    /// <inheritdoc/>
    public override ActivityLane? LaneIn => _block.Lane;

    /// <inheritdoc/>
    protected override IReadOnlySet<ActivityLane> ComputeLanes() => MergeLanes([_diamond1, .. _cases]);

    /// <summary>
    ///     Gets the offset of the hexagon with the test.
    /// </summary>
    private (double X, double Y) Offset1 => (Geometry.Left - _diamond1.Geometry.Left, 0);

    /// <summary>
    ///     Gets the offset of the diamond that joins the cases.
    /// </summary>
    private (double X, double Y) Offset2 => (Geometry.Left - _diamond2.Geometry.Left, Geometry.Height - _diamond2.Geometry.Height);

    /// <summary>
    ///     Creates the tile of a switch with its arrows.
    /// </summary>
    /// <param name="layout">The layout.</param>
    /// <param name="block">The switch.</param>
    /// <param name="cases">The cases.</param>
    /// <param name="diamond1">The hexagon with the test.</param>
    /// <param name="diamond2">The diamond that joins the cases.</param>
    /// <returns>The tile.</returns>
    public static ConnectedTile Create(ActivityLayout layout, ActivitySwitch block, List<CaseTile> cases, HexagonTile diamond1, HexagonTile diamond2)
    {
        var tile = new SwitchTile(layout, block, cases, diamond1, diamond2);
        var connections = new List<TileConnection>();
        var last = cases.Count - 1;

        // As in PlantUML, a case that starts in another swimlane counts neither as the first nor as the last way out
        bool IsAway(ActivityLane? lane) => lane is not null && block.Lane is not null && lane != block.Lane;
        bool GoesOn(int i) => cases[i].Geometry.HasOut && !IsAway(cases[i].LaneIn);
        var firstOut = 0;
        while (firstOut < last && !GoesOn(firstOut))
        {
            firstOut++;
        }

        var lastOut = last;
        while (lastOut >= 0 && !GoesOn(lastOut))
        {
            lastOut--;
        }

        if (last == 0)
        {
            connections.Add(tile.InStraight());
            if (cases[0].Geometry.HasOut)
            {
                connections.Add(tile.OutStraight());
            }

            return new ConnectedTile(tile, connections);
        }

        connections.Add(tile.InFromSide(0));
        connections.Add(tile.InFromSide(last));
        for (var i = 0; i <= last; i++)
        {
            if (i > 0 && i < last)
            {
                connections.Add(tile.InFromAbove(i));
            }

            if (IsAway(cases[i].LaneIn))
            {
                connections.Add(tile.InFromOtherLane(i));
            }
        }

        if (lastOut >= 0 && firstOut < last)
        {
            connections.Add(tile.OutToSide(firstOut));
        }

        if (lastOut > 0)
        {
            connections.Add(tile.OutToSide(lastOut));
        }

        for (var i = (firstOut < last ? firstOut : last) + 1; i < lastOut; i++)
        {
            if (cases[i].Geometry.HasOut)
            {
                connections.Add(tile.OutBelow(i));
            }
        }

        for (var i = 0; i <= last; i++)
        {
            if (!cases[i].Geometry.HasOut)
            {
                continue;
            }

            if (IsAway(cases[i].LaneOut))
            {
                connections.Add(tile.OutToOtherLane(i));
            }
            else if (i < firstOut || i > lastOut)
            {
                // (PlantUML loses the arrow of a case that starts in another swimlane and comes back)
                connections.Add(tile.OutToSide(i));
            }
        }

        return new ConnectedTile(tile, connections);
    }

    /// <inheritdoc/>
    public override void Draw(TileCanvas canvas, double x, double y)
    {
        canvas.Tile(_diamond1, x + Offset1.X, y + Offset1.Y);
        for (var i = 0; i < _cases.Count; i++)
        {
            // PlantUML draws the cases below a wide hexagon in every lane, as part of the switch
            if (_isWide)
            {
                _cases[i].Draw(canvas, x + _lefts[i], y + _top);
            }
            else
            {
                canvas.Tile(_cases[i], x + _lefts[i], y + _top);
            }
        }

        if (Geometry.HasOut)
        {
            canvas.Tile(_diamond2, x + Offset2.X, y + Offset2.Y);
        }
    }

    /// <inheritdoc/>
    protected override TileGeometry ComputeGeometry()
    {
        var height = _cases.Max(c => c.Geometry.Height) + BottomSpace + _top - _diamond1.Geometry.Height;
        var width = _lefts[^1] + _cases[^1].Geometry.Width;
        var first = _cases[0].Geometry;
        var (d1, d2) = (_diamond1.Geometry, _diamond2.Geometry);
        var result = _isWide
            ? new TileGeometry(width, d1.Height + height + d2.Height, first.Left + SideSpace + d1.Left, 0, d1.Height + height + d2.Height)
            : d1.AppendBottom(TileGeometry.NoOut(width, height, width / 2, 0)).AppendBottom(d2);
        return _cases.Exists(c => c.Geometry.HasOut) ? result : result.WithoutOut();
    }

    /// <summary>
    ///     Moves a point of a part of the switch to its place in the drawing.
    /// </summary>
    /// <param name="x">The x of the origin of the switch.</param>
    /// <param name="y">The y of the origin of the switch.</param>
    /// <param name="offset">The offset of the part.</param>
    /// <param name="point">The point of the part.</param>
    /// <returns>The place.</returns>
    private static (double X, double Y) At(double x, double y, (double X, double Y) offset, (double X, double Y) point) =>
        (x + offset.X + point.X, y + offset.Y + point.Y);

    /// <summary>
    ///     Creates an arrow in the color of the theme; PlantUML does not read the colors of arrows in a switch.
    /// </summary>
    /// <param name="end">The direction of its head.</param>
    /// <param name="label">The text, or null.</param>
    /// <param name="place">The place of the text.</param>
    /// <returns>The arrow.</returns>
    private Snake Arrow(ArrowDirection end, TextBlock? label = null, SnakeLabelPlace place = SnakeLabelPlace.Beside) =>
        new(Layout.Rainbow(null), end) { Label = label, LabelPlace = place };

    /// <summary>
    ///     Creates the arrow into the only case.
    /// </summary>
    /// <returns>The connection.</returns>
    private DelegateConnection InStraight() =>
        new(
            _diamond1,
            _cases[0],
            (canvas, x, y) =>
            {
                var from = At(x, y, Offset1, _diamond1.Geometry.PointOut);
                var to = At(x, y, (_lefts[0], _top), _cases[0].Geometry.PointIn);
                canvas.Add(Arrow(ArrowDirection.Down, _cases[0].TextIn).Add(to.X, from.Y).Add(to.X, to.Y));
            },
            (canvas, x, y, dx1, dx2) => canvas.Add(BetweenLanes(
                At(x + dx1, y, Offset1, _diamond1.Geometry.PointOut),
                At(x + dx2, y, (_lefts[0], _top), _cases[0].Geometry.PointIn),
                _cases[0].TextIn)));

    /// <summary>
    ///     Creates the arrow out of the only case.
    /// </summary>
    /// <returns>The connection.</returns>
    private DelegateConnection OutStraight() =>
        new(
            _cases[0],
            _diamond2,
            (canvas, x, y) =>
            {
                var from = At(x, y, (_lefts[0], _top), _cases[0].Geometry.PointOut);
                var to = At(x, y, Offset2, _diamond2.Geometry.PointIn);
                canvas.Add(Arrow(ArrowDirection.Down, _cases[0].TextOut, SnakeLabelPlace.Center).Add(to.X, from.Y).Add(to.X, to.Y));
            },
            (canvas, x, y, dx1, dx2) => canvas.Add(BetweenLanes(
                At(x + dx1, y, (_lefts[0], _top), _cases[0].Geometry.PointOut),
                At(x + dx2, y, Offset2, _diamond2.Geometry.PointIn),
                _cases[0].TextOut)));

    /// <summary>
    ///     Creates the arrow into or out of the only case when it is in another swimlane, where PlantUML loses it.
    /// </summary>
    /// <param name="from">The start.</param>
    /// <param name="to">The end.</param>
    /// <param name="label">The text, or null.</param>
    /// <returns>The arrow.</returns>
    private Snake BetweenLanes((double X, double Y) from, (double X, double Y) to, TextBlock? label)
    {
        var middle = (from.Y + to.Y) / 2;
        return Arrow(ArrowDirection.Down, label).Add(from.X, from.Y).Add(from.X, middle).Add(to.X, middle).Add(to.X, to.Y);
    }

    /// <summary>
    ///     Creates the arrow from a side of the hexagon into the first or the last case.
    /// </summary>
    /// <param name="i">The index of the case.</param>
    /// <returns>The connection.</returns>
    private DelegateConnection InFromSide(int i) =>
        new(_diamond1, _cases[i], (canvas, x, y) =>
        {
            var d = _diamond1.Geometry;
            var from = At(x, y, Offset1, i == 0 ? d.PointD : d.PointB);
            var to = At(x, y, (_lefts[i], _top), _cases[i].Geometry.PointIn);
            var arrow = Arrow(ArrowDirection.Down, _cases[i].TextIn).Add(from.X, from.Y);
            if (i > 0 && from.X > to.X)
            {
                const double side = ActivityLayout.HexagonHalfSize;
                arrow.Add(from.X + side, from.Y).Add(from.X + side, from.Y + d.Height).Add(to.X, from.Y + d.Height);
            }
            else
            {
                arrow.Add(to.X, from.Y);
            }

            canvas.Add(arrow.Add(to.X, to.Y));
        });

    /// <summary>
    ///     Creates the arrow into a case between the first and the last: from the arrow at the side of the hexagon, or
    ///     from its bottom when the case is below it.
    /// </summary>
    /// <param name="i">The index of the case.</param>
    /// <returns>The connection.</returns>
    private DelegateConnection InFromAbove(int i) =>
        new(_diamond1, _cases[i], (canvas, x, y) =>
        {
            var d = _diamond1.Geometry;
            var (left, right) = (At(x, y, Offset1, d.PointD), At(x, y, Offset1, d.PointB));
            var to = At(x, y, (_lefts[i], _top), _cases[i].Geometry.PointIn);
            var arrow = Arrow(ArrowDirection.Down, _cases[i].TextIn, SnakeLabelPlace.Center);
            if (to.X < left.X - Beside || to.X > right.X + Beside)
            {
                arrow.Add(to.X, left.Y);
            }
            else
            {
                var from = At(x, y, Offset1, d.PointOut);
                var middle = ((from.Y * 2) + to.Y) / 3;
                arrow.Add(from.X, from.Y).Add(from.X, middle).Add(to.X, middle);
            }

            canvas.Add(arrow.Add(to.X, to.Y));
        });

    /// <summary>
    ///     Creates the arrow into a case in another swimlane.
    /// </summary>
    /// <param name="i">The index of the case.</param>
    /// <returns>The connection.</returns>
    private DelegateConnection InFromOtherLane(int i)
    {
        (double X, double Y) From(double x, double y) => At(x, y, Offset1, _diamond1.Geometry.PointOut);
        (double X, double Y) To(double x, double y) => At(x, y, (_lefts[i], _top), _cases[i].Geometry.PointIn);
        return new DelegateConnection(
            _diamond1,
            _cases[i],
            (canvas, x, y) =>
            {
                var (from, to) = (From(x, y), To(x, y));
                canvas.Add(Arrow(ArrowDirection.Down).Add(from.X, from.Y).Add(to.X, to.Y));
            },
            (canvas, x, y, dx1, dx2) =>
            {
                var (from, to) = (From(x + dx1, y), To(x + dx2, y));
                var d = _diamond1.Geometry;
                var side = from.X > to.X ? -d.Width / 2 : d.Width / 2;
                var middle = from.Y - (d.Height / 2);
                canvas.Add(Arrow(ArrowDirection.Down, _cases[i].TextIn).Add(from.X + side, middle).Add(to.X, middle).Add(to.X, to.Y));
            });
    }

    /// <summary>
    ///     Creates the arrow from the first or the last case that goes on to a side of the diamond, or to its top.
    /// </summary>
    /// <param name="i">The index of the case.</param>
    /// <returns>The connection.</returns>
    private DelegateConnection OutToSide(int i) =>
        new(_cases[i], _diamond2, (canvas, x, y) =>
        {
            var d = _diamond2.Geometry;
            var from = At(x, y, (_lefts[i], _top), _cases[i].Geometry.PointOut);
            var (left, right) = (At(x, y, Offset2, d.PointD), At(x, y, Offset2, d.PointB));
            var (to, end) = from.X < left.X ? (left, ArrowDirection.Right)
                : from.X > right.X ? (right, ArrowDirection.Left)
                : (At(x, y, Offset2, d.PointIn), ArrowDirection.Down);
            var arrow = Arrow(end, _cases[i].TextOut, SnakeLabelPlace.Center).Add(from.X, from.Y);
            if (end == ArrowDirection.Left && to.X > from.X - 10)
            {
                // Too near for a head: around the end of it
                arrow.Add(from.X, to.Y - 8).Add(from.X + 12, to.Y - 8).Add(from.X + 12, to.Y);
            }
            else
            {
                arrow.Add(from.X, to.Y);
            }

            canvas.Add(arrow.Add(to.X, to.Y));
        });

    /// <summary>
    ///     Creates the arrow out of a case between: down to the arrow at the side of the diamond, or to its top when the
    ///     case is below the hexagon.
    /// </summary>
    /// <param name="i">The index of the case.</param>
    /// <returns>The connection.</returns>
    private DelegateConnection OutBelow(int i) =>
        new(_cases[i], _diamond2, (canvas, x, y) =>
        {
            var from = At(x, y, (_lefts[i], _top), _cases[i].Geometry.PointOut);
            var (left, right) = (At(x, y, Offset1, _diamond1.Geometry.PointD), At(x, y, Offset1, _diamond1.Geometry.PointB));
            var arrow = Arrow(ArrowDirection.Down, _cases[i].TextOut, SnakeLabelPlace.Center).Add(from.X, from.Y);
            if (from.X < left.X - Beside || from.X > right.X + Beside)
            {
                arrow.Add(from.X, At(x, y, Offset2, _diamond2.Geometry.PointD).Y);
            }
            else
            {
                var to = At(x, y, Offset2, _diamond2.Geometry.PointIn);
                var middle = (from.Y + to.Y) / 2;
                arrow.Add(from.X, middle).Add(to.X, middle).Add(to.X, to.Y);
            }

            canvas.Add(arrow);
        });

    /// <summary>
    ///     Creates the arrow out of a case that ends in another swimlane.
    /// </summary>
    /// <param name="i">The index of the case.</param>
    /// <returns>The connection.</returns>
    private DelegateConnection OutToOtherLane(int i) =>
        new(
            _cases[i],
            _diamond2,
            (_, _, _) => { },
            (canvas, x, y, dx1, dx2) =>
            {
                var d = _diamond2.Geometry;
                var from = At(x + dx1, y, (_lefts[i], _top), _cases[i].Geometry.PointOut);
                var to = At(x + dx2, y, Offset2, d.PointIn);
                var toLeft = from.X > to.X;
                var middle = to.Y + (d.Height / 2);
                canvas.Add(Arrow(toLeft ? ArrowDirection.Left : ArrowDirection.Right, _cases[i].TextOut)
                    .Add(from.X, from.Y).Add(from.X, middle).Add(to.X + (toLeft ? d.Width / 2 : -d.Width / 2), middle));
            });
}
