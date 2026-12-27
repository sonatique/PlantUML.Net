// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.State;

/// <summary>
///     The kind of an element of a state diagram (PlantUML's leaf types of the state diagram).
/// </summary>
internal enum StateKind
{
    /// <summary>A state: a rounded box with its name and its descriptions, or a composite state.</summary>
    State,

    /// <summary>The start pseudo-state (<c>[*]</c> as a source, <c>&lt;&lt;start&gt;&gt;</c>): a filled circle.</summary>
    Start,

    /// <summary>The end pseudo-state (<c>[*]</c> as a target, <c>&lt;&lt;end&gt;&gt;</c>): a ring around a filled circle.</summary>
    End,

    /// <summary>A choice (<c>&lt;&lt;choice&gt;&gt;</c>): a small diamond.</summary>
    Choice,

    /// <summary>A fork or a join (<c>&lt;&lt;fork&gt;&gt;</c>, <c>&lt;&lt;join&gt;&gt;</c>): a black bar.</summary>
    ForkJoin,

    /// <summary>A junction (<c>&lt;&lt;junction&gt;&gt;</c>): a small filled circle.</summary>
    Junction,

    /// <summary>The shallow history (<c>[H]</c>, <c>X[H]</c>, <c>&lt;&lt;history&gt;&gt;</c>): a circle with an H.</summary>
    History,

    /// <summary>The deep history (<c>[H*]</c>, <c>X[H*]</c>, <c>&lt;&lt;history*&gt;&gt;</c>): a circle with H*.</summary>
    DeepHistory,

    /// <summary>An entry point (<c>&lt;&lt;entryPoint&gt;&gt;</c>) on the border of a composite state: a circle.</summary>
    EntryPoint,

    /// <summary>An exit point (<c>&lt;&lt;exitPoint&gt;&gt;</c>) on the border: a circle with a cross.</summary>
    ExitPoint,

    /// <summary>An input pin (<c>&lt;&lt;inputPin&gt;&gt;</c>) on the border: a small square.</summary>
    InputPin,

    /// <summary>An output pin (<c>&lt;&lt;outputPin&gt;&gt;</c>) on the border: a small square.</summary>
    OutputPin,

    /// <summary>An expansion input (<c>&lt;&lt;expansionInput&gt;&gt;</c>) on the border: four squares in a row.</summary>
    ExpansionInput,

    /// <summary>An expansion output (<c>&lt;&lt;expansionOutput&gt;&gt;</c>) on the border: four squares in a row.</summary>
    ExpansionOutput,

    /// <summary>A received signal (<c>&lt;&lt;sdlreceive&gt;&gt;</c>): a rounded box with a folded corner.</summary>
    ReceivedSignal,

    /// <summary>A map or a table of json (<c>map</c>, <c>json</c>), drawn as in a class diagram.</summary>
    Table,
}

/// <summary>
///     A node of a state diagram: an element (a state or a pseudo-state) or a note.
/// </summary>
/// <param name="id">The id: the qualified name PlantUML gives the node (<c>Active.Online</c>, <c>.start.</c>).</param>
/// <param name="location">The location of the statement that created it.</param>
internal abstract class StateNode(string id, PlantUmlLocation location)
{
    /// <summary>
    ///     Gets the id.
    /// </summary>
    public string Id { get; } = id;

    /// <summary>
    ///     Gets the location of the statement that created the node.
    /// </summary>
    public PlantUmlLocation Location { get; } = location;

    /// <summary>
    ///     Gets or sets the region the node is in, or null for the first one of the diagram; for a note at a state or on a
    ///     transition, the region it is written in.
    /// </summary>
    public StateRegion? Region
    {
        get;
        set
        {
            field = value;
            if (value?.Owner is { } owner)
            {
                owner.HasMembers = true;
            }
        }
    }

    /// <summary>
    ///     Gets or sets the name that <c>hide</c> and <c>remove</c> find the node by.
    /// </summary>
    public string KnownName { get; set; } = id;

    /// <summary>
    ///     Gets the tags, without their <c>$</c>.
    /// </summary>
    public List<string> Tags { get; } = [];
}

