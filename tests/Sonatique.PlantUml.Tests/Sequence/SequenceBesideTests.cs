using Sonatique.PlantUml.Sequence;

namespace Sonatique.PlantUml.Tests.Sequence;

/// <summary>
///     Tests of the rows and groups side by side (<c>&amp;</c>, <c>par2</c>). The numbers are those of PlantUML's own drawings.
/// </summary>
public class SequenceBesideTests
{
    /// <summary>Gets the rules: what each one says, the statements, the x of the life lines, the y of the arrows, the edges of the frames (left, top, right, bottom), and the end of the life lines.</summary>
    public static TheoryData<string, string, double[], double[], double[], double> Rules => new()
    {
        {
            "rows of different heights have their arrows on one line",
            "A -> B : a\n& C -> D : b\\nb\\nb\n& note over E : n\nA -> B : c",
            [21.669, 55.007, 88.731, 122.841, 156.565],
            [105.664, 146.191],
            [],
            164.191
        },
        {
            "a second note at one place stands below everything",
            "A -> B : a\n& note over C : x\n& note over C : y\\ny\nA -> B : c",
            [21.669, 55.007, 88.731],
            [72.961, 166.191],
            [],
            184.191
        },
        {
            "a message with a note forgets how far down the row before it goes",
            "A -> B : a\\na\\na\\na\n& C -> D : b\nnote right : n\nA -> B : c",
            [21.669, 55.007, 88.731, 122.841],
            [122.016, 158.367],
            [],
            176.367
        },
        {
            "groups side by side start together and the row ends with the longer one",
            "loop one\nA -> B : a\nend\n& opt two\nC -> D : b\\nb\\nb\nC -> D : c\nend\nA -> B : d",
            [29, 62.338, 171.317, 205.427],
            [105.313, 138.016, 168.367, 212.719],
            [13, 54.609, 143.317, 113.312, 155.317, 54.609, 277.793, 176.367],
            230.719
        },
        {
            "the sections of par2 stand below each other and its rows too",
            "A -> B : a\npar2 one\nA -> B : b\nelse two\nC -> D : c\\nc\nend\nA -> B : d",
            [29, 62.338, 96.062, 130.172],
            [72.961, 105.313, 171.852, 208.203],
            [13, 54.609, 146.172, 171.851],
            226.203
        },
        {
            "both replies stand on one row",
            "A -> B ++ : a\nA -> C ++ : b\nreturn c\n& return d",
            [21.669, 57.899, 91.623],
            [72.961, 103.313, 133.664],
            [],
            151.664
        },
        {
            "the row of the later participant is pushed past the end of the other one",
            "A -> B : a\n& B -> C : a longer text\n& note over D : note",
            [21.669, 55.007, 150.551, 184.662],
            [72.961],
            [],
            101.137
        },
        {
            "a frame beside a row is drawn as it was read before the columns moved",
            "participant A\nDora ->> A : two\n& break ab\nA --> A : cd lorem\nC <-] : in\nend",
            [176.187, 240.035, 284.263],
            [72.961, 105.313, 118.313, 148.664],
            [13, 54.609, 167.187, 156.664],
            180.664
        },
        {
            "a note at a message in such a frame widens its own side only",
            "participant B\nparticipant D\nparticipant E\nF -> A : two\n& loop again\nE ->> D : one\nnote right : a note on the right\nend\nB -> D : a longer text than that",
            [21.669, 171.422, 217.112, 377.912, 422.142],
            [72.961, 105.313, 155.664],
            [155.422, 54.609, 294.913, 119.312],
            173.664
        },
        {
            "the room of a note over two participants is the one before the columns moved",
            "group x\nnote over A, B : a note over both of them\nend\nA -> B : a message that is much longer than the note over them\nC -> C : c\n& note over A, B : a note over both",
            [40.669, 382.629, 419.298],
            [155.664, 186.016, 199.016],
            [13, 54.609, 410.298, 119.312],
            217.016
        },
        {
            "an empty group starts at the left edge",
            "A -> B : a\nnote left : a note on the left\nloop empty\nend\nA -> B : b",
            [137.853, 171.19],
            [72.961, 155.664],
            [126.184, 90.961, 269.343, 119.313],
            173.664
        },
        {
            "a delay without a text holds the frame around it",
            "break x\n...\nend\nA -> B : a longer text",
            [21.669, 117.213],
            [147.313],
            [53.441, 54.609, 177.575, 110.961],
            165.313
        },
        {
            "a note on the right of a loop does not push what is left of its group",
            "A <- A : a\nbreak x\nloop y\nG ->> G : text\nnote right : ab\nend\nend",
            [60, 94.114],
            [72.961, 85.961, 181.016, 194.016],
            [59.114, 97.961, 222.574, 216.016, 78.114, 130.313, 197.574, 202.016],
            240.016
        },
        {
            "the life lines end below the lowest thing that is drawn",
            "break x\nC ->> C : a text\ndestroy D\n& D -> C : b\nend",
            [29, 79],
            [105.313, 107.813, 118.313],
            [13, 54.609, 137.134, 126.312],
            154.313
        },
        {
            "the label of a section widens the frame and does not push the next participant",
            "participant A\nparticipant Bob\nopt efgh\nA -> A : x\nelse two consectetur efgh consectetur\nA -> A : x\nend\nA -> Bob : x",
            [29, 148.756],
            [105.313, 118.313, 168.5, 181.5, 225.852],
            [13, 54.609, 203.358, 189.5],
            243.852
        },
        {
            "a cross and a taller row beside the last one",
            "A -> B : a\\na\\na\\na\n& note over C : c",
            [21.669, 55.007, 88.731],
            [122.016],
            [],
            150.191
        }
    };

