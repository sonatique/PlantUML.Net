// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     How a part of a link decoration is filled.
/// </summary>
internal enum ExtremityFill
{
    /// <summary>Not filled.</summary>
    None,

    /// <summary>Filled with the color of the link.</summary>
    Line,

    /// <summary>Filled with the background of the document (white by default).</summary>
    Background,
}

/// <summary>
///     One part of a link decoration: a closed shape or open lines, its fill, and its stroke width.
/// </summary>
/// <param name="Segments">The geometry in scene units.</param>
/// <param name="Fill">How it is filled.</param>
/// <param name="StrokeWidth">The stroke width, or null for 1 (a thick link has the same ends); 0 for no outline.</param>
internal sealed record ExtremityPart(IReadOnlyList<SceneSegment> Segments, ExtremityFill Fill, double? StrokeWidth);

/// <summary>
///     The drawing of a decoration at one end of a link, and how far the line stops before the end.
/// </summary>
/// <param name="Decor">The decoration.</param>
/// <param name="Parts">The parts in paint order.</param>
/// <param name="ContactLength">How far before the end the line stops (PlantUML's decoration length).</param>
internal sealed record SvekExtremity(LinkDecor Decor, IReadOnlyList<ExtremityPart> Parts, double ContactLength);

/// <summary>
///     The decorations of <see cref="SvekGeometry"/> (PlantUML's <c>svek/extremity</c> classes).
/// </summary>
internal static partial class SvekGeometry
{
    /// <summary>
    ///     Gets the space a decoration needs at the end of a link in the layout (PlantUML's <c>LinkDecor</c> margin).
    /// </summary>
    /// <param name="decor">The decoration.</param>
    /// <returns>The margin in pixels.</returns>
    public static double Margin(LinkDecor decor) => decor switch
    {
        LinkDecor.Extends or LinkDecor.Redefines or LinkDecor.DefinedBy => 30,
        LinkDecor.Composition or LinkDecor.Aggregation => 15,
        LinkDecor.CircleCrowfoot => 14,
        LinkDecor.Crowfoot or LinkDecor.CircleLine or LinkDecor.LineCrowfoot or LinkDecor.Arrow or LinkDecor.ArrowTriangle => 10,
        LinkDecor.DoubleLine => 7,
        LinkDecor.NotNavigable => 1,
        LinkDecor.None => 2,
        _ => 0,
    };

