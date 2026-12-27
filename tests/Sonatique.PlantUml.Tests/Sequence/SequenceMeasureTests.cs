using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;

namespace Sonatique.PlantUml.Tests.Sequence;

/// <summary>
///     Tests of the arrows between the rows of two messages (<c>{start} &lt;-&gt; {end} : 10 s</c>). The numbers are those of
///     PlantUML's own drawings.
/// </summary>
public class SequenceMeasureTests
{
    /// <summary>Gets the rules: what each one says, the statements, the x and both ends of every arrow, the end of the life lines, and the width of the page.</summary>
    public static TheoryData<string, string, double[], double, double> Rules => new()
    {
        {
            "it goes from line to line in the middle of both messages",
            "{s} A -> B : a\n{e} B -> C : b\n{s} <-> {e} : 10 s",
            [55.103, 74.961, 101.313],
            121.313,
            111
        },
        {
            "between two messages on one row it has no length",
            "{s} A -> B : a\n& {e} B -> C : b\\nb\n{s} <-> {e}",
            [55.103, 91.313, 87.313],
            111.313,
            111
        },
        {
            "it may stand before the messages, and the first message with a name has it",
            "{s} <-> {e} : x\nloop\n{e} A -> A : a loop\nend\n{s} B -> C : b\n{s} C -> A : c",
            [90.648, 109.813, 160.664],
            211.016,
            167
        },
        {
            "a note at a message counts with it",
            "{s} A -> B : a\nnote left : a note\n{e} A -> B : b\nnote right : another note\n{s} <-> {s} : x\n{e} <-> {e} : y\n{s} <-> {e} : z",
            [60.241, 74.961, 70.961, 145.815, 111.313, 107.313, 103.028, 74.961, 107.313],
            133.313,
            225
        },
        {
            "a message from the left border counts with its text only",
            "{s} [-> B : a\nA -> B : b\n{e} A ->] : c\n{f} ?-> A : d\n{s} <-> {e} : x\n{f} <-> {s} : y",
            [57.716, 74.961, 131.664, 42.284, 74.961, 162.016],
            182.016,
            116
        },
        {
            "the page has room for a wide text",
            "{s} A -> B : a\n{e} A -> B : b\n{s} <-> {e} : a text that is much wider than the diagram",
            [38.338, 74.961, 101.313],
            121.313,
            284
        },
        {
            "a text that starts above the life lines makes them longer",
            "{s} A -> B : a\n{e} A -> B : b\n{s} <-> {e} : 1\\n2\\n3\\n4\\n5\\n6\\n7",
            [38.338, 74.961, 101.313],
            167.07,
            77
        },
        {
            "a tree at the end of a text counts to its last line",
            "{s} A -> B : a\n{e} A -> B : b\n{s} <-> {e} : 1\\n2\\n3\\n4\\n|_ 5\\n|_ 6",
            [38.338, 74.961, 101.313],
            152.719,
            77
        },
        {
            "an icon at the end of a text counts to its own bottom",
            "{s} A -> B : a\n{e} A -> B : b\n{s} <-> {e} : 1\\n2\\n3\\n4\\n<&heart*3>",
            [38.338, 74.961, 101.313],
            145.372,
            77
        },
        {
            "an icon in the first line counts from its own top",
            "{s} A -> B : a\n{e} A -> B : b\n{s} <-> {e} : <&heart*3>\\n2\\n3\\n4\\n5\\n6\\n7",
            [38.338, 74.961, 101.313],
            175.362,
            77
        },
    };

    /// <summary>
    ///     Validates where the arrows stand, and the room they take.
    /// </summary>
    /// <param name="rule">What the case shows.</param>
    /// <param name="body">The statements.</param>
    /// <param name="arrows">The x, the upper tip and the lower tip of every arrow.</param>
    /// <param name="end">The y where the life lines end.</param>
    /// <param name="width">The width of the page.</param>
    [Theory]
    [MemberData(nameof(Rules))]
    public void PlantUmlSequenceLayout_Measure_StandsWherePlantUmlHasIt(string rule, string body, double[] arrows, double end, double width)
    {
        // Act
        var (_, geometry) = SequenceTestHelpers.Layout(body);

        // Assert
        var found = geometry.Items.OfType<PlacedMeasure>().SelectMany(m => new[] { m.X + geometry.OffsetX, m.Y1, m.Y2 }).Append(geometry.Participants[0].TailTop).ToList();
        Assert.True(
            found.Count == arrows.Length + 1 && arrows.Append(end).Zip(found).All(p => Math.Abs(p.First - p.Second) < 0.05),
            string.Create(CultureInfo.InvariantCulture, $"{rule}: found {string.Join(' ', found)}"));
        Assert.InRange(geometry.Width, width - 1.5, width + 0.5);
    }

