// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <content>
///     The dotted lines between two links (<c>constraint on links : xor</c>).
/// </content>
internal sealed partial class SvekLayout
{
    /// <summary>The places along a link that such a line may end at, as parts of its length; the middle is the best.</summary>
    private static readonly double[] ConstraintPlaces = [0.5, 0.4, 0.6, 0.3, 0.7];

    /// <summary>
    ///     Places the constraints: a straight line from the middle of one link to the middle of the other, with the text on
    ///     the middle of the line (<c>LinkConstraint.drawMe</c>). An end moves along its link when the line or the text
    ///     would lie on an element or on the label of a link.
    /// </summary>
    /// <remarks>
    ///     PlantUML ends the line at a corner of an invisible square beside each link, or of the label of the link, and
    ///     draws all twice, a little apart; its built-in layout draws nothing.
    /// </remarks>
    /// <param name="frame">The placed diagram.</param>
    private void PlaceConstraints(Frame frame)
    {
        if (_diagram.Constraints.Count == 0)
        {
            return;
        }

        var drawn = frame.Links.Where(l => l.Drawn && !l.Link.IsHidden && l.Route.Count > 1).ToList();
        var routes = drawn.ToDictionary(l => l.Link, l => PointsAlong(l.Route));
        var boxes = frame.Entities.Where(e => !e.Entity.IsHidden).Select(e => e.Box).Concat(frame.Notes.Where(n => !n.Note.IsHidden).Select(n => n.Box)).ToList();
        var labels = drawn.SelectMany(l => new[] { l.Label, l.Tail, l.Head, l.TailRole, l.HeadRole }).OfType<WLabel>().Select(l => l.Box).ToList();
        foreach (var constraint in _diagram.Constraints)
        {
            // (without one of its links, the constraint says nothing)
            if (!routes.TryGetValue(constraint.First, out var first) || !routes.TryGetValue(constraint.Second, out var second))
            {
                continue;
            }

            _meter.Charge((long)ConstraintPlaces.Length * ConstraintPlaces.Length * (boxes.Count + labels.Count + first.Count + second.Count));
            var text = Measure(constraint.Text, SkinElement.SvekArrow, constraint.Location, TextMode.Full);
            WConstraint Between(double at1, double at2)
            {
                var (from, to) = (PointAt(first, at1), PointAt(second, at2));
                return new WConstraint(text, from, to, new SceneRect(((from.X + to.X) / 2) - (text.Width / 2), ((from.Y + to.Y) / 2) - (text.Height / 2), text.Width, text.Height));
            }

            double Cost(WConstraint c, double at1, double at2) =>
                (CrossedNode * boxes.Count(b => SegmentHitsRect(c.From, c.To, b) || Overlaps(c.Box, b)))
                + (CrossedLabel * labels.Count(b => SegmentHitsRect(c.From, c.To, b) || Overlaps(c.Box, b)))
                + (CrossedLabel / 2 * ((Crosses(first, c.Box) ? 1 : 0) + (Crosses(second, c.Box) ? 1 : 0)))
                + Math.Abs(at1 - 0.5) + Math.Abs(at2 - 0.5);

            frame.Constraints.Add(ConstraintPlaces
                .SelectMany(at1 => ConstraintPlaces.Select(at2 => (Line: Between(at1, at2), At1: at1, At2: at2)))
                .MinBy(c => Cost(c.Line, c.At1, c.At2)).Line);
        }
    }

    /// <summary>
    ///     Gets the point at a part of the length of a line.
    /// </summary>
    /// <param name="line">The points of the line.</param>
    /// <param name="part">The part, from 0 to 1.</param>
    /// <returns>The point.</returns>
    private static SvekPoint PointAt(List<SvekPoint> line, double part)
    {
        var rest = part * line.Zip(line.Skip(1), Distance).Sum();
        for (var k = 1; k < line.Count; k++)
        {
            var (a, b) = (line[k - 1], line[k]);
            var length = Distance(a, b);
            if (rest <= length && length > 0)
            {
                return new SvekPoint(a.X + ((b.X - a.X) * rest / length), a.Y + ((b.Y - a.Y) * rest / length));
            }

            rest -= length;
        }

        return line[^1];
    }

    /// <summary>
    ///     A placed constraint during the layout.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="from">The end at the first link.</param>
    /// <param name="to">The end at the second link.</param>
    /// <param name="box">The box of the text.</param>
    private sealed class WConstraint(TextBlock text, SvekPoint from, SvekPoint to, SceneRect box)
    {
        /// <summary>Gets the text.</summary>
        public TextBlock Text { get; } = text;

        /// <summary>Gets or sets the end at the first link.</summary>
        public SvekPoint From { get; set; } = from;

        /// <summary>Gets or sets the end at the second link.</summary>
        public SvekPoint To { get; set; } = to;

        /// <summary>Gets or sets the box of the text.</summary>
        public SceneRect Box { get; set; } = box;
    }
}