    /// <summary>
    ///     Builds the decoration at one end of a link, with PlantUML's geometry.
    /// </summary>
    /// <remarks>
    ///     The decoration is drawn with its tip at the end of the link (on the outline of the entity) and turned to the
    ///     direction in which the link arrives there; the line itself stops <see cref="SvekExtremity.ContactLength"/>
    ///     before the tip. The sizes are PlantUML's: the arrow head 9 long and 8 wide with its line stopping 5 before the
    ///     tip, the extension triangle 18 long and 12 wide, the diamonds 12 long and 8 wide, the circles of radius 6
    ///     (stroke 1.5), the socket arc of radius 9 over 140 degrees, the square of 10, the circled plus of radius 8, the
    ///     circled cross of radius 7 around the tip, the cross 8 by 8 at 5 from the tip, the half arrows 9 long, the crow's
    ///     foot 8 long and 16 wide (12 with a bar or a circle, whose radius is 4), and the triangles of a redefinition and a
    ///     definition 19 long and 14 wide, with a bar or two dots behind them.
    /// </remarks>
    /// <param name="decor">The decoration.</param>
    /// <param name="tip">The end of the link.</param>
    /// <param name="angle">The direction in which the link arrives at its end, in radians (y down).</param>
    /// <returns>The decoration, or null for <see cref="LinkDecor.None"/>.</returns>
    public static SvekExtremity? Extremity(LinkDecor decor, SvekPoint tip, double angle)
    {
        // The frame of the decoration: 'along' points into the entity, 'across' is perpendicular to it
        var along = new SvekPoint(Math.Cos(angle), Math.Sin(angle));
        var (ux, uy) = (along.X, along.Y);
        var across = new SvekPoint(-uy, ux);
        SvekPoint At(double a, double c) => new(tip.X + (a * along.X) + (c * across.X), tip.Y + (a * along.Y) + (c * across.Y));
        IReadOnlyList<SceneSegment> Polygon(params (double A, double C)[] points) =>
            SceneShapes.Polygon(points.Select(p => { var q = At(p.A, p.C); return (q.X, q.Y); }).ToArray());
        IReadOnlyList<SceneSegment> Line((double A, double C) p, (double A, double C) q)
        {
            var (a, b) = (At(p.A, p.C), At(q.A, q.C));
            return SceneShapes.Line(a.X, a.Y, b.X, b.Y);
        }

        ExtremityPart Stroke((double A, double C) p, (double A, double C) q) => new(Line(p, q), ExtremityFill.None, null);
        ExtremityPart[] Foot(double half) => [Stroke((-8, 0), (0, -half)), Stroke((-8, 0), (0, half)), Stroke((-8, 0), (0, 0))];
        ExtremityPart Ring(double a) => new(Circle(At(a, 0).X, At(a, 0).Y, 4), ExtremityFill.None, null);
        ExtremityPart Dot(double c) => new(Circle(At(-24.7, c).X, At(-24.7, c).Y, 2), ExtremityFill.Line, null);

        var back = angle + Math.PI;
        var diagonal = 7 * Math.Sqrt(0.5);
        return decor switch
        {
            LinkDecor.Arrow => new SvekExtremity(decor, [new(Polygon((0, 0), (-9, -4), (-5, 0), (-9, 4)), ExtremityFill.Line, null)], 5),
            LinkDecor.Extends => new SvekExtremity(decor, [new(Polygon((0, 0), (-18, -6), (-18, 6)), ExtremityFill.None, null)], 18),
            LinkDecor.ArrowTriangle => new SvekExtremity(decor, [new(Polygon((0, 0), (-8, -3), (-8, 3)), ExtremityFill.Line, null)], 8),
            LinkDecor.Composition => new SvekExtremity(decor, [new(Polygon((0, 0), (-6, -4), (-12, 0), (-6, 4)), ExtremityFill.Line, null)], 12),
            LinkDecor.Aggregation => new SvekExtremity(decor, [new(Polygon((0, 0), (-6, -4), (-12, 0), (-6, 4)), ExtremityFill.None, null)], 12),
            LinkDecor.NotNavigable => new SvekExtremity(
                decor,
                [new(Line((-5, -4), (-13, 4)), ExtremityFill.None, null), new(Line((-5, 4), (-13, -4)), ExtremityFill.None, null)],
                8),
            LinkDecor.Circle or LinkDecor.CircleFill => new SvekExtremity(
                decor,
                [new(Circle(At(-6, 0).X, At(-6, 0).Y, 6), decor == LinkDecor.CircleFill ? ExtremityFill.Line : ExtremityFill.Background, 1.5)],
                12),
            LinkDecor.CircleCross => new SvekExtremity(
                decor,
                [
                    new(Circle(tip.X, tip.Y, 7), ExtremityFill.Background, 1.5),
                    new(SceneShapes.Line(tip.X + diagonal, tip.Y + diagonal, tip.X - diagonal, tip.Y - diagonal), ExtremityFill.None, null),
                    new(SceneShapes.Line(tip.X + diagonal, tip.Y - diagonal, tip.X - diagonal, tip.Y + diagonal), ExtremityFill.None, null),
                ],
                8),
            LinkDecor.CircleConnect => new SvekExtremity(
                decor,
                [
                    new(Circle(tip.X, tip.Y, 6), ExtremityFill.Background, 1.5),
                    new(Arc(tip.X, tip.Y, 10, back - (Math.PI / 4), Math.PI / 2), ExtremityFill.None, 1.5),
                ],
                10),
            LinkDecor.Parenthesis => new SvekExtremity(
                decor,
                [new(Arc(tip.X, tip.Y, 9, back - (70 * Math.PI / 180), 140 * Math.PI / 180), ExtremityFill.None, 1.5)],
                10),
            LinkDecor.Square => new SvekExtremity(decor, [new(SceneShapes.Rect(tip.X - 5, tip.Y - 5, 10, 10), ExtremityFill.Background, 1.5)], 5),
            LinkDecor.Plus => new SvekExtremity(
                decor,
                [
                    new(Circle(At(-8, 0).X, At(-8, 0).Y, 8), ExtremityFill.Background, null),
                    new(Line((0, 0), (-16, 0)), ExtremityFill.None, null),
                    new(Line((-8, -8), (-8, 8)), ExtremityFill.None, null),
                ],
                16),
            LinkDecor.HalfArrowUp or LinkDecor.HalfArrowDown => new SvekExtremity(
                decor,
                [
                    new(Line((0, 0), (-9, decor == LinkDecor.HalfArrowUp ? -4 : 4)), ExtremityFill.None, null),
                    new(Line((0, 0), (-8, 0)), ExtremityFill.None, null),
                ],
                8),
            LinkDecor.Crowfoot => new SvekExtremity(decor, Foot(8), 8),
            LinkDecor.CircleCrowfoot => new SvekExtremity(decor, [.. Foot(6), Ring(-14)], 18),
            LinkDecor.LineCrowfoot => new SvekExtremity(decor, [.. Foot(6), Stroke((-10, -4), (-10, 4))], 8),
            LinkDecor.CircleLine => new SvekExtremity(decor, [Stroke((-11, 0), (0, 0)), Ring(-11), Stroke((-4, -4), (-4, 4))], 15),
            LinkDecor.DoubleLine => new SvekExtremity(decor, [Stroke((-4, -4), (-4, 4)), Stroke((-7, -4), (-7, 4)), Stroke((-8, 0), (0, 0))], 8),
            LinkDecor.Redefines => new SvekExtremity(
                decor,
                [new(Polygon((0, 0), (-19, -7), (-19, 7)), ExtremityFill.Background, null), new(Line((-22.8, -7), (-22.8, 7)), ExtremityFill.None, 2)],
                18),
            LinkDecor.DefinedBy => new SvekExtremity(
                decor,
                [new(Polygon((0, 0), (-19, -7), (-19, 7)), ExtremityFill.Background, null), Dot(-5), Dot(5)],
                18),
            _ => null,
        };
    }

