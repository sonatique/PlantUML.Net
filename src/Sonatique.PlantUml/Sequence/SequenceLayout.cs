// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     A placed participant: its column, its text, and where its head and tail are drawn.
/// </summary>
/// <param name="Participant">The participant.</param>
/// <param name="PosB">The left edge of its column.</param>
/// <param name="PosC">The x of its life line.</param>
/// <param name="Width">The width of its column.</param>
/// <param name="PrefHeight">The height of its head (and tail), with the pixel below it.</param>
/// <param name="Text">Its stereotypes and its name.</param>
/// <param name="Style">Its style.</param>
/// <param name="HeadBottom">
///     The y where its head ends (the heads are aligned at the bottom), or NaN when a message creates it: then its head is
///     a <see cref="PlacedHead"/>.
/// </param>
/// <param name="TailTop">The y where its tail starts, or NaN when the foot box is hidden.</param>
internal sealed record PlacedParticipant(
    SequenceParticipant Participant,
    double PosB,
    double PosC,
    double Width,
    double PrefHeight,
    ParticipantText Text,
    ElementStyle Style,
    double HeadBottom,
    double TailTop);

/// <summary>
///     The text of a participant: the stereotypes above the name, and the circled character left of both.
/// </summary>
/// <param name="Lines">The stereotypes and the name.</param>
/// <param name="Spot">The circled character, or null.</param>
internal sealed record ParticipantText(TextBlock Lines, ClassRenderer.ClassSpot? Spot)
{
    /// <summary>The space between the circle and the text.</summary>
    private const double SpotGap = 6;

    /// <summary>
    ///     Gets the width.
    /// </summary>
    public double Width => TextLeft + Lines.Width;

    /// <summary>
    ///     Gets the height.
    /// </summary>
    public double Height => Math.Max(Lines.Height, Spot is null ? 0 : 2 * Spot.Radius);

    /// <summary>
    ///     Gets the left of the lines from the left of the whole.
    /// </summary>
    private double TextLeft => Spot is null ? 0 : (2 * Spot.Radius) + SpotGap;

    /// <summary>
    ///     Draws the text with its top left corner at a point. As in PlantUML, a rule in the name does not go below the
    ///     circle.
    /// </summary>
    /// <param name="x">The left.</param>
    /// <param name="top">The top, where the circle and the first line begin.</param>
    /// <param name="spotStroke">The outline of the circle, or null.</param>
    /// <param name="role">The role of the texts.</param>
    /// <param name="width">The width of the box that holds the text, or null for the width of the text.</param>
    /// <param name="line">The outline of the box, which gives the rules their color.</param>
    /// <param name="margin">The space between the left of the box and the left of the text.</param>
    /// <param name="fill">The fill of the box, or null.</param>
    /// <returns>The items.</returns>
    public IEnumerable<SceneItem> Draw(double x, double top, SceneStroke? spotStroke, string role, double? width = null, SceneStroke? line = null, double margin = 0, Rgba32? fill = null) =>
        (Spot?.Draw(x + Spot.Radius, top + Spot.Radius, spotStroke) ?? []).Concat(Lines.Draw(x + TextLeft, top, TextAlign.Center, role, width - TextLeft, line, margin, fill));
}

/// <summary>
///     A part of a life line.
/// </summary>
/// <param name="Participant">The participant code.</param>
/// <param name="X">The x.</param>
/// <param name="Y1">The top.</param>
/// <param name="Y2">The bottom.</param>
/// <param name="Delay">Whether the part is in a delay (drawn dotted).</param>
internal sealed record PlacedLifeline(string Participant, double X, double Y1, double Y2, bool Delay);

