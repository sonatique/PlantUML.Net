// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The messages (arrows, heads, numbers, and labels), the self messages, and the notes.
/// </content>
internal static partial class SequenceRenderer
{
    /// <summary>The length of an arrow head.</summary>
    private const double HeadLength = 10;

    /// <summary>The half height of an arrow head.</summary>
    private const double HeadHalf = 4;

    /// <summary>The size of the fold of a note.</summary>
    private const double Fold = 10;

    /// <summary>
    ///     Draws the arrow of a message, and its text when it has one.
    /// </summary>
    /// <param name="message">The placed message.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawMessage(PlacedMessage message, SkinTheme theme, List<SceneItem> items)
    {
        var arrow = message.Message.Arrow;
        var stroke = StrokeOf(arrow, theme);
        var (y, slant) = (message.ArrowY, message.Slant);

        // The receiver's end and the sender's end, each with its head and circle
        var (leftHead, leftCircle, rightHead, rightCircle) = message.ToLeft
            ? (arrow.ToHead, arrow.ToCircle, arrow.FromHead, arrow.FromCircle)
            : (arrow.FromHead, arrow.FromCircle, arrow.ToHead, arrow.ToCircle);
        var width = message.XRight - message.XLeft;
        var heads = new List<SceneItem>();
        var (x1, _) = DrawEnd((message.XLeft, y + slant.Left), -1, leftHead, leftCircle, Math.Atan2(-slant.Left, width), stroke, heads);
        var (x2, tip) = DrawEnd((message.XRight, y + slant.Right), 1, rightHead, rightCircle, Math.Atan2(slant.Right, width), stroke, heads);
        items.AddRange(heads);

        // (a slanted line goes to the tip of the lower end)
        var line = slant switch
        {
            { Left: > 0 } => SceneShapes.Line(message.XLeft, y + slant.Left, x2, y),
            { Right: > 0 } => SceneShapes.Line(x1, y, tip, y + slant.Right),
            _ => SceneShapes.Line(x1, y, x2, y),
        };
        items.Add(new ScenePath(line) { Role = "message", Stroke = stroke });
        if (message.Label is { } label)
        {
            DrawMessageText(message.Number, label, message.TextX, message.TextTop, stroke.Color, items);
        }
    }

    /// <summary>
    ///     Draws the arrow between two rows, with a head at both ends, and its text.
    /// </summary>
    /// <param name="measure">The placed arrow.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawMeasure(PlacedMeasure measure, SkinTheme theme, List<SceneItem> items)
    {
        const double Down = Math.PI / 2;
        var stroke = StrokeOf(new ArrowStyle(false, ArrowHead.Filled, ArrowHead.Filled), theme);
        items.Add(new ScenePath(SceneShapes.Line(measure.X, measure.Y1, measure.X, measure.Y2)) { Role = "message", Stroke = stroke });
        DrawHead((measure.X, measure.Y1), 1, ArrowHead.Filled, Down, stroke, items);
        DrawHead((measure.X, measure.Y2), -1, ArrowHead.Filled, Down, stroke, items);
        if (measure.Text is { } text)
        {
            items.AddRange(text.Draw(measure.TextX, measure.TextTop, TextAlign.Center, "message-text", line: TextRule.Hidden));
        }
    }

    /// <summary>
    ///     Gets the stroke of the line of a message.
    /// </summary>
    /// <param name="arrow">The look of the arrow.</param>
    /// <param name="theme">The theme.</param>
    /// <returns>The stroke.</returns>
    private static SceneStroke StrokeOf(ArrowStyle arrow, SkinTheme theme) =>
        new(arrow.Color ?? theme[SkinElement.Arrow].Line ?? SkinTheme.LineColor, theme.ArrowThickness) { Dash = arrow.Dotted ? [2, 2] : null };

    /// <summary>
    ///     Draws the number and the label of a message; the smaller one is at half the height of the other one.
    /// </summary>
    /// <param name="number">The number, or null.</param>
    /// <param name="label">The label.</param>
    /// <param name="x">The x of the text.</param>
    /// <param name="top">The top of the text.</param>
    /// <param name="color">The color of the arrow.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawMessageText(TextBlock? number, TextBlock label, double x, double top, Rgba32 color, List<SceneItem> items)
    {
        if (number is not null)
        {
            // The number and the label have the same middle
            var height = Math.Max(number.Height, label.Height);
            items.AddRange(number.Draw(x, top + ((height - number.Height) / 2), TextAlign.Left, "message-number"));
            x += number.Width + 4;
            top += (height - label.Height) / 2;
        }

        items.AddRange(label.Draw(x, top, TextAlign.Left, "message-text", label.Width + 14, new SceneStroke(color, 1), 7));
    }

