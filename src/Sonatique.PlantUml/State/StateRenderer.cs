// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.State;

/// <summary>
///     The image of one element of a state diagram: its size, the outline its transitions end on, and the painter of
///     its items.
/// </summary>
/// <remarks>
///     The image is measured once, when the diagram is lowered for a call, and is immutable afterwards.
/// </remarks>
/// <param name="width">The width.</param>
/// <param name="height">The height.</param>
/// <param name="shape">The outline the transitions end on (inscribed in the box).</param>
/// <param name="draw">The painter: the items with the top-left corner at a point.</param>
internal sealed class StateImage(double width, double height, ClipShape shape, Func<double, double, IReadOnlyList<SceneItem>> draw) : ISvekEntityImage
{
    /// <inheritdoc/>
    public double Width { get; } = width;

    /// <inheritdoc/>
    public double Height { get; } = height;

    /// <inheritdoc/>
    public SvekClip Clip => new(shape, new SceneRect(0, 0, Width, Height));

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(double x, double y) => draw(x, y);
}

/// <summary>
///     The image of a composite state (PlantUML's <c>Cluster.drawUState</c> with its <c>RoundedContainer</c>): a
///     rounded outline with a filled header band that holds the name, a line under it, and the descriptions of the
///     composite state below the line.
/// </summary>
/// <remarks>
///     The members are <see cref="StateRenderer.CompositePadding"/> from the outline (half of it is left on each side
///     when there are none any more); an image is immutable and safe for concurrent use.
/// </remarks>
internal sealed class StateCompositeImage : ISvekClusterImage
{
    /// <summary>The composite state.</summary>
    private readonly StateElement _element;

    /// <summary>The laid-out name.</summary>
    private readonly TextBlock _name;

    /// <summary>The laid-out descriptions.</summary>
    private readonly TextBlock _description;

    /// <summary>The style: its fill is the header's (and the whole outline's when the state has its own color).</summary>
    private readonly ElementStyle _style;

    /// <summary>The height of the name band.</summary>
    private readonly double _nameHeight;

    /// <summary>
    ///     Initializes an image.
    /// </summary>
    /// <param name="element">The composite state.</param>
    /// <param name="name">The laid-out name.</param>
    /// <param name="description">The laid-out descriptions.</param>
    /// <param name="style">The style of the state.</param>
    /// <param name="emptied">Whether <c>remove</c> took all its states.</param>
    public StateCompositeImage(StateElement element, TextBlock name, TextBlock description, ElementStyle style, bool emptied = false)
    {
        (_element, _name, _description, _style) = (element, name, description, style);
        _nameHeight = name.Height + (2 * StateRenderer.Margin);
        HeaderHeight = _nameHeight + (description.Height > 0 ? description.Height + StateRenderer.Margin : 0);
        MinWidth = Math.Max(name.Width, description.Width) + (4 * StateRenderer.Margin);
        Padding = emptied ? StateRenderer.CompositePadding / 2 : StateRenderer.CompositePadding;
    }

    /// <inheritdoc/>
    public double HeaderHeight { get; }

    /// <inheritdoc/>
    public double MinWidth { get; }

    /// <inheritdoc/>
    public double Padding { get; }

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(SceneRect box)
    {
        var (x, y, w, h) = (box.X, box.Y, box.Width, box.Height);
        var (radius, outline) = (_style.RoundCorner / 2, _style.Stroke);
        var items = new List<SceneItem>();
        ScenePath Shape(IReadOnlyList<SceneSegment> segments, Rgba32? fill, SceneStroke? stroke) =>
            new(segments) { Role = "cluster", Id = _element.Id, Fill = fill, Stroke = stroke };

        // The header band filled, the outline (filled whole only when the state has its own color), the line under the
        // name and under the descriptions
        items.Add(Shape(StateRenderer.RoundedTop(x, y, w, Math.Min(HeaderHeight, h), radius), _style.Fill, null));
        items.Add(Shape(SceneShapes.Rect(x, y, w, h, radius), _element.Colors?.Back, outline));
        items.Add(Shape(SceneShapes.Line(x, y + _nameHeight, x + w, y + _nameHeight), null, outline));
        if (_description.Height > 0)
        {
            items.Add(Shape(SceneShapes.Line(x, y + HeaderHeight, x + w, y + HeaderHeight), null, outline));
        }

        // The name centered 5 below the top, the descriptions 5 from the left below the name band
        items.AddRange(_name.Draw(x + ((w - _name.Width) / 2), y + StateRenderer.Margin, TextAlign.Center, "cluster-title", line: TextRule.Hidden)
            .Select(t => t with { Id = _element.Id }));
        items.AddRange(StateRenderer.DrawDescription(_description, x + StateRenderer.Margin, y + _nameHeight + (StateRenderer.Margin / 2), _element.Id, TextRule.Hidden));
        return items;
    }
}