    /// <summary>
    ///     Builds the sign in the middle of a link, with the numbers of PlantUML's <c>MiddleCircle</c> and
    ///     <c>MiddleCircleCircled</c>: a circle of radius 6, and quarter arcs of radius 10 toward the ends; two arcs erase
    ///     the line between them.
    /// </summary>
    /// <param name="middle">The sign.</param>
    /// <param name="route">The route of the line as it is drawn.</param>
    /// <param name="type">How the links are drawn.</param>
    /// <returns>The parts in paint order; none without a sign.</returns>
    public static IReadOnlyList<ExtremityPart> MiddleSign(LinkMiddle middle, IReadOnlyList<SvekPoint> route, LineType type = LineType.Curve)
    {
        if (middle == LinkMiddle.None)
        {
            return [];
        }

        var ((x, y), angle) = type == LineType.Curve ? Middle(route) : MiddleOfPiece(route);
        ExtremityPart Toward(double direction) => new(Arc(x, y, 10, direction - (Math.PI / 4), Math.PI / 2), ExtremityFill.None, 1.5);
        var parts = new List<ExtremityPart>();
        if (middle == LinkMiddle.CircleBoth)
        {
            parts.Add(new(Circle(x, y, 10), ExtremityFill.Background, 0));
        }

        if (middle is LinkMiddle.CircleRight or LinkMiddle.CircleBoth)
        {
            parts.Add(Toward(angle));
        }

        if (middle is LinkMiddle.CircleLeft or LinkMiddle.CircleBoth)
        {
            parts.Add(Toward(angle + Math.PI));
        }

        parts.Add(new(Circle(x, y, 6), ExtremityFill.Background, 1.5));
        return parts;
    }

    /// <summary>
    ///     Finds the middle of the curve of a route as PlantUML does (<c>DotPath.getMiddle</c>): among the ends and the
    ///     middles of its pieces, the point with the least sum of the squares of its distances from both ends.
    /// </summary>
    /// <param name="route">The route; at least two points.</param>
    /// <returns>The point, and the direction of the curve there in radians (y down).</returns>
    private static (SvekPoint Point, double Angle) Middle(IReadOnlyList<SvekPoint> route)
    {
        double Cost(SvekPoint p) => new[] { route[0], route[^1] }.Sum(end => ((p.X - end.X) * (p.X - end.X)) + ((p.Y - end.Y) * (p.Y - end.Y)));
        var straight = route.Count == 2;
        List<SvekPoint> points = straight ? [route[0], new((route[0].X + route[1].X) / 2, (route[0].Y + route[1].Y) / 2), route[1]] : Flatten(route, 32);
        var half = straight ? 1 : 16;
        var best = half * Enumerable.Range(0, (points.Count / half) + (points.Count % half > 0 ? 1 : 0)).MinBy(k => Cost(points[half * k]));

        // The chord between the two neighbors has the direction of the curve
        var (from, to) = (points[Math.Max(0, best - 1)], points[Math.Min(points.Count - 1, best + 1)]);
        return (points[best], Math.Atan2(to.Y - from.Y, to.X - from.X));
    }

    /// <summary>
    ///     Finds the middle of a route that is drawn as it is: that of one of its pieces, because a sign on a corner has no
    ///     direction. It is the piece nearest to both ends of those that are long enough for the sign.
    /// </summary>
    /// <param name="route">The route; at least two points.</param>
    /// <returns>The point, and the direction of the piece in radians (y down).</returns>
    private static (SvekPoint Point, double Angle) MiddleOfPiece(IReadOnlyList<SvekPoint> route)
    {
        static double Square(SvekPoint a, SvekPoint b) => ((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y));
        var pieces = route.Zip(route.Skip(1), (a, b) => (Point: new SvekPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2), Angle: Math.Atan2(b.Y - a.Y, b.X - a.X), Length: Square(a, b))).ToList();
        var least = Math.Min(24 * 24, pieces.Max(p => p.Length));
        var (point, angle, _) = pieces.Where(p => p.Length >= least).MinBy(p => Square(p.Point, route[0]) + Square(p.Point, route[^1]));
        return (point, angle);
    }
}
