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
    ///     Reads a reference: <c>ref[#color] over A[, B ...] [[[address]]] : text</c>, or the same without a colon and the text
    ///     on the following lines up to <c>end ref</c> or <c>end</c>. The address is not drawn.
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
            // (as in PlantUML, a color at the end is that of nothing)
            reader.TryReadColor(out _, single: true);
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
    ///     closing bracket. As in PlantUML, the color and the address are not drawn.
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

        int? order = null;
        if (reader.TryReadWord("order"))
        {
            order = reader.ReadInteger() ?? throw Error("'order' needs a whole number", reader.Location, "write for example 'order 10'");
        }

        var address = reader.ReadAddress();
        Rgba32? fill = reader.TryReadColor(out var color, single: true) ? color : null;
        if (!reader.TryReadChar('[') || !reader.AtEnd)
        {
            throw Error($"'{Shorten(reader.Rest)}' is not expected before the text block of a participant", reader.Location, "write for example 'participant Alice order 10 ['");
        }

        (var text, index) = ReadBlock(index, DiagramDetector.ParticipantCloser, "the text block");
        var end = _statements[index];
        if (end.Text.Length > 1)
        {
            // (PlantUML drops it)
            throw Error("a text before the closing bracket is not drawn", end.Location, "write the ']' on a line of its own");
        }

        CheckLabel(text, statement.Location);
        var participant = new SequenceParticipant(name.Text, text, ParticipantKind.Participant, statement.Location) { Order = order, Address = address };
        if (_byCode.TryGetValue(name.Text, out var existing))
        {
            DeclareAgain(existing, participant with { Fill = fill }, hasText: true);
        }
        else
        {
            Declare(participant);
        }

        return index;
    }
}