/// <summary>
///     An activation box, or a part of one between two delays.
/// </summary>
/// <param name="Participant">The participant code.</param>
/// <param name="X">The left edge.</param>
/// <param name="Y1">The top.</param>
/// <param name="Y2">The bottom.</param>
/// <param name="Fill">The fill, or null for the theme's.</param>
internal sealed record PlacedActivation(string Participant, double X, double Y1, double Y2, Rgba32? Fill)
{
    /// <summary>
    ///     Gets a value indicating whether a delay is above the box, which so has no line at its top.
    /// </summary>
    public bool OpenTop { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a delay is below the box, which so has no line at its bottom.
    /// </summary>
    public bool OpenBottom { get; init; }
}

/// <summary>
///     A placed event, drawn in event order over the life lines.
/// </summary>
internal abstract record PlacedItem;

/// <summary>
///     The head of a participant in the row of the message that creates it.
/// </summary>
/// <param name="Participant">The index of the participant.</param>
/// <param name="Shift">How far right of its place in the column the head is: the arrow ends at an activation box.</param>
/// <param name="Top">The top of the head.</param>
internal sealed record PlacedHead(int Participant, double Shift, double Top) : PlacedItem;

/// <summary>
///     A placed arrow between two participants, or between a participant and the border.
/// </summary>
/// <param name="Message">The message.</param>
/// <param name="XLeft">The x where the arrow meets the left participant (its activation box included) or the border.</param>
/// <param name="XRight">The x where the arrow meets the right participant (its activation box included) or the border.</param>
/// <param name="ArrowY">The y of the arrow (of its higher end when it is slanted).</param>
/// <param name="ToLeft">Whether the arrow points to the left.</param>
/// <param name="Label">The label, or null for the arrow to one more receiver.</param>
/// <param name="Number">The number, or null.</param>
/// <param name="TextX">The x of the text (the number, then the label).</param>
/// <param name="TextTop">The top of the text.</param>
internal sealed record PlacedMessage(
    SequenceArrow Message,
    double XLeft,
    double XRight,
    double ArrowY,
    bool ToLeft,
    TextBlock? Label,
    TextBlock? Number,
    double TextX,
    double TextTop) : PlacedItem
{
    /// <summary>
    ///     Gets how much lower than <see cref="ArrowY"/> each end of a slanted arrow is.
    /// </summary>
    public (double Left, double Right) Slant { get; init; }
}

/// <summary>
///     A placed message from a participant to itself.
/// </summary>
/// <param name="Message">The message.</param>
/// <param name="StartX">The x where the loop leaves the participant.</param>
/// <param name="EndX">The x where the loop comes back to the participant.</param>
/// <param name="TurnX">The x of the vertical line of the loop.</param>
/// <param name="TopY">The y of the outgoing line.</param>
/// <param name="BottomY">The y of the returning line.</param>
/// <param name="Level">The activation level of the participant before the message.</param>
/// <param name="Label">The label.</param>
/// <param name="Number">The number, or null.</param>
/// <param name="TextX">The x of the text.</param>
/// <param name="TextTop">The top of the text.</param>
internal sealed record PlacedSelf(
    SequenceMessage Message,
    double StartX,
    double EndX,
    double TurnX,
    double TopY,
    double BottomY,
    int Level,
    TextBlock Label,
    TextBlock? Number,
    double TextX,
    double TextTop) : PlacedItem;

/// <summary>
///     A placed reference.
/// </summary>
/// <param name="Reference">The reference.</param>
/// <param name="X">The left edge of the frame.</param>
/// <param name="Y">The top of the frame.</param>
/// <param name="Width">The width of the frame.</param>
/// <param name="Height">The height of the frame.</param>
/// <param name="Header">The text of the tab.</param>
/// <param name="TabWidth">The width of the tab.</param>
/// <param name="TabHeight">The height of the tab.</param>
/// <param name="Text">The text.</param>
internal sealed record PlacedReference(
    SequenceReference Reference,
    double X,
    double Y,
    double Width,
    double Height,
    TextBlock Header,
    double TabWidth,
    double TabHeight,
    TextBlock Text) : PlacedItem;

/// <summary>
///     A placed note.
/// </summary>
/// <param name="Note">The note.</param>
/// <param name="X">The left edge of the outline.</param>
/// <param name="Y">The top of the outline.</param>
/// <param name="Width">The width of the outline.</param>
/// <param name="Height">The height of the outline.</param>
/// <param name="Text">The text.</param>
/// <param name="TextX">The x of the text.</param>
/// <param name="TextTop">The top of the text.</param>
internal sealed record PlacedNote(
    SequenceNote Note,
    double X,
    double Y,
    double Width,
    double Height,
    TextBlock Text,
    double TextX,
    double TextTop) : PlacedItem
{
    /// <summary>
    ///     Gets the dashed line from a message to a note above or below it, or null.
    /// </summary>
    public (double X1, double Y1, double X2, double Y2)? Line { get; init; }
}

/// <summary>
///     A section separator (<c>else</c>) of a placed group.
/// </summary>
/// <param name="Y">The y of the dashed line.</param>
/// <param name="Label">The condition text (with brackets), or null.</param>
/// <param name="Fill">The fill of the section, or null for the one of the frame.</param>
internal sealed record PlacedElse(double Y, TextBlock? Label, Rgba32? Fill);

/// <summary>
///     A placed group frame.
/// </summary>
/// <param name="Start">The group start.</param>
/// <param name="X">The left edge of the frame.</param>
/// <param name="Y">The top of the frame.</param>
/// <param name="Width">The width of the frame.</param>
/// <param name="Height">The height of the frame.</param>
/// <param name="Keyword">The text of the header tab.</param>
/// <param name="Label">The condition text (with brackets), or null.</param>
/// <param name="TabWidth">The width of the header tab.</param>
/// <param name="TabHeight">The height of the header tab.</param>
/// <param name="Sections">The section separators.</param>
internal sealed record PlacedGroup(
    SequenceGroupStart Start,
    double X,
    double Y,
    double Width,
    double Height,
    TextBlock Keyword,
    TextBlock? Label,
    double TabWidth,
    double TabHeight,
    IReadOnlyList<PlacedElse> Sections) : PlacedItem
{
    /// <summary>
    ///     Gets the outline of a partition, which goes from one side of the diagram to the other; null for the frame itself.
    /// </summary>
    public (double X, double Width)? Outline { get; init; }
}

/// <summary>
///     A placed divider.
/// </summary>
/// <param name="Text">The text, or null when it is empty.</param>
/// <param name="X1">The left end.</param>
/// <param name="X2">The right end.</param>
/// <param name="Top">The top of the row.</param>
/// <param name="Height">The height of the row.</param>
/// <param name="RectWidth">The width of the text box.</param>
/// <param name="RectHeight">The height of the text box.</param>
internal sealed record PlacedDivider(TextBlock? Text, double X1, double X2, double Top, double Height, double RectWidth, double RectHeight) : PlacedItem;

/// <summary>
///     A placed page break: a dashed line in the row that the page before it and the page after it have in common.
/// </summary>
/// <param name="Break">The page break.</param>
/// <param name="X1">The left end.</param>
/// <param name="X2">The right end.</param>
/// <param name="Top">The top of the row.</param>
internal sealed record PlacedPageBreak(SequencePageBreak Break, double X1, double X2, double Top) : PlacedItem;

/// <summary>
///     The text of a placed delay.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="X">The x of the text.</param>
/// <param name="Top">The top of the text.</param>
internal sealed record PlacedDelay(TextBlock Text, double X, double Top) : PlacedItem;

/// <summary>
///     A placed vertical arrow between the rows of two messages.
/// </summary>
/// <param name="Measure">The event.</param>
/// <param name="X">The x of the arrow.</param>
/// <param name="Y1">The tip of its upper head.</param>
/// <param name="Y2">The tip of its lower head (above the other one when both messages stand on one row).</param>
/// <param name="Text">The text on its right, or null.</param>
internal sealed record PlacedMeasure(SequenceMeasure Measure, double X, double Y1, double Y2, TextBlock? Text) : PlacedItem
{
    /// <summary>Gets the left of the text.</summary>
    public double TextX => X + 4;

