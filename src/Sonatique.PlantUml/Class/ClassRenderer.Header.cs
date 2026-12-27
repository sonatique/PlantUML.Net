// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Class;

/// <content>
///     The header of a class box (PlantUML's <c>EntityImageClassHeader</c>, <c>HeaderLayout</c>, and
///     <c>CircledCharacter</c>) and the class box itself (<c>EntityImageClass</c>).
/// </content>
internal static partial class ClassRenderer
{
    /// <summary>
    ///     The distance from the center of the circled character to its baseline, as a fraction of its size (the
    ///     character is centered on the circle: half the cap height of the bold monospaced face).
    /// </summary>
    private const double SpotBaseline = 0.296;

    /// <summary>
    ///     Builds the image of a class box: the header above the compartments, as wide as the wider of them.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <param name="least">The least size.</param>
    /// <returns>The image.</returns>
    private static ClassImage ClassBoxImage(Painter painter, ClassPortions portions, (double Width, double Height) least)
    {
        var header = MeasureHeader(painter, portions);
        var body = ClassCompartments(painter, portions);
        var width = Math.Max(least.Width, Math.Max(header.Width, body.Count == 0 ? 0 : body.Max(c => c.Width)));
        var height = Math.Max(least.Height, header.Height + body.Sum(c => c.Height));
        return new ClassImage(width, height, (x, y) =>
        {
            var (radius, stroke) = (painter.Style.RoundCorner / 2, painter.Stroke(painter.Style.LineWidth, painter.Style.Dash));
            var items = new List<SceneItem> { painter.Path(SceneShapes.Rect(x, y, width, height, radius), "class", painter.Fill, stroke) };
            if (painter.Entity.Colors?.Header is { } color && color != painter.Fill)
            {
                // The header in its own color, square at its bottom, and the outline over it
                var ownStroke = stroke is not null && radius > 0 ? stroke with { Color = color } : stroke;
                items.Add(painter.Path(SceneShapes.Rect(x, y, width, header.Height, radius), "class-header", color, ownStroke));
                if (radius > 0)
                {
                    items.Add(painter.Path(SceneShapes.Rect(x, y + header.Height - radius, width, radius), "class-header", color, ownStroke));
                    items.Add(painter.Path(SceneShapes.Rect(x, y, width, height, radius), "class-header", null, stroke));
                }
            }

            items.AddRange(DrawHeader(painter, header, x, y, width));
            var top = y + header.Height;
            foreach (var compartment in body)
            {
                items.AddRange(DrawCompartment(painter, compartment, x, top, width));
                top += compartment.Height;
            }

            return items;
        }, rowOf: member => MemberRowOf(member, painter.Entity.Body, body, header.Height));
    }

    /// <summary>
    ///     Measures the header of a class box: the circled character, the stereotypes, the visibility icon, the name, and
    ///     the generic parameters.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <returns>The measured header.</returns>
    private static ClassHeader MeasureHeader(Painter painter, ClassPortions portions)
    {
        var entity = painter.Entity;
        var italic = entity.Kind is ClassKind.AbstractClass or ClassKind.Interface;
        var name = painter.Layout(entity.Display, painter.NameStyle, italic, TextMode.NoUnderscores);
        var labels = entity.Stereotypes.Where(s => portions.HiddenLabels?.Contains(s) != true).ToList();
        var stereotype = portions.Stereotype && labels.Count > 0
            ? painter.Layout(string.Join("\n", labels.Select(s => "\u00AB" + s + "\u00BB")), painter.StereotypeStyle)
            : null;
        var generic = entity.Generic is null ? null : painter.Layout(entity.Generic, painter.StereotypeStyle with { Fill = SkinTheme.White });
        var radius = painter.Theme.CircledCharacterRadius;
        var spot = portions.Circle
            ? Spot(painter.Text, entity.SpotCharacter ?? SpotCharacter(entity.Kind), entity.SpotColor ?? SpotColor(entity.Kind), painter.Theme[SkinElement.Document], radius, painter.Location)
            : null;
        var iconSize = entity.Visibility == MemberVisibility.None ? 0 : painter.Theme.ClassAttributeIconSize;
        return new ClassHeader(name, stereotype, generic, spot, iconSize);
    }

    /// <summary>
    ///     Draws the header of a class box.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="header">The measured header.</param>
    /// <param name="x">The left of the box.</param>
    /// <param name="y">The top of the box.</param>
    /// <param name="width">The width of the box.</param>
    /// <returns>The items.</returns>
    private static IEnumerable<SceneItem> DrawHeader(Painter painter, ClassHeader header, double x, double y, double width)
    {
        // HeaderLayout: the spare width is split around the circle and the texts
        var stereoAndName = Math.Max(header.StereotypeWidth, header.NameWidth);
        var spare = Math.Max(0, width - header.CircleWidth - stereoAndName - header.GenericWidth);
        var h2 = Math.Min(header.CircleWidth / 4, spare * 0.1);
        var h1 = (spare - h2) / 2;
        if (header.Spot is { } spot)
        {
            var cx = x + h1 + 4 + spot.Radius;
            var cy = y + ((header.Height - header.CircleHeight) / 2) + 5 + spot.Radius;
            foreach (var item in spot.Draw(cx, cy, new SceneStroke(SkinTheme.LineColor, 1)))
            {
                yield return item with { Id = painter.Id };
            }
        }

        var diff = header.Height - header.StereotypeHeight - header.NameHeight;
        if (header.Stereotype is { } stereotype)
        {
            var sx = x + header.CircleWidth + ((stereoAndName - header.StereotypeWidth) / 2) + h1 + h2 + 1;
            foreach (var item in painter.DrawText(stereotype, sx, y + (diff / 2), TextAlign.Center, "class-stereotype"))
            {
                yield return item;
            }
        }

        var nx = x + header.CircleWidth + ((stereoAndName - header.NameWidth) / 2) + h1 + h2 + 3;
        var ny = y + (diff / 2) + header.StereotypeHeight;
        if (header.IconSize > 0)
        {
            yield return Icon(painter.Entity.Visibility, true, nx, ny + ((header.NameHeight - header.IconHeight) / 2) + 4, header.IconSize) with { Id = painter.Id };
        }

        foreach (var item in painter.DrawText(header.Name, nx + header.IconWidth, ny + ((header.NameHeight - header.Name.Height) / 2), TextAlign.Center, "class-name"))
        {
            yield return item;
        }

        if (header.Generic is { } generic)
        {
            // The generic box sits over the top-right corner: 4 right of and 4 above the box
            var gx = x + width - header.GenericWidth + 4;
            var gy = y - 4;
            yield return painter.Path(
                SceneShapes.Rect(gx + 1, gy + 1, generic.Width + 2, generic.Height + 2),
                "class-generic",
                SkinTheme.White,
                new SceneStroke(SkinTheme.LineColor, 1) { Dash = [2, 2] });
            foreach (var item in painter.DrawText(generic, gx + 2, gy + 2, TextAlign.Left, "class-generic-text"))
            {
                yield return item;
            }
        }
    }