/// <summary>
///     A state, a pseudo-state, or a frame of a state diagram; a state or a frame with regions is a composite state.
/// </summary>
/// <param name="id">The id.</param>
/// <param name="display">The name that is drawn.</param>
/// <param name="kind">The kind.</param>
/// <param name="location">The location of the statement that created it.</param>
internal sealed class StateElement(string id, string display, StateKind kind, PlantUmlLocation location) : StateNode(id, location)
{
    /// <summary>
    ///     Gets or sets the name that is drawn.
    /// </summary>
    public string Display { get; set; } = display;

    /// <summary>
    ///     Gets or sets the kind.
    /// </summary>
    public StateKind Kind { get; set; } = kind;

    /// <summary>
    ///     Gets or sets where the text gives it another shown name than its own, and not a blank one, or null.
    /// </summary>
    public PlantUmlLocation? DisplayLocation { get; set; }

    /// <summary>
    ///     Gets a value indicating whether its kind shows its name.
    /// </summary>
    public bool ShowsName => Kind is StateKind.State or >= StateKind.EntryPoint;

    /// <summary>
    ///     Gets the side of its composite state that it stands on, or null when it stands inside. As in PlantUML, the
    ///     regions after the first one have no border for a point or a pin.
    /// </summary>
    public BorderSide? Border => (Region is { Owner: not null, IsConcurrent: false } ? Kind : StateKind.State) switch
    {
        StateKind.EntryPoint or StateKind.InputPin or StateKind.ExpansionInput => BorderSide.In,
        StateKind.ExitPoint or StateKind.OutputPin or StateKind.ExpansionOutput => BorderSide.Out,
        _ => null,
    };

    /// <summary>
    ///     Gets or sets the map or the table of json, or null for another element.
    /// </summary>
    public ClassEntity? Table { get; set; }

    /// <summary>
    ///     Gets the description lines (<c>state X : text</c>, <c>X : text</c>), in order.
    /// </summary>
    public List<string> Descriptions { get; } = [];

    /// <summary>
    ///     Gets or sets where its first description line that is not blank is written, or null.
    /// </summary>
    public PlantUmlLocation? DescriptionLocation { get; set; }

