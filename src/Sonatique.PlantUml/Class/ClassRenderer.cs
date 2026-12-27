// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <summary>
///     The image of one entity of a class or object diagram: its size, its outline, and the painter of its items.
/// </summary>
/// <remarks>
///     The image is measured once, when the diagram is lowered for a call, and is immutable afterwards.
/// </remarks>
/// <param name="width">The width.</param>
/// <param name="height">The height.</param>
/// <param name="draw">The painter: the items with the top-left corner at a point.</param>
/// <param name="clip">The shape that links end at.</param>
/// <param name="rowOf">Finds the row that a member names (<see cref="ISvekRows"/>), or null for an image without rows.</param>
/// <param name="rowsOfLinks">Finds the rows that the ends of links name, or null for an image that has none for them.</param>
internal sealed class ClassImage(
    double width,
    double height,
    Func<double, double, IReadOnlyList<SceneItem>> draw,
    ClipShape clip = ClipShape.Rectangle,
    Func<string, SceneRect?>? rowOf = null,
    Func<IReadOnlyCollection<string>, Dictionary<string, SceneRect>>? rowsOfLinks = null) : ISvekEntityImage, ISvekRows
{
    /// <inheritdoc/>
    public double Width { get; } = width;

    /// <inheritdoc/>
    public double Height { get; } = height;

    /// <inheritdoc/>
    public SvekClip Clip => new(clip, new SceneRect(0, 0, Width, Height));

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(double x, double y) => draw(x, y);

    /// <inheritdoc/>
    public SceneRect? RowOf(string member) => rowOf?.Invoke(member);

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, SceneRect> RowsOfLinks(IReadOnlyCollection<string> members) => rowsOfLinks?.Invoke(members) ?? [];
}

