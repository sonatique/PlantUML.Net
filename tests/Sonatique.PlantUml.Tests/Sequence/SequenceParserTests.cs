using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Sequence;

/// <summary>
///     Unit tests for the <c>SequenceParser</c> unit: the statements of a sequence diagram, their errors, the refusal
///     of what is not drawn, and their limits.
/// </summary>
public class SequenceParserTests
{
    /// <summary>
    ///     Validates the participant declarations: the eight kinds, aliases both ways, quoted names, colors and order.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Declarations_ReadKindsAliasesColorsAndOrder()
    {
        // Arrange
        const string body = "actor User\nboundary B\ncontrol C\nentity E\ndatabase D\ncollections Q\nqueue J\n" +
                            "participant \"Long Name\" as L #FFEECC\nparticipant S as \"Short\"\nparticipant First order -1\n";

        // Act
        var model = SequenceTestHelpers.Parse(body);

        // Assert
        Assert.Equal("First", model.Participants[0].Code);
        Assert.Equal(
            [ParticipantKind.Participant, ParticipantKind.Actor, ParticipantKind.Boundary, ParticipantKind.Control, ParticipantKind.Entity, ParticipantKind.Database, ParticipantKind.Collections, ParticipantKind.Queue],
            model.Participants.Take(8).Select(p => p.Kind));
        var aliased = model.Participants.Single(p => p.Code == "L");
        Assert.Equal("Long Name", aliased.Display);
        Assert.Equal(new Rgba32(0xFF, 0xEE, 0xCC, 255), aliased.Fill);
        Assert.Equal("Short", model.Participants.Single(p => p.Code == "S").Display);
        Assert.Equal(-1, model.Participants[0].Order);
    }

    /// <summary>
    ///     Validates that a declaration of a participant that exists moves it to the last place, as in PlantUML, when it
    ///     says nothing or the same of its look and its order. The word <c>participant</c> says nothing of its shape.
    /// </summary>
    /// <param name="first">The first declaration or use.</param>
    /// <param name="again">The declaration after it.</param>
    /// <param name="display">The text of the participant.</param>
    /// <param name="kind">The shape of the participant.</param>
    [Theory]
    [InlineData("A -> B : hi", "participant A", "A", "Participant")]
    [InlineData("A -> B : hi", "participant \"A\" order 0", "A", "Participant")]
    [InlineData("A -> B : hi", "participant A as A", "A", "Participant")]
    [InlineData("actor \"One\" as A <<x>> <<(S,red) y>> [[http://a.b]] #red", "participant A", "One", "Actor")]
    [InlineData("actor \"One\" as A <<x>> <<(S,red) y>> order 1 [[http://a.b]] #red", "actor A as \"One\" <<x>> <<(S,red) y>> order 1 [[http://a.b]] #FF0000", "One", "Actor")]
    [InlineData("participant A #red [\none\n]", "participant A #red [\none\n]", "one", "Participant")]
    [InlineData("participant A [\none\n]", "participant \"one\" as A", "one", "Participant")]
    [InlineData("\"One\" as A -> B : hi", "\"One\" as A -> B : hi\nparticipant A", "One", "Participant")]
    public void PlantUmlSequenceParser_ParticipantDeclaredAgain_OnlyMoves(string first, string again, string display, string kind)
    {
        // Act
        var model = SequenceTestHelpers.Parse($"{first}\nA -> B : x\n{again}");

        // Assert
        Assert.Equal([("B", "B", "Participant"), ("A", display, kind)], model.Participants.Select(p => (p.Code, p.Display, p.Kind.ToString())));
        Assert.Equal(SequenceTestHelpers.Parse(first).Participants[0].Fill, model.Participants[1].Fill);
    }

    /// <summary>
    ///     Validates that a statement that would change a participant that exists is refused at the part that is new in it,
    ///     which PlantUML drops.
    /// </summary>
    /// <param name="again">The statement after the first use of A in line 2 and the declaration of C in line 3.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The end of the reason.</param>
    [Theory]
    [InlineData("participant \"Long\" as A", 4, 13, "'A' is in use since line 2, so its text cannot change")]
    [InlineData("participant A as \"Long\"", 4, 18, "'A' is in use since line 2, so its text cannot change")]
    [InlineData("participant Long as A", 4, 13, "'A' is in use since line 2, so its text cannot change")]
    [InlineData("participant A [\n  text\n]", 5, 3, "'A' is in use since line 2, so its text cannot change")]
    [InlineData("\"Long\" as A -> B : x", 4, 1, "'A' is in use since line 2, so its text cannot change")]
    [InlineData("A -> B as \"Long\" : x", 4, 11, "'B' is in use since line 2, so its text cannot change")]
    [InlineData("& A <- \"Long\" as B : x", 4, 8, "'B' is in use since line 2, so its text cannot change")]
    [InlineData("actor A", 4, 1, "'A' is in use since line 2, so its kind cannot change")]
    [InlineData("database C", 4, 1, "'C' is declared in line 3, so its kind cannot change")]
    [InlineData("participant A  <<x>>", 4, 16, "'A' is in use since line 2, so its stereotype cannot change")]
    [InlineData("actor C <<x>> <<y>>", 4, 9, "'C' is declared in line 3, so its stereotype cannot change")]
    [InlineData("actor C <<(S,red) x>>", 4, 9, "'C' is declared in line 3, so its stereotype cannot change")]
    [InlineData("participant A order -5", 4, 15, "'A' is in use since line 2, so its order cannot change")]
    [InlineData("actor C order 3", 4, 9, "'C' is declared in line 3, so its order cannot change")]
    [InlineData("participant A order 5 [\nA\n]", 4, 15, "'A' is in use since line 2, so its order cannot change")]
    [InlineData("participant A [[http://a.b]]", 4, 15, "'A' is in use since line 2, so its address cannot change")]
    [InlineData("actor C [[http://a.c]] #red", 4, 9, "'C' is declared in line 3, so its address cannot change")]
    [InlineData("participant A #red", 4, 15, "'A' is in use since line 2, so its color cannot change")]
    [InlineData("actor C order 2 #blue", 4, 17, "'C' is declared in line 3, so its color cannot change")]
    [InlineData("participant A #red [\nA\n]", 4, 15, "'A' is in use since line 2, so its color cannot change")]
    [InlineData("create C #blue", 4, 10, "'C' is declared in line 3, so its color cannot change")]
    [InlineData("B -> C **  #blue : m", 4, 12, "'C' is declared in line 3, so its color cannot change")]
    [InlineData("create participant A", 4, 1, "'A' is in use since line 2, so this creates nothing")]
    [InlineData("create actor C", 4, 1, "'C' is declared in line 3, so this creates nothing")]
    public void PlantUmlSequenceParser_ParticipantDeclaredAgainWithAnotherLook_IsRefused(string again, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse($"A -> B : hi\nactor C <<x>> order 2 [[http://a.b]] #red\n{again}\nA -> B"));

