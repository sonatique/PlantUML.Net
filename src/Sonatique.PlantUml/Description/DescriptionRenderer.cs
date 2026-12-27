// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Description;

/// <summary>
///     The image of one leaf element of a description diagram: its size, the outline its links end on, and the painter
///     of its items.
/// </summary>
/// <remarks>
///     The image is measured once, when the diagram is lowered for a call, and is immutable afterwards.
/// </remarks>
/// <param name="width">The width.</param>
/// <param name="height">The height.</param>
/// <param name="clip">The outline the links end on, relative to the top-left corner.</param>
/// <param name="draw">The painter: the items with the top-left corner at a point.</param>
internal sealed class DescriptionImage(double width, double height, SvekClip clip, Func<double, double, IReadOnlyList<SceneItem>> draw) : ISvekEntityImage
{
    /// <inheritdoc/>
    public double Width { get; } = width;

    /// <inheritdoc/>
    public double Height { get; } = height;

    /// <inheritdoc/>
    public SvekClip Clip { get; } = clip;

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(double x, double y) => draw(x, y);
}

/// <summary>
///     Measures and paints the elements and containers of description diagrams as PlantUML does
///     (<c>svek/image/EntityImageDescription</c>, the small and large forms of <c>decoration/symbol/USymbolComponent2</c>,
///     <c>USymbolInterface</c> with <c>svek/CircleInterface2</c>, <c>USymbolNode</c>, <c>USymbolRectangle</c>,
///     <c>USymbolFolder</c>, <c>USymbolFrame</c>, <c>USymbolCloud</c>, <c>USymbolDatabase</c>, <c>USymbolCard</c>,
///     <c>USymbolActor</c>, <c>USymbolActorBusiness</c>, <c>USymbolUsecase</c>, and the deployment symbols
///     <c>USymbolArtifact</c>, <c>USymbolStorage</c>, <c>USymbolFile</c>, <c>USymbolQueue</c>, <c>USymbolStack</c>,
///     <c>USymbolHexagon</c>, <c>USymbolPerson</c>, <c>USymbolBoundary</c>, <c>USymbolControl</c>,
///     <c>USymbolEntityDomain</c>, <c>USymbolCollections</c>, and <c>USymbolLabel</c>).
/// </summary>
/// <remarks>
///     <para>
///         <b>Texts.</b> An element shows its stereotypes (each <c>«name»</c> on its own line, italic, centered, with a
///         margin of 1 on each side) above its name or multi-line description (14, its lines aligned left); the two
///         blocks are centered on each other.
///     </para>
///     <para>
///         <b>Component.</b> A rectangle with corners of 5 filled <c>#F1F1F1</c> and outlined <c>#181818</c> half a
///         pixel wide, the texts 15 from the left and 20 from the top, 25 from the right and 10 from the bottom, and the
///         UML component icon: a box of 15 by 10, 20 from the right and 5 from the top, with two tabs of 4 by 2 over its
///         left side. <b>Interface.</b> A circle of radius 8 (in a box of 18), the name 8 below it and the stereotypes 8
///         above it; links end on the circle. <b>Node</b>, <b>rectangle</b>, <b>folder</b>, <b>package</b>,
///         <b>frame</b>, <b>cloud</b>, <b>database</b>, and <b>card</b> are drawn with their symbol's outline and
///         margins. <b>Actor.</b> The stick figure (head filled <c>#F1F1F1</c>) with the stereotypes above it and the
///         name below it; a business actor's head is crossed by a slash. <b>Use case.</b> The texts, centered, in the
///         smallest ellipse of their proportions that holds every line, grown by 6; links end on the ellipse; a
///         business use case has a margin of 7 on each side of its texts and a slash across its lower right side.
///         <b>Deployment symbols.</b> Artifact, storage, file, queue, stack, agent, hexagon, person, boundary, control,
///         entity, collections, label, action, and process are drawn with their symbol's outline and margins (a label has
///         none, a hexagon the outline Graphviz gives it); a circle is drawn as an interface, and an archimate element as a
///         rectangle. <b>Port.</b> A square of 12 on the border of its container, with its name above or below it
///         (<see cref="NameBeside"/>).
///     </para>
///     <para>
///         <b>Containers.</b> A component container is a rectangle (corners of 5, <c>#181818</c> one pixel wide, not
///         filled) with the component icon at its top right, its stereotypes 13 from the top, and its bold title below
///         them, centered; artifact, storage, file, queue, stack, hexagon, action, and process containers are their
///         symbol's large form (<see cref="DescriptionContainerImage"/>); the other containers are the Svek cluster
///         symbols (<see cref="SvekRenderer.ClusterImage"/>) with stereotypes of 14.
///     </para>
///     <para>
///         Every item of an element carries its id and one of the roles <c>description</c> (the outline),
///         <c>description-detail</c> (the other lines of an outline), <c>description-icon</c>,
///         <c>description-stereotype</c>, and <c>description-name</c>; the items of a container image carry the
///         roles <c>cluster</c>, <c>cluster-stereotype</c>, and <c>cluster-title</c>. The class is stateless and safe for
///         concurrent use.
///     </para>
/// </remarks>
internal static partial class DescriptionRenderer
{
    /// <summary>The radius of an interface circle (<c>CircleInterface2</c>).</summary>
    public const double InterfaceRadius = 8;

