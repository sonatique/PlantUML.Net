// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     The shape of a participant.
/// </summary>
internal enum ParticipantKind
{
    /// <summary>A box (<c>participant</c>).</summary>
    Participant,

    /// <summary>A stick figure (<c>actor</c>).</summary>
    Actor,

    /// <summary>A circle on a T-bar (<c>boundary</c>).</summary>
    Boundary,

    /// <summary>A circle with an arrow (<c>control</c>).</summary>
    Control,

    /// <summary>An underlined circle (<c>entity</c>).</summary>
    Entity,

    /// <summary>A cylinder (<c>database</c>).</summary>
    Database,

    /// <summary>Two stacked boxes (<c>collections</c>).</summary>
    Collections,

    /// <summary>A horizontal cylinder (<c>queue</c>).</summary>
    Queue,
}

/// <summary>
///     A participant of a sequence diagram.
/// </summary>
/// <param name="Code">The name messages use (the alias when one is given).</param>
/// <param name="Display">The text drawn in the head and the tail.</param>
/// <param name="Kind">The shape.</param>
/// <param name="Location">The location of the declaration or first use.</param>
internal sealed record SequenceParticipant(string Code, string Display, ParticipantKind Kind, PlantUmlLocation Location)
{
    /// <summary>
    ///     Gets the fill written after the declaration (<c>#color</c>), or null for the theme's.
    /// </summary>
    public Rgba32? Fill { get; init; }

    /// <summary>
    ///     Gets the stereotypes drawn above the name with their spot, or null.
    /// </summary>
    public Stereotype? Stereotype { get; init; }

    /// <summary>
    ///     Gets the address of the declaration as it is written, which is not drawn, or null.
    /// </summary>
    public string? Address { get; init; }

    /// <summary>
    ///     Gets the <c>order</c> value of the declaration, or null.
    /// </summary>
    public int? Order { get; init; }
}

/// <summary>
///     A box around participants (<c>box "title" #color</c> ... <c>end box</c>), which may hold other boxes.
/// </summary>
/// <param name="Title">The title, or null.</param>
/// <param name="First">The index of the first participant in the box or in a box inside it.</param>
/// <param name="Last">The index of the last one.</param>
/// <param name="Location">The location of the <c>box</c> statement.</param>
internal sealed record SequenceBox(string? Title, int First, int Last, PlantUmlLocation Location)
{
    /// <summary>
    ///     Gets the fill, or null for the theme's.
    /// </summary>
    public Rgba32? Fill { get; init; }

    /// <summary>
    ///     Gets the box around this one, or null.
    /// </summary>
    public SequenceBox? Parent { get; init; }

    /// <summary>
    ///     Gets how many boxes are around this one.
    /// </summary>
    public int Depth { get; init; }
}

/// <summary>
///     The decoration at one end of an arrow.
/// </summary>
internal enum ArrowHead
{
    /// <summary>No head.</summary>
    None,

    /// <summary>A filled head (<c>&gt;</c>).</summary>
    Filled,

    /// <summary>An open head of two lines (<c>&gt;&gt;</c>).</summary>
    Open,

    /// <summary>The upper half of a filled head (<c>\</c>).</summary>
    HalfTop,

    /// <summary>The lower half of a filled head (<c>/</c>).</summary>
    HalfBottom,

    /// <summary>The upper line of an open head (<c>\\</c>).</summary>
    OpenHalfTop,

    /// <summary>The lower line of an open head (<c>//</c>).</summary>
    OpenHalfBottom,

    /// <summary>A cross: the message is lost (<c>x</c>).</summary>
    Cross,
}

/// <summary>
///     The look of a message arrow: its body and the decorations of both ends.
/// </summary>
/// <param name="Dotted">Whether the body is dotted (<c>--&gt;</c>).</param>
/// <param name="FromHead">The decoration at the end of the sender.</param>
/// <param name="ToHead">The decoration at the end of the receiver.</param>
internal sealed record ArrowStyle(bool Dotted, ArrowHead FromHead, ArrowHead ToHead)
{
    /// <summary>
    ///     Gets a value indicating whether a circle is drawn at the end of the sender (<c>o-&gt;</c>).
    /// </summary>
    public bool FromCircle { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a circle is drawn at the end of the receiver (<c>-&gt;o</c>).
    /// </summary>
    public bool ToCircle { get; init; }

    /// <summary>
    ///     Gets the color of the arrow (<c>-[#red]&gt;</c>), or null for the theme's.
    /// </summary>
    public Rgba32? Color { get; init; }
}

/// <summary>
///     A change of the life of a participant.
/// </summary>
internal enum LifeAction
{
    /// <summary>An activation starts (<c>activate</c>, <c>++</c>).</summary>
    Activate,

    /// <summary>The latest activation ends (<c>deactivate</c>, <c>--</c>).</summary>
    Deactivate,

    /// <summary>The life line ends with a cross (<c>destroy</c>, <c>!!</c>).</summary>
    Destroy,