    /// <summary>
    ///     Validates where the rows and groups beside others stand.
    /// </summary>
    /// <param name="rule">What the case shows.</param>
    /// <param name="body">The statements.</param>
    /// <param name="lifelines">The x of the life lines.</param>
    /// <param name="arrows">The y of the arrows, and of both ends of the loops.</param>
    /// <param name="frames">The edges of the frames.</param>
    /// <param name="end">The y where the life lines end.</param>
    [Theory]
    [MemberData(nameof(Rules))]
    public void PlantUmlSequenceLayout_RowsSideBySide_StandWherePlantUmlHasThem(string rule, string body, double[] lifelines, double[] arrows, double[] frames, double end)
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout(body);

        // Assert
        var x = geometry.OffsetX;
        var rows = geometry.Items.OfType<PlacedMessage>().Select(m => m.ArrowY)
            .Concat(geometry.Items.OfType<PlacedSelf>().SelectMany(s => new[] { s.TopY, s.BottomY }));
        var groups = geometry.Items.OfType<PlacedGroup>().OrderBy(g => g.Y).ThenBy(g => g.X).SelectMany(g => new[] { g.X + x, g.Y, g.X + x + g.Width, g.Y + g.Height });
        AssertClose(lifelines, geometry.Participants.Select(p => p.PosC + x));
        AssertClose(arrows, rows.Select(y => Math.Round(y, 2)).Distinct().Order());
        AssertClose(frames, groups);
        AssertClose([end], [geometry.Participants[0].TailTop]);