/// <summary>
///     Measures and paints the entities of class and object diagrams as PlantUML does (<c>svek/image/EntityImageClass</c>,
///     <c>EntityImageClassHeader</c>, <c>HeaderLayout</c>, <c>klimt/shape/CircledCharacter</c>,
///     <c>cucadiagram/MethodsOrFieldsArea</c>, <c>BodyEnhanced1</c>, <c>skin/VisibilityModifier</c>,
///     <c>EntityImageObject</c>, and <c>EntityImageMap</c>).
/// </summary>
/// <remarks>
///     <para>
///         <b>Class.</b> A rounded rectangle (corners of 5) filled <c>#F1F1F1</c> and outlined <c>#181818</c> half a
///         pixel wide: a header with the circled character of its kind (a circle of radius 11 in the spot color, the
///         letter in bold monospaced 17), its stereotypes (italic 12) above its name (14, italic for an abstract class
///         and an interface), and its generic parameters in a dashed white box over the top-right corner; then the
///         fields and the methods, each compartment below a line, 6 from the sides and 4 from the lines, with a
///         visibility icon before each member that has one (a square, diamond, triangle, or circle, hollow for a
///         field and filled for a method). A body with separators (<c>--</c>, <c>..</c>, <c>==</c>, <c>__</c>, with
///         optional titles) is drawn in the blocks it separates instead.
///     </para>
///     <para>
///         <b>Object and map.</b> An object has a centered name and its fields below a line, without a spot; a map
///         has a table of its keys (centered) and values, one row per entry; a JSON value has a <see cref="JsonTable"/>.
///     </para>
///     <para>
///         <b>Circle and diamond.</b> A circle is drawn as the interface of a description diagram
///         (<see cref="DescriptionRenderer"/>, with its roles), and a diamond as an empty one of 24 by 24 in the look of
///         an activity diamond (<c>EntityImageAssociation</c>), with the role <c>class-diamond</c>. The small circle on a
///         line has the role <c>class-lollipop</c>.
///     </para>
///     <para>
///         <b>Package.</b> A package around its members is a folder, or a container of a description diagram when it has
///         the shape of one. One without members is a small gray folder with the roles <c>class-package</c>,
///         <c>class-package-title</c>, and <c>class-package-stereotype</c>, or the element whose shape it has.
///     </para>
///     <para>
///         Every item carries the entity's id and one of the roles
///         <c>class</c>, <c>class-spot</c>, <c>class-spot-text</c>, <c>class-stereotype</c>, <c>class-name</c>,
///         <c>class-generic</c>, <c>class-generic-text</c>, <c>class-separator</c>, <c>class-separator-title</c>,
///         <c>class-icon</c>, and <c>class-member</c> (objects, maps, and JSON boxes use the same roles, with
///         <c>map-separator</c>, <c>map-key</c>, and <c>map-value</c> for the table of a map, and those of
///         <see cref="JsonTable"/>). The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class ClassRenderer
{
    /// <summary>The margin of a compartment's members from the sides of the box (<c>BodyEnhanced1.getMarginX</c>).</summary>
    public const double MarginX = 6;

    /// <summary>The margin of a compartment's members from its line and from the next one.</summary>
    public const double MarginY = 4;

    /// <summary>The width and the height of a diamond.</summary>
    public const double DiamondSize = 24;

    /// <summary>The width and the height of the circle on a line (<c>EntityImageLollipopInterface.SIZE</c>).</summary>
    public const double LollipopSize = 10;

    /// <summary>The family of the circled character's font (PlantUML's <c>CIRCLED_CHARACTER</c>: monospaced bold 17).</summary>
    public const string SpotFontFamily = "Monospaced";

    /// <summary>The size of the circled character's font.</summary>
    public const double SpotFontSize = 17;

    /// <summary>
    ///     Builds the image of an entity.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="portions">What is shown of it.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <param name="least">The least size, which has room for the qualifiers at it; PlantUML widens only a class.</param>
    /// <returns>The image.</returns>
    public static ISvekEntityImage Image(ClassEntity entity, ClassPortions portions, SkinTheme theme, TextLayout text, (double Width, double Height) least = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        var context = new Painter(entity, theme, text);
        return entity.Kind switch
        {
            ClassKind.Circle or ClassKind.Element => ElementImage(entity, portions, theme, text),
            ClassKind.State => StateImage(entity, theme, text),
            ClassKind.Diamond => DiamondImage(context),
            ClassKind.Lollipop or ClassKind.HalfLollipop => LollipopImage(context),
            ClassKind.Object => ObjectImage(context, portions, least.Height),
            ClassKind.Map => MapImage(context, portions, least.Height),
            ClassKind.Json => JsonImage(context, portions, least.Height),
            _ => ClassBoxImage(context, portions, least),
        };
    }

    /// <summary>
    ///     Builds the image of a package around its members.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static ISvekClusterImage PackageImage(ClassPackage package, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Symbol is { } symbol
            ? DescriptionRenderer.ContainerImage(FrameOf(package, symbol), theme, text)
            : FolderImage(package, package.ShownStereotypes, theme, text);
    }

    /// <summary>
    ///     Builds the image of a package without members: a small folder with the title in its tab
    ///     (<c>EntityImageEmptyPackage</c>), or the element whose shape it has.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="showsStereotypes">Whether the small folder shows its stereotypes. An element has a rule for each label.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static ISvekEntityImage EmptyPackageImage(ClassPackage package, bool showsStereotypes, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(theme);
        if (package.Symbol is { } symbol)
        {
            return DescriptionRenderer.Image(FrameOf(package, symbol), theme, text);
        }

        var stereotypes = showsStereotypes ? package.Stereotypes.Select(Stereotype.Shown).ToList() : [];
        var folder = FolderImage(package, stereotypes, theme.With(SkinElement.Package, _ => theme[SkinElement.EmptyPackage]), text);
        var (title, stereotype) = (folder.Title, folder.Stereotype);
        var width = Math.Max(title?.Width ?? 0, stereotype is null ? 0 : stereotype.Width + 2) + 20;
        var titleHeight = title?.Height ?? 0;
        var height = Math.Max(titleHeight + (stereotype?.Height ?? 0), 2 * titleHeight) + 20;
        return new ClassImage(width, height, (x, y) =>
            [.. folder.Draw(new SceneRect(x, y, width, height)).Select(i => i with { Role = i.Role!.Replace("cluster", "class-package", StringComparison.Ordinal) })]);
    }

    /// <summary>
    ///     Builds the folder of a package.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="stereotypes">The stereotype labels that are drawn.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    private static SvekClusterImage FolderImage(ClassPackage package, IReadOnlyList<string> stereotypes, SkinTheme theme, TextLayout text) =>
        SvekRenderer.ClusterImage(ClusterSymbol.Folder, package.Id, package.Title, stereotypes, theme, text, package.Location, package.Colors);

    /// <summary>
    ///     Gets the element of a description diagram that a frame looks like.
    /// </summary>
    /// <param name="package">The frame.</param>
    /// <param name="symbol">Its symbol.</param>
    /// <returns>The element.</returns>
    private static DescriptionElement FrameOf(ClassPackage package, DescriptionSymbol symbol) =>
        new(package.Id, package.Title, symbol, package.Location) { Colors = package.Colors, Stereotypes = package.ShownStereotypes };

    /// <summary>
    ///     Gets the stereotype labels that are drawn, without the blanks inside their brackets.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="portions">What is shown of it.</param>
    /// <returns>The labels.</returns>
    private static List<string> LabelsOf(ClassEntity entity, ClassPortions portions) => portions.Stereotype
        ? entity.Stereotypes.Where(s => portions.HiddenLabels?.Contains(s) != true).Select(Stereotype.Shown).ToList()
        : [];

    /// <summary>
    ///     Builds the image of an element of a description diagram; PlantUML draws a circle as an interface of one.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="portions">What is shown of it.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    private static ISvekEntityImage ElementImage(ClassEntity entity, ClassPortions portions, SkinTheme theme, TextLayout text) =>
        DescriptionRenderer.Image(ElementOf(entity, portions), theme, text);

    /// <summary>
    ///     Lays out the name of a port, which is drawn beside its square.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The name, or null for another entity.</returns>
    public static TextBlock? NameBeside(ClassEntity entity, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return entity.Border is null ? null : DescriptionRenderer.NameBeside(ElementOf(entity, ClassPortions.All), theme, text);
    }

    /// <summary>
    ///     Gets the element of a description diagram that an entity looks like; a circle is an interface of one.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="portions">What is shown of it.</param>
    /// <returns>The element.</returns>
    private static DescriptionElement ElementOf(ClassEntity entity, ClassPortions portions) =>
        new(entity.Id, entity.Name, entity.Symbol ?? DescriptionSymbol.Interface, entity.Location)
        {
            Display = entity.Display,
            Colors = entity.Colors,
            Stereotypes = LabelsOf(entity, portions),
        };

    /// <summary>
    ///     Builds the image of a state, whose stereotypes are not drawn, as in a state diagram.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    private static StateImage StateImage(ClassEntity entity, SkinTheme theme, TextLayout text)
    {
        var state = new StateElement(entity.Id, entity.Display, StateKind.State, entity.Location) { Colors = entity.Colors };
        state.Descriptions.AddRange(entity.Body);
        return StateRenderer.Image(state, hideEmptyDescription: false, SvekRankDir.TopToBottom, theme, text);
    }

    /// <summary>
    ///     Builds the image of a diamond (<c>EntityImageAssociation</c>), which takes no color of its declaration.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static ClassImage DiamondImage(Painter p)
    {
        const double Half = DiamondSize / 2;
        var style = p.Theme[SkinElement.ActivityDiamond];
        return new ClassImage(
            DiamondSize,
            DiamondSize,
            (x, y) => [p.Path(SceneShapes.Polygon((x + Half, y), (x + DiamondSize, y + Half), (x + Half, y + DiamondSize), (x, y + Half)), "class-diamond", style.Fill, style.Stroke)],
            ClipShape.Diamond);
    }

    /// <summary>
    ///     Builds the image of a small circle on a line, or of its half (<c>EntityImageLollipopInterface</c>). PlantUML
    ///     draws the name below the circle, also when the line leaves there; here it is above the circle then.
    /// </summary>
    /// <remarks>
    ///     Beside its element, the image has the room of the name on both sides, so that the circle is in its middle and the
    ///     line is straight.
    /// </remarks>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage LollipopImage(Painter p)
    {
        const double Radius = LollipopSize / 2;
        var side = p.Entity.LineSide;
        var name = p.Layout(p.Entity.Display, p.NameStyle);
        var width = Math.Max(LollipopSize, name.Width);
        var above = side == LinkDirection.Up ? 0 : name.Height;
        var circle = new SceneRect((width - LollipopSize) / 2, above, LollipopSize, LollipopSize);
        var middle = side switch
        {
            LinkDirection.Up => -Math.PI / 2,
            LinkDirection.Down => Math.PI / 2,
            LinkDirection.Left => Math.PI,
            _ => 0,
        };
        return new DescriptionImage(width, above + LollipopSize + (side == LinkDirection.Down ? 0 : name.Height), new SvekClip(ClipShape.Ellipse, circle), (x, y) =>
        {
            var (cx, cy) = (x + (width / 2), y + above + Radius);
            var outline = p.Entity.Kind == ClassKind.HalfLollipop
                ? SvekGeometry.Arc(cx, cy, Radius, middle - (Math.PI / 2), Math.PI)
                : SvekGeometry.Circle(cx, cy, Radius);
            return
            [
                p.Path(outline, "class-lollipop", p.Style.Fill, p.Stroke(p.Style.LineWidth)),
                .. p.DrawText(name, x + ((width - name.Width) / 2), side == LinkDirection.Down ? y : cy + Radius, TextAlign.Center, "class-name"),
            ];
        });
    }

    /// <summary>
    ///     Gets the spot color of a kind (the <c>spot</c> section of PlantUML's default skin).
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The color.</returns>
    public static Rgba32 SpotColor(ClassKind kind) => kind switch
    {
        ClassKind.AbstractClass => Rgb(0xA9DCDF),
        ClassKind.Interface => Rgb(0xB4A7E5),
        ClassKind.Enum => Rgb(0xEB937F),
        ClassKind.Annotation => Rgb(0xE3664A),
        ClassKind.Exception => Rgb(0xD94321),
        ClassKind.Metaclass => Rgb(0xCCCCCC),
        ClassKind.Stereotype => Rgb(0xFF77FF),
        ClassKind.DataClass => Rgb(0x7E57C2),
        ClassKind.Record => Rgb(0xFF8F00),
        ClassKind.Struct or ClassKind.Protocol => SkinTheme.CommonBackground,
        _ => Rgb(0xADD1B2),
    };

    /// <summary>
    ///     Gets the circled character of a kind (<c>EntityImageClassHeader.getCircledChar</c>).
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The character.</returns>
    public static char SpotCharacter(ClassKind kind) => kind switch
    {
        ClassKind.AbstractClass => 'A',
        ClassKind.Interface => 'I',
        ClassKind.Enum or ClassKind.Entity => 'E',
        ClassKind.Annotation => '@',
        ClassKind.Exception => 'X',
        ClassKind.Struct or ClassKind.Stereotype => 'S',
        ClassKind.Protocol => 'P',
        ClassKind.Metaclass => 'M',
        ClassKind.DataClass => 'D',
        ClassKind.Record => 'R',
        _ => 'C',
    };

    /// <summary>
    ///     Gets the line and fill colors of a visibility icon (the <c>visibilityIcon</c> section of PlantUML's default
    ///     skin).
    /// </summary>
    /// <param name="visibility">The visibility.</param>
    /// <returns>The line color and the fill of a method's icon.</returns>
    public static (Rgba32 Line, Rgba32 Fill) IconColors(MemberVisibility visibility) => visibility switch
    {
        MemberVisibility.Private => (Rgb(0xC82930), Rgb(0xF24D5C)),
        MemberVisibility.Protected => (Rgb(0xB38D22), Rgb(0xFFFF44)),
        MemberVisibility.Package => (Rgb(0x1963A0), Rgb(0x4177AF)),
        MemberVisibility.Public => (Rgb(0x038048), Rgb(0x84BE84)),
        _ => (SkinTheme.Black, SkinTheme.Black),
    };

    /// <summary>
    ///     Creates an opaque color from its hexadecimal value.
    /// </summary>
    /// <param name="rgb">The value <c>0xRRGGBB</c>.</param>
    /// <returns>The color.</returns>
    private static Rgba32 Rgb(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    /// <summary>
    ///     The shared state of the painting of one entity: its style, its fonts, and the text layout.
    /// </summary>
    private sealed class Painter
    {
        /// <summary>
        ///     Initializes a painter.
        /// </summary>
        /// <param name="entity">The entity.</param>
        /// <param name="theme">The look.</param>
        /// <param name="text">The text layout.</param>
        public Painter(ClassEntity entity, SkinTheme theme, TextLayout text)
        {
            (Entity, Theme, Text) = (entity, theme, text);
            Skin = theme[entity.Kind switch
            {
                ClassKind.Json => SkinElement.Json,
                ClassKind.Map => SkinElement.Map,
                ClassKind.Object => SkinElement.Object,
                ClassKind.Lollipop or ClassKind.HalfLollipop => SkinElement.Lollipop,
                _ => SkinElement.Class,
            }];

            // PlantUML draws no text color and no line style at a map
            var colors = entity is { Kind: ClassKind.Map, Colors: { } ofMap } ? ofMap with { Text = null, Pattern = null } : entity.Colors;
            Style = colors?.Over(Skin) ?? Skin;

            // (the fill behind a text decides an automatic text color)
            NameStyle = Style with { Fill = colors?.Header ?? Style.Fill };
            StereotypeStyle = theme[entity.IsObjectLike ? SkinElement.ObjectStereotype : SkinElement.ClassStereotype] with { Fill = NameStyle.Fill };
            TreeStyle = (entity.IsObjectLike ? Skin : theme[SkinElement.ClassAttribute]) with { Fill = Style.Fill };
            MemberStyle = TreeStyle with { FontColor = colors?.Text ?? TreeStyle.FontColor };
        }

        /// <summary>Gets the entity.</summary>
        public ClassEntity Entity { get; }

        /// <summary>Gets the look.</summary>
        public SkinTheme Theme { get; }

        /// <summary>Gets the text layout.</summary>
        public TextLayout Text { get; }

        /// <summary>Gets the style of the box, with the colors of the entity.</summary>
        public ElementStyle Style { get; }

        /// <summary>Gets the style of the box without the colors of the entity.</summary>
        public ElementStyle Skin { get; }

        /// <summary>Gets the style of the name.</summary>
        public ElementStyle NameStyle { get; }

        /// <summary>Gets the style of the stereotypes and generic parameters.</summary>
        public ElementStyle StereotypeStyle { get; }

        /// <summary>Gets the style of the members, the separator titles, and the map entries.</summary>
        public ElementStyle MemberStyle { get; }

        /// <summary>Gets the style of the trees and tables among the members, which PlantUML draws without the text color of the entity.</summary>
        public ElementStyle TreeStyle { get; }

        /// <summary>Gets the fill of the box, or null.</summary>
        public Rgba32? Fill => Style.Fill;

        /// <summary>Gets the id the items carry.</summary>
        public string Id => Entity.Id;

        /// <summary>Gets the location of a refused markup.</summary>
        public PlantUmlLocation Location => Entity.Location;

        /// <summary>
        ///     Lays out a text in the box's font (or a variant).
        /// </summary>
        /// <param name="value">The text.</param>
        /// <param name="style">The style of the font.</param>
        /// <param name="italic">Whether the text is italic regardless of the style.</param>
        /// <param name="mode">The markup that the text has.</param>
        /// <returns>The block.</returns>
        public TextBlock Layout(string value, ElementStyle style, bool italic = false, TextMode mode = TextMode.Full)
        {
            var font = new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic || italic);
            return Text.Layout(value, font, style.FontColor, 0, Location, mode);
        }

        /// <summary>
        ///     Draws a block with its items carrying the entity's id.
        /// </summary>
        /// <param name="block">The block.</param>
        /// <param name="x">The left.</param>
        /// <param name="y">The top.</param>
        /// <param name="align">The alignment of its lines.</param>
        /// <param name="role">The role.</param>
        /// <returns>The items.</returns>
        public IEnumerable<SceneItem> DrawText(TextBlock block, double x, double y, TextAlign align, string role) =>
            block.Draw(x, y, align, role, line: Stroke(1), fill: Fill).Select(t => t with { Id = Id });

        /// <summary>
        ///     Creates a path item that carries the entity's id.
        /// </summary>
        /// <param name="segments">The segments.</param>
        /// <param name="role">The role.</param>
        /// <param name="fill">The fill, or null.</param>
        /// <param name="stroke">The stroke, or null.</param>
        /// <returns>The item.</returns>
        public ScenePath Path(IReadOnlyList<SceneSegment> segments, string role, Rgba32? fill, SceneStroke? stroke) =>
            new(segments) { Role = role, Id = Id, Fill = fill, Stroke = stroke };

        /// <summary>
        ///     Creates the stroke of the box's lines.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="dash">The dash pattern, or null.</param>
        /// <returns>The stroke, transparent for a box without a line, or null when the width is zero.</returns>
        public SceneStroke? Stroke(double width, IReadOnlyList<double>? dash = null) =>
            width > 0 ? new SceneStroke(Style.Line ?? default, width) { Dash = dash } : null;
    }
}