    /// <summary>The next message starts the life line (<c>create</c>, <c>**</c>).</summary>
    Create,
}

/// <summary>
///     A change of the life of one participant.
/// </summary>
/// <param name="Participant">The index of the participant.</param>
/// <param name="Action">The change.</param>
/// <param name="Fill">The fill of an activation, or null for the theme's.</param>
internal sealed record LifeChange(int Participant, LifeAction Action, Rgba32? Fill);

/// <summary>
///     One event of a sequence diagram, in the order the diagram draws them from top to bottom.
/// </summary>
internal abstract record SequenceEvent
{
    /// <summary>
    ///     Gets the location of the statement.
    /// </summary>
    public PlantUmlLocation Location { get; init; }

    /// <summary>
    ///     Gets a value indicating whether it stands beside the event before it (<c>&amp; A -&gt; B</c>): a message, a note, or a
    ///     group. A <c>par2</c> group and its sections always do.
    /// </summary>
    public bool WithPrevious { get; init; }
}

/// <summary>
///     A message of any kind: one arrow with its label and its number.
/// </summary>
/// <param name="Label">The label text (creole allowed), possibly empty.</param>
/// <param name="Arrow">The look of the arrow.</param>
internal abstract record SequenceArrow(string Label, ArrowStyle Arrow) : SequenceEvent
{
    /// <summary>
    ///     Gets the participants at the two ends; the same one twice when the arrow meets only one.
    /// </summary>
    public abstract (int From, int To) Ends { get; }

    /// <summary>
    ///     Gets the number drawn before the label (<c>autonumber</c>), or null.
    /// </summary>
    public string? Number { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the message keeps its row and is not drawn (<c>-[hidden]&gt;</c>).
    /// </summary>
    public bool Hidden { get; init; }
}

/// <summary>
///     A message between two participants (or a participant and itself).
/// </summary>
/// <param name="From">The index of the sender.</param>
/// <param name="To">The index of the receiver.</param>
/// <param name="Label">The label text (creole allowed), possibly empty.</param>
/// <param name="Arrow">The look of the arrow.</param>
internal sealed record SequenceMessage(int From, int To, string Label, ArrowStyle Arrow) : SequenceArrow(Label, Arrow)
{
    /// <summary>
    ///     Gets the receivers after the first one (<c>A -&gt; B &amp; C</c>), each with an arrow of its own without a label.
    /// </summary>
    public int[] MoreReceivers { get; init; } = [];

