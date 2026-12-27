// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The decoration at one end of a link (PlantUML's <c>LinkDecor</c>): what is drawn where the link meets an entity.
/// </summary>
/// <remarks>The names follow PlantUML's.</remarks>
internal enum LinkDecor
{
    /// <summary>No decoration: the line ends at the entity.</summary>
    None,

    /// <summary>The hollow triangle of an extension or implementation (<c>&lt;|</c>, <c>|&gt;</c>, <c>^</c>).</summary>
    Extends,

    /// <summary>The filled diamond of a composition (<c>*</c>).</summary>
    Composition,

    /// <summary>The hollow diamond of an aggregation (<c>o</c>).</summary>
    Aggregation,

    /// <summary>The cross of a non-navigable end (<c>x</c>).</summary>
    NotNavigable,

    /// <summary>The redefinition triangle, with a bar (<c>&lt;||</c>, <c>||&gt;</c>).</summary>
    Redefines,

    /// <summary>The definition triangle, with two dots (<c>&lt;|:</c>, <c>:|&gt;</c>).</summary>
    DefinedBy,

    /// <summary>The crow's foot (<c>}</c>, <c>{</c>).</summary>
    Crowfoot,

    /// <summary>The crow's foot with a circle (<c>}o</c>, <c>o{</c>).</summary>
    CircleCrowfoot,

    /// <summary>The bar with a circle (<c>|o</c>, <c>o|</c>).</summary>
    CircleLine,

    /// <summary>The double bar (<c>||</c>).</summary>
    DoubleLine,

    /// <summary>The crow's foot with a bar (<c>}|</c>, <c>|{</c>).</summary>
    LineCrowfoot,

    /// <summary>The filled arrow head (<c>&lt;</c>, <c>&gt;</c>, <c>&lt;_</c>, <c>_&gt;</c>).</summary>
    Arrow,

    /// <summary>The small filled triangle (<c>&lt;&lt;</c>, <c>&gt;&gt;</c>).</summary>
    ArrowTriangle,

    /// <summary>The hollow circle (<c>0</c>).</summary>
    Circle,

    /// <summary>The filled circle (<c>@</c>).</summary>
    CircleFill,

    /// <summary>The circle with a socket arc (<c>0)</c>, <c>(0</c>).</summary>
    CircleConnect,

    /// <summary>The socket arc of a required interface (<c>)</c>, <c>(</c>).</summary>
    Parenthesis,

    /// <summary>The hollow square (<c>#</c>).</summary>
    Square,

    /// <summary>The circled plus of a nested element (<c>+</c>).</summary>
    Plus,

    /// <summary>The circled cross at the start of a transition (<c>x</c> in a state diagram).</summary>
    CircleCross,

    /// <summary>The upper half arrow (<c>\\</c>).</summary>
    HalfArrowUp,

    /// <summary>The lower half arrow (<c>//</c>).</summary>
    HalfArrowDown,
}

/// <summary>
///     The sign in the middle of a link (PlantUML's <c>LinkMiddleDecor</c>).
/// </summary>
internal enum LinkMiddle
{
    /// <summary>No sign.</summary>
    None,

    /// <summary>A circle (<c>-0-</c>).</summary>
    Circle,

    /// <summary>A circle with an arc toward the first end (<c>-(0-</c>).</summary>
    CircleLeft,

    /// <summary>A circle with an arc toward the second end (<c>-0)-</c>).</summary>
    CircleRight,

    /// <summary>A circle between two arcs, which interrupt the line (<c>-(0)-</c>).</summary>
    CircleBoth,
}

/// <summary>
///     The line style of a link.
/// </summary>
internal enum LinkStyle
{
    /// <summary>A solid line.</summary>
    Solid,

    /// <summary>A dashed line (dashes of 7 and gaps of 7).</summary>
    Dashed,

    /// <summary>A dotted line (dashes of 1 and gaps of 3).</summary>
    Dotted,

    /// <summary>A solid line 2 pixels wide.</summary>
    Bold,

    /// <summary>A link that is laid out but not drawn.</summary>
    Hidden,
}

/// <summary>
///     The direction hint of a link arrow (<c>-up-&gt;</c>, <c>-down-&gt;</c>, <c>-left-&gt;</c>, <c>-right-&gt;</c>).
/// </summary>
internal enum LinkDirection
{
    /// <summary>No hint: the length decides.</summary>
    None,

    /// <summary>The second end above the first.</summary>
    Up,