    /// <summary>
    ///     Draws the head and the circle at one end of an arrow.
    /// </summary>
    /// <param name="end">Where the arrow meets the participant.</param>
    /// <param name="side">-1 for the left end, 1 for the right end.</param>
    /// <param name="head">The head.</param>
    /// <param name="circle">Whether a circle is drawn at the end.</param>
    /// <param name="angle">The angle of the arrow, in radians.</param>
    /// <param name="stroke">The stroke of the line.</param>
    /// <param name="items">The scene items.</param>
    /// <returns>The x where the line ends, and the x of the tip of the head.</returns>
    private static (double LineEnd, double Tip) DrawEnd((double X, double Y) end, int side, ArrowHead head, bool circle, double angle, SceneStroke stroke, List<SceneItem> items)
    {
        // Measured toward the inside of the arrow: on the right the tip is 2 pixels inside and the line 1 pixel, on the
        // left the tip is 1 pixel inside and the line starts at the end
        var inward = -side;
        double line = side > 0 ? 1 : 0;
        if (circle)
        {
            DrawCircle(end.X - 0.5, end.Y, stroke.Color, items);
            line += head == ArrowHead.None ? 4 : 5.5;
        }

        if (head == ArrowHead.Cross)
        {
            line += 12;
            DrawCross(end.X + (inward * line), end.Y, stroke.Color, items);
        }

        var tip = end.X + (inward * ((side > 0 ? 2 : 1) + (circle ? 5.5 : 0)));
        DrawHead((tip, end.Y), inward, head, angle, stroke, items);
        return (end.X + (inward * (line + (head == ArrowHead.Filled ? 5 : 0))), tip);
    }

    /// <summary>
    ///     Draws a circle at the end of an arrow.
    /// </summary>
    /// <param name="x">The x of its center.</param>
    /// <param name="y">The y of its center.</param>
    /// <param name="color">The color.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawCircle(double x, double y, Rgba32 color, List<SceneItem> items) =>
        items.Add(new ScenePath(SceneShapes.Ellipse(x, y, 4, 4)) { Role = "message-head", Fill = SkinTheme.Black, Stroke = new SceneStroke(color, 1.5) });

    /// <summary>
    ///     Draws the cross of a lost message.
    /// </summary>
    /// <param name="x">The x of its center.</param>
    /// <param name="y">The y of its center.</param>
    /// <param name="color">The color.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawCross(double x, double y, Rgba32 color, List<SceneItem> items) =>
        items.Add(new ScenePath([.. SceneShapes.Line(x - 5, y - 5, x + 5, y + 5), .. SceneShapes.Line(x - 5, y + 5, x + 5, y - 5)])
        {
            Role = "message-head",
            Stroke = new SceneStroke(color, 2),
        });

    /// <summary>
    ///     Draws an arrow head; a cross and no head draw nothing here.
    /// </summary>
    /// <param name="tip">The tip.</param>
    /// <param name="inward">1 when the arrow lies right of the tip, -1 when it lies left of it.</param>
    /// <param name="head">The head.</param>
    /// <param name="angle">The angle of the arrow, in radians.</param>
    /// <param name="stroke">The stroke of the line.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawHead((double X, double Y) tip, int inward, ArrowHead head, double angle, SceneStroke stroke, List<SceneItem> items)
    {
        var (sin, cos) = Math.SinCos(angle);
        (double X, double Y) At(double along, double down) => (tip.X + (inward * along * cos) - (down * sin), tip.Y + (inward * along * sin) + (down * cos));
        var (top, bottom) = (At(HeadLength, -HeadHalf), At(HeadLength, HeadHalf));

        // A filled head keeps a thin outline, as in PlantUML, so that a thick arrow does not grow its head over the label;
        // an open head has the width of the line
        void Fill(params (double X, double Y)[] points) =>
            items.Add(new ScenePath(SceneShapes.Polygon(points)) { Role = "message-head", Fill = stroke.Color, Stroke = new SceneStroke(stroke.Color, 1) });
        void Open(params (double X, double Y)[] ends) =>
            items.Add(new ScenePath([.. ends.SelectMany(e => SceneShapes.Line(tip.X, tip.Y, e.X, e.Y))]) { Role = "message-head", Stroke = stroke with { Dash = null } });
        switch (head)
        {
            case ArrowHead.Filled:
                Fill(top, tip, bottom, At(6, 0));
                break;
            case ArrowHead.HalfTop:
                Fill(top, tip, At(HeadLength, 0));
                break;
            case ArrowHead.HalfBottom:
                Fill(At(HeadLength, 0), tip, bottom);
                break;
            case ArrowHead.Open:
                Open(top, bottom);
                break;
            case ArrowHead.OpenHalfTop:
                Open(top);
                break;
            case ArrowHead.OpenHalfBottom:
                Open(bottom);
                break;
        }
    }