    /// <summary>
    ///     Gets how far the arrow goes down on its way (<c>-&gt;(20)</c>), in pixels.
    /// </summary>
    public double Slant { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the arrow is written with its head on the left (<c>A &lt;- B</c>): a message to
    ///     itself then loops on the left of the life line.
    /// </summary>
    public bool HeadOnLeft { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the message creates its receiver: the head stands in the row of the message.
    /// </summary>
    public bool Creates { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the message goes from a participant to itself.
    /// </summary>
    public bool IsSelf => From == To;

    /// <inheritdoc/>
    public override (int From, int To) Ends => (From, To);
}

/// <summary>
///     A message from or to the border of the diagram (<c>[-&gt; A</c>, <c>A -&gt;]</c>, <c>?-&gt; A</c>).
/// </summary>
/// <param name="Participant">The index of the participant at the other end.</param>
/// <param name="FromBorder">Whether the participant receives the message.</param>
/// <param name="Left">Whether it is the left border.</param>
/// <param name="Short">Whether the arrow is only as long as its label needs, and does not reach the border.</param>
/// <param name="Label">The label text (creole allowed), possibly empty.</param>
/// <param name="Arrow">The look of the arrow.</param>
internal sealed record SequenceBorderMessage(int Participant, bool FromBorder, bool Left, bool Short, string Label, ArrowStyle Arrow) : SequenceArrow(Label, Arrow)
{
    /// <inheritdoc/>
    public override (int From, int To) Ends => (Participant, Participant);
}

/// <summary>
///     A life change, at its place among the events: a statement of its own (<c>activate X</c>) or a shorthand of the
///     message before it (<c>++</c>).
/// </summary>
/// <param name="Change">The change.</param>
internal sealed record SequenceLifeEvent(LifeChange Change) : SequenceEvent
{
    /// <summary>
    ///     Gets a value indicating whether the last message before it touches the participant, with no delay between them:
    ///     then the change happens at the arrow of that message, unless something else is drawn between them.
    /// </summary>
    public bool AtMessage { get; init; }
}

/// <summary>
///     Where a note is drawn.
/// </summary>
internal enum NotePosition
{
    /// <summary>Left of a participant.</summary>
    Left,

    /// <summary>Right of a participant.</summary>
    Right,

    /// <summary>Over one participant, or across several.</summary>
    Over,

    /// <summary>Above the message before it.</summary>
    Top,

    /// <summary>Below the message before it.</summary>
    Bottom,
}

/// <summary>
///     The outline of a note.
/// </summary>
internal enum NoteShape
{
    /// <summary>A sheet with a folded corner (<c>note</c>).</summary>
    Note,

    /// <summary>A hexagon (<c>hnote</c>).</summary>
    Hexagon,

    /// <summary>A rectangle (<c>rnote</c>).</summary>
    Box,
}

/// <summary>
///     A note.
/// </summary>
/// <param name="Position">Where it is drawn.</param>
/// <param name="First">The index of the participant (the first one that a note over several names).</param>
/// <param name="Last">The index of the other participant of a note over several; else <paramref name="First"/>.</param>
/// <param name="Text">The text (creole allowed).</param>
/// <param name="Shape">The outline.</param>
internal sealed record SequenceNote(NotePosition Position, int First, int Last, string Text, NoteShape Shape) : SequenceEvent
{
    /// <summary>
    ///     Gets the colors, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the note belongs to the message, the reference or the group end before it and
    ///     the notes at that (<c>note left</c>, <c>right</c>, <c>top</c> or <c>bottom</c> without a participant).
    /// </summary>
    public bool OnMessage { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the note goes from one participant to another one (which may be the same):
    ///     <c>note over A, B</c> and <c>note across</c>.
    /// </summary>
    public bool IsSeveral { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the note goes over all participants (<c>note across</c>).
    /// </summary>
    public bool IsAcross { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the note shares the row of the notes right before it (the old <c>/ note</c>).
    /// </summary>
    public bool IsMerged { get; init; }
}

/// <summary>
///     A reference to another diagram (<c>ref over A, B : text</c>): a frame over the life lines.
/// </summary>
/// <param name="First">The index of its first participant.</param>
/// <param name="Last">The index of its last participant; the same when it is over one.</param>
/// <param name="Text">The text (creole allowed), possibly empty.</param>
/// <param name="Colors">The fill of its tab, or null for the theme's.</param>
internal sealed record SequenceReference(int First, int Last, string Text, ElementColors? Colors) : SequenceEvent
{
    /// <summary>
    ///     Gets the indexes of all participants that it names.
    /// </summary>
    public int[] Over { get; init; } = [];
}

/// <summary>
///     The start of a group (<c>alt</c>, <c>opt</c>, <c>loop</c>, <c>par</c>, <c>break</c>, <c>critical</c>,
///     <c>group</c>, <c>partition</c>).
/// </summary>
/// <param name="Keyword">The keyword drawn in the header tab (for <c>group</c>, its first text), or the title of a partition.</param>
/// <param name="Label">The condition drawn in brackets after the tab, or null.</param>
internal sealed record SequenceGroupStart(string Keyword, string? Label) : SequenceEvent
{
    /// <summary>
    ///     Gets the fill of the frame, or null for none.
    /// </summary>
    public Rgba32? Fill { get; init; }

    /// <summary>
    ///     Gets the fill of the header tab (<c>alt#Gold</c>), or null for the theme's.
    /// </summary>
    public Rgba32? HeaderFill { get; init; }

    /// <summary>
    ///     Gets a value indicating whether it is a <c>partition</c>: a frame as wide as the diagram with its title in the
    ///     middle and no tab.
    /// </summary>
    public bool IsPartition { get; init; }
}

/// <summary>
///     A new section of the innermost group (<c>else</c> or <c>also</c>).
/// </summary>
/// <param name="Label">The condition drawn in brackets, or null.</param>
internal sealed record SequenceGroupElse(string? Label) : SequenceEvent
{
    /// <summary>
    ///     Gets the fill of the section, or null for the one of the frame.
    /// </summary>
    public Rgba32? Fill { get; init; }
}

/// <summary>
///     The end of the innermost group (<c>end</c>).
/// </summary>
internal sealed record SequenceGroupEnd : SequenceEvent;

/// <summary>
///     A divider across the diagram (<c>== text ==</c>).
/// </summary>
/// <param name="Text">The text, possibly empty.</param>
internal sealed record SequenceDivider(string Text) : SequenceEvent;

/// <summary>
///     A delay: dotted life lines (<c>...</c> or <c>... text ...</c>).
/// </summary>
/// <param name="Text">The text, possibly empty.</param>
internal sealed record SequenceDelay(string Text) : SequenceEvent;

/// <summary>
///     Vertical space (<c>|||</c> or <c>||N||</c>).
/// </summary>
/// <param name="Height">The height in pixels.</param>
internal sealed record SequenceSpace(double Height) : SequenceEvent;

/// <summary>
///     The end of a page (<c>newpage</c>), drawn as a dashed line at the bottom of it and at the top of the next one.
/// </summary>
/// <param name="Title">The title of the next page, or null.</param>
internal sealed record SequencePageBreak(PageText? Title) : SequenceEvent;

/// <summary>
///     A vertical arrow with two heads between the rows of two messages (<c>{start} &lt;-&gt; {end} : 10 s</c>). It takes no
///     row, and all of them stand after the other events.
/// </summary>
/// <param name="FromEvent">The event index of the first message.</param>
/// <param name="ToEvent">The event index of the other message.</param>
/// <param name="Text">The text (creole allowed), possibly empty.</param>
internal sealed record SequenceMeasure(int FromEvent, int ToEvent, string Text) : SequenceEvent;
