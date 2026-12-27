using Sonatique.PlantUml.Sequence;

namespace Sonatique.PlantUml.Tests.Sequence;

/// <summary>
///     Unit tests for the <c>SequenceLayout</c> unit: the participant columns, the rows, activations, notes, groups,
///     boxes, dividers, delays, the foot box, and the layout limits. The expected numbers are PlantUML's.
/// </summary>
public class SequenceLayoutTests
{
    /// <summary>
    ///     Validates the columns: the first participant at the margin and a message that pushes its receiver until the
    ///     arrow is as long as its text plus 24 pixels.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Columns_MessagePushesReceiver()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("participant A\nparticipant B\nA -> B : hello");

        // Assert
        var a = geometry.Participants[0];
        var b = geometry.Participants[1];
        Assert.Equal(10, a.PosB + geometry.OffsetX, 3);
        Assert.Equal(21.669, a.PosC + geometry.OffsetX, 3);
        Assert.Equal(27.466 + 24, b.PosC - a.PosC, 3);
    }

    /// <summary>
    ///     Validates the rows: heads aligned at the bottom, the first arrow 8 pixels below the life line start plus its
    ///     text, one row per message, the life line end 10 pixels below the last row, and the height with the foot box.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Rows_StackMessagesBelowHeads()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("A -> B : one\nB -> A : two");

        // Assert
        var messages = geometry.Items.OfType<PlacedMessage>().ToList();
        Assert.Equal(42.609, geometry.Participants[0].HeadBottom, 3);
        Assert.Equal(72.961, messages[0].ArrowY, 3);
        Assert.Equal(30.352, messages[1].ArrowY - messages[0].ArrowY, 3);
        Assert.Equal(121.313, geometry.Participants[0].TailTop, 2);
        Assert.Equal(121.313 + 32.609 + 10, geometry.Height, 2);
        Assert.True(messages[1].ToLeft);
    }

    /// <summary>
    ///     Validates that a thick arrow (<c>sequenceArrowThickness 4</c>) keeps its label clear: the arrow moves down by
    ///     half the width beyond 1 pixel (1.5 pixels) for a label above it, the row grows by as much, and a label below a
    ///     response arrow moves down by as much too; the label tops do not move.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_ThickArrow_LeavesTheLabelsClearOfTheLine()
    {
        // Arrange
        const string body = "A -> B : one\nB --> A : two\nA -> B : three";

        // Act
        var (_, thin) = SequenceTestHelpers.Layout(body);
        var (_, thick) = SequenceTestHelpers.Layout("skinparam sequenceArrowThickness 4\n" + body);
        var (_, below) = SequenceTestHelpers.Layout("skinparam sequenceArrowThickness 4\nskinparam responseMessageBelowArrow true\n" + body);
        var (_, thinBelow) = SequenceTestHelpers.Layout("skinparam responseMessageBelowArrow true\n" + body);

        // Assert
        var thinMessages = thin.Items.OfType<PlacedMessage>().ToList();
        var thickMessages = thick.Items.OfType<PlacedMessage>().ToList();
        Assert.Equal(thinMessages[0].TextTop, thickMessages[0].TextTop, 6);
        Assert.Equal(thinMessages[0].ArrowY + 1.5, thickMessages[0].ArrowY, 6);
        Assert.Equal(thinMessages[1].ArrowY - thinMessages[0].ArrowY + 1.5, thickMessages[1].ArrowY - thickMessages[0].ArrowY, 6);
        var response = below.Items.OfType<PlacedMessage>().ToList()[1];
        var thinResponse = thinBelow.Items.OfType<PlacedMessage>().ToList()[1];
        Assert.Equal(thinResponse.TextTop - thinResponse.ArrowY + 1.5, response.TextTop - response.ArrowY, 6);
    }

    /// <summary>
    ///     Validates the activations: a box 10 pixels wide centered on the life line from the arrow that starts it,
    ///     arrows that meet the box, and a nested box 5 pixels to the right.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Activations_BoxesAndArrowEnds()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("A -> B ++ : x\nB -> C : y\nB -> B ++ : z\nB -> A -- : w");

        // Assert
        var b = geometry.Participants[1];
        var messages = geometry.Items.OfType<PlacedMessage>().ToList();
        var boxes = geometry.Activations.Where(a => a.Participant == "B").OrderBy(a => a.X).ToList();
        Assert.Equal(2, boxes.Count);
        Assert.Equal(b.PosC - 5, boxes[0].X, 3);
        Assert.Equal(b.PosC, boxes[1].X, 3);
        Assert.Equal(messages[0].ArrowY, boxes[0].Y1, 3);
        Assert.Equal(b.PosC - 5, messages[0].XRight, 3);
        Assert.Equal(b.PosC + 5, messages[1].XLeft, 3);
        Assert.Equal(b.PosC, messages[2].XRight, 3);
        Assert.Equal(messages[2].ArrowY, boxes[1].Y2, 3);
    }

    /// <summary>
    ///     Validates a self message: the loop leaves the life line and returns 13 pixels lower, and the next participant
    ///     clears the wider of the loop and the text.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_SelfMessage_PushesNextParticipant()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("participant A\nparticipant B\nA -> A : x\nA -> A : a much longer label");

        // Assert
        var loops = geometry.Items.OfType<PlacedSelf>().ToList();
        var a = geometry.Participants[0];
        Assert.Equal(13, loops[0].BottomY - loops[0].TopY, 3);
        Assert.Equal(a.PosC, loops[0].StartX, 3);
        Assert.Equal(a.PosC + 7, loops[0].TextX, 3);
        Assert.True(geometry.Participants[1].PosC - a.PosC >= loops[1].Label.Width + 14 - 1e-6);
    }

    /// <summary>
    ///     Validates the notes: the outline 5 pixels inside its layout box, a left note that moves the diagram right, a
    ///     note across participants as wide as their columns, and a note on a message's row.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Notes_PlacedBesideOverAndOnRows()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("A -> B : m\nnote right : r\nnote left of A : a long note on the left\nnote over A, B : x");

        // Assert
        var notes = geometry.Items.OfType<PlacedNote>().ToList();
        var message = geometry.Items.OfType<PlacedMessage>().Single();
        var (a, b) = (geometry.Participants[0], geometry.Participants[1]);
        Assert.Equal(b.PosC + 5, notes[0].X, 3);
        Assert.Equal(message.ArrowY - 22.352 + 5, notes[0].Y, 3);
        Assert.Equal(10 + 5, notes[1].X + geometry.OffsetX, 3);
        Assert.Equal(Math.Floor(b.PosB + b.Width - a.PosB - 10), notes[2].Width);
        Assert.Equal(a.PosB + 5, notes[2].X, 3);
    }

    /// <summary>
    ///     Validates a group frame: 16 pixels outside its messages, its header tab, its sections, and the next
    ///     participant pushed past a wide header.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Groups_FrameAroundContent()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout(
            "participant A\nparticipant B\nparticipant C\nalt a long condition that is wider than the messages\nA -> B : m\nelse other\nA -> B : n\nend");

        // Assert
        var group = geometry.Items.OfType<PlacedGroup>().Single();
        var (a, c) = (geometry.Participants[0], geometry.Participants[2]);
        Assert.Equal(a.PosC - 16, group.X, 3);
        Assert.Equal(group.Keyword.Width + 45, group.TabWidth, 3);
        Assert.Single(group.Sections);
        Assert.True(c.PosC >= group.X + group.Width + 9 - 1e-6);
    }

    /// <summary>
    ///     Validates a box: 4 pixels around its participants (widened for a wide title), the participants after it 20
    ///     pixels away, and the heads below its title.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Boxes_AroundParticipants()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("box \"A rather wide box title\"\nparticipant A\nend box\nparticipant B\nA -> B");

        // Assert
        var box = Assert.Single(geometry.Boxes);
        var (a, b) = (geometry.Participants[0], geometry.Participants[1]);
        Assert.True(box.X < a.PosB - 4);
        Assert.True(box.Width >= box.Title!.Width);
        Assert.Equal(20, b.PosB - (box.X + box.Width - 4), 3);
        Assert.Equal(10 + 1 + box.Title.Height + 4 + a.PrefHeight, a.HeadBottom, 3);
    }

    /// <summary>
    ///     Validates dividers across the whole diagram, delays with dotted life lines, and spaces (after a message row of 14 pixels, the height of a message without a label).
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Separators_DividersDelaysAndSpaces()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("A -> B\n== a very long divider text here ==\nA -> B\n... later ...\nA -> B\n||40||\nA -> B");

        // Assert
        var divider = geometry.Items.OfType<PlacedDivider>().Single();
        Assert.Equal(10, divider.X1 + geometry.OffsetX, 3);
        Assert.Equal(geometry.Width - 10, divider.X2 + geometry.OffsetX, 3);
        Assert.Equal(2, geometry.Lifelines.Count(l => l.Delay));
        Assert.Single(geometry.Items.OfType<PlacedDelay>());
        var arrows = geometry.Items.OfType<PlacedMessage>().Select(m => m.ArrowY).ToList();
        Assert.Equal(14 + 40, arrows[3] - arrows[2], 3);
    }

    /// <summary>
    ///     Validates that a hidden foot box draws no tails and ends the diagram 10 pixels below the life lines, and that
    ///     a destroyed life line ends with its row.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_HiddenFootboxAndDestroy()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("hide footbox\nA -> B : x\nA -> B !! : y\nA -> A : z");

        // Assert
        Assert.All(geometry.Participants, p => Assert.True(double.IsNaN(p.TailTop)));
        var destroy = geometry.Items.OfType<PlacedDestroy>().Single();
        var lifelineB = geometry.Lifelines.Where(l => l.Participant == "B").Max(l => l.Y2);
        var lifelineA = geometry.Lifelines.Where(l => l.Participant == "A").Max(l => l.Y2);
        Assert.Equal(destroy.Y + 8, lifelineB, 3);
        Assert.Equal(lifelineA + 10, geometry.Height, 3);
    }

    /// <summary>
    ///     Validates the border messages: a long arrow reaches the edge of the diagram, a short one is as long as its text
    ///     plus 24 pixels, a circle at the border is 6 pixels inside, and (as in PlantUML) the message that ends a life
    ///     line draws no cross.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_BorderMessages_ReachTheEdge()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("A -> B : first\n[-> B : in\nA ->] : out\n?-> A : in\n[o-> A\nB ->] !! : a long text to the border");

        // Assert
        var messages = geometry.Items.OfType<PlacedMessage>().ToList();
        var (left, right) = (10 - geometry.OffsetX, geometry.Width - 10 - geometry.OffsetX);
        var b = geometry.Participants[1].PosC;
        Assert.Equal((left, right, left + 6, right), (messages[1].XLeft, messages[2].XRight, messages[4].XLeft, messages[5].XRight));
        Assert.Equal(messages[3].Label!.Width + 24, messages[3].XRight - messages[3].XLeft, 3);
        Assert.Equal(b + messages[5].Label!.Width + 24, right, 3);
        Assert.Empty(geometry.Items.OfType<PlacedDestroy>());
        Assert.Equal(messages[5].ArrowY + 8, geometry.Lifelines.Single(l => l.Participant == "B").Y2, 3);
    }

    /// <summary>
    ///     Validates that a hidden message keeps its row and its room, and draws nothing.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_HiddenMessages_KeepTheirRows()
    {
        // Act
        var (_, hidden) = SequenceTestHelpers.Layout("A -[hidden]> B ++ : a long text\n[-[hidden]> A : in\nB -[hidden]> B : loop\nB -> A");
        var (_, drawn) = SequenceTestHelpers.Layout("A -> B ++ : a long text\n[-> A : in\nB -> B : loop\nB -> A");

        // Assert
        var (last, only) = (drawn.Items.OfType<PlacedMessage>().Last(), Assert.IsType<PlacedMessage>(Assert.Single(hidden.Items)));
        Assert.Equal((last.XLeft, last.XRight, last.ArrowY), (only.XLeft, only.XRight, only.ArrowY));
        Assert.Equal((drawn.Width, drawn.Height), (hidden.Width, hidden.Height));
        Assert.Equal(drawn.Activations, hidden.Activations);
    }

    /// <summary>
    ///     Validates the places that PlantUML gives to what stands together at one message: levels that its sender and its
    ///     receiver already have, several activations, a start and an end of one activation, and a new start after an end.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_LifeChangesAtOneMessage_AreWherePlantUmlDrawsThem()
    {
        // Act
        var (_, sender) = SequenceTestHelpers.Layout("activate A\nactivate A\nA -> B : some text");
        var (_, several) = SequenceTestHelpers.Layout("A -> B ++ : x\nactivate B\nactivate B\nB -> A");
        var (_, ended) = SequenceTestHelpers.Layout("A -> B : x\nactivate B\ndeactivate B\nA -> B");
        var (_, again) = SequenceTestHelpers.Layout("A -> B : x\nactivate A\nA -> A --++ : x\nA -> B : y");

        // Assert
        Assert.Equal(102.023, sender.Participants[1].PosC + sender.OffsetX, 2);
        Assert.Equal(several.Participants[1].PosC + 5, several.Items.OfType<PlacedMessage>().First().XRight, 3);
        var box = Assert.Single(ended.Activations);
        Assert.Equal((72.961, 85.961), (Math.Round(box.Y1, 3), Math.Round(box.Y2, 3)));
        Assert.Equal([72.961, 124.312], again.Activations.Select(b => Math.Round(b.Y1, 3)));
    }

    /// <summary>
    ///     Validates that a group goes around the loops, the notes and the activations in it as PlantUML's does: a loop
    ///     on the left and a note at a loop push the participants outside, the title starts at the first participant, and
    ///     a group in a group moves both borders by as much.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Groups_GoAroundLoopsAndTheirNotes()
    {
        // Act
        var (_, notes) = SequenceTestHelpers.Layout("A -> B\nopt\nB -> B : one\nnote right : r\nend\nopt\nB <- B : one\nnote left : l\nend\nB -> C");
        var (_, title) = SequenceTestHelpers.Layout(
            "participant A\nparticipant B\nalt a rather long title of the outer group\nA <- A : hello\nend\nalt a rather long title of the outer group\n[-> A : a long text\nend");

        var (_, active) = SequenceTestHelpers.Layout("participant A\nparticipant B\nparticipant C\nloop\nC -> A ++ : two\\nlines\nend");
        var (_, side) = SequenceTestHelpers.Layout(
            "participant A\nparticipant C\nparticipant D\nloop\nC -> C : two\\nlines\nnote left : n\nnote over A : over\nend");
        var (_, nested) = SequenceTestHelpers.Layout("participant A\nparticipant B\nloop\nalt\nB <- B : one\nend\nend");

        // Assert
        static double[] At(SequenceGeometry geometry, IEnumerable<double> xs) => xs.Select(x => Math.Round(x + geometry.OffsetX, 2)).ToArray();
        Assert.Equal([21.67, 122.56, 224.89], At(notes, notes.Participants.Select(p => p.PosC)));
        Assert.Equal([106.56, 215.89, 30.67, 138.56], At(notes, notes.Items.OfType<PlacedGroup>().SelectMany(g => new[] { g.X, g.X + g.Width })));
        Assert.Equal([34, 13], At(active, [active.Participants[0].PosC, active.Items.OfType<PlacedGroup>().Single().X]));
        Assert.Equal(140.87, At(side, [side.Participants[2].PosC])[0]);
        Assert.Equal(92, Math.Round(nested.Participants[1].PosC - nested.Participants[0].PosC, 2));
        Assert.Equal(278.50, Math.Round(title.Participants[1].PosC - title.Participants[0].PosC, 2));
    }

    /// <summary>
    ///     Validates that a layout over the work limit fails located with plantuml-limit-exceeded, and that a canceled
    ///     layout stops.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_Limits_WorkAndCancellation()
    {
        // Arrange
        var model = SequenceTestHelpers.Parse(string.Join('\n', Enumerable.Range(0, 300).Select(i => $"P{i % 20} -> P{(i + 1) % 20} : m{i}")));
        var receivers = SequenceTestHelpers.Parse("A -> " + string.Join(" & ", Enumerable.Repeat("B", 500)));
        var tight = new PlantUmlLimits { MaxLayoutWork = 100 };
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceLayout.Run(model, SequenceTestHelpers.Context(tight)));
        Assert.Throws<PlantUmlException>(() => SequenceLayout.Run(receivers, SequenceTestHelpers.Context(tight)));
        Assert.ThrowsAny<OperationCanceledException>(() => SequenceLayout.Run(model, SequenceTestHelpers.Context(cancellationToken: canceled.Token)));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(2, ex.Line);
    }
}