    /// <summary>
    ///     Draws a message from a participant to itself: out 42 pixels, down 13, and back with the head.
    /// </summary>
    /// <param name="self">The placed self message.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawSelf(PlacedSelf self, SkinTheme theme, List<SceneItem> items)
    {
        var arrow = self.Message.Arrow;
        var stroke = StrokeOf(arrow, theme);
        var heads = new List<SceneItem>();
        var (start, end) = self.Message.HeadOnLeft ? DrawLeftLoopEnds(self, stroke, heads) : DrawRightLoopEnds(self, stroke, heads);
        items.Add(new ScenePath(SceneShapes.Line(start, self.TopY, self.TurnX, self.TopY)) { Role = "message", Stroke = stroke });
        items.Add(new ScenePath(SceneShapes.Line(self.TurnX, self.TopY, self.TurnX, self.BottomY)) { Role = "message", Stroke = stroke });
        items.Add(new ScenePath(SceneShapes.Line(end, self.BottomY, self.TurnX, self.BottomY)) { Role = "message", Stroke = stroke });
        items.AddRange(heads);
        DrawMessageText(self.Number, self.Label, self.TextX, self.TextTop, stroke.Color, items);
    }

    /// <summary>
    ///     Draws the heads, the circles and the crosses of a loop right of the life line.
    /// </summary>
    /// <param name="self">The placed self message.</param>
    /// <param name="stroke">The stroke of the lines.</param>
    /// <param name="items">The scene items.</param>
    /// <returns>The x where the outgoing line starts, and the x where the returning line ends.</returns>
    private static (double Start, double End) DrawRightLoopEnds(PlacedSelf self, SceneStroke stroke, List<SceneItem> items)
    {
        var arrow = self.Message.Arrow;
        var (start, end, cross) = (self.StartX, self.EndX, self.TurnX - 31);
        if (arrow.FromCircle)
        {
            DrawCircle(start - 0.5, self.TopY, stroke.Color, items);
            start += arrow.FromHead == ArrowHead.None ? 4 : 6.5;
        }

        if (arrow.ToCircle)
        {
            DrawCircle(end - 1.5, self.BottomY, stroke.Color, items);
            end += 5.5;
        }

        if (arrow.FromHead == ArrowHead.Cross)
        {
            DrawCross(cross, self.TopY, stroke.Color, items);
            start += 12;
        }

        if (arrow.ToHead == ArrowHead.Cross)
        {
            DrawCross(cross, self.BottomY, stroke.Color, items);
            end += 12;
        }

        DrawHead((start - (IsHalf(arrow.FromHead) ? 1 : 0), self.TopY), 1, arrow.FromHead, 0, stroke, items);
        DrawHead((end - (IsHalf(arrow.ToHead) ? 1 : 0), self.BottomY), 1, arrow.ToHead, 0, stroke, items);
        return (start, end - (IsOpen(arrow.ToHead) ? 1 : 0));
    }