    /// <summary>The second end below the first.</summary>
    Down,

    /// <summary>The second end left of the first, in the same rank.</summary>
    Left,

    /// <summary>The second end right of the first, in the same rank.</summary>
    Right,
}

/// <summary>
///     The direction mark of a link label (<c>: label &gt;</c> or <c>: &lt; label</c>), drawn as a small triangle beside
///     the label that points along the link.
/// </summary>
internal enum LinkLabelArrow
{
    /// <summary>No mark.</summary>
    None,

    /// <summary>The triangle points from the first end to the second.</summary>
    Forward,

    /// <summary>The triangle points from the second end to the first.</summary>
    Backward,
}

/// <summary>
///     The rank direction of a diagram.
/// </summary>
internal enum SvekRankDir
{
    /// <summary>Ranks from top to bottom (the default).</summary>
    TopToBottom,

    /// <summary>Ranks from left to right (<c>left to right direction</c>).</summary>
    LeftToRight,
}

/// <summary>
///     The kind of outline that links end on.
/// </summary>
internal enum ClipShape
{
    /// <summary>A rectangle.</summary>
    Rectangle,

    /// <summary>An ellipse inscribed in the box (a circle when the box is square).</summary>
    Ellipse,

    /// <summary>A diamond whose corners are the middles of the sides of the box.</summary>
    Diamond,
}

/// <summary>
///     The outline of a cluster (PlantUML's container symbols).
/// </summary>
internal enum ClusterSymbol
{
    /// <summary>Nothing is drawn: a cluster that only keeps its members side by side (<c>together</c>).</summary>
    None,

    /// <summary>A folder with a title tab (a <c>package</c> and a <c>folder</c>).</summary>
    Folder,

    /// <summary>A rectangle with rounded corners and a centered title.</summary>
    Rectangle,

    /// <summary>A frame with the title in a cut tab at the top left.</summary>
    Frame,

    /// <summary>A box with a 3D top and right side.</summary>
    Node,

    /// <summary>A cloud outline.</summary>
    Cloud,

    /// <summary>A cylinder.</summary>
    Database,

    /// <summary>A card: a rectangle with a line under the title.</summary>
    Card,
}

/// <summary>
///     The side of an entity, or of a link label, that a note is attached to.
/// </summary>
internal enum NotePosition
{
    /// <summary>Left of it.</summary>
    Left,

    /// <summary>Right of it.</summary>
    Right,

    /// <summary>Above it.</summary>
    Top,

    /// <summary>Below it.</summary>
    Bottom,
}

/// <summary>
///     The side of a cluster that an entity stands on (PlantUML's <c>EntityPosition</c>).
/// </summary>
internal enum BorderSide
{
    /// <summary>Where the ranks begin: the top, or the left in a left to right diagram.</summary>
    In,

    /// <summary>Where the ranks end: the bottom, or the right in a left to right diagram.</summary>
    Out,
}

/// <summary>
///     How the regions of a cluster with concurrent regions (a composite state split by <c>--</c> or <c>||</c>) are
///     arranged.
/// </summary>
internal enum ClusterConcurrency
{
    /// <summary>No concurrent regions.</summary>
    None,

    /// <summary>The regions are stacked, separated by horizontal dashed lines (<c>--</c>).</summary>
    Stacked,

    /// <summary>The regions are side by side, separated by vertical dashed lines (<c>||</c>).</summary>
    SideBySide,
}

/// <summary>
///     A point in scene units.
/// </summary>
/// <param name="X">The x.</param>
/// <param name="Y">The y.</param>
internal readonly record struct SvekPoint(double X, double Y);

/// <summary>
///     The outline that links end on, inside the box of an entity.
/// </summary>
/// <param name="Shape">The kind of outline.</param>
/// <param name="Box">The box of the outline relative to the top-left corner of the entity.</param>
internal readonly record struct SvekClip(ClipShape Shape, SceneRect Box);

/// <summary>
///     The drawing of one entity of a diagram (PlantUML's <c>IEntityImage</c>): its size, the outline its links end on,
///     and the painter of its items.
/// </summary>
/// <remarks>
///     Each diagram subsystem implements its own images (class boxes, states, use cases, actors, components, ...),
///     measured with the text layout of the call before the diagram is laid out. An image is immutable and is drawn
///     once per call at the place the layout chose.
/// </remarks>
internal interface ISvekEntityImage
{
    /// <summary>
    ///     Gets the width of the entity; not negative.
    /// </summary>
    double Width { get; }