    /// <summary>
    ///     Validates that the arrow has two filled heads in the color of the arrows, and its text beside it.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Measure_HasTwoHeadsAndItsText()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("skinparam ArrowColor red\n{s} A -[#blue]-> B\n{e} A -> B\n{s} <-> {e} : **ten** s");

        // Assert
        var heads = SequenceTestHelpers.Bounds(scene, "message-head").TakeLast(2).Select(b => (Math.Round(b.Width, 1), Math.Round(b.Height, 1)));
        Assert.Equal([(8, 10), (8, 10)], heads);
        var line = scene.Items.OfType<ScenePath>().Last(p => p.Role == "message").Stroke!;
        Assert.Equal((255, 0, 0, true), (line.Color.R, line.Color.G, line.Color.B, line.Dash is null));
        Assert.Equal("ten s", string.Concat(SequenceTestHelpers.Texts(scene, "message-text").SelectMany(t => t.Runs).Select(r => r.Text)));
    }

    /// <summary>
    ///     Validates how the names and the statement are written, with Windows line ends and in the Turkish culture too.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Measure_FindsTheMessagesByTheirNames()
    {
        // Arrange
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            // Act
            var model = SequenceTestHelpers.Parse("{i}<->{İ_1}: two : words \r\n{i} A -> B ++ : x\r\nnote left : n\r\n&{I}   [-> A\r\n& {İ_1} A -> B & C\r\n{I} <-> {I} :\r\n{İ_1}  <->  {i}");

            // Assert
            Assert.Equal(
                [(0, 4, "two : words"), (3, 3, ""), (4, 0, "")],
                model.Events.OfType<SequenceMeasure>().Select(m => (m.FromEvent, m.ToEvent, m.Text)));
            Assert.Equal([(typeof(SequenceMessage), false), (typeof(SequenceBorderMessage), true), (typeof(SequenceMessage), true)], new[] { 0, 3, 4 }.Select(i => (model.Events[i].GetType(), model.Events[i].WithPrevious)));
            Assert.All(model.Events.TakeLast(3), e => Assert.IsType<SequenceMeasure>(e));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates that a word in braces before an arrow without a sender is the name of the message, and that the same word
    ///     in quotes is a participant, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_WordInBracesBeforeAnArrow_IsTheNameOfTheMessage()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> B : a\n{s} -> B : z\n\"{s}\" -> B : y\n{s} <-> {s}");

        // Assert
        Assert.Equal(["A", "B", "{s}"], model.Participants.Select(p => p.Code));
        Assert.Equal((1, 1), model.Events.OfType<SequenceMeasure>().Select(m => (m.FromEvent, m.ToEvent)).Single());
    }

    /// <summary>
    ///     Validates that a name without a message, and a name or an arrow at the wrong place, is refused where it stands.
    /// </summary>
    /// <param name="statement">The statement after the messages.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The start of the reason.</param>
    [Theory]
    [InlineData("{s} <-> {none} : x", 9, "no message has the name '{none}'")]
    [InlineData("{S} <-> {s}", 1, "no message has the name '{S}'")]
    [InlineData("& {s} <-> {s}", 1, "'& {s} <-> {s}' cannot stand beside the statement before it")]
    [InlineData("{s} <-> {s} x", 1, "a message needs a sender")]
    [InlineData("{ s } <-> {s}", 1, "a message needs a sender")]
    [InlineData("{e} return x", 1, "'{e} return x' is not a statement of a sequence diagram")]
    [InlineData("{e} note over A : x", 1, "'{e} note over A : x' is not a statement of a sequence diagram")]
    [InlineData("{e} & A -> B", 1, "a message needs a sender")]
    [InlineData("{e}A -> B", 1, "a message needs a sender")]
    public void PlantUmlSequenceParser_NameAtTheWrongPlace_IsRefused(string statement, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("{s} A -> B ++ : a\n" + statement));

        // Assert
        Assert.Equal((3, column), (ex.Line, ex.Column));
        Assert.StartsWith(reason, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a text with so many lines that it starts above the diagram is refused.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceLayout_MeasureWithATextAboveTheDiagram_IsRefused()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Layout("{s} A -> B : a\n{e} A -> B : b\n{s} <-> {e} : " + string.Join("\\n", Enumerable.Range(1, 14))));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, 4, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("the text of this arrow is so high that it starts above the diagram", ex.Message);
    }

    /// <summary>
    ///     Validates that the arrows count with the messages, and that their texts have the limit of every text.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Measures_HaveTheLimitsOfMessages()
    {
        // Arrange
        const string Body = "{s} A -> B : a\n{s} <-> {s} : 12345\n{s} <-> {s}";

        // Act
        var arrows = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse(Body, new PlantUmlLimits { MaxEdges = 2 }));
        var label = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse(Body, new PlantUmlLimits { MaxLabelLength = 4 }));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 4), (arrows.Code, arrows.Line));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 3), (label.Code, label.Line));
    }
}
