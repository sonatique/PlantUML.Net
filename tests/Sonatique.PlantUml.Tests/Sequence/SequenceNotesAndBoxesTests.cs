using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Sequence;

/// <summary>
///     Tests of the notes at messages, the references and the boxes. The numbers are those of PlantUML's own drawings.
/// </summary>
public class SequenceNotesAndBoxesTests
{
    /// <summary>
    ///     Gets the rules: what each one says, the statements, the size of the picture (0 for a side that is not compared),
    ///     the x of the life lines, and the edges (left, top, right, bottom) of the notes, of the frames of references and
    ///     groups, and of the boxes. (PlantUML writes a warning above the notes with a slash, which is taken off here.)
    /// </summary>
    public static TheoryData<string, string, double[], double[], double[], double[], double[]> Rules => new()
    {
        {
            "notes with a slash share a row",
            "A -> B : x\nnote over A : first\n/ note over B : second one\n/ hnote right of C : third\n/ rnote right of C : fourth\nA -> B : y",
            [0, 201],
            [35.97, 111.05, 160.16],
            [15, 85.96, 56, 111.96, 66.94, 85.96, 154.94, 111.96, 165.16, 85.96, 214.16, 109.96, 224.45, 85.96, 265.45, 109.96],
            [],
            []
        },
        {
            "a note at participants without a line is none but names its participant",
            "A -> B : x\nnote over C\nend note\nB -> A : y",
            [111, 164],
            [21.67, 55.01, 88.73],
            [],
            [],
            []
        },
        {
            "a reference over one participant pushes nobody",
            "participant A\nparticipant B\nref over A : a text that is much longer than the head\nnote left : left\nnote right : right\nA -> B : x",
            [348, 181],
            [70.01, 103.35],
            [15, 55.61, 53, 81.61, 286.14, 55.61, 332.14, 81.61],
            [60.34, 50.61, 279.14, 92.05],
            []
        },
        {
            "a reference names its participants in any order",
            "A -> B : x\nref over D, A, C\none\ntwo\nend ref",
            [145, 196],
            [21.67, 55.01, 88.73, 122.84],
            [],
            [12, 80.96, 132.9, 137.5],
            []
        },
        {
            "a note that grew with the columns is on the page",
            "participant A_long_name\nparticipant C\nC -> C : one one one\nnote over A_long_name, B : n",
            [245, 183],
            [60.2, 132.46, 218.75],
            [34.27, 98.96, 244.26, 124.96],
            [],
            []
        },
        {
            "a row stands beside a loop with a note below it and one on its right",
            "A -> A : x\nnote bottom : below\nnote right : right\n& B -> A : y",
            [275, 193],
            [142.92, 192.92],
            [147.92, 108.96, 201.92, 134.96, 212.89, 55.61, 258.89, 81.61],
            [],
            []
        },
        {
            "a row beside a note across all is not pushed",
            "A -> Bob : x\nnote across : all\n& C -> A ++ : y",
            [127, 175],
            [21.67, 62.79, 104.3],
            [14.81, 90.14, 110.81, 116.14],
            [],
            []
        },
        {
            "a frame beside a row goes around a reference where it was at first",
            "opt two\nA -> A : three\nref over E : a very very long text\nend\n& Fred ->] : x",
            [253, 225],
            [29, 79, 211.71],
            [],
            [13, 54.61, 176.05, 172.76, 69.33, 126.31, 184.71, 167.76],
            []
        },
        {
            "a box goes around the loops and the notes of its participants",
            "participant A\nbox one\nparticipant B\nparticipant C\nend box\nparticipant D\nC -> C : a loop of its own\nnote left of B : a note on the left\nB -> C : x\nnote right : not this one",
            [367, 251],
            [21.67, 171.19, 204.91, 344.92],
            [48.34, 120.31, 165.34, 146.31, 209.91, 156.66, 297.92, 182.66],
            [],
            [39.34, 11, 316.86, 236.62]
        },
        {
            "boxes in each other share the margins of their participants",
            "participant A\nbox \"a title that is wider than all that is in it\"\nparticipant B\nbox \"in\"\nparticipant C\nend box\nend box\nbox\nend box\nbox next to it #Pink\nparticipant D\nend box",
            [416, 156],
            [21.67, 154.85, 190.3, 359.09],
            [],
            [],
            [39.34, 11, 306.2, 141.92, 172.52, 32.35, 306.2, 141.92, 318.2, 11, 399.98, 141.92]
        },
        {
            "a participant that is declared again moves into the open box",
            "box one\nparticipant A\nparticipant B\nend box\nparticipant C\nbox two\nparticipant A\nend box\nA -> C : x",
            [172, 165],
            [39.56, 91.17, 132.41],
            [],
            [],
            [16, 11, 63.11, 150.92, 109.22, 11, 155.6, 150.92]
        },
        {
            "a box without a linked participant is not drawn",
            "box one\nparticipant A\nparticipant B\nend box\nbox two\nparticipant C\nend box\nnote over C : n\nB -> D : x\nhide unlinked",
            [172, 202],
            [39.56, 98.3, 149.55],
            [84.19, 76.96, 112.19, 102.96],
            [],
            [16, 11, 63.11, 187.27, 75.11, 11, 121.49, 187.27]
        },
        {
            "notes above and below a loop move the line of the row",
            "A -> A : loop\nnote top : above\nnote bottom\nbelow\nit\nend note\n& B -> C : x\nC -> B : y",
            [144, 286],
            [21.67, 88.09, 121.81],
            [26.67, 55.61, 82.67, 81.61, 26.67, 155.31, 80.67, 197.31],
            [],
            []
        },
        {
            "a note at the end of a group stands outside of the frame",
            "participant A\nparticipant B\nparticipant C\nopt x\nB -> B : loop\nend\nnote left : a note on the left\nnote right : right\nB -> C : y",
            [326, 224],
            [123.52, 156.85, 259.51],
            [18, 59.61, 135, 85.61, 255.51, 59.61, 301.51, 85.61],
            [140.85, 54.61, 250.51, 126.31],
            []
        },
        {
            "two notes beside each other have one line",
            "A -> B : x\nnote left : one\nnote right\ntwo\nlines\nend note\nB -> A : y",
            [164, 187],
            [62.69, 96.03],
            [15, 55.61, 57, 81.61, 101.03, 55.61, 148.03, 97.61],
            [],
            []
        },
        {
            "a note above a message that is wider than the note beside it is on the page",
            "A -> B : x\nnote top : two of them are above\nnote right : box",
            [176, 180],
            [21.67, 55.01],
            [26.67, 55.61, 175.67, 81.61, 60.01, 55.61, 101.01, 81.61],
            [],
            []
        }
    };