    /// <summary>
    ///     Gets the height of the entity; not negative.
    /// </summary>
    double Height { get; }

    /// <summary>
    ///     Gets the outline that links end on, relative to the top-left corner (usually the whole box; an interface
    ///     circle with its name below it clips to the circle only).
    /// </summary>
    SvekClip Clip { get; }

    /// <summary>
    ///     Draws the entity with its top-left corner at a point.
    /// </summary>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <returns>The scene items in paint order.</returns>
    IReadOnlyList<SceneItem> Draw(double x, double y);
}

/// <summary>
///     The rows of an entity that a statement can name: the members of a class, the fields of an object, and the keys of
///     a map and of a JSON object. An <see cref="ISvekEntityImage"/> with such rows implements it.
/// </summary>
/// <remarks>
///     The rule is PlantUML's for a note beside a member (<c>EntityImageTips</c>). The ends of links use another one: there
///     a whole word counts more, the text as shown is compared, and the rows of a JSON object take no links.
/// </remarks>
internal interface ISvekRows
{
    /// <summary>
    ///     Finds the row that a member names.
    /// </summary>
    /// <param name="member">The member as written in the statement.</param>
    /// <returns>
    ///     The box of the row, as wide as its text with its icon, relative to the top-left corner of the entity; or null
    ///     when no drawn row has the name.
    /// </returns>
    SceneRect? RowOf(string member);

    /// <summary>
    ///     Finds the rows that the ends of links name (PlantUML's <c>svek/Ports</c>).
    /// </summary>
    /// <param name="members">The members that all links to the entity name.</param>
    /// <returns>The box of the row of every member that has one, as wide as the entity, relative to its top-left corner.</returns>
    IReadOnlyDictionary<string, SceneRect> RowsOfLinks(IReadOnlyCollection<string> members) => System.Collections.ObjectModel.ReadOnlyDictionary<string, SceneRect>.Empty;

    /// <summary>
    ///     Finds the height of the row that a member names.
    /// </summary>
    /// <param name="member">The member as written in the statement.</param>
    /// <param name="top">Receives the top of the row, from the top of the entity.</param>
    /// <param name="bottom">Receives the bottom of the row, from the top of the entity.</param>
    /// <returns>True when a drawn row has the name.</returns>
    bool TryGetRow(string member, out double top, out double bottom)
    {
        var row = RowOf(member);
        (top, bottom) = (row?.Y ?? 0, row?.Bottom ?? 0);
        return row is not null;
    }
}

/// <summary>
///     The drawing of one cluster (a package, a container, a composite state): the space its header needs and the
///     painter of its outline and title.
/// </summary>
/// <remarks>
///     <see cref="SvekRenderer.ClusterImage"/> builds the images of the standard container symbols; a diagram can supply
///     its own (a composite state with its name band). An image is immutable.
/// </remarks>
internal interface ISvekClusterImage
{
    /// <summary>
    ///     Gets the height of the header band above the members (the title and stereotypes); zero for none.
    /// </summary>
    double HeaderHeight { get; }

    /// <summary>
    ///     Gets the narrowest width that shows the header.
    /// </summary>
    double MinWidth { get; }

    /// <summary>
    ///     Gets the space between the members and the outline on every side.
    /// </summary>
    double Padding { get; }

    /// <summary>
    ///     Draws the cluster in its box.
    /// </summary>
    /// <param name="box">The box the layout gave the cluster.</param>
    /// <returns>The scene items in paint order (drawn before the members).</returns>
    IReadOnlyList<SceneItem> Draw(SceneRect box);
}

/// <summary>
///     An element of a diagram that the layout places and links connect: an entity, a note, or a cluster.
/// </summary>
/// <remarks>
///     The id is the qualified name the scene items carry (the reference comparison and the hosts find elements by
///     it); ids are unique in a diagram.
/// </remarks>
internal abstract class SvekNode
{
    /// <summary>
    ///     Initializes a node.
    /// </summary>
    /// <param name="id">The id; not null or empty.</param>
    /// <exception cref="ArgumentException">Thrown when the id is null or empty.</exception>
    protected SvekNode(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        Id = id;
    }

    /// <summary>
    ///     Gets the id (the qualified name).
    /// </summary>
    public string Id { get; }

    /// <summary>
    ///     Gets the cluster that contains the node, or null at the top of the diagram.
    /// </summary>
    public SvekCluster? Parent { get; init; }

