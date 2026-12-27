// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The references to other diagrams (<c>ref over</c>).
/// </content>
/// <remarks>
///     As in PlantUML, a reference over several participants goes from the first head to the last one and pushes that one
///     away until its text fits. One over a single participant grows to the right instead and pushes nobody.
/// </remarks>
internal sealed partial class SequenceLayout
{
    /// <summary>The space between the head of a participant and the frame of a reference.</summary>
    private const double ReferenceInset = 2;

    /// <summary>The space below the frame of a reference.</summary>
    private const double ReferenceGap = 5;

    /// <summary>The space around the text of a reference.</summary>
    private const double ReferencePadding = 4;

    /// <summary>
    ///     Measures a reference: its tab, its text, and the height of its row.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="info">The measures to fill.</param>
    private void MeasureReference(SequenceReference reference, EventInfo info)
    {
        info.Text = Text("ref", Theme[SkinElement.ReferenceHeader], reference.Location);
        info.Label = Text(reference.Text, Theme[SkinElement.Reference], reference.Location);
        info.TabWidth = Math.Floor(info.Text.Width + 45);
        info.TabHeight = Math.Floor(info.Text.Height + 2);
        info.TextWidth = Math.Max(info.Label.Width + (2 * ReferencePadding), info.Text.Width + 45) + (2 * ReferenceInset);
        info.Height = info.Label.Height + (2 * ReferencePadding) + info.Text.Height + 2 + ReferenceGap;
    }

    /// <summary>
    ///     Adds the constraints of the references over several participants, and reads where the others are.
    /// </summary>
    /// <param name="constraints">The constraints.</param>
    private void AddReferenceConstraints(List<Push> constraints)
    {
        for (var i = 0; i < _info.Length; i++)
        {
            Tick();
            if (_model.Events[i] is SequenceReference { First: var first, Last: var last })
            {
                constraints.Add(first == last
                    ? new Push(last, last, 0) { Reference = i }
                    : new Push(last, first, _info[i].TextWidth - ((_columns[first].Width + _columns[last].Width) / 2)));
            }
        }
    }

    /// <summary>
    ///     Gets how far a reference reaches to the right of its last life line.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="info">Its measures.</param>
    /// <returns>The distance.</returns>
    private double ReferenceRight(SequenceReference reference, EventInfo info)
    {
        var width = _columns[reference.Last].Width;
        return reference.First != reference.Last ? width / 2 : Math.Max(width, info.TextWidth) - (width / 2);
    }

    /// <summary>
    ///     Places the row of a reference with the notes at it.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <param name="index">Its event index.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The index of the last note at it.</returns>
    private int PlaceReference(SequenceReference reference, int index, double[] positions, RowState state)
    {
        var info = _info[index];
        var left = positions[reference.First] - (_columns[reference.First].Width / 2);

        // (as in PlantUML, the frame of a group that is read early goes around a reference over one participant where that
        // was before the messages moved it)
        var last = state.EarlyEdge is { } edge && reference.First == reference.Last ? info.Offset - edge : positions[reference.Last];
        var right = last + ReferenceRight(reference, info);
        state.Items.Add(new PlacedReference(
            reference,
            left + ReferenceInset,
            state.Y,
            right - left - (2 * ReferenceInset),
            info.Height - ReferenceGap,
            info.Text!,
            info.TabWidth,
            info.TabHeight,
            info.Label!));
        state.Extent(left - info.Notes.Left, right + info.Notes.Right);
        index = PlaceNotesBeside(index, left, right, state.Y, state);
        state.Advance(info.Height);
        return index;
    }
}