    /// <summary>Gets the top of the text, which has the middle of the arrow.</summary>
    public double TextTop => ((Y1 + Y2) / 2) - ((Text?.Height ?? 0) / 2);
}

/// <summary>
///     The cross that ends a destroyed life line.
/// </summary>
/// <param name="X">The x of the center.</param>
/// <param name="Y">The y of the center.</param>
internal sealed record PlacedDestroy(double X, double Y) : PlacedItem;

/// <summary>
///     A placed box around participants.
/// </summary>
/// <param name="Box">The box.</param>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
/// <param name="Title">The title, or null.</param>
internal sealed record PlacedBox(SequenceBox Box, double X, double Y, double Width, double Height, TextBlock? Title);

/// <summary>
///     A page: the part of the rows that stands between its heads and its tails. Two pages have the row of their break in
///     common.
/// </summary>
/// <param name="Title">The title, or null.</param>
/// <param name="Location">Where the page starts in the text.</param>
/// <param name="Top">The top of the part; that of the first page is where the life lines start.</param>
/// <param name="Bottom">The bottom of the part; that of the last page is where the life lines end.</param>
/// <param name="Overhang">The part of <see cref="SequenceGeometry.Overhang"/> that something on the page needs.</param>
internal sealed record SequencePage(PageText? Title, PlantUmlLocation Location, double Top, double Bottom, double Overhang);

/// <summary>
///     The laid-out geometry of a sequence diagram, before the page texts. The pages of a diagram with page breaks are laid
///     out as one.
/// </summary>
/// <param name="Participants">The participants.</param>
/// <param name="Lifelines">The parts of the life lines.</param>
/// <param name="Activations">The activation boxes.</param>
/// <param name="Items">The events in drawing order.</param>
/// <param name="Boxes">The boxes.</param>
/// <param name="Pages">The pages from top to bottom, at least one.</param>
/// <param name="OffsetX">The horizontal offset that moves the leftmost extent to the margin.</param>
/// <param name="Width">The width of the body (with its margins).</param>
/// <param name="Height">The height of the body (with its margins).</param>
internal sealed record SequenceGeometry(
    IReadOnlyList<PlacedParticipant> Participants,
    IReadOnlyList<PlacedLifeline> Lifelines,
    IReadOnlyList<PlacedActivation> Activations,
    IReadOnlyList<PlacedItem> Items,
    IReadOnlyList<PlacedBox> Boxes,
    IReadOnlyList<SequencePage> Pages,
    double OffsetX,
    double Width,
    double Height)
{
    /// <summary>
    ///     Gets the part of the width at the right that the page texts do not count (see <see cref="Scene.Overhang"/>).
    /// </summary>
    public double Overhang { get; init; }
}

/// <summary>
///     Lays a sequence diagram out as PlantUML's sequence engine does: participant columns spaced by the width their
///     messages need, and rows of messages, notes, groups, dividers, delays and spaces from top to bottom.
/// </summary>
/// <remarks>
///     <para>
///         <b>Columns.</b> Every participant has a column as wide as its head; neighbor columns are at least 10 pixels
///         apart (20 between two boxes, and more where a box has a margin). A message pushes its receiver right until the arrow is as long as its text
///         plus 24 pixels (plus 5 pixels for each activation box it meets); a message to itself pushes the participants
///         apart on the side of its loop; a group frame pushes the participants outside it past its margins. The
///         constraints all point from left to right, so one pass in column order solves them, except when rows stand side
///         by side (<see cref="SolveInPasses"/>). The diagram is then moved so that its leftmost extent (a note left of
///         the first participant, a group frame) is at the 10-pixel margin. An arrow from or to the border is drawn to the
///         edge of the finished diagram; only one at the left border pushes its participant, until its text fits.
///     </para>
///     <para>
///         <b>Rows.</b> The heads are aligned at the bottom, the life lines start below them, and the first row starts
///         8 pixels lower. A message row is as tall as its text plus 14 pixels (and its slant), a self message adds 25, a
///         note adds 20, a group adds its header, 18 pixels of margins, and its sections, a divider is its text box plus
///         20, a delay 28 (plus its text), a page break 21, and a space its height. The row of a message that creates its
///         receiver is at least as tall as the head in it, and a <c>destroy</c> without a message has a row of 18 pixels
///         for its cross. Rows side by side have their arrows on one line, and the next row starts below the lowest of
///         them. The life lines end 10 pixels below the last row, where the tails start unless the foot box is hidden.
///     </para>
///     <para>
///         <b>Limits.</b> The work of a layout is counted against <see cref="PlantUmlLimits.MaxLayoutWork"/>
///         (<see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>) and the cancellation token is checked as it goes. An
///         instance lays out one diagram on one thread; <see cref="Run"/> is thread-safe.
///     </para>
/// </remarks>
internal sealed partial class SequenceLayout
{
    /// <summary>The margin around the diagram.</summary>
    private const double Margin = 10;