/// <summary>
///     The image of a concurrent region that <c>remove</c> left empty: only a space.
/// </summary>
internal sealed class EmptiedRegionImage : ISvekClusterImage
{
    /// <summary>Initializes the image.</summary>
    private EmptiedRegionImage()
    {
    }

    /// <summary>Gets the image.</summary>
    public static EmptiedRegionImage Instance { get; } = new();

    /// <inheritdoc/>
    public double HeaderHeight => 0;

    /// <inheritdoc/>
    public double MinWidth => 0;

    /// <inheritdoc/>
    public double Padding => 6;

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(SceneRect box) => [];
}

/// <summary>
///     Measures and paints the elements of state diagrams as PlantUML does (<c>svek/image/EntityImageState</c>,
///     <c>EntityImageStateCommon</c>, <c>EntityImageStateEmptyDescription</c>, <c>EntityImageCircleStart</c>,
///     <c>EntityImageCircleEnd</c>, <c>EntityImageBranch</c>, <c>EntityImageSynchroBar</c>,
///     <c>EntityImagePseudoState</c>, <c>EntityImageDeepHistory</c>, and the composite states of
///     <c>svek/Cluster.drawUState</c> and <c>RoundedContainer</c>).
/// </summary>
/// <remarks>
///     <para>
///         <b>State.</b> A rectangle with corners of 25 (a radius of 12.5) filled <c>#F1F1F1</c> and outlined
///         <c>#181818</c> half a pixel wide, at least 50 by 50: the name (14) centered 5 below the top, a line 5 below
///         the name, and the descriptions (14) 5 from the left and 5 below the line; the box is the name and the
///         descriptions with margins of 10 on each side. After <c>hide empty description</c> a state without
///         descriptions is at least 50 by 40, its name centered, without the line.
///     </para>
///     <para>
///         <b>Pseudo-states.</b> The start is a circle of 20 filled and outlined <c>#222222</c>; the end a ring of 22
///         (outlined <c>#222222</c>) around a filled circle of 12; a junction a filled circle of 12; a choice a diamond of
///         24 by 24; a fork or a join a <c>#555555</c> bar of 80 by 8 (8 by 80 in a left to right diagram); a history a
///         circle of 22 filled <c>#F1F1F1</c> with <c>H</c> (or <c>H*</c>) centered in it.
///     </para>
///     <para>
///         <b>Points and pins.</b> An entry point is a circle of 12, an exit point one with a cross, a pin a square of 12,
///         an expansion four squares in a row across the ranks; all have the color of a state and a line of 1.5, and
///         their name is above or below them (<see cref="NameBeside"/>).
///     </para>
///     <para>
///         <b>Frame.</b> The container of a description diagram with the line and the corners of a state; one without
///         members is the element <c>frame</c> of a description diagram, with its roles.
///     </para>
///     <para>
///         Every item carries the element's id and one of the roles <c>state</c>, <c>state-separator</c>,
///         <c>state-name</c>, <c>state-description</c>, <c>state-rule</c>, <c>state-start</c>, <c>state-end</c>,
///         <c>state-junction</c>, <c>state-choice</c>, <c>state-bar</c>, <c>state-history</c>,
///         <c>state-history-text</c>, <c>state-fold</c>, <c>state-point</c>, <c>state-point-line</c>, <c>state-pin</c>,
///         and <c>state-pin-line</c>; a composite state draws <c>cluster</c>, <c>cluster-title</c>,
///         <c>state-description</c>, and <c>state-rule</c> items. The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class StateRenderer
{
    /// <summary>The margin around the name and the descriptions (PlantUML's <c>IEntityImage.MARGIN</c> and <c>MARGIN_LINE</c>).</summary>
    public const double Margin = 5;

    /// <summary>The smallest width of a state (<c>EntityImageState.MIN_WIDTH</c>).</summary>
    public const double MinWidth = 50;

    /// <summary>The smallest height of a state (<c>EntityImageState.MIN_HEIGHT</c>).</summary>
    public const double MinHeight = 50;

    /// <summary>The smallest height of a state drawn without descriptions (<c>EntityImageStateEmptyDescription</c>).</summary>
    public const double EmptyMinHeight = 40;

    /// <summary>The size of the start circle (<c>CircleStart.SIZE</c>).</summary>
    public const double StartSize = 20;

    /// <summary>The size of a junction (<c>CircleStart.JUNCTION_SIZE</c>).</summary>
    public const double JunctionSize = 12;

    /// <summary>The size of the end ring (<c>CircleEnd.SIZE</c>).</summary>
    public const double EndSize = 22;

    /// <summary>The gap between the end ring and its inner circle.</summary>
    public const double EndInset = 5;

    /// <summary>The size of a choice diamond (twice <c>EntityImageBranch.SIZE</c>).</summary>
    public const double ChoiceSize = 24;

    /// <summary>The length of a fork or join bar.</summary>
    public const double BarLength = 80;

    /// <summary>The thickness of a fork or join bar.</summary>
    public const double BarThickness = 8;

    /// <summary>The size of a history circle (<c>EntityImagePseudoState.SIZE</c>).</summary>
    public const double HistorySize = 22;

    /// <summary>The space between the members of a composite state and its outline.</summary>
    public const double CompositePadding = 10;

    /// <summary>
    ///     Builds the image of a simple state or a pseudo-state.
    /// </summary>
    /// <param name="element">The element (not a composite state).</param>
    /// <param name="hideEmptyDescription">Whether a state without descriptions is drawn without its line.</param>
    /// <param name="rankDir">The rank direction (a fork bar lies across it).</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static StateImage Image(StateElement element, bool hideEmptyDescription, SvekRankDir rankDir, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        return element.Kind switch
        {
            // As in PlantUML, a line style is not drawn at a start, a junction or an end, and no color at a choice or a bar
            StateKind.Start => Circle(element, StyleOf(element, theme[SkinElement.StateStart], withPattern: false), StartSize, "state-start"),
            StateKind.Junction => Circle(element, StyleOf(element, theme[SkinElement.StateStart], withPattern: false), JunctionSize, "state-junction"),
            StateKind.End => EndImage(element, StyleOf(element, theme[SkinElement.StateEnd], withPattern: false)),
            StateKind.Choice => ChoiceImage(element, theme[SkinElement.StatePseudo]),
            StateKind.ForkJoin => BarImage(element, theme[SkinElement.ActivityBar], rankDir),
            StateKind.History or StateKind.DeepHistory => HistoryImage(element, StyleOf(element, theme[SkinElement.StatePseudo]), text),

            // (as in PlantUML, 'hide empty description' makes a received signal a plain state)
            StateKind.ReceivedSignal when !hideEmptyDescription => SignalImage(element, theme[SkinElement.State], text),
            StateKind.EntryPoint or StateKind.ExitPoint or StateKind.InputPin or StateKind.OutputPin or StateKind.ExpansionInput or StateKind.ExpansionOutput
                => PointImage(element, rankDir, theme),
            _ => BoxImage(element, hideEmptyDescription, theme, text),
        };
    }

    /// <summary>
    ///     Builds the image of a composite state.
    /// </summary>
    /// <param name="element">The composite state.</param>
    /// <param name="showsTextColor">Whether its own text color is drawn (only when a transition or a note's line enters or leaves it).</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <param name="emptied">Whether <c>remove</c> took all its states.</param>
    /// <returns>The image.</returns>
    public static StateCompositeImage CompositeImage(StateElement element, bool showsTextColor, SkinTheme theme, TextLayout text, bool emptied = false)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        var style = StyleOf(element, theme[SkinElement.State]);

        // As in PlantUML, text:automatic is not drawn here, and an automatic color of the skin is the one seen on the page
        var color = showsTextColor && element.Colors?.Text is { } written && written != ElementStyle.AutomaticText ? written : (theme[SkinElement.State] with { Fill = null }).FontColor;
        var name = Layout(text, element.Display, style with { FontColor = color, Bold = style.Bold || element.IsImplied }, element.Location);
        var description = Describe(element, theme, text, null);
        return new StateCompositeImage(element, name, description, style, emptied);
    }

    /// <summary>
    ///     Builds the image of a frame around its members. As in PlantUML, its stereotypes have the font of a state, and so
    ///     has its name when a later block made a state of it.
    /// </summary>
    /// <param name="element">The frame.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static SvekClusterImage FrameImage(StateElement element, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);

        // The fill of a state only where a skin parameter sets it
        var state = theme[SkinElement.State];
        var look = theme.With(SkinElement.Container, s => s with
        {
            Fill = state.Fill == SkinTheme.Default[SkinElement.State].Fill ? s.Fill : state.Fill,
            Line = state.Line,
            LineWidth = state.LineWidth,
            RoundCorner = state.RoundCorner,
        });
        look = element.IsFrame ? look : look.With(SkinElement.Container, s => state with { Fill = s.Fill });
        return SvekRenderer.ClusterImage(ClusterSymbol.Frame, element.Id, element.Display, element.Stereotypes, look, text, element.Location, element.Colors, state with { Italic = state.Italic || !state.Bold });
    }

    /// <summary>
    ///     Builds the image of a frame without members.
    /// </summary>
    /// <param name="element">The frame.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The image.</returns>
    public static ISvekEntityImage EmptyFrameImage(StateElement element, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        var frame = new DescriptionElement(element.Id, element.Display, DescriptionSymbol.Frame, element.Location)
        {
            Colors = element.Colors,
            Stereotypes = element.Stereotypes,
        };
        return DescriptionRenderer.Image(frame, theme, text);
    }

    /// <summary>
    ///     Lays out the descriptions of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout.</param>
    /// <param name="fill">The fill that decides an automatic text color, or null for the page.</param>
    /// <returns>The descriptions, one line or more for each.</returns>
    private static TextBlock Describe(StateElement element, SkinTheme theme, TextLayout text, Rgba32? fill) =>
        Layout(text, string.Join('\n', element.Descriptions), theme[SkinElement.StateAttribute] with { Fill = fill }, element.Location) with { Natural = null };

    /// <summary>
    ///     Draws the descriptions of a state.
    /// </summary>
    /// <param name="description">The descriptions, laid out.</param>
    /// <param name="x">The left.</param>
    /// <param name="y">The top.</param>
    /// <param name="id">The id the items carry.</param>
    /// <param name="line">The outline of the state, which gives the rules their color.</param>
    /// <param name="fill">The fill of the state, or null.</param>
    /// <returns>The items.</returns>
    internal static IEnumerable<SceneItem> DrawDescription(TextBlock description, double x, double y, string id, SceneStroke? line, Rgba32? fill = null) =>
        description.Draw(x, y, TextAlign.Left, "state-description", line: line, fill: fill)
            .Select(item => item with { Id = id, Role = item is ScenePath ? "state-rule" : item.Role });

    /// <summary>
    ///     Builds the outline of a band with rounded top corners and a square bottom.
    /// </summary>
    /// <param name="x">The left.</param>
    /// <param name="y">The top.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="radius">The radius of the top corners.</param>
    /// <returns>The closed outline.</returns>
    public static IReadOnlyList<SceneSegment> RoundedTop(double x, double y, double width, double height, double radius)
    {
        // A quarter circle as one cubic curve (the usual 0.5523 handle)
        const double Kappa = 0.5522847498;
        var r = Math.Max(0, Math.Min(radius, Math.Min(height, width / 2)));
        var k = Kappa * r;
        return
        [
            SceneSegment.Move(x, y + height),
            SceneSegment.Line(x, y + r),
            SceneSegment.Cubic(x, y + r - k, x + r - k, y, x + r, y),
            SceneSegment.Line(x + width - r, y),
            SceneSegment.Cubic(x + width - r + k, y, x + width, y + r - k, x + width, y + r),
            SceneSegment.Line(x + width, y + height),
            SceneSegment.Close(),
        ];
    }

    /// <summary>
    ///     Builds the image of a simple state: its name band and its descriptions, or its name alone after
    ///     <c>hide empty description</c>.
    /// </summary>
    /// <param name="element">The state.</param>
    /// <param name="hideEmptyDescription">Whether a state without descriptions is drawn without its line.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The image.</returns>
    private static StateImage BoxImage(StateElement element, bool hideEmptyDescription, SkinTheme theme, TextLayout text)
    {
        var style = StyleOf(element, theme[SkinElement.State]);
        var name = Layout(text, element.Display, style, element.Location);
        var description = Describe(element, theme, text, style.Fill);
        var stroke = style.Stroke;
        var radius = style.RoundCorner / 2;
        ScenePath Path(IReadOnlyList<SceneSegment> segments, string role, Rgba32? pathFill) =>
            new(segments) { Role = role, Id = element.Id, Fill = pathFill, Stroke = stroke };
        IEnumerable<SceneItem> Name(double x, double y) => name.Draw(x, y, TextAlign.Left, "state-name", line: stroke, fill: style.Fill).Select(t => t with { Id = element.Id });

        if (hideEmptyDescription && element.Descriptions.Count == 0)
        {
            var (ew, eh) = (Math.Max(name.Width + (2 * Margin), MinWidth), Math.Max(name.Height + (2 * Margin), EmptyMinHeight));
            return new StateImage(ew, eh, ClipShape.Rectangle, (x, y) =>
            {
                var items = new List<SceneItem> { Path(SceneShapes.Rect(x, y, ew, eh, radius), "state", style.Fill) };
                items.AddRange(Name(x + ((ew - name.Width) / 2), y + ((eh - name.Height) / 2)));
                return items;
            });
        }

        var width = Math.Max(Math.Max(name.Width, description.Width) + (4 * Margin), MinWidth);
        var height = Math.Max(name.Height + description.Height + (4 * Margin), MinHeight);
        var lineY = Margin + name.Height + Margin;
        return new StateImage(width, height, ClipShape.Rectangle, (x, y) =>
        {
            var items = new List<SceneItem>
            {
                Path(SceneShapes.Rect(x, y, width, height, radius), "state", style.Fill),
                Path(SceneShapes.Line(x, y + lineY, x + width, y + lineY), "state-separator", null),
            };
            items.AddRange(Name(x + ((width - name.Width) / 2), y + Margin));
            items.AddRange(DrawDescription(description, x + Margin, y + lineY + Margin, element.Id, stroke, style.Fill));
            return items;
        });
    }

    /// <summary>
    ///     Builds the image of a filled circle (the start, a junction).
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of the circle.</param>
    /// <param name="size">The diameter.</param>
    /// <param name="role">The role of the circle.</param>
    /// <returns>The image.</returns>
    private static StateImage Circle(StateElement element, ElementStyle style, double size, string role)
    {
        var stroke = style.Stroke;
        return new StateImage(size, size, ClipShape.Ellipse, (x, y) =>
        [
            new ScenePath(SceneShapes.Ellipse(x + (size / 2), y + (size / 2), size / 2, size / 2))
            {
                Role = role, Id = element.Id, Fill = style.Fill, Stroke = stroke,
            },
        ]);
    }

    /// <summary>
    ///     Builds the image of the end: a ring around a filled circle.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of the end.</param>
    /// <returns>The image.</returns>
    private static StateImage EndImage(StateElement element, ElementStyle style)
    {
        var stroke = style.Stroke;
        const double Half = EndSize / 2;
        return new StateImage(EndSize, EndSize, ClipShape.Ellipse, (x, y) =>
        [
            new ScenePath(SceneShapes.Ellipse(x + Half, y + Half, Half, Half))
            {
                Role = "state-end", Id = element.Id, Stroke = stroke,
            },
            new ScenePath(SceneShapes.Ellipse(x + Half, y + Half, Half - EndInset, Half - EndInset))
            {
                Role = "state-end", Id = element.Id, Fill = style.Fill, Stroke = stroke,
            },
        ]);
    }

    /// <summary>
    ///     Builds the image of a choice: a diamond.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of the pseudo-states.</param>
    /// <returns>The image.</returns>
    private static StateImage ChoiceImage(StateElement element, ElementStyle style)
    {
        var stroke = style.Stroke;
        const double Half = ChoiceSize / 2;
        return new StateImage(ChoiceSize, ChoiceSize, ClipShape.Diamond, (x, y) =>
        [
            new ScenePath(SceneShapes.Polygon((x + Half, y), (x + ChoiceSize, y + Half), (x + Half, y + ChoiceSize), (x, y + Half)))
            {
                Role = "state-choice", Id = element.Id, Fill = style.Fill, Stroke = stroke,
            },
        ]);
    }

    /// <summary>
    ///     Builds the image of a fork or a join: a bar across the rank direction.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of the bars.</param>
    /// <param name="rankDir">The rank direction.</param>
    /// <returns>The image.</returns>
    private static StateImage BarImage(StateElement element, ElementStyle style, SvekRankDir rankDir)
    {
        var (w, h) = rankDir == SvekRankDir.LeftToRight ? (BarThickness, BarLength) : (BarLength, BarThickness);
        return new StateImage(w, h, ClipShape.Rectangle, (x, y) =>
        [
            new ScenePath(SceneShapes.Rect(x, y, w, h)) { Role = "state-bar", Id = element.Id, Fill = style.Fill },
        ]);
    }

    /// <summary>
    ///     Builds the image of a received signal: a rounded box with a folded corner at the top left (PlantUML's
    ///     <c>EntityImageState2</c>, a small <c>USymbolFrame</c>).
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of the states; as in PlantUML, only the text has a color of the element.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The image.</returns>
    private static StateImage SignalImage(StateElement element, ElementStyle style, TextLayout text)
    {
        // The margins of the frame and, at the sides, 6 more of its text; the fold is a third of the width, 12 high, and
        // its corner is cut by 7
        const double Left = 21, Right = 31, Top = 20, Bottom = 10, FoldHeight = 12, FoldCut = 7;
        var name = text.Layout(
            element.Display,
            new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic),
            element.Colors?.Text ?? style.FontColor,
            0,
            element.Location,
            TextMode.MemberBody);
        var (width, height) = (name.Width + Left + Right, name.Height + Top + Bottom);
        return new StateImage(width, height, ClipShape.Rectangle, (x, y) =>
        [
            new ScenePath(SceneShapes.Rect(x, y, width, height, style.RoundCorner / 2)) { Role = "state", Id = element.Id, Fill = style.Fill, Stroke = style.Stroke },
            new ScenePath(
            [
                SceneSegment.Move(x + (width / 3), y),
                SceneSegment.Line(x + (width / 3), y + FoldHeight - FoldCut),
                SceneSegment.Line(x + (width / 3) - FoldCut, y + FoldHeight),
                SceneSegment.Line(x, y + FoldHeight),
            ]) { Role = "state-fold", Id = element.Id, Stroke = style.Stroke },
            .. name.Draw(
                x + Left,
                y + Top,
                TextAlign.Center,
                "state-name",
                style.Stroke,
                (rule, ruleY) => rule.Draw(x, x + width, ruleY, style.Stroke, "state-name"),
                style.Fill).Select(t => t with { Id = element.Id }),
        ]);
    }

    /// <summary>
    ///     Lays out the name of a point or a pin, which is drawn beside its symbol.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="theme">The look; as in PlantUML, the element's own text color is not drawn.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The name, or null for an element of another kind.</returns>
    public static TextBlock? NameBeside(StateElement element, SkinTheme theme, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        return element.Kind is >= StateKind.EntryPoint and <= StateKind.ExpansionOutput
            ? Layout(text, element.Display, theme[SkinElement.State] with { Fill = null }, element.Location)
            : null;
    }

    /// <summary>
    ///     Builds the image of a point or a pin on the border of a composite state (PlantUML's
    ///     <c>EntityImageStateBorder</c> and <c>EntityPosition</c>), without its name.
    /// </summary>
    /// <param name="element">The element; as in PlantUML, its own line color is not drawn.</param>
    /// <param name="rankDir">The rank direction (an expansion lies across it).</param>
    /// <param name="theme">The look.</param>
    /// <returns>The image.</returns>
    private static StateImage PointImage(StateElement element, SvekRankDir rankDir, SkinTheme theme)
    {
        const double Size = 2 * SvekLayout.BorderRadius;
        var isPoint = element.Kind is StateKind.EntryPoint or StateKind.ExitPoint;
        var isExpansion = element.Kind is StateKind.ExpansionInput or StateKind.ExpansionOutput;
        var leftToRight = rankDir == SvekRankDir.LeftToRight;
        var (width, height) = !isExpansion ? (Size, Size) : leftToRight ? (Size, 4 * Size) : (4 * Size, Size);
        var stroke = (theme[SkinElement.State] with { LineWidth = 1.5 }).Stroke;
        var fill = element.Colors?.Back ?? theme[SkinElement.State].Fill ?? theme.Background;
        return new StateImage(width, height, isPoint ? ClipShape.Ellipse : ClipShape.Rectangle, (x, y) =>
        {
            ScenePath Path(IReadOnlyList<SceneSegment> segments, string role) => new(segments) { Role = role, Id = element.Id, Stroke = stroke };
            var outline = isPoint
                ? Path(SceneShapes.Ellipse(x + (Size / 2), y + (Size / 2), Size / 2, Size / 2), "state-point")
                : Path(SceneShapes.Rect(x, y, width, height), "state-pin");
            var items = new List<SceneItem> { outline with { Fill = fill } };
            if (element.Kind == StateKind.ExitPoint)
            {
                // (as in PlantUML, half a pixel off the middle)
                var (from, to) = (6.5 - (5.5 * Math.Sqrt(0.5)), 6.5 + (5.5 * Math.Sqrt(0.5)));
                items.Add(Path(SceneShapes.Line(x + to, y + to, x + from, y + from), "state-point-line"));
                items.Add(Path(SceneShapes.Line(x + from, y + to, x + to, y + from), "state-point-line"));
            }

            for (var k = 1; k < 4 && isExpansion; k++)
            {
                var at = k * Size;
                items.Add(Path(leftToRight ? SceneShapes.Line(x, y + at, x + Size, y + at) : SceneShapes.Line(x + at, y, x + at, y + Size), "state-pin-line"));
            }

            return items;
        });
    }

    /// <summary>
    ///     Builds the image of a history: a circle with <c>H</c> or <c>H*</c>.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of the pseudo-states.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The image.</returns>
    private static StateImage HistoryImage(StateElement element, ElementStyle style, TextLayout text)
    {
        var stroke = style.Stroke;
        var mark = Layout(text, element.Kind == StateKind.DeepHistory ? "H*" : "H", style, element.Location);
        const double Half = HistorySize / 2;
        return new StateImage(HistorySize, HistorySize, ClipShape.Ellipse, (x, y) =>
        {
            var items = new List<SceneItem>
            {
                new ScenePath(SceneShapes.Ellipse(x + Half, y + Half, Half, Half))
                {
                    Role = "state-history", Id = element.Id, Fill = style.Fill, Stroke = stroke,
                },
            };
            items.AddRange(mark.Draw(x + ((HistorySize - mark.Width) / 2), y + ((HistorySize - mark.Height) / 2), TextAlign.Center, "state-history-text")
                .Select(t => t with { Id = element.Id }));
            return items;
        });
    }

    /// <summary>
    ///     Lays out a text in the font of a style.
    /// </summary>
    /// <param name="text">The text layout.</param>
    /// <param name="value">The text.</param>
    /// <param name="style">The style.</param>
    /// <param name="location">The location for the exception.</param>
    /// <returns>The block.</returns>
    private static TextBlock Layout(TextLayout text, string value, ElementStyle style, PlantUmlLocation location) =>
        text.Layout(value, new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic), style.FontColor, 0, location);

    /// <summary>
    ///     Applies the colors of an element to the style of its kind. As in PlantUML, a line style without a known name
    ///     makes the line 1 wide.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="style">The style of its kind.</param>
    /// <param name="withPattern">Whether its line style is drawn.</param>
    /// <returns>The style of the element.</returns>
    private static ElementStyle StyleOf(StateElement element, ElementStyle style, bool withPattern = true)
    {
        if (element.Colors is not { } colors)
        {
            return style;
        }

        style = withPattern && colors.Pattern == LinePattern.Solid ? style with { LineWidth = 1 } : style;
        return (withPattern ? colors : colors with { Pattern = null }).Over(style);
    }
}