    /// <summary>
    ///     Gets or sets the colors and the line style of its last declaration, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether only the name of a state in it made it a state (<c>A</c> in
    ///     <c>A.B : text</c>); its name is then drawn bold.
    /// </summary>
    public bool IsImplied { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether it is a frame (<c>frame F {</c>).
    /// </summary>
    public bool IsFrame { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether one of its blocks was a frame. PlantUML keeps the shape when a later
    ///     block makes a state of it, and draws it when a line crosses the outline.
    /// </summary>
    public bool WasFrame { get; set; }

    /// <summary>
    ///     Gets or sets the stereotypes, which only a frame shows.
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; set; } = [];

    /// <summary>
    ///     Gets the regions of a composite state, in order (empty for a simple state); the first region holds what is
    ///     written before the first <c>--</c> or <c>||</c>.
    /// </summary>
    public List<StateRegion> Regions { get; } = [];

    /// <summary>
    ///     Gets or sets how the regions are arranged: stacked (<c>--</c>) or side by side (<c>||</c>); none for one
    ///     region.
    /// </summary>
    public ClusterConcurrency Concurrency { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the state is a composite state: a block of it was opened.
    /// </summary>
    public bool IsComposite => Regions.Count > 0;

    /// <summary>
    ///     Gets or sets a value indicating whether it holds something.
    /// </summary>
    public bool HasMembers { get; set; }

    /// <summary>
    ///     Gets a value indicating whether it is drawn around its members or regions; an empty composite state is drawn
    ///     as a state.
    /// </summary>
    public bool IsCluster => HasMembers || Regions.Count > 1;

    /// <summary>
    ///     Gets the nesting depth: zero at the top of the diagram, one inside a composite state, and so on.
    /// </summary>
    public int Depth
    {
        get
        {
            var depth = 0;
            for (var owner = Region?.Owner; owner is not null; owner = owner.Region?.Owner)
            {
                depth++;
            }

            return depth;
        }
    }
}

/// <summary>
///     A region of a composite state: the part before the first concurrent separator, or after one; or a part of the
///     diagram after a separator at its top.
/// </summary>
/// <param name="owner">The composite state, or null for a region at the top of the diagram.</param>
/// <param name="index">The index of the region in the composite or the diagram (0 for the first).</param>
internal sealed class StateRegion(StateElement? owner, int index)
{
    /// <summary>
    ///     Gets the composite state, or null for a region at the top of the diagram.
    /// </summary>
    public StateElement? Owner { get; } = owner;

    /// <summary>
    ///     Gets the index of the region in its composite or the diagram.
    /// </summary>
    public int Index { get; } = index;

    /// <summary>
    ///     Gets the name that <c>hide</c> and <c>remove</c> find a region after the first by (<c>Active.CONC1</c>).
    /// </summary>
    public string? KnownName { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the region is one of the concurrent regions after the first (PlantUML's
    ///     <c>CONCURRENT_STATE</c> groups, which no transition may leave).
    /// </summary>
    public bool IsConcurrent => Index > 0;
}

/// <summary>
///     A note of a state diagram: attached to a side of a state, to the last transition, or floating.
/// </summary>
/// <param name="id">The id (its alias, or a generated id).</param>
/// <param name="text">The text.</param>
/// <param name="location">The location.</param>
internal sealed class StateNote(string id, string text, PlantUmlLocation location) : StateNode(id, location)
{
    /// <summary>
    ///     Gets the text.
    /// </summary>
    public string Text { get; } = text;

    /// <summary>
    ///     Gets or sets the colors that are drawn, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; set; }

    /// <summary>
    ///     Gets the stereotypes of a floating note, which are not drawn: <c>hide</c> and <c>remove</c> find it by them.
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; init; } = [];

    /// <summary>
    ///     Gets or sets the state or the note the note is attached to, or null.
    /// </summary>
    public StateNode? Target { get; set; }

    /// <summary>
    ///     Gets or sets the transition the note is attached to, or null.
    /// </summary>
    public StateTransition? OnLink { get; set; }

    /// <summary>
    ///     Gets or sets the side of the target the note is on.
    /// </summary>
    public NotePosition Position { get; set; } = NotePosition.Right;

    /// <summary>
    ///     Gets a value indicating whether the note floats (has no target and no transition).
    /// </summary>
    public bool IsFloating => Target is null && OnLink is null;
}

/// <summary>
///     A transition of a state diagram (or a link to a floating note), with its arrow's settings and its label.
/// </summary>
/// <param name="id">The id.</param>
/// <param name="from">The first end as written.</param>
/// <param name="to">The second end as written.</param>
/// <param name="location">The location of the statement.</param>
internal sealed class StateTransition(string id, StateNode from, StateNode to, PlantUmlLocation location)
{
    /// <summary>Gets the id.</summary>
    public string Id { get; } = id;

    /// <summary>Gets the first end.</summary>
    public StateNode From { get; } = from;

    /// <summary>Gets the second end.</summary>
    public StateNode To { get; } = to;

    /// <summary>Gets the location of the statement.</summary>
    public PlantUmlLocation Location { get; } = location;

    /// <summary>Gets the decoration at the first end (an arrow head for <c>&lt;--</c>).</summary>
    public LinkDecor TailDecor { get; init; }

    /// <summary>Gets the decoration at the second end (an arrow head for <c>--&gt;</c>).</summary>
    public LinkDecor HeadDecor { get; init; }

    /// <summary>Gets the line style.</summary>
    public LinkStyle Style { get; init; }

    /// <summary>Gets the line width, or null.</summary>
    public double? Thickness { get; init; }

    /// <summary>Gets the line color, or null.</summary>
    public Rgba32? Color { get; init; }

    /// <summary>Gets the colors of the lines beside the transition, one for each (<c>-[#red;#green]-&gt;</c>).</summary>
    public IReadOnlyList<Rgba32> Colors { get; init; } = [];

    /// <summary>Gets the color of the label, or null.</summary>
    public Rgba32? TextColor { get; init; }

    /// <summary>Gets the length of the arrow body.</summary>
    public int Length { get; init; } = 2;

    /// <summary>Gets the direction hint.</summary>
    public LinkDirection Direction { get; init; }

    /// <summary>Gets a value indicating whether the transition moves nothing (<c>norank</c>).</summary>
    public bool NoRank { get; init; }

    /// <summary>Gets the label (<c>: event [guard] / action</c>), or null.</summary>
    public string? Label { get; init; }

    /// <summary>Gets a value indicating whether the transition touches a note (it is not counted).</summary>
    public bool TouchesNote => From is StateNote || To is StateNote;
}