    /// <summary>
    ///     Validates where the notes, the references and the boxes stand.
    /// </summary>
    /// <param name="rule">What the case shows.</param>
    /// <param name="body">The statements.</param>
    /// <param name="size">The width and the height of the picture.</param>
    /// <param name="lifelines">The x of the life lines.</param>
    /// <param name="notes">The edges of the notes.</param>
    /// <param name="frames">The edges of the frames.</param>
    /// <param name="boxes">The edges of the boxes.</param>
    [Theory]
    [MemberData(nameof(Rules))]
    public void PlantUmlSequenceLayout_NotesReferencesAndBoxes_StandWherePlantUmlHasThem(
        string rule, string body, double[] size, double[] lifelines, double[] notes, double[] frames, double[] boxes)
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout(body);

        // Assert
        var x = geometry.OffsetX;
        double[] Edges(double left, double top, double width, double height) => [left + x, top, left + x + width, top + height];
        AssertClose(size, [size[0] == 0 ? 0 : Math.Ceiling(geometry.Width - 0.01), Math.Ceiling(geometry.Height - 0.01)], 1);
        AssertClose(lifelines, geometry.Participants.Select(p => p.PosC + x));
        AssertClose(notes, geometry.Items.OfType<PlacedNote>().Select(n => Edges(n.X, n.Y, n.Width, n.Height)).OrderBy(e => e[0]).ThenBy(e => e[1]).SelectMany(e => e));
        AssertClose(frames, geometry.Items.Select(i => i switch
        {
            PlacedReference r => Edges(r.X, r.Y, r.Width, r.Height),
            PlacedGroup g => Edges(g.X, g.Y, g.Width, g.Height),
            _ => [],
        }).Where(e => e.Length > 0).OrderBy(e => e[1]).SelectMany(e => e));
        AssertClose(boxes, geometry.Boxes.SelectMany(b => Edges(b.X, b.Y, b.Width, b.Height)));