    /// <summary>The side of the box of an interface circle: the circle and a margin of 1.</summary>
    public const double InterfaceBox = (2 * InterfaceRadius) + 2;

    /// <summary>The space between an interface circle and its name or stereotypes.</summary>
    public const double InterfaceSpace = 8;

    /// <summary>
    ///     Gets the style element of a symbol.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>The element of the theme that styles it.</returns>
    public static SkinElement StyleOf(DescriptionSymbol symbol) => symbol switch
    {
        DescriptionSymbol.Component => SkinElement.Component,
        DescriptionSymbol.Interface or DescriptionSymbol.Circle => SkinElement.Interface,
        DescriptionSymbol.Node => SkinElement.Node,
        DescriptionSymbol.Folder or DescriptionSymbol.Package => SkinElement.Folder,
        DescriptionSymbol.Frame => SkinElement.Frame,
        DescriptionSymbol.Cloud => SkinElement.Cloud,
        DescriptionSymbol.Database => SkinElement.Database,
        DescriptionSymbol.Card => SkinElement.Card,
        DescriptionSymbol.Actor or DescriptionSymbol.BusinessActor => SkinElement.Actor,
        DescriptionSymbol.UseCase or DescriptionSymbol.BusinessUseCase => SkinElement.UseCase,
        DescriptionSymbol.Artifact => SkinElement.Artifact,
        DescriptionSymbol.Storage => SkinElement.Storage,
        DescriptionSymbol.File => SkinElement.File,
        DescriptionSymbol.Queue => SkinElement.Queue,
        DescriptionSymbol.Stack => SkinElement.Stack,
        DescriptionSymbol.Agent => SkinElement.Agent,
        DescriptionSymbol.Hexagon => SkinElement.Hexagon,
        DescriptionSymbol.Person => SkinElement.Person,
        DescriptionSymbol.Boundary => SkinElement.Boundary,
        DescriptionSymbol.Control => SkinElement.Control,
        DescriptionSymbol.Entity => SkinElement.Entity,
        DescriptionSymbol.Collections => SkinElement.Collections,
        DescriptionSymbol.Label => SkinElement.Label,
        DescriptionSymbol.Action => SkinElement.Action,
        DescriptionSymbol.Process => SkinElement.Process,
        DescriptionSymbol.Archimate => SkinElement.Archimate,
        DescriptionSymbol.Port or DescriptionSymbol.PortOut => SkinElement.Port,
        _ => SkinElement.Rectangle,
    };