    /// <summary>
    ///     Lays out a circled character. A participant of a sequence diagram may have one too.
    /// </summary>
    /// <param name="text">The text layout.</param>
    /// <param name="character">The character.</param>
    /// <param name="color">The fill of the circle.</param>
    /// <param name="style">The style that has the color of the character.</param>
    /// <param name="radius">The radius of the circle.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The circled character.</returns>
    internal static ClassSpot Spot(TextLayout text, char character, Rgba32 color, ElementStyle style, double radius, PlantUmlLocation location) =>
        new(text.Layout(character.ToString(), new SceneFont(SpotFontFamily, SpotFontSize, true, false), (style with { Fill = color }).FontColor, 0, location), color, radius);

    /// <summary>
    ///     A circled character.
    /// </summary>
    /// <param name="Letter">The character, laid out.</param>
    /// <param name="Color">The fill of the circle.</param>
    /// <param name="Radius">The radius of the circle.</param>
    internal sealed record ClassSpot(TextBlock Letter, Rgba32 Color, double Radius)
    {
        /// <summary>
        ///     Draws the circle and its character.
        /// </summary>
        /// <param name="cx">The x of the center.</param>
        /// <param name="cy">The y of the center.</param>
        /// <param name="stroke">The outline of the circle, or null.</param>
        /// <returns>The items, without an id.</returns>
        public IEnumerable<SceneItem> Draw(double cx, double cy, SceneStroke? stroke)
        {
            yield return new ScenePath(SceneShapes.Ellipse(cx, cy, Radius, Radius)) { Role = "class-spot", Fill = Color, Stroke = stroke };
            if (Letter.Lines.Count == 1)
            {
                var line = Letter.Lines[0];
                var top = cy + (SpotBaseline * SpotFontSize) - (line.Height - line.Descent);
                foreach (var item in Letter.Draw(cx - (line.Width / 2), top, TextAlign.Left, "class-spot-text"))
                {
                    yield return item;
                }
            }
        }
    }

    /// <summary>
    ///     A measured header (PlantUML's <c>HeaderLayout</c>): the circle with its margins (4 left, 5 above and below),
    ///     the stereotypes (1 each side), the visibility icon (4 above) and the name (3 each side of both), and the
    ///     generic box (its text with a margin of 2).
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="Stereotype">The stereotypes, or null.</param>
    /// <param name="Generic">The generic parameters, or null.</param>
    /// <param name="Spot">The circled character, or null when it is hidden.</param>
    /// <param name="IconSize">The size of the visibility icon, or zero without one.</param>
    private sealed record ClassHeader(TextBlock Name, TextBlock? Stereotype, TextBlock? Generic, ClassSpot? Spot, double IconSize)
    {
        /// <summary>Gets the width of the circle with its margins.</summary>
        public double CircleWidth => Spot is null ? 0 : (2 * Spot.Radius) + 4;

        /// <summary>Gets the height of the circle with its margins.</summary>
        public double CircleHeight => Spot is null ? 0 : (2 * Spot.Radius) + 10;

        /// <summary>Gets the width of the visibility icon.</summary>
        public double IconWidth => IconSize > 0 ? IconSize + 1 : 0;

        /// <summary>Gets the height of the visibility icon with its margin.</summary>
        public double IconHeight => IconSize > 0 ? IconSize + 5 : 0;

        /// <summary>Gets the width of the visibility icon and the name with their margins.</summary>
        public double NameWidth => IconWidth + Name.Width + 6;

        /// <summary>Gets the height of the visibility icon and the name.</summary>
        public double NameHeight => Math.Max(IconHeight, Name.Height);

        /// <summary>Gets the width of the stereotypes with their margins.</summary>
        public double StereotypeWidth => Stereotype is null ? 0 : Stereotype.Width + 2;

        /// <summary>Gets the height of the stereotypes.</summary>
        public double StereotypeHeight => Stereotype?.Height ?? 0;

        /// <summary>Gets the width of the generic box with its margins.</summary>
        public double GenericWidth => Generic is null ? 0 : Generic.Width + 4;

        /// <summary>Gets the width of the header.</summary>
        public double Width => CircleWidth + Math.Max(StereotypeWidth, NameWidth) + GenericWidth;

        /// <summary>Gets the height of the header.</summary>
        public double Height => Math.Max(Math.Max(CircleHeight, StereotypeHeight + NameHeight + 10), Generic is null ? 0 : Generic.Height + 4);
    }
}