        void AssertClose(double[] expected, IEnumerable<double> actual, double tolerance = 0.05)
        {
            var values = actual.ToList();
            Assert.True(
                expected.Length == values.Count && expected.Zip(values).All(p => Math.Abs(p.First - p.Second) <= tolerance),
                $"{rule}: expected {string.Join(' ', expected)}, found {string.Join(' ', values)}");
        }
    }

    /// <summary>
    ///     Validates that a second note at one side of a message, which PlantUML draws over the first one (and at a
    ///     reference instead of it), stands beside the first one.
    /// </summary>
    /// <param name="statement">What the notes are at.</param>
    [Theory]
    [InlineData("A -> B : x")]
    [InlineData("A -> A : x")]
    [InlineData("ref over A, B : x")]
    [InlineData("opt\nA -> B : x\nend")]
    public void PlantUmlSequenceLayout_TwoNotesAtOneSide_StandBesideEachOther(string statement)
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout(statement + "\nnote right : first\nnote right : second\nnote left : third\nnote left : fourth");

        // Assert
        var x = geometry.Items.OfType<PlacedNote>().ToDictionary(n => n.Note.Text, n => (Left: n.X + geometry.OffsetX, Right: n.X + n.Width + geometry.OffsetX));
        Assert.InRange(x["fourth"].Left, 10, x["fourth"].Right);
        Assert.InRange(x["third"].Left, x["fourth"].Right, double.MaxValue);
        Assert.InRange(x["first"].Left, x["third"].Right, double.MaxValue);
        Assert.InRange(x["second"].Left, x["first"].Right, double.MaxValue);
        Assert.InRange(geometry.Width, x["second"].Right, double.MaxValue);
    }

    /// <summary>
    ///     Validates how the lines of a text are aligned: those of a centered message on their middle, and those of a hexagon
    ///     or a rectangle on the right where <c>\\r</c> ends them, which a sheet does not do.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_LinesOfMessagesAndNotes_AreAlignedAsInPlantUml()
    {
        // Act
        var messages = SequenceTestHelpers.Draw(
            "skinparam sequenceMessageAlign center\nA -> B : a long first line\\nxx\nB -> A : a very very long message that makes it wide");
        var notes = SequenceTestHelpers.Draw(
            "A -> B : x\nrnote over A, B : a long first line\\rxx\\r\nhnote right of B : a long first line\\nxx\\r\nnote right of B : a long first line\\nxx\\r");

        // Assert
        AssertX(messages, "message-text", 119.648, 155.058);
        AssertX(notes, "note-text", 19, 89.821, 94.579, 165.4, 88.579, 88.579);

        static void AssertX(Scene scene, string role, params double[] expected) =>
            Assert.Equal(expected, SequenceTestHelpers.Texts(scene, role).Where(t => t.Text is "a long first line" or "xx").Select(t => t.X), (a, b) => Math.Abs(a - b) < 0.05);
    }

    /// <summary>
    ///     Validates what a reference and the line of a note draw: a frame with a tab that has the color of the reference,
    ///     the text in the middle below the tab, and a dotted line from the message to the note.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_ReferenceAndNoteLine_AreDrawn()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("skinparam sequenceReferenceBackgroundColor #ffffe0\nA -> B : x\nnote top : y\nref#Gold over A, B [[http://x.org]] : two\\nlines");

        // Assert
        var frame = Assert.Single(scene.Items.OfType<ScenePath>(), p => p.Role == "reference");
        var tab = Assert.Single(scene.Items.OfType<ScenePath>(), p => p.Role == "reference-header");
        Assert.Equal((new Rgba32(255, 255, 224, 255), 1.5), (frame.Fill!.Value, frame.Stroke!.Width));
        Assert.Equal((new Rgba32(255, 215, 0, 255), 2.0), (tab.Fill!.Value, tab.Stroke!.Width));
        Assert.Equal(["ref", "two", "lines"], SequenceTestHelpers.Texts(scene, "reference-text").Select(t => t.Text));
        Assert.Equal([2.0, 2.0], Assert.Single(scene.Items.OfType<ScenePath>(), p => p.Role == "note-line").Stroke!.Dash!);
    }

    /// <summary>
    ///     Validates what a note at the statement before it reads: its side, its shape and its end, for a message, a loop, a
    ///     message from the border, a reference and the end of a group. The shape of one above or below, and at a loop, is
    ///     always the sheet; at a message from the border every note stands where the arrow is not.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_NotesAtStatements_ReadSideShapeAndEnd()
    {
        // Act
        var model = SequenceTestHelpers.Parse(string.Join('\n',
            "A -> B : x",
            "hnote left #gold : one",
            "rnote right",
            "end hnote",
            "two",
            "end note",
            "hnote top <<st>> [[http://x.org]] : three",
            "note bottom #red",
            "end hnote",
            "endnote",
            "[-> A",
            "rnote bottom : four",
            "ref over A : r",
            "note right : five",
            "opt",
            "end",
            "note left : six"));

        // Assert
        Assert.Equal(
            [
                ("Left", "Hexagon", "one"), ("Right", "Box", "end hnote\ntwo"), ("Top", "Note", "three"), ("Bottom", "Note", "end hnote"),
                ("Right", "Box", "four"), ("Right", "Note", "five"), ("Left", "Note", "six"),
            ],
            model.Events.OfType<SequenceNote>().Select(n => (n.Position.ToString(), n.Shape.ToString(), n.Text)));
        Assert.All(model.Events.OfType<SequenceNote>(), n => Assert.True(n.OnMessage));
        Assert.Equal(new Rgba32(255, 215, 0, 255), model.Events.OfType<SequenceNote>().First().Colors!.Back);
    }

    /// <summary>
    ///     Validates the forms of a reference: on one line, up to each of its ends, with a color, an address (which draws
    ///     nothing), quoted names, and participants that nothing else names.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_References_ReadParticipantsColorAndText()
    {
        // Act
        var model = SequenceTestHelpers.Parse(string.Join('\n',
            "participant A",
            "ref over B, A : one",
            "ref#Gold over A",
            "",
            "two",
            "  lines",
            "end ref",
            "ref over \"A long name\",C [[http://x.org]] : three",
            "REF OVER A",
            "end reference",
            "endref",
            "ref over A",
            "four",
            "end"));

        // Assert
        var references = model.Events.OfType<SequenceReference>().ToList();
        Assert.Equal(["A", "B", "A long name", "C"], model.Participants.Select(p => p.Code));
        Assert.Equal([(0, 1, "one"), (0, 0, "\ntwo\n  lines"), (2, 3, "three"), (0, 0, "end reference"), (0, 0, "four")], references.Select(r => (r.First, r.Last, r.Text)));
        Assert.Equal(new Rgba32(255, 215, 0, 255), references[1].Colors!.Back);
        Assert.All(references.Where((_, i) => i != 1), r => Assert.Null(r.Colors));
    }

    /// <summary>
    ///     Validates that the color before a text block is that of the participant or of the reference. (PlantUML drops it.)
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ColorsBeforeATextBlock_AreRead()
    {
        // Act
        var model = SequenceTestHelpers.Parse("participant A #red [\none\n]\nref over A [[http://x.org]] #Gold\ntwo\nend ref\nref#gold over A #FFD700\nthree\nend ref");

        // Assert
        Assert.Equal(new Rgba32(255, 0, 0, 255), model.Participants[0].Fill);
        Assert.Equal(
            [("two", new Rgba32(255, 215, 0, 255)), ("three", new Rgba32(255, 215, 0, 255))],
            model.Events.OfType<SequenceReference>().Select(r => (r.Text, r.Colors!.Back!.Value)));
    }

    /// <summary>
    ///     Validates the boxes in which nobody stands and that lose no title: one with a color alone, one with a box inside
    ///     it that has participants, and one whose participants are hidden.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_EmptyBoxWithoutALostTitle_IsPassedOver()
    {
        // Act
        var model = SequenceTestHelpers.Parse("box #gold\nend box\nbox \" \"\nend box\nbox \"outer\"\nbox \"inner\"\nparticipant A\nend box\nend box\nbox \"hidden\"\nparticipant B\nend box\nA -> A\nhide unlinked");

        // Assert
        Assert.Equal(["outer", "inner"], model.Boxes.Select(b => b.Title));
    }

    /// <summary>
    ///     Validates the titles, the colors and the nesting of boxes: only a title in quotes that nothing but a stereotype
    ///     and a color follows loses its quotes.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_BoxesInBoxes_ReadTitleColorAndParent()
    {
        // Act
        var model = SequenceTestHelpers.Parse(string.Join('\n',
            "box \"one\" <<st>> #Gold",
            "participant A",
            "box \"a\" \"b\"",
            "participant B",
            "box",
            "participant C",
            "endbox",
            "end box",
            "participant D",
            "box #Gold",
            "end box",
            "end box",
            "box two <<st>>",
            "participant E",
            "end box"));

        // Assert
        Assert.Equal(
            [("one", 0, 3, 0, null), ("\"a\" \"b\"", 1, 2, 1, "one"), (null, 2, 2, 2, "\"a\" \"b\""), ("two <<st>>", 4, 4, 0, null)],
            model.Boxes.Select(b => (b.Title, b.First, b.Last, b.Depth, b.Parent?.Title)));
        Assert.Equal(new Rgba32(255, 215, 0, 255), model.Boxes[0].Fill);
    }

    /// <summary>
    ///     Validates the text blocks of participants: the lines up to the one that ends with a bracket, for a new
    ///     participant and for one that exists with the same text (which moves to the last place, as with any declaration).
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ParticipantWithTextBlock_ReadsTheLines()
    {
        // Act
        var model = SequenceTestHelpers.Parse("participant A order 2 [\n=Title\n----\ntext [1] here\n]\nparticipant B\nparticipant C[\nx\n  ]\nparticipant B [\nB\n]");

        // Assert
        Assert.Equal([("C", "x"), ("B", "B"), ("A", "=Title\n----\ntext [1] here")], model.Participants.Select(p => (p.Code, p.Display)));
    }

    /// <summary>
    ///     Validates that <c>hide unlinked</c> leaves out the participants that nothing names, in every form of the
    ///     statement, and that a later <c>show unlinked</c> brings them back.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_HideUnlinked_LeavesOutParticipants()
    {
        // Arrange
        const string Body = "participant A\nparticipant B\nparticipant C\nparticipant D\nparticipant E\nB -> D\nref over E, B : x\n";

        // Act
        var hidden = SequenceTestHelpers.Parse(Body + "hide unlinked");
        var hiddenToo = SequenceTestHelpers.Parse("HIDE @unlinked\n" + Body);
        var shown = SequenceTestHelpers.Parse("hide unlinked\n" + Body + "show unlinked");

        // Assert
        Assert.Equal(["B", "D", "E"], hidden.Participants.Select(p => p.Code));
        Assert.Equal((0, 2), hidden.Events.OfType<SequenceReference>().Select(r => (r.First, r.Last)).Single());
        Assert.Equal((0, 1), hidden.Events.OfType<SequenceMessage>().Select(m => (m.From, m.To)).Single());
        Assert.Equal(["B", "D", "E"], hiddenToo.Participants.Select(p => p.Code));
        Assert.Equal(5, shown.Participants.Count);
    }

    /// <summary>
    ///     Validates that the words of these statements stay names and words of messages, in every case and with the Turkish
    ///     letters and line ends of Windows.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("across")]
    [InlineData("bottom")]
    [InlineData("box")]
    [InlineData("endref")]
    [InlineData("over")]
    [InlineData("ref")]
    [InlineData("right")]
    [InlineData("top")]
    [InlineData("unlinked")]
    public void PlantUmlSequenceParser_WordsOfNotesReferencesAndBoxes_StayNames(string word)
    {
        // Arrange
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            foreach (var name in new[] { word, word.ToUpperInvariant() })
            {
                // Act
                var model = SequenceTestHelpers.Parse(
                    $"{name} -> B : {name}\r\nB -> {name} : ref over A\r\nREF OVER {name}, B : {name}\r\nNOTE LEFT OF {name} : {name}\r\nnote over B\r\n{name}\r\nEND NOTE\r\n"
                    + $"{name} -> B\r\nNOTE RIGHT : {name}\r\nBOX {name}\r\nPARTICIPANT Z\r\nEND BOX\r\nHIDE UNLINKED\r\nB -> Z");

                // Assert
                Assert.Equal([name, "B", "Z"], model.Participants.Select(p => p.Code));
                Assert.Equal([name, "ref over A", string.Empty, string.Empty], model.Events.OfType<SequenceMessage>().Select(m => m.Label));
                Assert.Equal([name, name, name], model.Events.OfType<SequenceNote>().Select(n => n.Text));
                Assert.Equal(name, model.Events.OfType<SequenceReference>().Single().Text);
                Assert.Equal(name, model.Boxes.Single().Title);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates that what cannot be drawn is refused at its place with its reason.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("  note top : x", 3, 3, "a note without a participant must follow a message")]
    [InlineData("ref over A : x\n note bottom : y", 4, 2, "only a message can have a note above or below it")]
    [InlineData("opt\nend\nnote top : y", 5, 1, "only a message can have a note above or below it")]
    [InlineData("alt\nA -> B\nelse\nnote left : y", 6, 1, "a note cannot stand at a new section of a group")]
    [InlineData("/ note left : y", 3, 3, "a note without a participant cannot stand beside the statement before it with '/'")]
    [InlineData("note over A : x\n/ note across : y", 4, 3, "a note across all participants cannot stand beside the statement before it")]
    [InlineData("note over A : x\n& / note right of B : y\n/ note", 5, 7, "a note needs a position: left, right, top, bottom, over, or across")]
    [InlineData("note middle : x", 3, 6, "a note needs a position: left, right, top, bottom, over, or across")]
    [InlineData("note over A,\nx\nend note", 3, 13, "'note over A,' needs a second participant")]
    [InlineData("note over A and B : x", 3, 13, "'and B : x' is not expected in a note")]
    [InlineData("A -> B\nnote left\nx\nend hnote", 4, 1, "the note is not closed")]
    [InlineData("ref", 3, 4, "a reference needs 'over' and its participants")]
    [InlineData("ref over", 3, 9, "a reference needs a participant here")]
    [InlineData("ref over A,", 3, 12, "a reference needs a participant here")]
    [InlineData("ref over A B : x", 3, 12, "'B : x' is not expected in a reference")]
    [InlineData("ref over A\nx", 3, 1, "the reference is not closed")]
    [InlineData("ref#nocolor over A : x", 3, 4, "'#nocolor' is not a color")]
    [InlineData("end ref", 3, 1, "'end ref' does not close anything")]
    [InlineData("box one\nparticipant B\nend box x", 5, 1, "'end box x' does not close anything")]
    [InlineData("box one\nparticipant B\nendbox x", 5, 1, "'endbox x' does not close anything")]
    [InlineData("box one\nparticipant B\nEndBox #red", 5, 1, "'EndBox #red' does not close anything")]
    [InlineData("box #gold title\nend box", 3, 11, "'title' is not expected after the color of a box")]
    [InlineData("box a\nbox b\nend box", 3, 1, "the box is not closed")]
    [InlineData("participant C [\nx", 3, 1, "the text block is not closed")]
    [InlineData("participant C [\ntext ]", 4, 1, "a text before the closing bracket is not drawn")]
    [InlineData("participant \"C\" [\nx\n]", 3, 13, "a participant with a text block needs a name without quotes")]
    [InlineData("hide linked", 3, 1, "'hide linked' is not drawn")]
    [InlineData("participant C [\n]", 3, 1, "the text block has no text")]
    [InlineData("participant C [\n' nothing\n]", 3, 1, "the text block has no text")]
    [InlineData("ref#gold over A #red\nx\nend ref", 3, 17, "a reference has one color")]
    [InlineData("box #gold\nend box\nbox \"one\"\nend box", 5, 1, "nobody stands in the box 'one', so its title is not drawn")]
    [InlineData("box one #gold\nend box", 3, 1, "nobody stands in the box 'one', so its title is not drawn")]
    [InlineData("box a\nbox b\nparticipant C\nend box\nbox c\nend box\nend box", 7, 1, "nobody stands in the box 'c', so its title is not drawn")]
    [InlineData("box \"one\"\nparticipant A\nend box\nparticipant A", 3, 1, "nobody stands in the box 'one', so its title is not drawn")]
    public void PlantUmlSequenceParser_InvalidNoteReferenceOrBox_IsRefusedAtItsPlace(string statements, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("participant A\n" + statements));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
        Assert.NotNull(ex.Hint);
    }
}