    /// <summary>The smallest space between neighbor columns.</summary>
    private const double ColumnGap = 10;

    /// <summary>The length a message arrow needs beyond its text.</summary>
    private const double MessageMargin = 24;

    /// <summary>The horizontal step of nested activation boxes (half their width).</summary>
    private const double LiveDelta = 5;

    /// <summary>The space between the life line start and the first row.</summary>
    private const double FirstRowGap = 8;

    /// <summary>The space between the last row and the life line end.</summary>
    private const double LastRowGap = 10;

    /// <summary>The smallest width of a self message.</summary>
    private const double SelfMinWidth = 50;

    /// <summary>The width of a self message loop.</summary>
    private const double SelfLoop = 42;

    /// <summary>The margin of a group frame around its content.</summary>
    private const double FrameMargin = 16;

    /// <summary>The space a group frame keeps on its left.</summary>
    private const double FrameOuterLeft = 3;

    /// <summary>The space a group frame keeps on its right.</summary>
    private const double FrameOuterRight = 9;

    /// <summary>The space above a group frame.</summary>
    private const double FrameTopMargin = 4;

    /// <summary>The height of the row of a cross without a message.</summary>
    private const double DestroyRow = 18;

    /// <summary>The height of the row of a page break: 10 above its line and 10 below it.</summary>
    private const double PageBreakRow = 21;

    /// <summary>The space below a group frame.</summary>
    private const double FrameBottomMargin = 14;

    /// <summary>How many units of work pass between two cancellation checks.</summary>
    private const long CancellationStride = 256;

    /// <summary>The model.</summary>
    private readonly SequenceModel _model;

    /// <summary>The context of the call.</summary>
    private readonly DiagramRenderContext _context;

    /// <summary>The measured events, by event index.</summary>
    private readonly EventInfo[] _info;

    /// <summary>The measured participants.</summary>
    private readonly ColumnInfo[] _columns;

    /// <summary>The left of every head side by side, without any space: where PlantUML starts to move them.</summary>
    private readonly double[] _starts;

    /// <summary>The work done so far.</summary>
    private long _work;

    /// <summary>
    ///     Initializes a layout.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="context">The context of the call.</param>
    private SequenceLayout(SequenceModel model, DiagramRenderContext context)
    {
        _model = model;
        _context = context;
        _info = new EventInfo[model.Events.Count];
        _columns = new ColumnInfo[model.Participants.Count];
        _starts = new double[_columns.Length];
        _titleMargins = new (double, double)[_columns.Length];
        _margins = new (double, double)[_columns.Length];
        _titles = new TextBlock?[model.Boxes.Count];
    }

    /// <summary>
    ///     Gets the theme.
    /// </summary>
    private SkinTheme Theme => _model.Theme;

    /// <summary>
    ///     Gets the extra space between a message text and its arrow for a thick arrow: half the width the line has
    ///     beyond 1 pixel, so that a thick line does not touch its label (0 at the default thickness).
    /// </summary>
    private double ArrowClearance => Math.Max(0, (Theme.ArrowThickness - 1) / 2);

    /// <summary>
    ///     Lays a sequence diagram out.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="context">The context of the call.</param>
    /// <returns>The geometry.</returns>
    /// <exception cref="PlantUmlException">Thrown when the layout needs more work than the limit allows.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the call is canceled.</exception>
    public static SequenceGeometry Run(SequenceModel model, DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(context);
        var layout = new SequenceLayout(model, context);
        layout.Measure();
        var positions = layout.SolveColumns();
        return layout.PlaceRows(positions);
    }