    /// <summary>
    ///     Gets what <c>hide</c> and <c>remove</c> find the node by, or null for a node that they never find.
    /// </summary>
    public SvekHandle? Handle { get; init; }

    /// <summary>
    ///     Gets or sets a value indicating whether the node keeps its place but is not drawn (<c>hide</c>).
    /// </summary>
    public bool IsHidden { get; set; }
}

/// <summary>
///     What <c>hide</c>, <c>show</c>, <c>remove</c> and <c>restore</c> find a node by.
/// </summary>
/// <param name="Name">The whole name.</param>
/// <param name="Tags">The tags, without their <c>$</c>.</param>
/// <param name="Stereotypes">The labels of its stereotypes, without their brackets.</param>
internal sealed record SvekHandle(string Name, IReadOnlyList<string> Tags, IReadOnlyList<string> Stereotypes);

/// <summary>
///     An entity of a diagram: a class, a state, a use case, a component, ...
/// </summary>
/// <param name="id">The id (the qualified name).</param>
/// <param name="image">The drawing of the entity.</param>
internal class SvekEntity(string id, ISvekEntityImage image) : SvekNode(id)
{
    /// <summary>
    ///     Gets the drawing of the entity.
    /// </summary>
    public ISvekEntityImage Image { get; } = image ?? throw new ArgumentNullException(nameof(image));

    /// <summary>
    ///     Gets a value indicating whether the entity is a package, a container or a frame without members. PlantUML knows
    ///     it as a group until it is drawn.
    /// </summary>
    public bool IsEmptyGroup { get; init; }

    /// <summary>
    ///     Gets the side of its cluster that the entity stands on, or null when it stands inside (a port, a pin, or a point
    ///     has one). Such a cluster is never laid out on its own.
    /// </summary>
    public BorderSide? Border { get; init; }

    /// <summary>
    ///     Gets the name that is drawn above or below the image (of a port, a pin, or a point), or null; the image of any
    ///     other entity draws its name itself.
    /// </summary>
    public TextBlock? Name { get; init; }
}

/// <summary>
///     The point in the middle of a link that an association class hangs on (<c>(A, B) .. C</c>): an entity of 4 by 4
///     without a name, between the two halves of the link.
/// </summary>
/// <param name="id">The id.</param>
/// <param name="theme">The look; the point has the color of the links.</param>
internal sealed class SvekPointNode(string id, SkinTheme theme) : SvekEntity(id, new PointImage(id, theme))
{
    /// <summary>
    ///     The drawing of the point (PlantUML's <c>EntityImageAssociationPoint</c>).
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="theme">The look.</param>
    private sealed class PointImage(string id, SkinTheme theme) : ISvekEntityImage
    {
        /// <summary>The width and the height.</summary>
        private const double Size = 4;

        /// <inheritdoc/>
        public double Width => Size;

        /// <inheritdoc/>
        public double Height => Size;

        /// <inheritdoc/>
        public SvekClip Clip => new(ClipShape.Ellipse, new SceneRect(0, 0, Size, Size));

        /// <inheritdoc/>
        public IReadOnlyList<SceneItem> Draw(double x, double y)
        {
            var color = theme[SkinElement.SvekArrow].Line ?? SkinTheme.LineColor;
            return [new ScenePath(SvekGeometry.Circle(x + (Size / 2), y + (Size / 2), Size / 2)) { Role = "link-point", Id = id, Fill = color, Stroke = new SceneStroke(color, 1) }];
        }
    }
}

/// <summary>
///     A cluster of a diagram: a package, a container, or a composite state, with its members (the nodes whose
///     <see cref="SvekNode.Parent"/> it is).
/// </summary>
/// <param name="id">The id (the qualified name).</param>
internal sealed class SvekCluster(string id) : SvekNode(id)
{
    /// <summary>
    ///     Gets or sets the drawing of the cluster, or null for a cluster that only groups its members (a region of a
    ///     composite state: no outline, no header, no padding).
    /// </summary>
    public ISvekClusterImage? Image { get; set; }