        // Assert
        Assert.Equal((line, column), (ex.Line, ex.Column));
        Assert.EndsWith(reason, ex.Message);
    }

    /// <summary>
    ///     Validates that a participant without a color takes the one of its creation (PlantUML loses it), and keeps its
    ///     place, its text, its kind and its box.
    /// </summary>
    /// <param name="before">The statements that make the participant C.</param>
    [Theory]
    [InlineData("participant C\nparticipant D")]
    [InlineData("actor C")]
    [InlineData("participant \"Long C\" as C")]
    [InlineData("box one #blue\nparticipant C\nend box")]
    [InlineData("create C")]
    [InlineData("A -> C\nD -> A")]
    public void PlantUmlSequenceParser_CreatedParticipantWithoutAColor_TakesTheOneOfItsCreation(string before)
    {
        foreach (var creation in new[] { "A -> C **{0}", "create C{0}\nA -> C" })
        {
            // Act
            var plain = SequenceTestHelpers.Parse(before + "\n" + creation.Replace("{0}", string.Empty, StringComparison.Ordinal));
            var colored = SequenceTestHelpers.Parse(before + "\n" + creation.Replace("{0}", " #gold", StringComparison.Ordinal));

            // Assert
            Assert.Equal(plain.Participants.Select(p => p.Code == "C" ? p with { Fill = new Rgba32(0xFF, 0xD7, 0, 255) } : p), colored.Participants);
            Assert.Equal(plain.Boxes.Count, colored.Boxes.Count);
            Assert.Equal(plain.Events.OfType<SequenceMessage>().Select(m => m.Creates), colored.Events.OfType<SequenceMessage>().Select(m => m.Creates));
        }
    }

    /// <summary>
    ///     Validates that the color of a participant that a message creates is one color, as after <c>create</c>, and that
    ///     the color after another shorthand is still that of the activation.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ColorAfterAShorthand_BelongsToWhatItMakes()
    {
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> C ** #red;line:blue"));
        var model = SequenceTestHelpers.Parse("A -> C ++ #red;line:blue");

        Assert.Equal(("'#red;line:blue' is not a color", 2, 11), (ex.Message, ex.Line, ex.Column));
        Assert.Null(model.Participants[1].Fill);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), model.Events.OfType<SequenceLifeEvent>().Single().Change.Fill);
    }

    /// <summary>
    ///     Validates that a second color or a second order in one declaration is refused where it stands.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="column">The column of the second one.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("participant C #red #blue", 20, "the participant has a color already")]
    [InlineData("participant C #red-#blue", 20, "the participant has a color already")]
    [InlineData("participant C #red #blue [\nC\n]", 20, "the participant has a color already")]
    [InlineData("actor C #red [[http://a.b]] #blue", 29, "the participant has a color already")]
    [InlineData("create C #red #blue", 15, "the participant has a color already")]
    [InlineData("create actor C #red #blue", 21, "the participant has a color already")]
    [InlineData("participant C order 1 order 2", 23, "the participant has an order already")]
    [InlineData("participant C order 0 #red order 0", 28, "the participant has an order already")]
    public void PlantUmlSequenceParser_TwoColorsOrOrders_AreRefusedAtTheSecond(string declaration, int column, string reason)
    {
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse($"A -> B\n{declaration}\nA -> C"));

        Assert.Equal((reason, 3, column), (ex.Message, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a participant with a gradient has its first color, as the elements of the other diagrams.
    /// </summary>
    /// <param name="color">The gradient.</param>
    [Theory]
    [InlineData("#red-blue")]
    [InlineData("#red|blue")]
    [InlineData("#red/blue")]
    [InlineData("#red\\blue")]
    public void PlantUmlSequenceParser_Gradient_IsReadAsItsFirstColor(string color)
    {
        var model = SequenceTestHelpers.Parse($"participant A {color}\ncreate B {color}\nA -> B");

        Assert.All(model.Participants, p => Assert.Equal(new Rgba32(0xFF, 0, 0, 255), p.Fill));
    }

    /// <summary>
    ///     Validates the arrows: bodies, heads, halves, crosses, circles, colors, and both directions.
    /// </summary>
    /// <param name="arrow">The arrow text.</param>
    /// <param name="dotted">The expected body.</param>
    /// <param name="fromHead">The expected head at the sender.</param>
    /// <param name="toHead">The expected head at the receiver.</param>
    /// <param name="reversed">Whether the right participant sends.</param>
    [Theory]
    [InlineData("->", false, "None", "Filled", false)]
    [InlineData("-->", true, "None", "Filled", false)]
    [InlineData("->>", false, "None", "Open", false)]
    [InlineData("-->>", true, "None", "Open", false)]
    [InlineData("->x", false, "None", "Cross", false)]
    [InlineData("-\\", false, "None", "HalfTop", false)]
    [InlineData("-/", false, "None", "HalfBottom", false)]
    [InlineData("<-", false, "None", "Filled", true)]
    [InlineData("<--", true, "None", "Filled", true)]
    [InlineData("<->", false, "Filled", "Filled", false)]
    [InlineData("-[#red]>", false, "None", "Filled", false)]
    [InlineData("-\\\\", false, "None", "OpenHalfTop", false)]
    [InlineData("--//", true, "None", "OpenHalfBottom", false)]
    [InlineData("/-", false, "None", "HalfTop", true)]
    [InlineData("\\\\-", false, "None", "OpenHalfBottom", true)]
    [InlineData("<<->>", false, "Open", "Open", false)]
    [InlineData("x-> ", false, "Cross", "Filled", false)]
    [InlineData("x<-", false, "None", "Cross", true)]
    [InlineData("--_>", true, "None", "Filled", false)]
    [InlineData("<_--", true, "None", "Filled", true)]
    [InlineData("X-> ", false, "Cross", "Filled", false)]
    [InlineData("->X ", false, "None", "Cross", false)]
    [InlineData("x[#red]->", false, "Cross", "Filled", false)]
    public void PlantUmlSequenceParser_Arrows_ReadBodyHeadsAndDirection(string arrow, bool dotted, string fromHead, string toHead, bool reversed)
    {
        // Act
        var model = SequenceTestHelpers.Parse($"participant A\nparticipant B\nA {arrow} B : m");

        // Assert
        var message = Assert.IsType<SequenceMessage>(model.Events.Single());
        Assert.Equal(dotted, message.Arrow.Dotted);
        Assert.Equal(Enum.Parse<ArrowHead>(fromHead), message.Arrow.FromHead);
        Assert.Equal(Enum.Parse<ArrowHead>(toHead), message.Arrow.ToHead);
        Assert.Equal(reversed ? 1 : 0, message.From);
        Assert.Equal("m", message.Label);
    }

    /// <summary>
    ///     Validates the circle decoration and the color of an arrow.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Arrows_CircleAndColor()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A ->o B\nA -[#0000FF]> B");

        // Assert
        var messages = model.Events.OfType<SequenceMessage>().ToList();
        Assert.True(messages[0].Arrow.ToCircle);
        Assert.Equal(string.Empty, messages[0].Label);
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), messages[1].Arrow.Color);
    }

    /// <summary>
    ///     Validates the activation shorthands and the activate, deactivate and destroy statements, and which of them
    ///     happen on the arrow of the message before them.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_LifeChanges_AttachToTheirMessage()
    {
        // Act
        var model = SequenceTestHelpers.Parse("activate A\nA -> B ++ : go\nB --> A -- : back\nactivate A\nA -> B !! : end\ndeactivate A");

        // Assert
        Assert.IsType<SequenceLifeEvent>(model.Events[0]);
        var changes = SequenceTestHelpers.ChangesAtMessages(model);
        Assert.Equal([new LifeChange(1, LifeAction.Activate, null)], changes[0]);
        Assert.Equal([new LifeChange(1, LifeAction.Deactivate, null), new LifeChange(0, LifeAction.Activate, null)], changes[1]);
        Assert.Equal([new LifeChange(1, LifeAction.Destroy, null), new LifeChange(0, LifeAction.Deactivate, null)], changes[2]);
    }

    /// <summary>
    ///     Validates that return replies to the sender of the innermost activating message with a dotted arrow and
    ///     ends the activation, and that a return with nothing to return to fails.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Return_RepliesAndDeactivates()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> B ++ : ask\nreturn answer");
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("participant A\nreturn x"));

        // Assert
        var reply = model.Events.OfType<SequenceMessage>().Last();
        Assert.Equal((1, 0), (reply.From, reply.To));
        Assert.True(reply.Arrow.Dotted);
        Assert.Equal("answer", reply.Label);
        Assert.Equal([new LifeChange(1, LifeAction.Deactivate, null)], SequenceTestHelpers.ChangesAtMessages(model)[1]);
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(3, ex.Line);
    }

    /// <summary>
    ///     Validates that the text of a return may start as a color: a color is a word with a text after it.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ReturnWithAColorAlone_HasItAsText()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> B\nreturn #123\nreturn ## x\nreturn #112233 x");

        // Assert
        Assert.Equal(
            [("#123", null), ("## x", null), ("x", new Rgba32(0x11, 0x22, 0x33, 255))],
            model.Events.OfType<SequenceMessage>().Skip(1).Select(m => (m.Label, m.Arrow.Color)));
    }

    /// <summary>
    ///     Validates that a bar closed after a delay is closed for a return, which goes to the sender before it.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ReturnAfterABarClosedAfterADelay_ClosesTheOneAround()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> B ++\nB -> C ++\n...\ndeactivate C\nreturn z");

        // Assert
        var reply = model.Events.OfType<SequenceMessage>().Last();
        Assert.Equal((1, 0), (reply.From, reply.To));
        Assert.Equal([false, true], model.Events.OfType<SequenceLifeEvent>().Skip(2).Select(l => l.AtMessage));
    }

    /// <summary>
    ///     Validates that a note beside a loop is a sheet, whatever its keyword says, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_NoteBesideALoop_IsASheet()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> A\nhnote right : x\nA -> B\nhnote right : y");

        // Assert
        Assert.Equal([NoteShape.Note, NoteShape.Hexagon], model.Events.OfType<SequenceNote>().Select(n => n.Shape));
    }

    /// <summary>
    ///     Validates the ways to create a participant: the message that creates it, its kind, its name, and its color.
    ///     A name alone comes before a kind, so a participant may be named <c>actor</c> or <c>create</c>.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="code">The code of the created participant.</param>
    /// <param name="display">Its text.</param>
    /// <param name="kind">Its kind.</param>
    /// <param name="filled">Whether it has a color of its own.</param>
    [Theory]
    [InlineData("create C\nA -> C : new", "C", "C", "Participant", false)]
    [InlineData("CREATE \"The C\"\nA -> \"The C\"", "The C", "The C", "Participant", false)]
    [InlineData("create C #red\nA -> C", "C", "C", "Participant", true)]
    [InlineData("create actor #red\nA -> actor", "actor", "actor", "Participant", true)]
    [InlineData("create C <<s>> #red\nA -> C", "C", "C", "Participant", true)]
    [InlineData("create C order 5 #red\nA -> C", "C", "C", "Participant", true)]
    [InlineData("participant C #red\ncreate C\nA -> C", "C", "C", "Participant", true)]
    [InlineData("participant C #red\ncreate C #FF0000\nA -> C", "C", "C", "Participant", true)]
    [InlineData("create C as \"The C\" #red\nA -> C", "C", "The C", "Participant", true)]
    [InlineData("create participant C\nA -> C", "C", "C", "Participant", false)]
    [InlineData("create Actor \"The C\" as C #red\nC <- A", "C", "The C", "Actor", true)]
    [InlineData("create database database\nA -> database", "database", "database", "Database", false)]
    [InlineData("create actor\nA -> actor", "actor", "actor", "Participant", false)]
    [InlineData("create create\nA -> create", "create", "create", "Participant", false)]
    [InlineData("A -> C ** : new", "C", "C", "Participant", false)]
    [InlineData("A -> C ** #red : new", "C", "C", "Participant", true)]
    [InlineData("A -> C **#red-blue", "C", "C", "Participant", true)]
    [InlineData("C <- A ** #red", "C", "C", "Participant", true)]
    [InlineData("A -> \"The C\" as C ** #red", "C", "The C", "Participant", true)]
    [InlineData("participant C #red\nA -> C ** #FF0000", "C", "C", "Participant", true)]
    [InlineData("actor C\nA ->> C **", "C", "C", "Actor", false)]
    public void PlantUmlSequenceParser_Create_NextMessageCreatesTheParticipant(string body, string code, string display, string kind, bool filled)
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> B\n" + body + "\nA -> B");

        // Assert
        var messages = model.Events.OfType<SequenceMessage>().ToList();
        Assert.Equal([false, true, false], messages.Select(m => m.Creates));
        var created = model.Participants[messages[1].To];
        Assert.Equal((code, display, kind, filled), (created.Code, created.Display, created.Kind.ToString(), created.Fill is not null));
        Assert.Equal(3, model.Participants.Count);
    }

    /// <summary>
    ///     Validates what creates nothing, as in PlantUML: a message from the border and one right after a delay draw no
    ///     head, and neither does a <c>create</c> without a message after it. A declaration of a participant that exists
    ///     moves it out of its box.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_CreateWithoutEffect_CreatesNothing()
    {
        // Act
        var moved = SequenceTestHelpers.Parse("box one\nparticipant A\nparticipant B\nend box\nparticipant A\nB -> A");
        var others = SequenceTestHelpers.Parse("A -> B\ncreate C\n[-> C\n...\nA -> D **\ncreate E");

        // Assert
        Assert.Equal(["B", "A"], moved.Participants.Select(p => p.Code));
        Assert.Equal((0, 0), (moved.Boxes[0].First, moved.Boxes[0].Last));
        Assert.Equal(["A", "B", "C", "D", "E"], others.Participants.Select(p => p.Code));
        Assert.All(moved.Events.Concat(others.Events).OfType<SequenceMessage>(), m => Assert.False(m.Creates));
    }

    /// <summary>
    ///     Validates the bars that a statement of its own opens and closes, with one or two colors. A word that starts
    ///     another statement is a participant there too, except for the groups and texts with a space after the word.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ShorthandsAlone_OpenAndCloseBars()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "B++ #gold\nB ++\nB--\nactivate B #red #blue\nnote++\nalt++\nTitle --\ncreate ++\nref--\nalso++\ntitle ++ #red\ngroup --\nB -- #red\nend\na++");

        // Assert
        var gold = new Rgba32(0xFF, 0xD7, 0, 255);
        var red = new Rgba32(0xFF, 0, 0, 255);
        Assert.Equal(["B", "note", "alt", "Title", "create", "ref", "also", "a"], model.Participants.Select(p => p.Code));
        Assert.Equal(
            [
                new LifeChange(0, LifeAction.Activate, gold), new(0, LifeAction.Activate, null), new(0, LifeAction.Deactivate, null),
                new(0, LifeAction.Activate, red), new(1, LifeAction.Activate, null), new(2, LifeAction.Activate, null),
                new(3, LifeAction.Deactivate, null), new(4, LifeAction.Activate, null), new(5, LifeAction.Deactivate, null),
                new(6, LifeAction.Activate, null), new(0, LifeAction.Deactivate, red), new(7, LifeAction.Activate, null),
            ],
            model.Events.OfType<SequenceLifeEvent>().Select(l => l.Change));
        Assert.Equal("++ #red", model.Title);
        Assert.Equal("--", model.Events.OfType<SequenceGroupStart>().Single().Keyword);
    }

    /// <summary>
    ///     Validates that <c>deactivate</c> alone closes the bar of the last message that opened one, and that
    ///     <c>autoactivate</c> opens a bar for every message and closes one for a dotted arrow without a shorthand.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_BarsWithoutAName_BelongToTheirMessages()
    {
        // Act
        var alone = SequenceTestHelpers.Parse("A -> B ++\nB -> C ++\ndeactivate\nDeactivate");
        var auto = SequenceTestHelpers.Parse(
            "autoactivate on\nA -> B #gold : one\nB --> A\nA ->x B\nA -> B !!\nA --> B ++\nAutoActivate OFF\nA -> B\nB --> A");

        // Assert
        Assert.Equal(
            [new LifeChange(1, LifeAction.Activate, null), new(2, LifeAction.Activate, null), new(2, LifeAction.Deactivate, null), new(1, LifeAction.Deactivate, null)],
            alone.Events.OfType<SequenceLifeEvent>().Select(l => l.Change));
        var changes = SequenceTestHelpers.ChangesAtMessages(auto).ConvertAll(c => c.ConvertAll(l => (l.Participant, l.Action)));
        Assert.Equal(
            [[(1, LifeAction.Activate)], [(1, LifeAction.Deactivate)], [], [(1, LifeAction.Destroy)], [(1, LifeAction.Activate)], [], []],
            changes);
    }

    /// <summary>
    ///     Validates that the new keywords in any case, with Windows line ends, and in a culture with other rules for the
    ///     case of an I give the same drawing.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_LifeKeywords_DoNotDependOnTheCulture()
    {
        // Arrange
        const string Source =
            "@startuml\n{0} i\nA -> i\n{1} i\n{2}\n{3} on\nA -> i\n{3} off\n{4} 1.1\nA -> i : x\n{4} inc\n{4} inc b\nA -> i : %autonumber%\n{5} i\n@enduml\n";
        string[] words = ["create", "activate", "deactivate", "autoactivate", "autonumber", "destroy"];
        var expected = PlantUmlDiagram.ToSvg(string.Format(CultureInfo.InvariantCulture, Source, words));
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            // Act
            var upper = string.Format(CultureInfo.InvariantCulture, Source, Array.ConvertAll(words, w => w.ToUpperInvariant()));
            var svg = PlantUmlDiagram.ToSvg(upper.Replace("inc", "INC", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal));

            // Assert
            Assert.Equal(expected, svg);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates the numbers with levels, <c>inc</c>, <c>resume</c> with a step and a format, and the number in a text.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Autonumber_HasLevelsAndGoesIntoTexts()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "A -> B : %autonumber%\nautonumber 1.1.1\nA -> B : is %autonumber%\nautonumber inc\nA -> B\nautonumber inc A\nA -> B\n" +
            "note right : after %autonumber%\nautonumber 7 \"<b>#0.\"\nA -> B : %autonumber%\nautonumber stop\nautonumber resume 3 \"(0)\"\nA -> B\nA -> B");

        // Assert
        var messages = model.Events.OfType<SequenceMessage>().ToList();
        Assert.Equal([null, "<b>1.1.1", "<b>1.2.1", "<b>2.1.1", "<b>7.", "(8)", "(11)"], messages.Select(m => m.Number));
        Assert.Equal(["", "is 1.1.1", "", "", "7.", "", ""], messages.Select(m => m.Label));
        Assert.Equal("after 2.1.1", model.Events.OfType<SequenceNote>().Single().Text);
    }

    /// <summary>
    ///     Validates autonumber: the default bold numbers, a start and a step, a format, stop and resume.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Autonumber_NumbersMessages()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "autonumber\nA -> B\nautonumber 10 5 \"<b>[000]\"\nA -> B\nA -> B\nautonumber stop\nA -> B\nautonumber resume\nA -> B");

        // Assert
        var numbers = model.Events.OfType<SequenceMessage>().Select(m => m.Number).ToList();
        Assert.Equal(["<b>1", "<b>[010]", "<b>[015]", null, "<b>[020]"], numbers);
    }

    /// <summary>
    ///     Validates the notes: positions, participants, on the row of a message, across, multi-line and shapes.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Notes_ReadPositionsShapesAndText()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "A -> B : m\nnote right : on the row\nnote left of A #Pink : left\nnote over A, B : both\n" +
            "hnote over B : hex\nrnote over A : box\nnote across : all\nnote over A\nline one\n\nline three\nend note");

        // Assert
        var notes = model.Events.OfType<SequenceNote>().ToList();
        Assert.True(notes[0].OnMessage);
        Assert.Equal(NotePosition.Right, notes[0].Position);
        Assert.Equal((NotePosition.Left, 0, 0, "left"), (notes[1].Position, notes[1].First, notes[1].Last, notes[1].Text));
        Assert.NotNull(notes[1].Colors);
        Assert.Equal((NotePosition.Over, 0, 1), (notes[2].Position, notes[2].First, notes[2].Last));
        Assert.Equal(NoteShape.Hexagon, notes[3].Shape);
        Assert.Equal(NoteShape.Box, notes[4].Shape);
        Assert.Equal((0, 1), (notes[5].First, notes[5].Last));
        Assert.Equal("line one\n\nline three", notes[6].Text);
    }

    /// <summary>
    ///     Validates that the look after a color (<c>#red;line:blue</c>) is read with its values, so that the text
    ///     after it is drawn as it is written.
    /// </summary>
    /// <param name="color">The color with its look.</param>
    [Theory]
    [InlineData("#red")]
    [InlineData("#red;line.dashed")]
    [InlineData("#red;line:blue")]
    [InlineData("#red;line:blue;line.bold;Text:green")]
    public void PlantUmlSequenceParser_LookAfterAColor_IsNotPartOfTheText(string color)
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            $"box \"one\" {color}\nparticipant A\nend box\nbox two {color}\nparticipant B\nend box\n" +
            $"A -> B ++ {color} : sent\nnote left of A {color} : x\nreturn {color} back");

        // Assert
        Assert.Equal(["one", "two "], model.Boxes.Select(b => b.Title));
        Assert.Equal(["sent", "back"], model.Events.OfType<SequenceMessage>().Select(m => m.Label));
        Assert.Equal("x", model.Events.OfType<SequenceNote>().Single().Text);
        var red = new Rgba32(255, 0, 0, 255);
        Assert.All(model.Boxes, b => Assert.Equal(red, b.Fill));
        Assert.Equal(red, model.Events.OfType<SequenceNote>().Single().Colors!.Back);
    }

    /// <summary>
    ///     Validates that a note with a look and no text on its line takes the lines up to its end as text: the colon
    ///     of <c>line:blue</c> starts no text.
    /// </summary>
    /// <param name="opener">The first line of the note.</param>
    /// <param name="closer">The last line of the note.</param>
    [Theory]
    [InlineData("note left of A #red;line:blue", "end note")]
    [InlineData("note over A #red;line:blue", "end note")]
    [InlineData("note over A, B #red;line:blue;line.dashed;Text:green", "endnote")]
    [InlineData("note across #yellow;back:red", "end note")]
    [InlineData("hnote over A #red;line:blue", "end hnote")]
    [InlineData("rnote right of B #red;line:blue", "end rnote")]
    public void PlantUmlSequenceParser_LookOfANoteOfSeveralLines_StartsNoText(string opener, string closer)
    {
        // Act
        var model = SequenceTestHelpers.Parse($"A -> B : x\n{opener}\nthe text\n{closer}\nB -> A : y");

        // Assert
        var note = Assert.Single(model.Events.OfType<SequenceNote>());
        Assert.Equal(("the text", new Rgba32(255, 0, 0, 255)), (note.Text, note.Colors!.Back!.Value));
        Assert.Equal(["x", "y"], model.Events.OfType<SequenceMessage>().Select(m => m.Label));
    }

    /// <summary>
    ///     Validates the groups: keywords, conditions, colors, group titles, else and end.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Groups_ReadKeywordsConditionsAndSections()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "alt #LightBlue success\nA -> B\nelse failure\nA -> B\nend\nloop\nA -> B\nend\ngroup Title [detail]\nA -> B\nend");

        // Assert
        var starts = model.Events.OfType<SequenceGroupStart>().ToList();
        Assert.Equal(("alt", "success"), (starts[0].Keyword, starts[0].Label));
        Assert.NotNull(starts[0].Fill);
        Assert.Equal(("loop", null), (starts[1].Keyword, starts[1].Label));
        Assert.Equal(("Title ", "detail"), (starts[2].Keyword, starts[2].Label));
        Assert.Equal("failure", model.Events.OfType<SequenceGroupElse>().Single().Label);
        Assert.Equal(3, model.Events.OfType<SequenceGroupEnd>().Count());
    }

    /// <summary>
    ///     Validates the colors of a group and of its sections: one word glued to the keyword is the color of the header, one
    ///     after it that of the frame, and anything else is text, as in PlantUML. The case, the line ends and the culture
    ///     change nothing.
    /// </summary>
    /// <param name="line">The first line of the group.</param>
    /// <param name="header">The expected color of the header, or null.</param>
    /// <param name="fill">The expected color of the frame, or null.</param>
    /// <param name="label">The expected condition, or null.</param>
    [Theory]
    [InlineData("loop#Red #Lime ok", "FF0000", "00FF00", "ok")]
    [InlineData("LOOP#Red ok", "FF0000", null, "ok")]
    [InlineData("loop#Red", "FF0000", null, null)]
    [InlineData("loop #Lime", null, "00FF00", null)]
    [InlineData("loop #Lime #Red ok", null, "00FF00", "#Red ok")]
    [InlineData("loop # ok", null, null, "# ok")]
    [InlineData("loop ## ok", null, null, "## ok")]
    [InlineData("loop #Red/Lime ok", null, null, "#Red/Lime ok")]
    [InlineData("loop #red;line:blue ok", null, null, "#red;line:blue ok")]
    public void PlantUmlSequenceParser_GroupColors_AreOneWord(string line, string? header, string? fill, string? label)
    {
        // Arrange
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            // Act
            var model = SequenceTestHelpers.Parse($"{line}\r\nA -> B\r\nALSO #LIME x\r\nA -> B\r\nelse\r\nend loop");

            // Assert
            var start = model.Events.OfType<SequenceGroupStart>().Single();
            Assert.Equal(("loop", label), (start.Keyword, start.Label));
            Assert.Equal((header, fill), (Hex(start.HeaderFill), Hex(start.Fill)));
            Assert.Equal([("x", "00FF00"), (null, null)], model.Events.OfType<SequenceGroupElse>().Select(e => (e.Label, Hex(e.Fill))));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        static string? Hex(Rgba32? color) => color is { } c ? $"{c.R:X2}{c.G:X2}{c.B:X2}" : null;
    }

    /// <summary>
    ///     Validates the text of a <c>group</c>: only brackets at its end hold a condition, and those of an address before
    ///     them stay in the title.
    /// </summary>
    /// <param name="text">The text after the keyword.</param>
    /// <param name="title">The expected title.</param>
    /// <param name="condition">The expected condition, or null.</param>
    [Theory]
    [InlineData("a [b] c", "a [b] c", null)]
    [InlineData("a [b [c] d]", "a ", "b [c] d")]
    [InlineData("a [b] [c]", "a ", "b] [c")]
    [InlineData("a [[http://a.b x]] c", "a [[http://a.b x]] c", null)]
    [InlineData("a [[http://a.b x]] c [d]", "a [[http://a.b x]] c ", "d")]
    [InlineData("a]] [b]", "a]] ", "b")]
    [InlineData("[b]", "", "b")]
    [InlineData("[]", "", "")]
    [InlineData("]", "]", null)]
    public void PlantUmlSequenceParser_GroupText_EndsWithItsCondition(string text, string title, string? condition)
    {
        // Act
        var model = SequenceTestHelpers.Parse($"group {text}\nA -> B\nend");

        // Assert
        var start = model.Events.OfType<SequenceGroupStart>().Single();
        Assert.Equal((title, condition), (start.Keyword, start.Label));
    }

    /// <summary>
    ///     Validates a partition: its whole text is the title, with brackets and a brace, and <c>end partition</c> closes it.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Partition_TakesTheWholeTextAsTitle()
    {
        // Act
        var model = SequenceTestHelpers.Parse("Partition#Red #Lime Part [one] {\nA -> B\nend partition\npartition \"two\"\nend");

        // Assert
        Assert.Equal(
            [("Part [one] {", null, true, true), ("\"two\"", null, true, false)],
            model.Events.OfType<SequenceGroupStart>().Select(g => (g.Keyword, g.Label, g.IsPartition, g.Fill is not null)));
    }

    /// <summary>
    ///     Validates where a wrong color or a missing title of a group is reported.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="column">The expected column.</param>
    /// <param name="reason">The expected reason.</param>
    [Theory]
    [InlineData("loop#nocolor x", 5, "'#nocolor' is not a color")]
    [InlineData("loop  #nocolor x", 7, "'#nocolor' is not a color")]
    [InlineData("loop#red#blue x", 9, "'#blue x' is not expected here")]
    [InlineData("loop#red/blue x", 9, "'/blue x' is not expected here")]
    [InlineData("else#blue x", 5, "'#blue x' is not expected here")]
    [InlineData("also #nocolor", 6, "'#nocolor' is not a color")]
    [InlineData("partition #red", 1, "a partition needs a title")]
    public void PlantUmlSequenceParser_WrongGroupColor_IsReportedWhereItStands(string line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse($"alt x\nA -> B\n{line}\nend\nend"));

        // Assert
        Assert.Equal((4, column, PlantUmlDiagnosticCodes.SyntaxError), (ex.Line, ex.Column, ex.Code));
        Assert.StartsWith(reason, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates the errors of groups and boxes: else and end outside a group, an unclosed group, unclosed boxes,
    ///     and an end that closes nothing.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The expected line of the error.</param>
    [Theory]
    [InlineData("A -> B\nelse x", 3)]
    [InlineData("A -> B\nalso x", 3)]
    [InlineData("A -> B\nend", 3)]
    [InlineData("alt x\nA -> B", 2)]
    [InlineData("box\nparticipant A\nbox\nend box", 2)]
    [InlineData("box \"b\"\nparticipant A", 2)]
    [InlineData("A -> B\nend box", 3)]
    [InlineData("A -> B\nend nothing", 3)]
    public void PlantUmlSequenceParser_Blocks_InvalidFailLocated(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse(body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(line, ex.Line);
    }

    /// <summary>
    ///     Validates the boxes: titles quoted or not, colors, and their participants.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Boxes_ReadTitleColorAndMembers()
    {
        // Act
        var model = SequenceTestHelpers.Parse("box \"Front\" #LightBlue\nparticipant A\nparticipant B\nend box\nbox Back end #Pink\nparticipant C\nendbox\nparticipant D");

        // Assert
        Assert.Equal(2, model.Boxes.Count);
        Assert.Equal(("Front", 0, 1), (model.Boxes[0].Title, model.Boxes[0].First, model.Boxes[0].Last));
        Assert.NotNull(model.Boxes[0].Fill);
        Assert.Equal(("Back end ", 2, 2), (model.Boxes[1].Title, model.Boxes[1].First, model.Boxes[1].Last));
        Assert.NotNull(model.Boxes[1].Fill);
    }

    /// <summary>
    ///     Validates which blanks belong to the text of a divider and of a delay, as in PlantUML: those before the end of a
    ///     divider, and all those of a delay. Only the first and the last signs are no text.
    /// </summary>
    /// <param name="line">The statement.</param>
    /// <param name="expected">The text.</param>
    [Theory]
    [InlineData("==  Step ==", "Step ")]
    [InlineData("==Step==", "Step")]
    [InlineData("=== Step ===", "= Step =")]
    [InlineData("====", "")]
    [InlineData("== Step", "Step")]
    [InlineData("... later ...", " later ")]
    [InlineData("....later....", ".later.")]
    [InlineData("...", "")]
    [InlineData("......", "")]
    [InlineData("... later", "later")]
    public void PlantUmlSequenceParser_Separators_KeepTheirBlanks(string line, string expected)
    {
        var item = SequenceTestHelpers.Parse("A -> B\n" + line).Events[1];
        Assert.Equal(expected, item is SequenceDivider divider ? divider.Text : Assert.IsType<SequenceDelay>(item).Text);
    }

    /// <summary>
    ///     Validates the dividers, delays and spaces, and that a space that is not a number fails.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Separators_ReadDividersDelaysAndSpaces()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A -> B\n== Step ==\n...\n... later ...\n|||\n||45||\n\u2026\n\u2026 5 min\u2026\n\u20267...");
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\n||x||"));

        // Assert
        Assert.Equal("Step ", Assert.IsType<SequenceDivider>(model.Events[1]).Text);
        Assert.Equal(string.Empty, Assert.IsType<SequenceDelay>(model.Events[2]).Text);
        Assert.Equal(" later ", Assert.IsType<SequenceDelay>(model.Events[3]).Text);
        Assert.Equal(25, Assert.IsType<SequenceSpace>(model.Events[4]).Height);
        Assert.Equal(45, Assert.IsType<SequenceSpace>(model.Events[5]).Height);
        Assert.Equal(["", " 5 min", "7"], model.Events.Skip(6).Cast<SequenceDelay>().Select(d => d.Text));
        Assert.Equal(3, ex.Line);
    }

    /// <summary>
    ///     Validates the page texts: title, header and footer with their alignments, caption, and legend blocks.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_PageTexts_ReadTextsAndAlignments()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "title The Title\nleft header Head\nfooter\nfoot line\nend footer\ncaption Cap\nlegend left\nLeg\nend legend\nA -> B");

        // Assert
        Assert.Equal("The Title", model.Title);
        Assert.Equal(("Head", TextAlign.Left), (model.Page.Header!.Text, model.Page.Header.Align));
        Assert.Equal(("foot line", TextAlign.Center), (model.Page.Footer!.Text, model.Page.Footer.Align));
        Assert.Equal("Cap", model.Page.Caption!.Text);
        Assert.Equal(("Leg", TextAlign.Left), (model.Page.Legend!.Text, model.Page.Legend.Align));
    }

    /// <summary>
    ///     Validates hide footbox, scale, and skin parameters.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Settings_ApplyFootboxScaleAndSkin()
    {
        // Act
        var model = SequenceTestHelpers.Parse("hide footbox\nscale 3/2\nskinparam participantBackgroundColor #FF0000\nA -> B");

        // Assert
        Assert.False(model.Theme.Footbox);
        Assert.Equal(1.5, model.Scale!.Factor);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), model.Theme[SkinElement.Participant].Fill);
    }

    /// <summary>
    ///     Validates the stereotypes of a participant: every label, the spot, one written before the order, the address
    ///     and the color.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Stereotypes_AreRead()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "participant \"Long\" as L <<(C,red) a>> << b >> order 5 [[http://a.b x]] #blue\nactor U<<x>>\nactor U\n"
            + "participant P\nurl of P is [[http://a.b]]\nurl for \"N n\" is [[http://a.b]]\nurl M [[http://a.b]]");

        // Assert
        SequenceParticipant Of(string code) => model.Participants.Single(p => p.Code == code);
        var stereotype = Of("L").Stereotype!;
        Assert.Equal((5, new Rgba32(0, 0, 255, 255), "Long"), (Of("L").Order, Of("L").Fill, Of("L").Display));
        Assert.Equal(["a", "b"], stereotype.Labels);
        Assert.Equal(('C', new Rgba32(255, 0, 0, 255)), (stereotype.Spot, stereotype.SpotColor));
        Assert.Equal(["x"], Of("U").Stereotype!.Labels);
        Assert.Null(Of("P").Stereotype);
        Assert.Equal(["U", "P", "\"N n\"", "M", "L"], model.Participants.Select(p => p.Code));
        Assert.Null(Of("M").Stereotype);
    }

    /// <summary>
    ///     Validates that a stereotype is limited as every other text is.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_LongStereotype_IsRefused()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse($"participant A <<{new string('x', PlantUmlLimits.Default.MaxLabelLength + 1)}>>"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 2), (ex.Code, ex.Line));
    }

    /// <summary>
    ///     Validates that a statement PlantUML accepts but this version does not draw is refused at its line.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("skin debug", 3, "'skin debug' is not drawn")]
    [InlineData("autonumber 1 \"<b>\" 5", 3, "'autonumber 1 \"<b>\" 5' is not drawn")]
    public void PlantUmlSequenceParser_UnsupportedStatement_IsRefused(string statement, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\n" + statement));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that <c>&amp;</c> puts messages, notes, groups and replies beside the statement before them, and that a
    ///     <c>par2</c> group and its sections stand there without one. Before <c>end</c> and <c>else</c> it says nothing.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Ampersand_PutsTheEventBesideTheOneBeforeIt()
    {
        // Act
        var model = SequenceTestHelpers.Parse("""
            A -> B ++ : one
            & C -> D : two
            &hnote over C : text
            & note over D
            more
            end note
            & [-> A : in
            & loop again
            B -> C : three
            & else
            & end
            PAR2 x
            A -> B : four
            also
            end
            & return five
            A -> B : six
            """);

        // Assert
        Assert.Equal(
            [
                (nameof(SequenceMessage), false), (nameof(SequenceLifeEvent), false), (nameof(SequenceMessage), true), (nameof(SequenceNote), true),
                (nameof(SequenceNote), true), (nameof(SequenceBorderMessage), true), (nameof(SequenceGroupStart), true), (nameof(SequenceMessage), false),
                (nameof(SequenceGroupElse), false), (nameof(SequenceGroupEnd), false), (nameof(SequenceGroupStart), true), (nameof(SequenceMessage), false),
                (nameof(SequenceGroupElse), true), (nameof(SequenceGroupEnd), false), (nameof(SequenceMessage), true), (nameof(SequenceLifeEvent), false),
                (nameof(SequenceMessage), false),
            ],
            model.Events.Select(e => (e.GetType().Name, e.WithPrevious)));
    }

    /// <summary>
    ///     Validates that a statement that PlantUML does not read after an <c>&amp;</c> is refused at its place.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("& == later ==", 1, "'& == later ==' cannot stand beside the statement before it")]
    [InlineData("& ...", 1, "'& ...' cannot stand beside the statement before it")]
    [InlineData("& activate B", 1, "'& activate B' cannot stand beside the statement before it")]
    [InlineData("& B++", 1, "'& B++' cannot stand beside the statement before it")]
    [InlineData("& create C", 1, "'& create C' cannot stand beside the statement before it")]
    [InlineData("& participant C", 1, "'& participant C' cannot stand beside the statement before it")]
    [InlineData("& & B -> C : x", 1, "'& & B -> C : x' cannot stand beside the statement before it")]
    [InlineData("&  end box", 4, "'end box' does not close anything")]
    [InlineData("&  note left : x", 4, "a note without a participant cannot stand beside the statement before it with '&'")]
    [InlineData("& note right\nx\nend note", 3, "a note without a participant cannot stand beside the statement before it with '&'")]
    [InlineData("& note across : x", 3, "a note across all participants cannot stand beside the statement before it")]
    [InlineData("&", 1, "'&' is not a statement of a sequence diagram")]
    public void PlantUmlSequenceParser_AmpersandBeforeAnotherStatement_IsRefused(string statement, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\n" + statement));

        // Assert
        Assert.Equal((3, column, reason), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that the text of a delay is refused when no participant stands in the diagram, because PlantUML draws
    ///     nothing then, and the text would be lost. A delay without a text loses nothing.
    /// </summary>
    /// <param name="before">The statements before the delay.</param>
    /// <param name="after">The statements after it.</param>
    [Theory]
    [InlineData("", "")]
    [InlineData("title t\n== d ==\n...\n... ...\n", "newpage\n")]
    [InlineData("loop 3\n", "end\n")]
    public void PlantUmlSequenceParser_DelayWithoutAParticipant_IsRefusedForItsText(string before, string after)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse($"{before}... later ...\n{after}"));

        // Assert
        Assert.Equal((before.Count(c => c == '\n') + 2, 1, "no participant stands in the diagram, so the text 'later' of the delay is not drawn"), (ex.Line, ex.Column, ex.Message));
        Assert.NotEmpty(SequenceTestHelpers.Parse($"{before}... ...\n{after}").Events);
        Assert.NotEmpty(SequenceTestHelpers.Parse($"{before}... later ...\n{after}A -> B").Events);
    }

    /// <summary>
    ///     Validates that a participant may have the name <c>par2</c>, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_ParticipantNamedPar2_SendsAMessage()
    {
        // Act
        var model = SequenceTestHelpers.Parse("par2 -> B : x\n& B -> par2 : y");

        // Assert
        Assert.Equal(["par2", "B"], model.Participants.Select(p => p.Display));
        Assert.Equal(2, model.Events.OfType<SequenceMessage>().Count());
    }

    /// <summary>
    ///     Validates the messages from and to the border: which border, which way, whether the arrow is short, and its
    ///     heads. An end that is left out is the border too: the left one before the arrow, the right one after it.
    /// </summary>
    /// <param name="text">The message.</param>
    /// <param name="fromBorder">Whether the border sends.</param>
    /// <param name="left">Whether it is the left border.</param>
    /// <param name="isShort">Whether the arrow is short.</param>
    /// <param name="fromHead">The head at the sender.</param>
    /// <param name="toHead">The head at the receiver.</param>
    [Theory]
    [InlineData("[-> A", true, true, false, "None", "Filled")]
    [InlineData("[<<- A", false, true, false, "None", "Open")]
    [InlineData("A ->>]", false, false, false, "None", "Open")]
    [InlineData("A <-]", true, false, false, "None", "Filled")]
    [InlineData("?-> A", true, true, true, "None", "Filled")]
    [InlineData("A ->?", false, false, true, "None", "Filled")]
    [InlineData("]-> A", true, false, false, "None", "Filled")]
    [InlineData("A ->[", false, true, false, "None", "Filled")]
    [InlineData("[x-> A", true, true, false, "Cross", "Filled")]
    [InlineData("A ->x]", false, false, false, "None", "Cross")]
    [InlineData("[<-> A", true, true, false, "Filled", "Filled")]
    [InlineData("[-\\ A", true, true, false, "None", "HalfTop")]
    [InlineData("[-// A", true, true, false, "None", "OpenHalfBottom")]
    [InlineData("-> A", true, true, false, "None", "Filled")]
    [InlineData("<- A", false, true, false, "None", "Filled")]
    [InlineData("A ->", false, false, false, "None", "Filled")]
    [InlineData("[O-> A", true, true, false, "None", "Filled")]
    [InlineData("A X->] ", false, false, false, "None", "Filled")]
    [InlineData("A <-", true, false, false, "None", "Filled")]
    public void PlantUmlSequenceParser_BorderMessages_ReadBorderDirectionAndHeads(string text, bool fromBorder, bool left, bool isShort, string fromHead, string toHead)
    {
        // Act
        var model = SequenceTestHelpers.Parse($"participant Z\nparticipant A\n{text} : see [-x] and x->]");

        // Assert
        var arrow = new ArrowStyle(false, Enum.Parse<ArrowHead>(fromHead), Enum.Parse<ArrowHead>(toHead));
        var message = Assert.IsType<SequenceBorderMessage>(Assert.Single(model.Events));
        Assert.Equal((1, fromBorder, left, isShort), (message.Participant, message.FromBorder, message.Left, message.Short));
        Assert.Equal((arrow, "see [-x] and x->]"), (message.Arrow, message.Label));
    }

    /// <summary>
    ///     Validates that brackets and arrows of a label, a color, a component, and a state are not the border.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="isMessage">Whether it is a message.</param>
    [Theory]
    [InlineData("A -> B : see [-x] and x->]", true)]
    [InlineData("A ->x B", true)]
    [InlineData("A -[#red]-> B", true)]
    [InlineData("[A] --> [B]", false)]
    [InlineData("A --> [*]", false)]
    [InlineData("A -[#red]", false)]
    [InlineData("\"A\"o-> B", false)]
    public void PlantUmlSequenceMessageSyntax_NoBorder_HasTwoParticipantsOrIsNoMessage(string text, bool isMessage)
    {
        // Act
        var message = SequenceMessageSyntax.Read(text);

        // Assert
        Assert.Equal(isMessage, SequenceMessageSyntax.IsMessage(text));
        Assert.Equal(isMessage, message is { Problem: null, Left: not null, Right: not null });
    }

    /// <summary>
    ///     Validates the life changes, the numbers, the notes and the replies of border messages.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_BorderMessages_TakeChangesNumbersNotesAndReplies()
    {
        // Act
        var model = SequenceTestHelpers.Parse("autonumber\nA -> B\n?-[#red]>> A ++ #blue : ask\nnote left : t\nreturn answer\nB ->]--\nB ->] !!\nnote right : t");

        // Assert
        var messages = model.Events.OfType<SequenceBorderMessage>().ToList();
        var changes = SequenceTestHelpers.ChangesAtMessages(model);
        Assert.Equal([new LifeChange(0, LifeAction.Activate, new Rgba32(0, 0, 0xFF, 255))], changes[1]);
        Assert.Equal([new LifeChange(0, LifeAction.Deactivate, null)], changes[2]);
        Assert.Equal((false, true, false, true), (messages[1].FromBorder, messages[1].Left, messages[1].Short, messages[1].Arrow.Dotted));
        Assert.Equal((messages[0].Arrow.Color, ArrowHead.Open), (messages[1].Arrow.Color, messages[1].Arrow.ToHead));
        Assert.Equal([new LifeChange(1, LifeAction.Deactivate, null)], changes[3]);
        Assert.Equal([new LifeChange(1, LifeAction.Destroy, null)], changes[4]);
        Assert.Equal(["<b>2", "<b>3", "<b>4", "<b>5"], messages.Select(m => m.Number));

        // (a note at such a message is on the side where the arrow is not)
        Assert.All(model.Events.OfType<SequenceNote>(), note => Assert.True(note.OnMessage));
        Assert.Equal([NotePosition.Right, NotePosition.Left], model.Events.OfType<SequenceNote>().Select(n => n.Position));
    }

    /// <summary>
    ///     Validates the names at an arrow: a text in quotes with its alias at both ends, the alias first, a participant
    ///     that is declared with the same text, and the further receivers, which are participants in their order.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_NamesAtAnArrow_ReadAliasesAndReceivers()
    {
        // Act
        var model = SequenceTestHelpers.Parse(
            "participant \"The bank\" as B\n\"Long A\" as A -> \"The bank\" as B : x\nC as \"Long C\" <- B\nA -> B & D & C & D : y");

        // Assert
        Assert.Equal([("B", "The bank"), ("A", "Long A"), ("C", "Long C"), ("D", "D")], model.Participants.Select(p => (p.Code, p.Display)));
        var last = Assert.IsType<SequenceMessage>(model.Events[^1]);
        Assert.Equal((1, 0), (last.From, last.To));
        Assert.Equal([3, 2, 3], last.MoreReceivers);
    }

    /// <summary>
    ///     Validates a slant at either end or both, and a hidden arrow, and that a reply keeps the slant but is drawn.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_SlantAndHidden_AreRead()
    {
        // Act
        var model = SequenceTestHelpers.Parse("A ->(20) B\nA (5)<->>(7) B\nA -[hidden,#red]>(3) B ++\nreturn\nA -[hidden,dashed]> B");

        // Assert
        var messages = model.Events.OfType<SequenceMessage>().ToList();
        Assert.Equal([20, 12, 3, 3, 0], messages.Select(m => m.Slant));
        Assert.Equal([false, false, true, false, false], messages.Select(m => m.Hidden));
    }

    /// <summary>
    ///     Validates that a word which starts another statement is a participant wherever PlantUML reads a message, at
    ///     both ends, in any case, with Windows line ends, and in a culture with other rules for the case of an I.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("activate")]
    [InlineData("actor")]
    [InlineData("also")]
    [InlineData("alt")]
    [InlineData("as")]
    [InlineData("autonumber")]
    [InlineData("box")]
    [InlineData("create")]
    [InlineData("destroy")]
    [InlineData("else")]
    [InlineData("end")]
    [InlineData("endif")]
    [InlineData("hide")]
    [InlineData("hnote")]
    [InlineData("if")]
    [InlineData("left")]
    [InlineData("newpage")]
    [InlineData("note")]
    [InlineData("par2")]
    [InlineData("participant")]
    [InlineData("partition")]
    [InlineData("ref")]
    [InlineData("return")]
    [InlineData("skinparam")]
    [InlineData("start")]
    public void PlantUmlSequenceParser_Keyword_IsAParticipantInAMessage(string word)
    {
        // Arrange
        var before = CultureInfo.CurrentCulture;
        string[] names = [word, word.ToUpperInvariant(), char.ToUpperInvariant(word[0]) + word[1..]];
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            foreach (var name in names)
            {
                // Act
                var alone = SequenceTestHelpers.Parse($"{name} -> B : x");
                var model = SequenceTestHelpers.Parse($"A -> B\r\nA ->> {name} : x\r\n{name} <-- A\r\n[-> {name}\r\nA -> B & {name}\r\n{name} -> {name}\r\n{name} ->");

                // Assert
                Assert.Equal([name, "B"], alone.Participants.Select(p => p.Code));
                Assert.Equal(["A", "B", name], model.Participants.Select(p => p.Code));
                Assert.Equal([(0, 1), (0, 2), (0, 2), (2, 2), (0, 1), (2, 2), (2, 2)], model.Events.Cast<SequenceArrow>().Select(m => m.Ends));
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates that the words of the texts around the diagram come before the messages, as in PlantUML, in any case.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_PageTextWords_AreNoSenders()
    {
        // Act
        var model = SequenceTestHelpers.Parse("title -> B\nCaption -> C\nA -> title\n\"footer\" -> A\nmainframe -> B : x");

        // Assert
        Assert.Equal(("-> B", "-> C", "-> B : x"), (model.Title, model.Page.Caption!.Text, model.Page.MainFrame!.Text));
        Assert.Equal(["A", "title", "footer"], model.Participants.Select(p => p.Code));
    }

    /// <summary>
    ///     Validates that invalid statements fail at their statements with a hint: an unknown statement, a message
    ///     without a receiver or with text after it, incomplete declarations, and invalid or unclosed notes.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The expected line.</param>
    [Theory]
    [InlineData("A -> B\nfoo bar baz", 3)]
    [InlineData("A -> B\n[ -> A : x", 3)]
    [InlineData("A -> B\n[- A : x", 3)]
    [InlineData("A -> B\n[-> : x", 3)]
    [InlineData("A -> B\n-> : x", 3)]
    [InlineData("A -> B\nA -> ] : x", 3)]
    [InlineData("A -> B\n[-> \"Long name\" as L : x", 3)]
    [InlineData("A -> B\nA ->] & B : x", 3)]
    [InlineData("A -> B\nA -> B &C : x", 3)]
    [InlineData("A -> B\nA -[wavy]> B", 3)]
    [InlineData("A -> B\nA ->(10001) B", 3)]
    [InlineData("A -> B\nA ->(20)] : x", 3)]
    [InlineData("A -> B\nA -> B extra : x", 3)]
    [InlineData("A -> B\nA <-[#red/blue]-B : hello", 3)]
    [InlineData("A -> B\nZoe //-[#red;bold]--B : q", 3)]
    [InlineData("A -> B\nA <-[#red-blue]-B : hello", 3)]
    [InlineData("A -> B\nA ->] #red;line:blue : x", 3)]
    [InlineData("A -> B\nparticipant", 3)]
    [InlineData("A -> B\nparticipant X order", 3)]
    [InlineData("A -> B\nparticipant X #bogus", 3)]
    [InlineData("A -> B\nactivate", 3)]
    [InlineData("A -> B\ndeactivate", 3)]
    [InlineData("A -> B\nactivate A as B", 3)]
    [InlineData("A -> B\nautoactivate yes", 3)]
    [InlineData("A -> B\nautonumber inc", 3)]
    [InlineData("autonumber 1.1\nautonumber inc C", 3)]
    [InlineData("A -> B\ncreate", 3)]
    [InlineData("A -> B\ncreate C\nA -> B", 4)]
    [InlineData("A -> B\ncreate C\nC -> A", 4)]
    [InlineData("A -> B\nA -> A **", 3)]
    [InlineData("A -> B\nA -> C **++", 3)]
    [InlineData("participant A\nnote up of A : x", 3)]
    [InlineData("participant A\nnote left : x", 3)]
    [InlineData("participant A\nnote over A\ntext", 3)]
    public void PlantUmlSequenceParser_InvalidStatement_FailsLocated(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse(body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates the limits on participants, boxes, messages, text length and the nesting of groups and boxes.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceParser_Limits_AreEnforced()
    {
        // Act
        var nodes = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nB -> C", new PlantUmlLimits { MaxNodes = 2 }));
        var edges = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nB -> A", new PlantUmlLimits { MaxEdges = 1 }));
        var receivers = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nB -> A & B & A", new PlantUmlLimits { MaxEdges = 3 }));
        var borders = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("[-> A\nA ->]", new PlantUmlLimits { MaxEdges = 1 }));
        var name = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B & " + new string('x', 20), new PlantUmlLimits { MaxLabelLength = 10 }));
        var label = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B : " + new string('x', 20), new PlantUmlLimits { MaxLabelLength = 10 }));
        var depth = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("alt\nalt\nA -> B\nend\nend", new PlantUmlLimits { MaxNestingDepth = 1 }));
        var start = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nautonumber 1.1.1.1.1.1", new PlantUmlLimits { MaxLabelLength = 10 }));
        var note = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nnote over A : " + string.Concat(Enumerable.Repeat("%autonumber%", 400))));
        var number = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("autonumber 1.1.1.1.1.1.1\nA -> B : %autonumber%%autonumber%", new PlantUmlLimits { MaxLabelLength = 24 }));

        var boxes = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("box\nend box\nbox\nend box\nA -> B", new PlantUmlLimits { MaxNodes = 1 }));
        var boxDepth = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("box\nbox\nend box\nend box\nA -> B", new PlantUmlLimits { MaxNestingDepth = 1 }));
        var title = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nbox " + new string('x', 20) + "\nend box", new PlantUmlLimits { MaxLabelLength = 10 }));
        var reference = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nref over A : " + new string('x', 20), new PlantUmlLimits { MaxLabelLength = 10 }));
        var over = Assert.Throws<PlantUmlException>(() => SequenceTestHelpers.Parse("A -> B\nref over A, B, C : x", new PlantUmlLimits { MaxNodes = 2 }));

        // Assert
        Assert.All([nodes, edges, receivers, borders, name, label, depth, start, note, number, boxes, boxDepth, title, reference, over], ex => Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code));
        Assert.Equal(3, nodes.Line);
        Assert.Equal(3, edges.Line);
        Assert.Equal((3, 3), (receivers.Line, borders.Line));
        Assert.Equal((4, 3, 3, 3, 3), (boxes.Line, boxDepth.Line, title.Line, reference.Line, over.Line));
        Assert.Equal(3, depth.Line);

        // (a text is checked as written, and again with its numbers)
        Assert.Contains("4800 characters", note.Message, StringComparison.Ordinal);
        Assert.Contains("26 characters", number.Message, StringComparison.Ordinal);
    }
}