    /// <summary>
    ///     Builds the image of a leaf element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static DescriptionImage Image(DescriptionElement element, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        var painter = new Painter(element, theme, text);
        return element.Symbol switch
        {
            DescriptionSymbol.Component => ComponentImage(painter),
            DescriptionSymbol.Interface or DescriptionSymbol.Circle => InterfaceImage(painter),
            DescriptionSymbol.Node => NodeImage(painter),
            DescriptionSymbol.Folder => FolderImage(painter, packageTitle: false),
            DescriptionSymbol.Package => FolderImage(painter, packageTitle: true),
            DescriptionSymbol.Frame => FrameImage(painter),
            DescriptionSymbol.Cloud => CloudImage(painter),
            DescriptionSymbol.Database => DatabaseImage(painter),
            DescriptionSymbol.Card => CardImage(painter),
            DescriptionSymbol.Actor => ActorImage(painter, business: false),
            DescriptionSymbol.BusinessActor => ActorImage(painter, business: true),
            DescriptionSymbol.UseCase => UseCaseImage(painter, business: false),
            DescriptionSymbol.BusinessUseCase => UseCaseImage(painter, business: true),
            DescriptionSymbol.Artifact => ArtifactImage(painter),
            DescriptionSymbol.Storage => StorageImage(painter),
            DescriptionSymbol.File => FileImage(painter),
            DescriptionSymbol.Queue => QueueImage(painter),
            DescriptionSymbol.Stack => StackImage(painter),
            DescriptionSymbol.Hexagon => HexagonImage(painter),
            DescriptionSymbol.Person => PersonImage(painter),
            DescriptionSymbol.Boundary => SymbolImage(painter, ParticipantKind.Boundary),
            DescriptionSymbol.Control => SymbolImage(painter, ParticipantKind.Control),
            DescriptionSymbol.Entity => SymbolImage(painter, ParticipantKind.Entity),
            DescriptionSymbol.Collections => CollectionsImage(painter),
            DescriptionSymbol.Label => LabelImage(painter),
            DescriptionSymbol.Action => ActionImage(painter, process: false),
            DescriptionSymbol.Process => ActionImage(painter, process: true),
            DescriptionSymbol.Port or DescriptionSymbol.PortOut => PortImage(element, theme),
            _ => RectangleImage(painter),
        };
    }

    /// <summary>
    ///     Lays out the name of a port, which is drawn beside its square.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="theme">The look; as in PlantUML, the port's own text color is not drawn.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The name, or null for an element of another symbol.</returns>
    public static TextBlock? NameBeside(DescriptionElement element, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        var style = theme[SkinElement.Port] with { Fill = null };
        return element.Symbol is DescriptionSymbol.Port or DescriptionSymbol.PortOut
            ? text.Layout(element.Text, new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic), style.FontColor, 0, element.Location)
            : null;
    }

    /// <summary>
    ///     Builds the image of a port (<c>EntityImagePort</c>) without its name: a square of 12 with a line of 1.5,
    ///     whatever line style it is given.
    /// </summary>
    /// <param name="element">The port.</param>
    /// <param name="theme">The look.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage PortImage(DescriptionElement element, SkinTheme theme)
    {
        const double Size = 2 * SvekLayout.BorderRadius;
        var skin = theme[SkinElement.Port];
        var style = skin with { Fill = element.Colors?.Back ?? skin.Fill, Line = element.Colors?.Line ?? skin.Line, LineWidth = 1.5 };
        return Painter.Box(Size, Size, (x, y, items) =>
            items.Add(new ScenePath(SceneShapes.Rect(x, y, Size, Size)) { Role = "description", Id = element.Id, Fill = style.Fill, Stroke = style.Stroke }));
    }

    /// <summary>
    ///     Builds the image of a container.
    /// </summary>
    /// <param name="element">The container.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static ISvekClusterImage ContainerImage(DescriptionElement element, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        var title = element.Text.Length == 0 ? null : element.Text;
        theme = ContainerTheme(element, theme);
        if (element.Symbol is DescriptionSymbol.Component or DescriptionSymbol.Artifact or DescriptionSymbol.Storage or DescriptionSymbol.File
            or DescriptionSymbol.Queue or DescriptionSymbol.Stack or DescriptionSymbol.Hexagon or DescriptionSymbol.Action or DescriptionSymbol.Process
            or DescriptionSymbol.Collections)
        {
            return new DescriptionContainerImage(element, title, theme, text);
        }

        var symbol = element.Symbol switch
        {
            DescriptionSymbol.Package or DescriptionSymbol.Folder => ClusterSymbol.Folder,
            DescriptionSymbol.Node => ClusterSymbol.Node,
            DescriptionSymbol.Frame => ClusterSymbol.Frame,
            DescriptionSymbol.Cloud => ClusterSymbol.Cloud,
            DescriptionSymbol.Database => ClusterSymbol.Database,
            DescriptionSymbol.Card => ClusterSymbol.Card,
            _ => ClusterSymbol.Rectangle,
        };
        return SvekRenderer.ClusterImage(symbol, element.Id, title, element.ShownStereotypes, theme, text, element.Location, element.Colors);
    }

    /// <summary>
    ///     Gives the cluster styles the background and the line that a skin parameter of the container's symbol sets
    ///     (<c>skinparam nodeBackgroundColor</c> colors node containers too, as PlantUML's style of the symbol applies to
    ///     its groups).
    /// </summary>
    /// <param name="element">The container.</param>
    /// <param name="theme">The look.</param>
    /// <returns>The look for the container.</returns>
    private static SkinTheme ContainerTheme(DescriptionElement element, SkinTheme theme)
    {
        // A package is drawn as a folder, but the parameters of folders are not for packages
        if (element.Symbol == DescriptionSymbol.Package)
        {
            return theme;
        }

        var symbol = StyleOf(element.Symbol);
        var (set, defaults) = (theme[symbol], SkinTheme.Description[symbol]);
        ElementStyle Change(ElementStyle cluster) => cluster with
        {
            Fill = set.Fill != defaults.Fill ? set.Fill : cluster.Fill,
            Line = set.Line != defaults.Line ? set.Line : cluster.Line,
            LineWidth = set.LineWidth != defaults.LineWidth ? set.LineWidth : cluster.LineWidth,
        };

        // (a folder has the style of a package, but not the width that a parameter gives to the lines of packages)
        return theme.With(SkinElement.Container, Change)
            .With(SkinElement.Package, s => Change(s with { LineWidth = SkinTheme.Description[SkinElement.Package].LineWidth }));
    }

    /// <summary>
    ///     Builds the image of a component (<c>USymbolComponent2</c>): margins of 15, 25, 20, and 10 and the icon.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage ComponentImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 40, p.TextHeight + 30);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SceneShapes.Rect(x, y, w, h, p.Radius), "description"));
            ComponentIcon(items, x + w, y, (segments, role) => p.Path(segments, role));
            p.DrawTexts(items, x + 15, y + 20, x, w);
        });
    }

    /// <summary>
    ///     Adds the UML component icon at the top right of a box: a box of 15 by 10 with two tabs of 4 by 2.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="right">The right of the box.</param>
    /// <param name="top">The top of the box.</param>
    /// <param name="path">Creates a path item with a role.</param>
    internal static void ComponentIcon(List<SceneItem> items, double right, double top, Func<IReadOnlyList<SceneSegment>, string, SceneItem> path)
    {
        items.Add(path(SceneShapes.Rect(right - 20, top + 5, 15, 10), "description-icon"));
        items.Add(path(SceneShapes.Rect(right - 22, top + 7, 4, 2), "description-icon"));
        items.Add(path(SceneShapes.Rect(right - 22, top + 11, 4, 2), "description-icon"));
    }

    /// <summary>
    ///     Builds the image of an interface (<c>USymbolInterface</c> with <c>CircleInterface2</c> and the texts of
    ///     <c>EntityImageDescription</c> drawn around it): a circle of radius 8 in a box of 18, the name 8 below it and
    ///     the stereotypes 8 above it. The box is as tall above the circle as below it, so the circle is the center of
    ///     the layout node, as PlantUML's shield makes it; links end on the circle's box.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage InterfaceImage(Painter p)
    {
        var name = p.Name;
        var stereo = p.Stereotypes;
        var stereoWidth = stereo is null ? 0 : stereo.Width + 2;
        var stereoHeight = stereo?.Height ?? 0;
        var w = Math.Max(InterfaceBox, Math.Max(name.Width, stereoWidth));
        var margin = name.Height + stereoHeight > 0 ? Math.Max(name.Height, stereoHeight) + InterfaceSpace : 0;
        var h = InterfaceBox + (2 * margin);
        var circle = new SceneRect((w - InterfaceBox) / 2, margin, InterfaceBox, InterfaceBox);
        return new DescriptionImage(w, h, new SvekClip(ClipShape.Ellipse, circle), (x, y) =>
        {
            var items = new List<SceneItem>
            {
                p.Path(SceneShapes.Ellipse(x + (w / 2), y + margin + (InterfaceBox / 2), InterfaceRadius, InterfaceRadius), "description"),
            };
            if (stereo is not null)
            {
                items.AddRange(p.DrawText(stereo, x + ((w - stereo.Width) / 2), y + margin - InterfaceSpace - stereoHeight, TextAlign.Center, "description-stereotype"));
            }

            var left = x + ((w - name.Width) / 2);
            items.AddRange(p.DrawText(name, left, y + margin + InterfaceBox + InterfaceSpace, TextAlign.Left, "description-name", (rule, ruleY) =>
                rule.Draw(left, left + name.Width, ruleY, TextRule.Hidden, "description-name")));
            return items;
        });
    }

    /// <summary>
    ///     Builds the image of a rectangle (<c>USymbolRectangle</c>) or an agent: margins of 10.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage RectangleImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 20, p.TextHeight + 20);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SceneShapes.Rect(x, y, w, h, p.Radius), "description"));
            p.DrawTexts(items, x + 10, y + 10, x, w);
        });
    }

    /// <summary>
    ///     The shared state of the painting of one element: its style, its fonts, its texts, and the text layout.
    /// </summary>
    private sealed class Painter
    {
        /// <summary>The element.</summary>
        private readonly DescriptionElement _element;

        /// <summary>The fill, or null.</summary>
        private readonly Rgba32? _fill;

        /// <summary>The stroke, or null.</summary>
        private readonly SceneStroke? _stroke;

        /// <summary>The style around the texts, which gives their trees the line and the fill.</summary>
        private readonly ElementStyle _around;

        /// <summary>
        ///     Initializes a painter: lays out the stereotypes and the name or description of an element.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <param name="theme">The look.</param>
        /// <param name="text">The text layout.</param>
        public Painter(DescriptionElement element, SkinTheme theme, TextLayout text)
        {
            _element = element;
            var skin = theme[StyleOf(element.Symbol)];
            Style = element.Colors?.Over(skin) ?? skin;
            _fill = Style.Fill;
            _stroke = Style.Stroke;

            // (PlantUML draws the texts of these three without the line and the fill of the shape)
            _around = element.Symbol is DescriptionSymbol.Interface or DescriptionSymbol.Circle or DescriptionSymbol.Hexagon ? Style with { Fill = null, LineWidth = 0 } : Style;
            RuleStroke = _stroke is null ? null : _stroke with { Width = skin.LineWidth };
            Radius = Style.RoundCorner / 2;
            Name = text.Layout(element.Text, new SceneFont(Style.FontFamily, Style.FontSize, Style.Bold, Style.Italic), _around.FontColor, 0, element.Location, TextMode.Body);

            // A container without a name has only an id, which PlantUML shows ('##1') and this library does not. As in
            // PlantUML, only a container loses the marks around its name here
            var name = element.IsContainer ? SvekSyntax.CleanName(element.Name) : element.Name;
            Bold = text.Layout(element.Text.Length == 0 ? string.Empty : name, new SceneFont(Style.FontFamily, Style.FontSize, true, Style.Italic), _around.FontColor, 0, element.Location, TextMode.Body);

            // (PlantUML does not color the stereotypes)
            Stereotypes = element.ShownStereotypes.Count == 0
                ? null
                : text.Layout(string.Join("\n", element.ShownStereotypes.Select(s => "\u00AB" + s + "\u00BB")), new SceneFont(Style.FontFamily, Style.FontSize, false, true), (skin with { Fill = _around.Fill }).FontColor, 0, element.Location);
        }

        /// <summary>Gets the style.</summary>
        public ElementStyle Style { get; }

        /// <summary>Gets the corner radius of the outline.</summary>
        public double Radius { get; }

        /// <summary>Gets the fill, or null.</summary>
        public Rgba32? Fill => _fill;

        /// <summary>Gets the stroke, or null.</summary>
        public SceneStroke? Stroke => _stroke;

        /// <summary>Gets the stroke of the rules in the texts, or null: a line style of the element does not change its width.</summary>
        public SceneStroke? RuleStroke { get; }

        /// <summary>Gets the laid-out name or description.</summary>
        public TextBlock Name { get; }

        /// <summary>Gets the laid-out name in bold (the title in the tab of a package).</summary>
        public TextBlock Bold { get; }

        /// <summary>Gets the laid-out stereotypes, or null.</summary>
        public TextBlock? Stereotypes { get; }

        /// <summary>Gets or sets the block below the stereotypes: the name, or nothing for a package.</summary>
        public TextBlock? Label { get; set; }

        /// <summary>Gets the width of the stereotypes with their margins.</summary>
        public double StereotypeWidth => Stereotypes is null ? 0 : Stereotypes.Width + 2;

        /// <summary>Gets the width of the texts: the stereotypes (with their margins) and the label, centered on each other.</summary>
        public double TextWidth => Math.Max(StereotypeWidth, (Label ?? Name).Width);

        /// <summary>Gets the height of the texts: the stereotypes over the label.</summary>
        public double TextHeight => (Stereotypes?.Height ?? 0) + (Label ?? Name).Height;

        /// <summary>
        ///     Creates an image of a box that clips to its rectangle.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <param name="paint">Adds the items with the top-left corner at a point.</param>
        /// <returns>The image.</returns>
        public static DescriptionImage Box(double width, double height, Action<double, double, List<SceneItem>> paint) =>
            new(width, height, new SvekClip(ClipShape.Rectangle, new SceneRect(0, 0, width, height)), (x, y) =>
            {
                var items = new List<SceneItem>();
                paint(x, y, items);
                return items;
            });

        /// <summary>
        ///     Creates a path item that carries the element's id, filled and outlined in its colors.
        /// </summary>
        /// <param name="segments">The segments.</param>
        /// <param name="role">The role.</param>
        /// <param name="filled">Whether the path is filled.</param>
        /// <returns>The item.</returns>
        public ScenePath Path(IReadOnlyList<SceneSegment> segments, string role, bool filled = true) =>
            new(segments) { Role = role, Id = _element.Id, Fill = filled ? _fill : null, Stroke = _stroke };

        /// <summary>
        ///     Gives a path built elsewhere (a stick figure) a role and the element's id.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <param name="role">The role.</param>
        /// <returns>The item.</returns>
        public ScenePath Own(ScenePath path, string role) => path with { Role = role, Id = _element.Id };

        /// <summary>
        ///     Draws a block with its items carrying the element's id.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <param name="x">The left.</param>
        /// <param name="y">The top.</param>
        /// <param name="align">The alignment of its lines.</param>
        /// <param name="role">The role.</param>
        /// <param name="drawRule">Draws a rule at a y, or null for one as wide as the text.</param>
        /// <returns>The items.</returns>
        public IEnumerable<SceneItem> DrawText(TextBlock block, double x, double y, TextAlign align, string role, Func<TextRule, double, IEnumerable<SceneItem>>? drawRule = null) =>
            block.Draw(x, y, align, role, _around.Stroke, drawRule ?? ((rule, ruleY) => rule.Draw(x, x + block.Width, ruleY, RuleStroke, role)), _around.Fill)
                .Select(t => t with { Id = _element.Id });

        /// <summary>
        ///     Draws the stereotypes and the label with the top-left corner of their block at a point: the stereotypes
        ///     centered over the label (with a margin of 1 on each side), the label's lines aligned left.
        /// </summary>
        /// <param name="items">The items.</param>
        /// <param name="x">The left of the texts.</param>
        /// <param name="y">The top of the texts.</param>
        /// <param name="left">The left of the shape, where a rule starts.</param>
        /// <param name="shapeWidth">The width of the shape.</param>
        public void DrawTexts(List<SceneItem> items, double x, double y, double left, double shapeWidth) =>
            DrawTexts(items, x, y, (rule, ruleY) => rule.Draw(left, left + shapeWidth, ruleY, RuleStroke, "description-name"));

        /// <summary>
        ///     Draws the stereotypes and the label in a shape without straight sides.
        /// </summary>
        /// <param name="items">The items.</param>
        /// <param name="x">The left of the texts.</param>
        /// <param name="y">The top of the texts.</param>
        /// <param name="drawRule">Draws a rule at a y.</param>
        public void DrawTexts(List<SceneItem> items, double x, double y, Func<TextRule, double, IEnumerable<SceneItem>> drawRule)
        {
            var width = TextWidth;
            if (Stereotypes is not null)
            {
                items.AddRange(DrawText(Stereotypes, x + ((width - StereotypeWidth) / 2) + 1, y, TextAlign.Center, "description-stereotype"));
                y += Stereotypes.Height;
            }

            var label = Label ?? Name;
            items.AddRange(DrawText(label, x + ((width - label.Width) / 2), y, TextAlign.Left, "description-name", drawRule));
        }
    }
}