    /// <summary>
    ///     Gets what builds the drawing of the cluster once <c>remove</c> took all its members, or null when it looks as
    ///     before.
    /// </summary>
    public Func<ISvekClusterImage>? EmptiedImage { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the cluster is a composite state or a region. PlantUML draws one that no link
    ///     crosses first, as a picture of its own, and knows it as a simple state from then on.
    /// </summary>
    public bool IsState { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the cluster is one of the concurrent regions of a composite state or a frame.
    /// </summary>
    public bool IsRegion { get; init; }

    /// <summary>
    ///     Gets how the regions of the cluster are arranged; <see cref="ClusterConcurrency.None"/> by default. A cluster
    ///     with concurrent regions has only clusters (its regions) as members and is always laid out on its own.
    /// </summary>
    public ClusterConcurrency Concurrency { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the cluster is always laid out on its own, as one node of its parent, even
    ///     when links cross its border (a composite state); false by default, when only a cluster without crossing
    ///     links is.
    /// </summary>
    public bool Autonomous { get; init; }

    /// <summary>
    ///     Gets or sets a value indicating whether a note points at the cluster as at an entity while no link crosses its
    ///     border: a composite state, or a cluster that <c>remove</c> emptied. False by default, when a note has a line to
    ///     its border.
    /// </summary>
    public bool TakesPointers { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the cluster only keeps the elements of a <c>together</c> block side by side;
    ///     PlantUML does not count it as a container.
    /// </summary>
    public bool IsTogether { get; init; }
}

/// <summary>
///     A note of a diagram: attached to a side of an entity, a cluster or another note, attached to the label of a link,
///     or floating.
/// </summary>
/// <remarks>
///     A note attached to an entity is placed by it and points at it. The layout ties a note to a cluster, to another
///     note, and to an entity that is not in the note's own cluster (<see cref="SvekNode.Parent"/>) with a link. A
///     floating note is a node of its own that links may connect. A floating or a tied note with exactly one link, to an
///     entity, points at that entity instead of drawing the link, as PlantUML does.
/// </remarks>
/// <param name="id">The id.</param>
/// <param name="text">The text (creole markup and <c>\n</c> allowed).</param>
internal sealed class SvekNote(string id, string text) : SvekNode(id)
{
    /// <summary>
    ///     Gets or sets a value indicating whether the links of a floating note are drawn as links, also a single one:
    ///     <c>remove</c> took the others.
    /// </summary>
    public bool KeepsLinks { get; set; }

    /// <summary>
    ///     Gets the text.
    /// </summary>
    public string Text { get; } = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>
    ///     Gets the colors that are drawn, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; init; }

    /// <summary>
    ///     Gets or sets the entity, the cluster, or the note the note is attached to, or null.
    /// </summary>
    public SvekNode? Target { get; set; }

    /// <summary>
    ///     Gets or sets the row of the target that the note points at, relative to the top-left corner of the target
    ///     (<see cref="ISvekRows"/>), or null for a note on the whole target, and on a member that is not shown.
    /// </summary>
    public SceneRect? Row { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the note is on a member of its target. PlantUML has another kind of element for
    ///     it, without a visible link: <c>hide</c> and <c>remove</c> find it by a name of its own.
    /// </summary>
    public bool IsOnMember { get; init; }

    /// <summary>
    ///     Gets a value indicating whether only the room of the note is left, because its member is not shown.
    /// </summary>
    public bool IsBlank => IsOnMember && Row is null;

    /// <summary>
    ///     Gets the link whose label the note is attached to, or null.
    /// </summary>
    public SvekLink? Link { get; init; }

    /// <summary>
    ///     Gets the side of the target (or of the link label) the note is on; <see cref="NotePosition.Right"/> by default.
    /// </summary>
    public NotePosition Position { get; init; } = NotePosition.Right;

    /// <summary>
    ///     Gets the location of the statement that declared the note; unknown by default.
    /// </summary>
    public PlantUmlLocation Location { get; init; }
}

/// <summary>
///     A link between two nodes of a diagram, with its decorations, style, labels, length, and direction hint.
/// </summary>
/// <param name="id">The id; unique among the links of a diagram.</param>
/// <param name="from">The first end (the entity written first).</param>
/// <param name="to">The second end.</param>
internal sealed class SvekLink(string id, SvekNode from, SvekNode to)
{
    /// <summary>
    ///     Gets the id.
    /// </summary>
    public string Id { get; } = string.IsNullOrEmpty(id) ? throw new ArgumentException("The id must not be empty.", nameof(id)) : id;

    /// <summary>
    ///     Gets the first end.
    /// </summary>
    public SvekNode From { get; } = from ?? throw new ArgumentNullException(nameof(from));

    /// <summary>
    ///     Gets the second end.
    /// </summary>
    public SvekNode To { get; } = to ?? throw new ArgumentNullException(nameof(to));

    /// <summary>
    ///     Gets the decoration at the first end; none by default.
    /// </summary>
    public LinkDecor TailDecor { get; init; }

    /// <summary>
    ///     Gets the decoration at the second end; none by default.
    /// </summary>
    public LinkDecor HeadDecor { get; init; }

    /// <summary>
    ///     Gets the sign in the middle; none by default.
    /// </summary>
    public LinkMiddle Middle { get; init; }

    /// <summary>
    ///     Gets the line style; solid by default.
    /// </summary>
    public LinkStyle Style { get; init; }

    /// <summary>
    ///     Gets the line width, or null for the style's (1, or 2 for bold).
    /// </summary>
    public double? Thickness { get; init; }

    /// <summary>
    ///     Gets the line color, or null for the theme's arrow color.
    /// </summary>
    public Rgba32? Color { get; init; }

    /// <summary>
    ///     Gets the colors of the lines drawn beside the link, one for each; none by default.
    /// </summary>
    public IReadOnlyList<Rgba32> Colors { get; init; } = [];

    /// <summary>
    ///     Gets the color of the label, or null for the theme's.
    /// </summary>
    public Rgba32? TextColor { get; init; }

    /// <summary>
    ///     Gets the length of the arrow body (the number of <c>-</c>, <c>.</c>, and <c>=</c>): a length of 1 keeps both ends
    ///     in the same rank, each further character adds a rank; 2 by default. At least 1.
    /// </summary>
    public int Length { get; init; } = 2;

    /// <summary>
    ///     Gets the direction hint; none by default.
    /// </summary>
    public LinkDirection Direction { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the link moves neither of its ends (<c>norank</c>, Graphviz's
    ///     <c>constraint=false</c>): the ranks are those of a diagram without it.
    /// </summary>
    public bool NoRank { get; init; }

    /// <summary>
    ///     Gets the label at the middle of the link, or null.
    /// </summary>
    public string? Label { get; init; }

    /// <summary>
    ///     Gets the direction mark of the label; none by default.
    /// </summary>
    public LinkLabelArrow LabelArrow { get; init; }

    /// <summary>
    ///     Gets the label near the first end (a multiplicity), or null.
    /// </summary>
    public string? TailLabel { get; init; }

    /// <summary>
    ///     Gets the label near the second end, or null.
    /// </summary>
    public string? HeadLabel { get; init; }

    /// <summary>
    ///     Gets the role near the first end (<c>A /owner -- B</c>), or null: it stands where <see cref="TailLabel"/> does, or
    ///     on the other side of the line when there is one.
    /// </summary>
    public string? TailRole { get; init; }

    /// <summary>
    ///     Gets the role near the second end, or null.
    /// </summary>
    public string? HeadRole { get; init; }

    /// <summary>
    ///     Gets the row of the first end that the link starts at (<c>A::member --> B</c>), relative to the top-left corner of
    ///     the entity and as wide as it, or null for a link to the whole entity.
    /// </summary>
    public SceneRect? FromRow { get; init; }

    /// <summary>
    ///     Gets the row of the second end that the link ends at, or null.
    /// </summary>
    public SceneRect? ToRow { get; init; }

    /// <summary>
    ///     Gets the text of the small box between the first end and the link (<c>A [key] -- B</c>), or null.
    /// </summary>
    public string? TailQualifier { get; init; }

    /// <summary>
    ///     Gets the text of the small box between the link and the second end, or null.
    /// </summary>
    public string? HeadQualifier { get; init; }

    /// <summary>
    ///     Gets the weight that pulls the ends together (<c>@weight</c>); 1 by default. Positive.
    /// </summary>
    public double Weight { get; init; } = 1;

    /// <summary>
    ///     Gets the labels of its stereotypes, which <c>remove</c> finds the link by.
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; init; } = [];

    /// <summary>
    ///     Gets or sets a value indicating whether nothing of the link is drawn, because one of its ends is hidden.
    /// </summary>
    public bool IsHidden { get; set; }

    /// <summary>
    ///     Gets the location of the statement; unknown by default.
    /// </summary>
    public PlantUmlLocation Location { get; init; }
}

/// <summary>
///     A dotted line between two links with a text on it (<c>constraint on links : xor</c>).
/// </summary>
/// <param name="First">The first link.</param>
/// <param name="Second">The second link.</param>
/// <param name="Text">The text.</param>
/// <param name="Location">The location of the statement.</param>
internal sealed record SvekConstraint(SvekLink First, SvekLink Second, string Text, PlantUmlLocation Location);
