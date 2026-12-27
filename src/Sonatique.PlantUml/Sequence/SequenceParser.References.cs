// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The references to other diagrams, and the participants with a text block.
/// </content>
internal sealed partial class SequenceParser
{
    /// <summary>
    ///     Reads a reference: <c>ref[#color] over A[, B ...] [[[address]]] : text</c>, or the same with <c>[#color]</c> in
    ///     place of the colon and the text on the following lines up to <c>end ref</c> or <c>end</c>. The address is not drawn.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="statement">The statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadReference(int index, SourceStatement statement)
    {
        const string Example = "write for example 'ref over Alice, Bob : text'";
        var reader = new StatementReader(statement, "ref".Length);
        ElementColors? colors = null;
        if (statement.Text.StartsWith("ref#", StringComparison.OrdinalIgnoreCase) && reader.TryReadColor(out var fill, single: true))
        {
            colors = new ElementColors(fill, null, null, null, null);
        }

        if (!reader.TryReadWord("over"))
        {
            throw Error("a reference needs 'over' and its participants", reader.Location, Example);
        }

        var over = new List<int>();
        do
        {
            var name = reader.ReadName() ?? throw Error("a reference needs a participant here", reader.Location, Example);
            over.Add(Participant(name.Text, statement.Location));
        }
        while (reader.TryReadChar(','));

        reader.SkipAddress();
        var text = reader.ReadLabel();
        if (!reader.ConsumedColon)
        {
            // (PlantUML drops a color at the end)
            var place = reader.Location;
            if (reader.TryReadColor(out var last, single: true))
            {
                if (colors is not null && colors.Back != last)
                {
                    throw Error("a reference has one color", place, "write it only after 'ref'");
                }

                colors = new ElementColors(last, null, null, null, null);
            }

            if (!reader.AtEnd)
            {
                throw Error($"'{Shorten(reader.Rest)}' is not expected in a reference", reader.Location, "write the text after a colon, or on the next lines up to 'end ref'");
            }

            (text, index) = ReadBlock(index, "end ref", "the reference");
        }

        CheckLabel(text!, statement.Location);
        Add(new SequenceReference(over.Min(), over.Max(), text!, colors) { Over = [.. over], Location = statement.Location });
        return index;
    }

    /// <summary>
    ///     Reads a participant with a text block: <c>participant A [order N] [[[address]]] [#color] [</c>, its lines, and a
    ///     closing bracket. The address is not drawn.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="statement">The statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadParticipantBlock(int index, SourceStatement statement)
    {
        var reader = new StatementReader(statement, "participant".Length);
        if (reader.IsAtQuote || reader.ReadName() is not { } name)
        {
            throw Error("a participant with a text block needs a name without quotes", reader.Location, "write for example 'participant Alice ['");
        }

        if (reader.Rest.StartsWith("<<", StringComparison.Ordinal))
        {
            throw Unsupported("stereotypes of participants are not drawn", statement.Location);
        }

        // (PlantUML drops the color)
        var participant = ReadParts(reader, new SequenceParticipant(name.Text, string.Empty, ParticipantKind.Participant, statement.Location));
        if (!reader.TryReadChar('[') || !reader.AtEnd)
        {
            throw Error($"'{Shorten(reader.Rest)}' is not expected before the text block of a participant", reader.Location, "write for example 'participant Alice order 10 ['");
        }

        var start = index + 1;
        (var text, index) = ReadBlock(index, DiagramDetector.ParticipantCloser, "the text block");
        var end = _statements[index];
        if (end.Text.Length > 1)
        {
            // (PlantUML drops it)
            throw Error("a text before the closing bracket is not drawn", end.Location, "write the ']' on a line of its own");
        }

        if (index == start)
        {
            throw Error("the text block has no text", statement.Location, "write the text on the lines between the brackets");
        }

        CheckLabel(text, statement.Location);
        participant = participant with { Display = text };
        RefuseChange(participant, p => p.Display, "text", _statements[start].Location);
        DeclareOrMove(participant);
        return index;
    }
}