    /// <summary>
    ///     Draws the heads, the circles and the crosses of a loop left of the life line. The steps are PlantUML's own,
    ///     which are not the mirrored ones of a loop on the right.
    /// </summary>
    /// <param name="self">The placed self message.</param>
    /// <param name="stroke">The stroke of the lines.</param>
    /// <param name="items">The scene items.</param>
    /// <returns>The x where the outgoing line starts, and the x where the returning line ends.</returns>
    private static (double Start, double End) DrawLeftLoopEnds(PlacedSelf self, SceneStroke stroke, List<SceneItem> items)
    {
        var arrow = self.Message.Arrow;
        var (start, end) = (self.StartX, self.EndX);
        var crossGap = 6 + (self.Level > 0 ? 5 * self.Level : 6);
        if (arrow.FromCircle)
        {
            DrawCircle(start - 0.5, self.TopY, stroke.Color, items);
            start -= arrow.FromHead == ArrowHead.None ? 4 : 2.5;
        }

        if (arrow.ToCircle)
        {
            DrawCircle(end + 0.5, self.BottomY, stroke.Color, items);
            end -= 5.5;
        }

        if (arrow.FromHead == ArrowHead.Cross)
        {
            start -= crossGap;
            DrawCross(start + 1, self.TopY, stroke.Color, items);
        }

        if (arrow.ToHead == ArrowHead.Cross)
        {
            end -= crossGap;
            DrawCross(end + 2, self.BottomY, stroke.Color, items);
        }

        if (arrow.FromHead == ArrowHead.Filled)
        {
            DrawHead((self.TurnX + 42, self.TopY), -1, arrow.FromHead, 0, stroke, items);
        }

        DrawHead((end - 1, self.BottomY), -1, arrow.ToHead, 0, stroke, items);
        return (start - 1, end - (arrow.ToHead == ArrowHead.Filled ? 1 : 0));
    }

    /// <summary>
    ///     Decides whether a head is half of a filled one.
    /// </summary>
    /// <param name="head">The head.</param>
    /// <returns>True when it is.</returns>
    private static bool IsHalf(ArrowHead head) => head is ArrowHead.HalfTop or ArrowHead.HalfBottom;

    /// <summary>
    ///     Decides whether a head is an open one, or half of one.
    /// </summary>
    /// <param name="head">The head.</param>
    /// <returns>True when it is.</returns>
    private static bool IsOpen(ArrowHead head) => head is ArrowHead.Open or ArrowHead.OpenHalfTop or ArrowHead.OpenHalfBottom;

    /// <summary>
    ///     Draws a note: a sheet with a folded corner, a hexagon, or a rectangle, and its text.
    /// </summary>
    /// <param name="note">The placed note.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawNote(PlacedNote note, SkinTheme theme, List<SceneItem> items)
    {
        var style = note.Note.Colors?.Over(theme[SkinElement.Note]) ?? theme[SkinElement.Note];
        var fill = style.Fill;
        var stroke = StrokeOf(style);
        var (x, y, w, h) = (note.X, note.Y, note.Width, note.Height);
        switch (note.Note.Shape)
        {
            case NoteShape.Box:
                items.Add(new ScenePath(SceneShapes.Rect(x, y, w, h)) { Role = "note", Fill = fill, Stroke = stroke });
                break;
            case NoteShape.Hexagon:
                items.Add(new ScenePath(SceneShapes.Polygon((x + Fold, y), (x + w - Fold, y), (x + w, y + (h / 2)), (x + w - Fold, y + h), (x + Fold, y + h), (x, y + (h / 2))))
                {
                    Role = "note",
                    Fill = fill,
                    Stroke = stroke,
                });
                break;
            default:
                items.Add(new ScenePath(SceneShapes.Polygon((x, y), (x, y + h), (x + w, y + h), (x + w, y + Fold), (x + w - Fold, y)))
                {
                    Role = "note",
                    Fill = fill,
                    Stroke = stroke,
                });
                items.Add(new ScenePath(SceneShapes.Polygon((x + w - Fold, y), (x + w - Fold, y + Fold), (x + w, y + Fold)))
                {
                    Role = "note",
                    Fill = fill,
                    Stroke = stroke,
                });
                break;
        }

        // A rule is as long as the note that the text needs, also in a wider note; in a sheet it starts at the left side
        var (margin, width, lineWidth) = note.Note.Shape switch
        {
            NoteShape.Hexagon => (12, 24, 1),
            NoteShape.Box => (4, 8, 1),
            _ => (note.TextX - x, 21, style.LineWidth),
        };
        var rule = stroke is null ? TextRule.Hidden : stroke with { Width = lineWidth };
        items.AddRange(note.Text.Draw(note.TextX, note.TextTop, TextAlign.Left, "note-text", note.Text.Width + width, rule, margin, fill));
        if (note.Line is var (x1, y1, x2, y2))
        {
            items.Add(new ScenePath(SceneShapes.Line(x1, y1, x2, y2)) { Role = "note-line", Stroke = new SceneStroke(SkinTheme.LineColor, 1) { Dash = [2, 2] } });
        }
    }
}