        void AssertClose(double[] expected, IEnumerable<double> actual)
        {
            var values = actual.ToList();
            Assert.True(
                expected.Length == values.Count && expected.Zip(values).All(p => Math.Abs(p.First - p.Second) < 0.05),
                $"{rule}: expected {string.Join(' ', expected)}, found {string.Join(' ', values)}");
        }
    }

    /// <summary>
    ///     Validates that a row that would push the one before it, and be pushed by it, without end is refused (PlantUML
    ///     stops with an error there).
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_RowsThatPushEachOther_AreRefused()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Layout("A -> A : x\n& B -> A : y"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, 3, 3), (ex.Code, ex.Line, ex.Column));
        Assert.StartsWith("this cannot stand beside the row before it", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that two delays in groups side by side that overlap are refused (PlantUML stops with an error there),
    ///     and that two that start together are drawn.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_DelaysSideBySide_AreRefusedWhenTheyOverlap()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Layout("loop\nA -> B : x\n...\nend\n& loop\nC -> D : x\\ny\n...one...\nend"));
        var (_, together) = SequenceTestHelpers.Layout("loop\nA -> B : x\n...\nend\n& loop\nC -> D : x\n...one...\nend");

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, 8, 1, "a delay cannot start beside another one that has not ended"), (ex.Code, ex.Line, ex.Column, ex.Message));
        Assert.Single(together.Items.OfType<PlacedDelay>());
    }

    /// <summary>
    ///     Validates the bars of messages side by side: each starts at the first of these messages, also when the other one
    ///     creates the participant, and a loop at which no bar starts or ends does not end a bar.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_LifeChangesAtMessagesSideBySide_StartAtTheFirstOne()
    {
        // Act
        var (_, loop) = SequenceTestHelpers.Layout("C -> A ++ : efgh\n& D -> B : two\\namet amet\\nsit\n& critical\nA <- D ++ : three sit\nend\nA --> A : cd");
        var (_, message) = SequenceTestHelpers.Layout("C -> A ++ : efgh\n& D -> B : two\\namet amet\\nsit\n& critical\nA <- D ++ : three sit\nend\nA --> B : cd\nA -> A -- : cd");

        var (_, created) = SequenceTestHelpers.Layout("Bob -> A : dolor ab\ncreate A\n& G -> A : lorem three\nactivate A");

        // Assert
        Assert.Equal([(105.7, 180.7)], Bars(loop));
        Assert.Equal([(105.7, 211.0), (149.7, 180.0)], Bars(message));
        Assert.Equal([(73.0, 93.2)], Bars(created));

        static List<(double, double)> Bars(SequenceGeometry geometry) =>
            geometry.Activations.Select(a => (Math.Round(a.Y1, 1), Math.Round(a.Y2, 1))).ToList();
    }

    /// <summary>
    ///     Validates that the text of a border message moves by what its arrow is too long for the diagram, as in PlantUML,
    ///     and that the page has room for it.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_BorderMessageOutsideOfItsFrame_KeepsItsTextOnThePage()
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout("participant A\nDora ->> A : two\n& break ab\nA --> A : cd lorem\nC <-] : ipsum\nend");

        // Assert
        var message = geometry.Items.OfType<PlacedMessage>().Single(m => m.Message is SequenceBorderMessage);
        Assert.Equal(372.44, message.TextX + geometry.OffsetX, 1);
        Assert.Equal(407.1, geometry.Width, 1);
    }

    /// <summary>
    ///     Validates the fill of a section of <c>par2</c> when the frame ends above the next section: it ends with the frame.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_SectionThatEndsBelowItsFrame_IsFilledToTheFrame()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("par2\nA -> A : cd\nalso #pink\nA -> B : amet\nD <- A : sit\\nefgh\\ncd amet cd\\ncd\nalso\n& A ->> C : cd dolor\nend");

        // Assert
        var fill = Assert.Single(SequenceTestHelpers.Bounds(scene, "group-fill"));
        Assert.Equal((127.3, 236.1), (Math.Round(fill.Y, 1), Math.Round(fill.Y + fill.Height, 1)));
    }

    /// <summary>
    ///     Validates that a note that is cut by the frame around it is drawn over the frame, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_NoteThatStandsOutOfItsFrame_IsDrawnOverIt()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("loop\nA -> B : a\\na\\na\\na\n& note over C : b\n& note over C : b\nA -> B : a\nnote right : n\\nn\\nn\nend");

        // Assert
        var roles = scene.Items.Select(i => i.Role).ToList();
        Assert.True(SequenceTestHelpers.Bounds(scene, "note").Max(b => b.Bottom) > SequenceTestHelpers.Bounds(scene, "group").Single().Bottom + 20);
        Assert.True(roles.LastIndexOf("group") < roles.IndexOf("note"));
    }

    /// <summary>
    ///     Validates that a great many rows side by side (each is held apart from every other one) stop at the limit of the
    ///     layout work.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_ManyRowsSideBySide_StopAtTheWorkLimit()
    {
        // Arrange
        var body = "note over P : x\n" + string.Join('\n', Enumerable.Range(1, 1900).Select(i => $"& note over P{i} : x"));

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Layout(body));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, "the layout needs more than 50000000 units of work"), (ex.Code, ex.Message));
    }
}
