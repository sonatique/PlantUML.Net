// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The boxes around participants: the margins in them, the room beside them, and where they are drawn.
/// </content>
/// <remarks>
///     As in PlantUML, a margin belongs to a participant and not to a box: boxes in each other that end at one participant
///     have the same margin there. A title wider than the participants of its box widens it, and so do the loops of a
///     participant and the notes beside it. All of them are measured once, with the heads side by side.
/// </remarks>
internal sealed partial class SequenceLayout
{
    /// <summary>The space before a box, which is there twice after it.</summary>
    private const double BoxGap = 10;

    /// <summary>How far a box is drawn outside its margins.</summary>
    private const double BoxOutline = 4;

    /// <summary>The margins beside every participant for the titles of the boxes that start or end there.</summary>
    private readonly (double Left, double Right)[] _titleMargins;

    /// <summary>The margins beside every participant for all that is in the boxes.</summary>
    private readonly (double Left, double Right)[] _margins;

    /// <summary>The titles of the boxes.</summary>
    private readonly TextBlock?[] _titles;

    /// <summary>
    ///     Measures the titles of the boxes and the margins beside the participants.
    /// </summary>
    private void MeasureBoxes()
    {
        if (_titles.Length == 0)
        {
            return;
        }

        for (var b = 0; b < _titles.Length; b++)
        {
            var box = _model.Boxes[b];
            var style = Theme[SkinElement.Box];
            _titles[b] = box.Title is null ? null : Text(box.Title, style with { Fill = box.Fill ?? style.Fill }, box.Location);
            var margin = ((_titles[b]?.Width ?? 0) + 16 - (_starts[box.Last] + _columns[box.Last].Width - _starts[box.First])) / 2;
            Widen(_titleMargins, box.First, margin, 0);
            Widen(_titleMargins, box.Last, 0, margin);
        }

        _titleMargins.CopyTo(_margins, 0);
        for (var i = 0; i < _info.Length; i++)
        {
            Tick();
            var info = _info[i];
            switch (_model.Events[i])
            {
                case SequenceMessage { IsSelf: true } loop:
                    var half = _columns[loop.From].Width / 2;
                    var row = RowOf(i, 0, 0);
                    Widen(_margins, loop.From, -row.BoxLeft - half, row.BoxRight - half);
                    break;
                case SequenceNote { OnMessage: false, IsSeveral: true } note when !info.IsMerged:
                    var (first, last) = (_starts[note.First], _starts[note.Last] + _columns[note.Last].Width);
                    var middle = (first + (_columns[note.First].Width / 2) + last - (_columns[note.Last].Width / 2)) / 2;
                    Widen(_margins, note.First, first - middle + (WidthOver(note, info) / 2), 0);
                    Widen(_margins, note.Last, 0, middle + (WidthOver(note, info) / 2) - last);
                    break;
                case SequenceNote { OnMessage: false } note when !info.IsMerged:
                    var span = SpanOf(note, info);
                    var width = _columns[note.First].Width / 2;
                    Widen(_margins, note.First, -span.Left - width, span.Right - width);
                    break;
            }
        }
    }

    /// <summary>
    ///     Makes the margins beside a participant at least so wide.
    /// </summary>
    /// <param name="margins">The margins.</param>
    /// <param name="participant">The participant.</param>
    /// <param name="left">The room that is needed on its left.</param>
    /// <param name="right">The room that is needed on its right.</param>
    private static void Widen((double Left, double Right)[] margins, int participant, double left, double right) =>
        margins[participant] = (Math.Max(margins[participant].Left, left), Math.Max(margins[participant].Right, right));

    /// <summary>
    ///     Adds the constraints of the edges of the boxes.
    /// </summary>
    /// <param name="constraints">The constraints.</param>
    private void AddBoxConstraints(List<Push> constraints)
    {
        foreach (var box in _model.Boxes)
        {
            constraints.Add(new Push(box.First, box.First - 1, BesideOf(box.First - 1) + BoxGap + _margins[box.First].Left));
        }

        foreach (var box in _model.Boxes.Where(b => b.Last + 1 < _columns.Length))
        {
            constraints.Add(new Push(box.Last + 1, box.Last, BesideOf(box.Last) + _margins[box.Last].Right + (2 * BoxGap) + _margins[box.Last + 1].Left));
        }
    }

    /// <summary>
    ///     Gets the distance between the life lines of two participants whose heads touch each other.
    /// </summary>
    /// <param name="participant">The left one of them, or <see cref="Edge"/>.</param>
    /// <returns>The distance.</returns>
    private double BesideOf(int participant) => ((participant < 0 ? 0 : _columns[participant].Width) + _columns[participant + 1].Width) / 2;

    /// <summary>
    ///     Gets the height that the title of a box takes above what is in the box.
    /// </summary>
    /// <param name="title">The title, or null.</param>
    /// <returns>The height.</returns>
    private static double TitleHeight(TextBlock? title) => (title?.Height ?? 0) + 5;

    /// <summary>
    ///     Adds up the heights of the titles above every box, and of its own.
    /// </summary>
    /// <returns>The heights, by box.</returns>
    private Dictionary<SequenceBox, double> TitleHeights()
    {
        // (a box stands after the one around it)
        var heights = new Dictionary<SequenceBox, double>(ReferenceEqualityComparer.Instance);
        for (var b = 0; b < _titles.Length; b++)
        {
            var box = _model.Boxes[b];
            heights[box] = TitleHeight(_titles[b]) + (box.Parent is null ? 0 : heights[box.Parent]);
        }

        return heights;
    }

    /// <summary>
    ///     Places the boxes around their participants.
    /// </summary>
    /// <param name="participants">The placed participants.</param>
    /// <param name="heights">The heights of the titles (see <see cref="TitleHeights"/>).</param>
    /// <param name="bottom">The y of the bottom of the participants.</param>
    /// <returns>The boxes.</returns>
    private List<PlacedBox> PlaceBoxes(List<PlacedParticipant> participants, Dictionary<SequenceBox, double> heights, double bottom)
    {
        var boxes = new List<PlacedBox>();
        for (var b = 0; b < _titles.Length; b++)
        {
            var box = _model.Boxes[b];
            var (first, last) = (participants[box.First], participants[box.Last]);
            var left = first.PosB - _margins[box.First].Left - BoxOutline;
            var right = last.PosB + last.Width + _margins[box.Last].Right + BoxOutline;
            var top = Margin + 1 + (box.Parent is null ? 0 : heights[box.Parent]);
            boxes.Add(new PlacedBox(box, left, top, right - left, bottom + 6 - top, _titles[b]));
        }

        return boxes;
    }
}