    /// <summary>
    ///     Gets the font of a style.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <returns>The font.</returns>
    internal static SceneFont FontOf(ElementStyle style) => new(style.FontFamily, style.FontSize, style.Bold, style.Italic);

    /// <summary>
    ///     Counts work and checks the limit and the cancellation.
    /// </summary>
    /// <param name="units">The units of work.</param>
    /// <exception cref="PlantUmlException">Thrown when the work exceeds the limit.</exception>
    private void Tick(long units = 1)
    {
        var before = _work;
        _work += units;
        var limit = _context.Limits.MaxLayoutWork;
        if (_work > limit)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the layout needs more than {limit} units of work"),
                _model.KeywordLocation,
                "simplify the diagram, or raise PlantUmlLimits.MaxLayoutWork when the source is trusted");
        }

        if (before / CancellationStride != _work / CancellationStride)
        {
            _context.CancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>
    ///     Lays out a text in a style.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The style.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="wrap">The wrapping width, or zero.</param>
    /// <param name="mode">The markup that the text has.</param>
    /// <returns>The block.</returns>
    private TextBlock Text(string text, ElementStyle style, PlantUmlLocation location, double wrap = 0, TextMode mode = TextMode.Full)
    {
        Tick(1 + (text.Length / 64));
        return _context.Text.Layout(text, FontOf(style), style.FontColor, wrap, location, mode);
    }

    /// <summary>
    ///     Measures the participants and the events, and works out the activation levels of every message.
    /// </summary>
    private void Measure()
    {
        for (var i = 0; i < _columns.Length; i++)
        {
            _columns[i] = MeasureParticipant(_model.Participants[i]);
            _starts[i] = i == 0 ? 0 : _starts[i - 1] + _columns[i - 1].Width;
        }

        var levels = new int[_columns.Length];
        var (balances, maxLevels) = (new int[_columns.Length], new int[_columns.Length]);
        for (var i = 0; i < _info.Length; i++)
        {
            Tick();
            _info[i] = MeasureEvent(i, levels);
            if (_model.Events[i] is SequenceLifeEvent { Change: { Participant: var p, Action: not LifeAction.Create and var action } })
            {
                // (as PlantUML counts the room of the boxes, one that closes before it was open takes from the next one)
                balances[p] += action == LifeAction.Activate ? 1 : -1;
                maxLevels[p] = Math.Max(maxLevels[p], balances[p]);
            }
        }

        for (var i = 0; i < _columns.Length; i++)
        {
            _columns[i] = _columns[i] with { MaxLevel = maxLevels[i] };
        }

        MeasureNoteRows();
        MeasureBoxes();
    }

    /// <summary>
    ///     Measures a participant: its text, its column width, and its head height.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <returns>The measures.</returns>
    private ColumnInfo MeasureParticipant(SequenceParticipant participant)
    {
        var element = participant.Kind switch
        {
            ParticipantKind.Actor => SkinElement.Actor,
            ParticipantKind.Boundary => SkinElement.Boundary,
            ParticipantKind.Control => SkinElement.Control,
            ParticipantKind.Entity => SkinElement.Entity,
            ParticipantKind.Database => SkinElement.Database,
            ParticipantKind.Collections => SkinElement.Collections,
            ParticipantKind.Queue => SkinElement.Queue,
            _ => SkinElement.Participant,
        };
        var style = Theme[element];

        // The name of a figure stands on the page, the others in their box
        var fill = participant.Kind is ParticipantKind.Participant or ParticipantKind.Collections or ParticipantKind.Queue ? participant.Fill ?? style.Fill : null;
        var text = TextOf(participant, style with { Fill = fill });
        var (w, h) = (text.Width, text.Height);
        var pad = style.Padding;
        var (width, height) = participant.Kind switch
        {
            ParticipantKind.Actor => (Math.Max(27, w + 6), 60 + h),
            ParticipantKind.Boundary => (Math.Max(49, w + 6), 32 + h),
            ParticipantKind.Control or ParticipantKind.Entity => (Math.Max(32, w + 6), 32 + h),
            ParticipantKind.Database => (Math.Max(36, w + 6), 46 + h),
            ParticipantKind.Collections => (w + (2 * pad) + 4, h + (2 * pad) + 5),
            ParticipantKind.Queue => (w + 20, h + 10),
            _ => (w + (2 * pad), h + (2 * pad) + 1),
        };
        return new ColumnInfo(text, style, width, height, 0);
    }

    /// <summary>
    ///     Lays out the stereotypes and the name of a participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <param name="style">The style of the name. The stereotypes have it too, in italics unless it is bold.</param>
    /// <returns>The text.</returns>
    private ParticipantText TextOf(SequenceParticipant participant, ElementStyle style)
    {
        var name = Text(participant.Display, style, participant.Location);
        if (participant.Stereotype is not { } stereotype)
        {
            return new ParticipantText(name, null);
        }

        var labels = string.Join('\n', stereotype.Labels.Select(l => "\u00AB" + l + "\u00BB"));
        var lines = labels.Length == 0 ? [] : Text(labels, style with { Italic = style.Italic || !style.Bold }, participant.Location).Lines;

        // (PlantUML fails on a circle without a color here, so it gets the one of a class)
        var spot = stereotype.Spot is { } character
            ? ClassRenderer.Spot(_context.Text, character, stereotype.SpotColor ?? ClassRenderer.SpotColor(ClassKind.Class), style, Theme.CircledCharacterRadius, participant.Location)
            : null;
        return new ParticipantText(name with { Lines = [.. lines, .. name.Lines] }, spot);
    }

    /// <summary>
    ///     Measures an event and advances the activation levels.
    /// </summary>
    /// <param name="index">The index of the event.</param>
    /// <param name="levels">The current activation level of every participant.</param>
    /// <returns>The measures.</returns>
    private EventInfo MeasureEvent(int index, int[] levels)
    {
        var item = _model.Events[index];
        var info = new EventInfo();
        switch (item)
        {
            case SequenceArrow message:
                MeasureMessage(message, index, info, levels);
                break;
            case SequenceLifeEvent { Change: var change }:
                info.LevelFrom = levels[change.Participant] = change.Action switch
                {
                    LifeAction.Activate => levels[change.Participant] + 1,
                    LifeAction.Create => levels[change.Participant],
                    _ => Math.Max(0, levels[change.Participant] - 1),
                };
                break;
            case SequenceNote note:
                MeasureNote(note, info);
                info.LevelFrom = note is { Position: NotePosition.Right, OnMessage: false } ? LevelBeside(index, note.First, levels[note.First]) : 0;
                break;
            case SequenceGroupStart start:
                MeasureGroup(start, info);
                break;
            case SequenceGroupElse otherwise:
                info.Label = otherwise.Label is null ? null : Text("[" + otherwise.Label + "]", Theme[SkinElement.Group], item.Location);
                info.Height = (info.Label?.Height ?? 0) + 6;
                break;
            case SequenceDivider divider:
                MeasureDivider(divider, info);
                break;
            case SequenceDelay delay:
                info.Text = delay.Text.Length == 0 ? null : Text(delay.Text, Theme[SkinElement.Delay], item.Location);
                info.Height = info.Text is null ? 28 : info.Text.Height + 28;
                break;
            case SequenceSpace space:
                info.Height = space.Height;
                break;
            case SequenceReference reference:
                MeasureReference(reference, info);
                break;
            case SequencePageBreak:
                info.Height = PageBreakRow;
                break;
            case SequenceMeasure measure:
                info.Text = measure.Text.Length == 0 ? null : Text(measure.Text, Theme[SkinElement.Arrow], item.Location);
                break;
        }

        return info;
    }

    /// <summary>
    ///     Gets the room that a message to itself takes beside the life line: its loop or its text with the margins.
    /// </summary>
    /// <param name="info">The measures of the message.</param>
    /// <returns>The width.</returns>
    private static double LoopWidth(EventInfo info) => Math.Max(info.TextWidth + 14, SelfMinWidth);

    /// <summary>
    ///     Gets which columns a message touches and how much room its row takes beside them. The columns, the group
    ///     frames, the boxes, and the width of the diagram all follow from this.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="info">Its measures.</param>
    /// <returns>The reach.</returns>
    private Reach ReachOf(SequenceArrow message, EventInfo info)
    {
        var (from, to) = message.Ends;
        if (message is SequenceBorderMessage border)
        {
            var length = info.TextWidth + MessageMargin;
            var (left, right) = border.Left ? (length, 0.0) : (0.0, length);
            return new Reach(from, from, left, right, left, right, 0, LiveDelta * info.LevelTo);
        }

        if (message is SequenceMessage { Creates: true })
        {
            // The arrow ends at the head that it creates; as in PlantUML, a note on the right is always beside a head
            var (atLeft, atRight) = (to < from ? _columns[to].Width / 2 : 0, to > from ? _columns[to].Width / 2 : 0);
            return new Reach(Math.Min(from, to), Math.Max(from, to), -atLeft, -atRight, -atLeft, -atRight, 0, _columns[Math.Max(from, to)].Width / 2);
        }

        if (from != to)
        {
            return new Reach(Math.Min(from, to), Math.Max(from, to), 0, 0, 0, 0, 0, LiveDelta * (to > from ? info.LevelTo : info.LevelFrom));
        }

        var width = LoopWidth(info);
        var drawn = Math.Max(SelfLoop, info.TextWidth > 0 ? info.TextWidth + 7 : 0);
        var levels = LiveDelta * _columns[from].MaxLevel;
        if (message is not SequenceMessage { HeadOnLeft: true })
        {
            return new Reach(from, from, 0, levels + width, 0, levels + drawn, 0, levels + width);
        }

        var active = info.LevelFrom > 0 ? LiveDelta : 0;
        return new Reach(from, from, width + active, levels, drawn + active, levels, width + active, levels);
    }

    /// <summary>
    ///     Measures a message: its text, the activation levels at both ends, and the height of its row.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="index">Its event index.</param>
    /// <param name="info">The measures to fill.</param>
    /// <param name="levels">The current levels.</param>
    private void MeasureMessage(SequenceArrow message, int index, EventInfo info, int[] levels)
    {
        var style = Theme[SkinElement.Arrow];
        info.Label = Text(message.Label, style, message.Location, Theme.MaxMessageSize);
        if (message.Number is not null)
        {
            // PlantUML does not read the alignment of a text beside a number
            info.Label = info.Label with { Natural = null };
        }

        // (the lines of a label are aligned as the label itself; for 'direction' PlantUML leaves them on the left)
        info.Label = info.Label with
        {
            Natural = info.Label.Natural ?? Theme.MessageAlign switch
            {
                "center" => TextAlign.Center,
                "right" => TextAlign.Right,
                _ => null,
            },
        };

        info.Number = message.Number is null ? null : Text(message.Number, style, message.Location);
        var numberWidth = info.Number is null ? 0 : info.Number.Width + 4;

        // (as in PlantUML, a number without a label has a space after it)
        info.TextWidth = numberWidth + (info.Number is not null && message.Label.Length == 0 ? _context.Text.Width(" ", FontOf(style)) : info.Label.Width);

        // (a thick arrow keeps its label clear: the row grows by the clearance between the text and the line)
        info.TextHeight = Math.Max(info.Label.Height, info.Number?.Height ?? 0) + 2 + ArrowClearance;
        var (from, to) = message.Ends;
        info.AheadFrom = LookAhead(index, from, levels[from]);
        info.AheadTo = LookAhead(index, to, levels[to]);
        if (message is SequenceMessage { IsSelf: true })
        {
            // The loop leaves at the level before the message and comes back at the level after it
            (info.LevelFrom, info.LevelTo) = (levels[from], info.AheadTo.After);
            info.Height = info.TextHeight + 25;
            info.Line = info.TextHeight + 6.5;
            return;
        }

        // The activations at the arrow already count at both ends; a deactivation only after the arrow
        (info.LevelFrom, info.LevelTo) = (info.AheadFrom.Open, info.AheadTo.Open);
        info.Line = Theme.ResponseBelowArrow && message.Arrow.Dotted ? 6 : info.TextHeight + 4;
        info.Slant = SlantOf(message, to < from);
        info.Height = info.TextHeight + 12 + info.Slant.Left + info.Slant.Right;
        if (message is SequenceMessage { Creates: true })
        {
            info.Height = Math.Max(info.Height, _columns[to].Height);
        }
    }

    /// <summary>
    ///     Gets how much lower each end of a slanted arrow is, by PlantUML's rule: an end goes down when the other end has
    ///     no head or a cross, and the right end also when the left end has a full head.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="toLeft">Whether the arrow points to the left.</param>
    /// <returns>The slant at both ends.</returns>
    private static (double Left, double Right) SlantOf(SequenceArrow message, bool toLeft)
    {
        if (message is not SequenceMessage { Slant: > 0 and var slant })
        {
            return default;
        }

        var (left, right) = toLeft ? (message.Arrow.ToHead, message.Arrow.FromHead) : (message.Arrow.FromHead, message.Arrow.ToHead);
        return (
            right is ArrowHead.None or ArrowHead.Cross ? slant : 0,
            left is ArrowHead.Open or ArrowHead.OpenHalfTop or ArrowHead.OpenHalfBottom ? 0 : slant);
    }

    /// <summary>
    ///     Measures a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="info">The measures to fill.</param>
    private void MeasureNote(SequenceNote note, EventInfo info)
    {
        // A note has paddings of 6 and 15 around its text and 5 above and below; a hexagon 12 and a rectangle 4 on
        // every side; every outline is 5 pixels inside its layout box
        var style = note.Colors?.Over(Theme[SkinElement.Note]) ?? Theme[SkinElement.Note];
        info.Text = Text(note.Text, style, note.Location, mode: note.Shape == NoteShape.Note ? TextMode.Body : TextMode.Full);
        if (note.Shape == NoteShape.Note)
        {
            // (PlantUML does not read the alignment of a text on a sheet)
            info.Text = info.Text with { Natural = null };
        }

        var (padX, padY) = note.Shape switch
        {
            NoteShape.Hexagon => (24.0, 8.0),
            NoteShape.Box => (8.0, 8.0),
            _ => (21.0, 10.0),
        };
        info.TextWidth = info.Text.Width + padX + 10;
        info.TextHeight = info.Text.Height + padY;
        info.Height = info.TextHeight + 10;
        info.Line = info.Height / 2;
    }

    /// <summary>
    ///     Measures a group header: its tab text and its condition.
    /// </summary>
    /// <param name="start">The group start.</param>
    /// <param name="info">The measures to fill.</param>
    private void MeasureGroup(SequenceGroupStart start, EventInfo info)
    {
        if (start.IsPartition)
        {
            // (as in PlantUML, a backslash in the title stands as written)
            info.Text = Text(start.Keyword.Replace("\\", "\\\\", StringComparison.Ordinal), Theme[SkinElement.SequencePartition], start.Location);
            info.TextWidth = info.Text.Width;
            info.Height = info.Text.Height + 18 + FrameTopMargin;
            return;
        }

        info.Text = Text(start.Keyword, Theme[SkinElement.GroupHeader], start.Location);
        info.Label = start.Label is null ? null : Text("[" + start.Label + "]", Theme[SkinElement.Group], start.Location);
        info.TabWidth = info.Text.Width + 45;
        info.TabHeight = info.Text.Height + 2;
        info.TextWidth = info.TabWidth + (info.Label is null ? 0 : info.Label.Width + 15);

        // Beside the tab there is room for 15 of the condition
        info.Height = info.TabHeight + 10 + FrameTopMargin + Math.Max(0, (info.Label?.Height ?? 0) - 15);
    }

    /// <summary>
    ///     Measures a divider: its text box and its row height.
    /// </summary>
    /// <param name="divider">The divider.</param>
    /// <param name="info">The measures to fill.</param>
    private void MeasureDivider(SequenceDivider divider, EventInfo info)
    {
        var style = Theme[SkinElement.Separator];
        if (divider.Text.Length == 0)
        {
            info.Height = 28;
            return;
        }

        info.Text = Text(divider.Text, style, divider.Location);
        info.TextWidth = info.Text.Width + (2 * style.Padding) + 6;
        info.TextHeight = info.Text.Height + (2 * style.Padding);
        info.Height = info.TextHeight + 20;
    }

    /// <summary>
    ///     The measures of a participant.
    /// </summary>
    /// <param name="Text">The text.</param>
    /// <param name="Style">The style.</param>
    /// <param name="Width">The width of the column.</param>
    /// <param name="Height">The height of the head and tail.</param>
    /// <param name="MaxLevel">The deepest activation level.</param>
    private sealed record ColumnInfo(ParticipantText Text, ElementStyle Style, double Width, double Height, int MaxLevel);

    /// <summary>
    ///     How far the row of a message reaches (see <see cref="ReachOf"/>).
    /// </summary>
    /// <param name="First">The first participant that the message touches.</param>
    /// <param name="Last">The last participant that the message touches.</param>
    /// <param name="Left">The room that the row takes left of the first life line.</param>
    /// <param name="Right">The room that the row takes right of the last life line.</param>
    /// <param name="DrawnLeft">How far left of the first life line something is drawn, which a group frame goes around.</param>
    /// <param name="DrawnRight">How far right of the last life line something is drawn.</param>
    /// <param name="NoteLeft">How far left of the first life line a note at the message ends.</param>
    /// <param name="NoteRight">How far right of the last life line a note at the message starts.</param>
    private readonly record struct Reach(
        int First,
        int Last,
        double Left,
        double Right,
        double DrawnLeft,
        double DrawnRight,
        double NoteLeft,
        double NoteRight);

    /// <summary>
    ///     The measures of an event.
    /// </summary>
    private sealed class EventInfo
    {
        /// <summary>Gets or sets the main text (a note, a group tab, a divider, a delay).</summary>
        public TextBlock? Text { get; set; }

        /// <summary>Gets or sets the label (a message label, a condition).</summary>
        public TextBlock? Label { get; set; }

        /// <summary>Gets or sets the number of a message.</summary>
        public TextBlock? Number { get; set; }

        /// <summary>Gets or sets the width the text needs.</summary>
        public double TextWidth { get; set; }

        /// <summary>Gets or sets the height of the text.</summary>
        public double TextHeight { get; set; }

        /// <summary>Gets or sets the height of the row.</summary>
        public double Height { get; set; }

        /// <summary>Gets or sets how far below the top of its row the line is that rows side by side have in common.</summary>
        public double Line { get; set; }

        /// <summary>Gets or sets where a message was placed with the notes at it: its line, its left, and its right.</summary>
        public (double Y, double Left, double Right) Place { get; set; }

        /// <summary>Gets or sets the activation level of the sender, beside a note on the right, or after a life change.</summary>
        public int LevelFrom { get; set; }

        /// <summary>Gets or sets the activation level of the receiver (with an activation on the arrow).</summary>
        public int LevelTo { get; set; }

        /// <summary>Gets or sets how much lower each end of a slanted arrow is.</summary>
        public (double Left, double Right) Slant { get; set; }

        /// <summary>Gets or sets what the life changes right after a message do to its sender.</summary>
        public Ahead AheadFrom { get; set; }

        /// <summary>Gets or sets what the life changes right after a message do to its receiver.</summary>
        public Ahead AheadTo { get; set; }

        /// <summary>Gets or sets the width of the header tab of a group or a reference.</summary>
        public double TabWidth { get; set; }

        /// <summary>Gets or sets the height of the header tab of a group or a reference.</summary>
        public double TabHeight { get; set; }

        /// <summary>Gets or sets a value indicating whether a note shares its row with the notes beside it in the text.</summary>
        public bool IsMerged { get; set; }

        /// <summary>Gets or sets how far such a note is moved out by the others at its place; for a reference over one participant, the x where that was at first.</summary>
        public double Offset { get; set; }

        /// <summary>Gets or sets the widths of the notes at a reference, or at the end of a group that starts here.</summary>
        public (double Left, double Right) Notes { get; set; }
    }
}
