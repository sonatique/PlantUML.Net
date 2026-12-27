using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.State.StateTestHelpers;

namespace Sonatique.PlantUml.Tests.State;

/// <summary>
///     Unit tests for the <c>StateParser</c> unit: declarations, descriptions, transitions, pseudo-states, composite
///     states and their regions, notes, the common statements, the refusal of what is not drawn, and the errors.
/// </summary>
public class StateParserTests
{
    /// <summary>
    ///     Validates the forms of a state declaration: a name, a quoted display with an alias in both orders, and a quoted
    ///     name alone.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_Declarations_ReadNamesAndDisplays()
    {
        // Act
        var model = Parse("state Idle\nstate \"Waiting for input\" as Waiting\nstate Done as \"All done\"\nstate \"Quoted\"");

        // Assert
        Assert.Equal(["Idle", "Waiting", "Done", "Quoted"], model.Elements.Select(e => e.Id));
        Assert.Equal(["Idle", "Waiting for input", "All done", "Quoted"], model.Elements.Select(e => e.Display));
        Assert.All(model.Elements, e => Assert.Equal(StateKind.State, e.Kind));
    }

    /// <summary>
    ///     Validates that a transition creates its states, reads its length, direction, style, color, and label as
    ///     written.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_Transitions_ReadTheirArrows()
    {
        // Act
        var model = Parse("A -> B : one dash\nB ---> C\nC -up-> A : \"quoted\" >\nA -[dashed]-> C\nB -[#red,thickness=2]-> A");

        // Assert
        var t = model.Transitions;
        Assert.Equal(["A", "B", "C"], model.Elements.Select(e => e.Id));
        Assert.Equal((1, "one dash"), (t[0].Length, t[0].Label));
        Assert.Equal(3, t[1].Length);
        Assert.Null(t[1].Label);
        Assert.Equal((LinkDirection.Up, "\"quoted\" >"), (t[2].Direction, t[2].Label));
        Assert.Equal(LinkStyle.Dashed, t[3].Style);
        Assert.Equal((new Rgba32(0xFF, 0, 0, 255), 2.0), (t[4].Color!.Value, t[4].Thickness!.Value));
        Assert.All(t, x => Assert.Equal((LinkDecor.None, LinkDecor.Arrow), (x.TailDecor, x.HeadDecor)));
    }

    /// <summary>
    ///     Validates that a reverse arrow is a transition from its second end, as in PlantUML: <c>[*]</c> before it is the
    ///     end, a direction word says where the first end stands, and the second state is there first.
    /// </summary>
    /// <param name="transition">The transition.</param>
    /// <param name="expected">The two ends, the direction, and the length.</param>
    [Theory]
    [InlineData("A <-- B", "B>A Up 2")]
    [InlineData("A <- B : go", "B>A Up 1")]
    [InlineData("A <---up- B", "B>A Up 4")]
    [InlineData("A <-right- B", "B>A Right 1")]
    [InlineData("A <-[#red]- B", "B>A Up 2")]
    [InlineData("[*] <-- A", "A>.end. Up 2")]
    [InlineData("A <-- [*]", ".start.>A Up 2")]
    public void PlantUmlStateParser_Parse_ReverseArrow_GoesToTheFirstEnd(string transition, string expected)
    {
        // Act
        var model = Parse(transition);

        // Assert
        var read = model.Transitions.Single();
        Assert.Equal(expected, $"{read.From.Id}>{read.To.Id} {read.Direction} {read.Length}");
        Assert.Equal((LinkDecor.None, LinkDecor.Arrow), (read.TailDecor, read.HeadDecor));
        Assert.Same(read.From, model.Elements[0]);
    }

    /// <summary>
    ///     Validates the start, end, and history pseudo-states: one start and one end per composite state with PlantUML's
    ///     ids, the history of the current composite state, and the history of a named state (made composite).
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_PseudoStates_AreScoped()
    {
        // Act
        var model = Parse("[*] --> Active\nstate Active {\n[*] --> Idle\nIdle --> [*]\nIdle --> [H]\n}\nActive --> [*]\nPaused --> Editor[H*]\nPaused --> Editor[H]");

        // Assert
        Assert.Equal(StateKind.Start, ElementOf(model, ".start.").Kind);
        Assert.Equal(StateKind.End, ElementOf(model, ".end.").Kind);
        Assert.Equal(StateKind.Start, ElementOf(model, "Active..start.Active").Kind);
        Assert.Equal(StateKind.End, ElementOf(model, "Active..end.Active").Kind);
        Assert.Equal(StateKind.History, ElementOf(model, "Active..historical.Active").Kind);
        Assert.Equal(StateKind.DeepHistory, ElementOf(model, "Editor..deephistory.Editor").Kind);
        Assert.Equal(StateKind.History, ElementOf(model, "Editor..historical.Editor").Kind);
        Assert.True(ElementOf(model, "Editor").IsComposite);
        Assert.Same(ElementOf(model, "Active"), ElementOf(model, "Active.Idle").Region!.Owner);
        Assert.Equal((9, 7, 2), (model.NodeCount, model.EdgeCount, model.SubgraphCount));
    }

    /// <summary>
    ///     Validates nested composite states: the ids join the composite's id, names resolve in the composite states
    ///     around and by a unique name, and <c>end state</c> closes a block opened with <c>begin</c>.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_CompositeStates_NestAndResolve()
    {
        // Act
        var model = Parse("state Outside\nstate Active {\nstate Online {\nIdle --> Busy\nBusy --> Outside\n}\nOnline --> Offline\n}\nstate Later begin\nX --> Y\nend state\nIdle --> Later");

        // Assert
        Assert.Equal(
            ["Outside", "Active", "Active.Online", "Active.Online.Idle", "Active.Online.Busy", "Active.Offline", "Later", "Later.X", "Later.Y"],
            model.Elements.Select(e => e.Id));
        Assert.Same(ElementOf(model, "Outside"), model.Transitions[1].To);
        Assert.Same(ElementOf(model, "Active.Online.Idle"), model.Transitions[^1].From);
        Assert.Equal(3, model.SubgraphCount);
        Assert.Equal(1, ElementOf(model, "Active.Online").Depth);
    }

    /// <summary>
    ///     Validates the concurrent regions: each separator starts a region named as PlantUML names it (numbered across
    ///     the diagram), and the first separator of a composite state chooses stacked or side by side.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_ConcurrentRegions_AreNumbered()
    {
        // Act
        var model = Parse("state Running {\n[*] --> A\n--\n[*] --> B\n---\nstate C\n}\nstate Panel {\nstate L\n||\nstate R\n}");

        // Assert
        var running = ElementOf(model, "Running");
        var panel = ElementOf(model, "Panel");
        Assert.Equal((3, 2), (running.Regions.Count, panel.Regions.Count));
        Assert.Equal((ClusterConcurrency.Stacked, ClusterConcurrency.SideBySide), (running.Concurrency, panel.Concurrency));
        Assert.Equal("Running.CONC1..start.CONC1", model.Elements.Single(e => e.Kind == StateKind.Start && e.Region!.Index == 1).Id);
        Assert.Equal(["Running.CONC2.C", "Panel.L", "Panel.CONC3.R"], model.Elements.Where(e => e.Id.EndsWith(".C", StringComparison.Ordinal) || e.Id.EndsWith('L') || e.Id.EndsWith('R')).Select(e => e.Id));
    }

    /// <summary>
    ///     Validates the forms of a frame: the names, stereotypes, an address, colors, and the two openers.
    /// </summary>
    /// <param name="opener">The opening statement.</param>
    /// <param name="display">The expected text.</param>
    /// <param name="stereotypes">The expected stereotypes, joined with commas.</param>
    [Theory]
    [InlineData("frame F {", "F", "")]
    [InlineData("frame F{", "F", "")]
    [InlineData("FRAME F Begin", "F", "")]
    [InlineData("frame \"Long name\" as F <<a>> <<b>> [[http://a.example]] #pink ##[dashed]blue {", "Long name", "a,b")]
    [InlineData("frame F as \"Long name\" <<a>> {", "Long name", "a")]
    [InlineData("state F <<b>>\nframe F <<a>> {\n}\nstate F\nframe F {", "F", "a")]
    public void PlantUmlStateParser_Parse_Frame_ReadsItsParts(string opener, string display, string stereotypes)
    {
        // Act
        var model = Parse(opener + "\nstate B\n}\nB --> F");

        // Assert
        var frame = model.Elements[0];
        Assert.Equal(("F", display, true), (frame.Id, frame.Display, frame.IsFrame));
        Assert.Equal(stereotypes, string.Join(',', frame.Stereotypes));
        Assert.Equal(opener.Contains('#', StringComparison.Ordinal), frame.Colors is { Back: not null, Line: not null, Pattern: LinePattern.Dashed });
        Assert.Equal(["F", "F.B"], model.Elements.Select(e => e.Id));
        Assert.Same(frame, model.Transitions.Single().To);
    }

    /// <summary>The statements that every reading of the parser passes: 18 lines after the first one.</summary>
    private const string ReadSeveralTimes = "title Flow\n/' two\nlines '/\nOrder --> Paid : a /' in '/\nstate Order <<s>> [[http://a.example]] #pink { /' in '/\n' one\nframe \"Box one\" as F <<f>> [[http://a.example{tip} label]] #lime {\nstate Paid <<p>> : words\n} /' in '/\n/' block\nof lines '/\n[*] --> Paid\n--\nstate Sent\n}\nheader\nTop\nend header";

    /// <summary>
    ///     Validates that the readings of the text, for the declarations, the transitions and the notes, find each
    ///     statement once beside stereotypes, addresses, comments and page texts.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_StatementsOfEveryReading_AreReadOnce()
    {
        // Act
        var model = Parse(ReadSeveralTimes + "\nnote right of Paid : memo\ncaption Below");

        // Assert
        Assert.Equal(["Order", "Order.F", "Order.F.Paid", "Order..start.Order", "Order.CONC1.Sent"], model.Elements.Select(e => e.Id));
        Assert.Equal("Order>Order.F.Paid Order..start.Order>Order.F.Paid", string.Join(' ', model.Transitions.Select(t => $"{t.From.Id}>{t.To.Id}")));
        Assert.Equal(["words"], ElementOf(model, "Order.F.Paid").Descriptions);
        Assert.Equal(["f"], ElementOf(model, "Order.F").Stereotypes);
        Assert.Equal(("memo", ElementOf(model, "Order.F.Paid")), (model.Notes.Single().Text, model.Notes.Single().Target));
        Assert.Equal(("Flow", "Top", "Below"), (model.Page.Title!.Text, model.Page.Header!.Text, model.Page.Caption!.Text));
    }

    /// <summary>
    ///     Validates that each reading gives the line of what it refuses after comments and texts over several lines.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("state P [[http://a.example]] #zz", "'zz' is not a color")]
    [InlineData("Order x..> Paid", "'x..>' is not a transition arrow")]
    [InlineData("note right of Nobody : memo", "the note is on 'Nobody', but nothing has this name")]
    [InlineData("scale two", "'scale two' is not a size")]
    public void PlantUmlStateParser_Parse_RefusalOfEveryReading_HasItsLine(string statement, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse($"{ReadSeveralTimes}\n{statement}\nstate Last\nOrder --> Last"));

        // Assert
        Assert.Equal((20, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that the last block of a name decides whether it is a frame or a state, as in PlantUML; that it
    ///     keeps its first text and its place, and takes the colors of the last block; and that a declaration without a
    ///     block changes no frame, but takes a stereotype away that no opener gives.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_FrameAgain_IsTheSameElement()
    {
        // Act
        var model = Parse("state F <<s>> #red\nX --> F\nframe F as \"Second\" #pink {\nstate A\n}\nstate F #blue\nframe G #pink {\nstate B\n}\nstate G {\nstate C\n}");

        // Assert
        var (f, g) = (ElementOf(model, "F"), ElementOf(model, "G"));
        Assert.Equal((true, "F", 0), (f.IsFrame, f.Display, f.Stereotypes.Count));
        Assert.Equal(new Rgba32(0xFF, 0xC0, 0xCB, 255), f.Colors!.Back);
        Assert.False(g.IsFrame);
        Assert.Null(g.Colors);
        Assert.Equal(["F", "X", "F.A", "G", "G.B", "G.C"], model.Elements.Select(e => e.Id));
    }

    /// <summary>
    ///     Validates the names of frames, as in PlantUML: a frame or a state in a frame of the same name is another one,
    ///     the parts before a dot are composite states, and what only a dotted name made takes the first title.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="elements">The expected ids, each with its text, joined with commas.</param>
    /// <param name="frames">The expected ids of the frames, joined with commas.</param>
    [Theory]
    [InlineData("frame F {\nstate F\n}", "F F,F.F F", "F")]
    [InlineData("state F {\nstate F\n}", "F F,F.F F", "")]
    [InlineData("frame F {\nframe F {\nstate G\n}\n}", "F F,F.F F,F.F.G G", "F,F.F")]
    [InlineData("frame F {\nframe F {\nstate F\n}\n}", "F F,F.F F,F.F.F F", "F,F.F")]
    [InlineData("frame \"Title\" as A.B {\nstate X\n}", "A A,A.B Title,A.B.X X", "A.B")]
    [InlineData("state O {\nframe A.B {\nstate X\n}\n}", "O O,O.A A,O.A.B B,O.A.B.X X", "O.A.B")]
    [InlineData("A.B : text\nframe \"Title\" as A {\nstate X\n}\nframe \"Late\" as A {\n}", "A Title,A.B B,A.X X", "A")]
    [InlineData("state O {\nstate \"First\" as F\n}\nframe \"Second\" as F {\nstate X\n}", "O O,O.F First,O.F.X X", "O.F")]
    [InlineData("set separator none\nframe A.B {\nstate X\n}", "A.B A.B,A.B.X X", "A.B")]
    public void PlantUmlStateParser_Parse_NameOfAFrame_IsFound(string body, string elements, string frames)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(elements, string.Join(',', model.Elements.Select(e => $"{e.Id} {e.Display}")));
        Assert.Equal(frames, string.Join(',', model.Elements.Where(e => e.IsFrame).Select(e => e.Id)));
    }

    /// <summary>
    ///     Validates that a transition before a frame takes nothing from it: the frame keeps its title, and the place where
    ///     it is declared, not where the transition names it.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="id">The expected id of the frame.</param>
    /// <param name="title">The expected title.</param>
    [Theory]
    [InlineData("[*] --> F\nF --> G : go\nframe \"Order handling\" as F {\nstate Open\n}", "F", "Order handling")]
    [InlineData("state A {\nB --> F\n}\nframe F {\nstate X\n}", "F", "F")]
    [InlineData("F --> G\nstate A {\nframe F {\nstate X\n}\n}", "A.F", "F")]
    public void PlantUmlStateParser_Parse_TransitionBeforeAFrame_EndsAtTheFrame(string body, string id, string title)
    {
        // Act
        var model = Parse(body);

        // Assert
        var frame = model.Elements.Single(e => e.IsFrame);
        Assert.Equal((id, title), (frame.Id, frame.Display));
        Assert.Contains(model.Transitions, t => ReferenceEquals(t.From, frame) || ReferenceEquals(t.To, frame));
        Assert.Single(model.Elements, e => e.Id.EndsWith('F'));
    }

    /// <summary>
    ///     Validates that a transition may leave the first region of a frame, which PlantUML draws as one box with all
    ///     regions, but not another region.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_TransitionOutOfAFrame_LeavesTheFirstRegion()
    {
        // Arrange
        const string Frame = "frame F {\nstate B\n--\nstate C\n}\n";

        // Act
        var model = Parse(Frame + "B --> D\nD --> B");
        var ex = Assert.Throws<PlantUmlException>(() => Parse(Frame + "C --> D"));

        // Assert
        Assert.Equal(["B D", "D B"], model.Transitions.Select(t => $"{((StateElement)t.From).Display} {((StateElement)t.To).Display}"));
        Assert.Equal("'C' and 'D' are in different concurrent regions; a transition cannot leave a concurrent region", ex.Message);
    }

    /// <summary>
    ///     Validates that the word <c>frame</c> stays the name of a state where PlantUML reads a name.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_StateNamedFrame_IsAState()
    {
        // Act
        var model = Parse("state frame\nframe --> B : go {\nframe : more {\nframe: begin");

        // Assert
        Assert.Equal(["frame", "B"], model.Elements.Select(e => e.Id));
        Assert.Equal(["more {", "begin"], model.Elements[0].Descriptions);
    }

    /// <summary>
    ///     Validates the stereotypes that make a state a pseudo-state, and that another stereotype leaves it a state.
    /// </summary>
    /// <param name="stereotype">The stereotype.</param>
    /// <param name="kind">The expected kind (a <see cref="StateKind"/> name).</param>
    [Theory]
    [InlineData("choice", "Choice")]
    [InlineData("fork", "ForkJoin")]
    [InlineData("join", "ForkJoin")]
    [InlineData("end", "End")]
    [InlineData("start", "Start")]
    [InlineData("junction", "Junction")]
    [InlineData("history", "History")]
    [InlineData("history*", "DeepHistory")]
    [InlineData("sdlreceive", "ReceivedSignal")]
    [InlineData("SdlReceive", "State")]
    [InlineData("sdlreceive>> <<x", "State")]
    [InlineData("Custom", "State")]
    public void PlantUmlStateParser_Parse_Stereotypes_ChooseTheKind(string stereotype, string kind)
    {
        // Act
        var model = Parse($"state P <<{stereotype}>>\nP --> Q");

        // Assert
        Assert.Equal(Enum.Parse<StateKind>(kind), ElementOf(model, "P").Kind);
    }

    /// <summary>
    ///     Validates the points and pins in a composite state: their kind, the side of the state they stand on, and that
    ///     those of a later region and of a frame are read as well.
    /// </summary>
    /// <param name="stereotype">The stereotype.</param>
    /// <param name="kind">The expected kind (a <see cref="StateKind"/> name).</param>
    /// <param name="side">The side (a <see cref="BorderSide"/> name).</param>
    [Theory]
    [InlineData("entryPoint", "EntryPoint", "In")]
    [InlineData("EXITPOINT", "ExitPoint", "Out")]
    [InlineData("inputPin", "InputPin", "In")]
    [InlineData("outputPin", "OutputPin", "Out")]
    [InlineData("expansionInput", "ExpansionInput", "In")]
    [InlineData("expansionoutput", "ExpansionOutput", "Out")]
    public void PlantUmlStateParser_Parse_PointsAndPins_StandOnTheirSide(string stereotype, string kind, string side)
    {
        // Act
        var model = Parse($"state A {{\nstate \"long name\" as p <<{stereotype}>>\nframe F {{\nstate q <<{stereotype}>>\n}}\n--\nstate r <<{stereotype}>>\n}}");

        // Assert
        var points = model.Elements.Where(e => e.Kind == Enum.Parse<StateKind>(kind)).ToList();
        Assert.Equal(["A.p", "A.F.q", "A.CONC1.r"], points.Select(e => e.Id));
        Assert.Equal([Enum.Parse<BorderSide>(side), Enum.Parse<BorderSide>(side), null], points.Select(e => e.Border));
        Assert.Equal("long name", points[0].Display);
    }

    /// <summary>
    ///     Validates that a second declaration does not make a state a pseudo-state, as in PlantUML: the state would lose
    ///     its text, also one of another composite state.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("state P : text\nstate P <<choice>>")]
    [InlineData("state A {\nstate P : text\n}\nstate B {\nstate P <<choice>>\n}")]
    public void PlantUmlStateParser_Parse_StereotypeOfASecondDeclaration_LeavesAState(string body)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(["text"], model.Elements.Single(e => e.Display == "P" && e.Kind == StateKind.State).Descriptions);
    }

    /// <summary>
    ///     Validates the descriptions: after a colon in the declaration, with <c>Name : text</c> (creating the state),
    ///     and in a quoted name.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_Descriptions_AddLines()
    {
        // Act
        var model = Parse("state Heating : the element is on\nHeating : keeps 21 degrees\nCooling : the fan runs\n\"Cooling\" : ----");

        // Assert
        Assert.Equal(["the element is on", "keeps 21 degrees"], ElementOf(model, "Heating").Descriptions);
        Assert.Equal(["the fan runs", "----"], ElementOf(model, "Cooling").Descriptions);
    }

    /// <summary>
    ///     Validates the colors of a declaration: a fill, a line color with <c>##</c> or <c>line:</c>, and a line style;
    ///     a later declaration replaces them, but only one that opens it again replaces those of a state that a declaration
    ///     has opened. A history (<c>H[H]</c>) opens no state.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_Colors_AreRead()
    {
        // Act
        var model = Parse("state A #FFDDDD\nstate B ##blue\nstate C #lightgreen;line:red {\n}\nstate D #pink : text\nstate E ##[dashed]blue\nstate A\nstate C : more\nstate C #pink"
            + "\nstate F #pink {\n}\nstate F {\n}\nstate G #pink {\n}\nstate G ##blue begin\nend state"
            + "\nA --> H[H]\nstate H #pink\nA --> I[H*]\nstate I #pink : words\nA --> J[H]\nstate J #pink {\n}\nstate J");

        // Assert
        Assert.Null(ElementOf(model, "A").Colors);
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), ElementOf(model, "B").Colors!.Line);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), ElementOf(model, "C").Colors!.Line);
        Assert.True(ElementOf(model, "C").IsComposite);
        Assert.Equal(["text"], ElementOf(model, "D").Descriptions);
        Assert.Null(ElementOf(model, "F").Colors);
        Assert.Equal((null, new Rgba32(0, 0, 0xFF, 255)), (ElementOf(model, "G").Colors!.Back, ElementOf(model, "G").Colors!.Line));
        Assert.All(["D", "H", "I", "J"], name => Assert.Equal(new Rgba32(0xFF, 0xC0, 0xCB, 255), ElementOf(model, name).Colors?.Back));
        Assert.Equal((new Rgba32(0, 0, 0xFF, 255), LinePattern.Dashed), (ElementOf(model, "E").Colors!.Line!.Value, ElementOf(model, "E").Colors!.Pattern!.Value));
    }

    /// <summary>
    ///     Validates that the last block of a composite state gives its color, or none, as in PlantUML; a declaration
    ///     without a block does not change it.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="green">The green of the expected color, or null for no color.</param>
    [Theory]
    [InlineData("state A {\nstate X\n}\nstate A #yellow", null)]
    [InlineData("state A #pink {\nstate X\n}\nstate A {\nstate Y\n}", null)]
    [InlineData("state A #pink {\nstate X\n}\nstate A #yellow", 0xC0)]
    [InlineData("state A.X\nstate A #yellow", 0xFF)]
    public void PlantUmlStateParser_Parse_ColorOfACompositeState_IsThatOfItsLastBlock(string body, int? green)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(green, (int?)ElementOf(model, "A").Colors?.Back?.G);
    }

    /// <summary>
    ///     Validates the notes: on each side of a state, on the last transition, floating with an alias (and linked), and
    ///     on the last element.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_Notes_AreAttached()
    {
        // Act
        var model = Parse("A --> B : go\nnote on link : buffered\nnote left of A : left\nnote right of B\nline one\nline two\nend note\nnote \"shared\" as N\nN --> A\nstate D\nnote bottom : last");

        // Assert
        var notes = model.Notes;
        Assert.Same(model.Transitions[0], notes[0].OnLink);
        Assert.Equal((NotePosition.Left, "A"), (notes[1].Position, notes[1].Target!.Id));
        Assert.Equal("line one\nline two", notes[2].Text);
        Assert.True(notes[3].IsFloating);
        Assert.Equal("N", notes[3].Id);
        Assert.True(model.Transitions[1].TouchesNote);
        Assert.Equal((NotePosition.Bottom, "D"), (notes[4].Position, notes[4].Target!.Id));
        Assert.Equal(1, model.EdgeCount);
    }

    /// <summary>
    ///     Validates that the alias of a floating note is a name like any other: in a composite state it finds the note
    ///     from the outside and from a state in it, no state can have it, and the diagram lays out.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_ScopedNoteAlias_LinksTheNote()
    {
        // Act
        var model = Parse("state A {\nnote \"x\" as A.N\nN --> B\nstate C {\nN --> D\n}\n}");
        var scene = model.Layout(Context());
        var ex = Assert.Throws<PlantUmlException>(() => Parse("state A {\nnote \"x\" as N\nstate C {\nstate N\n}\n}"));

        // Assert
        var note = Assert.Single(model.Notes);
        Assert.Equal("A.N", note.Id);
        Assert.Same(note, model.Transitions[0].From);
        Assert.Equal("A.B", model.Transitions[0].To.Id);
        Assert.Same(note, model.Transitions[1].From);
        Assert.NotEmpty(scene.Items);
        Assert.Equal((5, "'N' is a note, not a state"), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates dotted names: they make the composite states around them, which are found by their whole names from
    ///     everywhere, and another separator or none may stand in for the dot. PlantUML reads the declarations again after
    ///     the last separator is set, so a dotted name before that is one more state.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_DottedNames_MakeCompositeStates()
    {
        // Act
        var model = Parse("state A.B\nstate \"see\" as A.C\nstate D {\nA.B --> A.C\nA.B : text\n}\nstate E.F {\nstate G\n}\nstate \"h.i\"");
        var other = Parse("set separator ::\nstate A::B.C");
        var changed = Parse("state A.B\nset separator none\nstate D.E");

        // Assert
        Assert.Equal(["A", "A.B", "A.C", "D", "E", "E.F", "E.F.G", "h", "h.i"], model.Elements.Select(e => e.Id));
        Assert.Equal(["see", "text"], [model.Elements[2].Display, .. model.Elements[1].Descriptions]);
        Assert.Equal(["E"], model.Elements.Where(e => e.IsImplied).Select(e => e.Id));
        Assert.Equal(["A", "A::B.C"], other.Elements.Select(e => e.Id));
        Assert.Equal(["A", "B", "A.B", "D.E"], changed.Elements.Select(e => e.Display));
    }

    /// <summary>
    ///     Validates that the transitions are read after all declarations: a state is where a statement declares it, also
    ///     when a transition before it has its name. The elements stay in the order in which the text names them.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="ids">The expected ids, in order.</param>
    [Theory]
    [InlineData("Browser --> Cache\nstate Server {\nstate Cache\n}", "Browser|Server|Server.Cache")]
    [InlineData("state Active {\nRunning --> Paused\n}\nstate Paused", "Active|Active.Running|Paused")]
    [InlineData("[*] --> Idle\nstate Active {\nIdle : waits\nIdle --> Busy\n}", ".start.|Active|Active.Idle|Active.Busy")]
    [InlineData("A.B --> C\nstate A {\nstate B\n}", "A|A.B|C")]
    [InlineData("A --> B\nC --> A\nstate C\nstate B\nstate A", "A|B|C")]
    [InlineData("state A {\nB --> F\n}\nstate F {\nstate D\n}", "A|A.B|F|F.D")]
    [InlineData("F --> G\nstate A {\nstate F {\nstate D\n}\n}", "A|A.F|G|A.F.D")]
    [InlineData("A --> P\nstate P {\nX --> Y\nstate Y\n--\nU --> V\nstate V\n}", "A|P|P.X|P.Y|P.CONC1.U|P.CONC1.V")]
    public void PlantUmlStateParser_Parse_TransitionBeforeADeclaration_FindsTheState(string body, string ids)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(ids, string.Join('|', model.Elements.Select(e => e.Id)));
    }

    /// <summary>
    ///     Validates one name in several composite states or frames: as in PlantUML, a declaration takes the state of that
    ///     name while there is only one, and gets its own once a transition or a block of that name has made a second. The
    ///     regions after a separator stay in the state that the block had first.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="ids">The expected ids, in order.</param>
    [Theory]
    [InlineData("state Cart {\nstate Open\n}\nstate Order {\nstate Open\n}", "Cart|Cart.Open|Order")]
    [InlineData("state Cart {\nstate Open\n}\nOrder.Open --> Cart\nstate Order {\nstate Open\n}\nstate Payment {\nstate Open\n}", "Cart|Cart.Open|Order|Order.Open|Payment|Payment.Open")]
    [InlineData("state Cart {\nstate Open\n}\nstate Order {\nstate Open\n}\nstate Payment {\nstate Open\n}\nCart.Open --> Order.Open", "Cart|Cart.Open|Order|Order.Open|Payment|Payment.Open")]
    [InlineData("frame Cart {\nstate Open\n}\nframe Order {\nstate Open\n}\nframe Payment {\nstate Open\n}\nCart.Open --> Order.Open", "Cart|Cart.Open|Order|Order.Open|Payment|Payment.Open")]
    [InlineData("state Cart {\nframe Open {\nstate X\n}\n}\nCart.Open --> Order.Open\nframe Order {\nstate Open {\nstate Y\n}\n}\nstate Payment {\nframe Open {\nA --> B\n}\n}", "Cart|Cart.Open|Cart.Open.X|Order|Order.Open|Cart.Open.Y|Payment|Payment.Open|Payment.Open.A|Payment.Open.B")]
    [InlineData("state Login {\nstate Order\n}\nstate Order {\nstate Order\n}", "Login|Login.Order|Order|Login.Order.Order|Order.Order")]
    [InlineData("state Login {\nstate Order\n}\nstate Order {\nstate Order\n}\nLogin --> Order", "Login|Login.Order|Order|Login.Order.Order|Order.Order")]
    [InlineData("state Login {\nstate Order\n}\nframe Order {\nstate Order\n}", "Login|Login.Order|Order|Login.Order.Order|Order.Order")]
    [InlineData("state Login {\nstate Shop\n}\nframe Shop {\nstate Shop\nstate Order\n}\nLogin --> Shop", "Login|Login.Shop|Shop|Login.Shop.Shop|Shop.Shop|Login.Shop.Order")]
    [InlineData("state Login {\nstate Order\n}\nstate Order {\nstate Order\n--\nstate Bill\n}", "Login|Login.Order|Order|Login.Order.Order|Order.Order|Login.Order.CONC1.Bill")]
    public void PlantUmlStateParser_Parse_NameInSeveralCompositeStates_GetsAStateInEach(string body, string ids)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(ids, string.Join('|', model.Elements.Select(e => e.Id)));
    }

    /// <summary>
    ///     Validates what a state has that a declaration gets only once a transition has made a second one of its name: its
    ///     shown name, its kind, and the note after it; the colors and the description went to the first state. A frame has
    ///     all that its opener gives.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_StateOfALaterReading_TakesItsNameKindAndNote()
    {
        // Act
        var model = Parse("state Cart {\nstate Open\nstate Way\nstate Box\n}\nstate Payment {\nstate \"Is open\" as Open #red : text\nnote right : last\nstate Way <<choice>>\nframe \"The box\" as Box <<s>> #red {\n}\n}\nCart.Open --> Order.Open\nCart.Way --> Order.Way\nCart.Box --> Order.Box\nstate Order {\n}");

        // Assert
        var (open, way, box) = (ElementOf(model, "Payment.Open"), ElementOf(model, "Payment.Way"), ElementOf(model, "Payment.Box"));
        Assert.Equal(("Is open", StateKind.State, false), (open.Display, open.Kind, open.IsImplied));
        Assert.Null(open.Colors);
        Assert.Empty(open.Descriptions);
        Assert.Same(open, model.Notes.Single().Target);
        Assert.Equal(StateKind.Choice, way.Kind);
        Assert.Equal(("The box", true, "s"), (box.Display, box.IsFrame, box.Stereotypes.Single()));
        Assert.NotNull(box.Colors);
        Assert.Equal(["text"], ElementOf(model, "Cart.Open").Descriptions);
    }

    /// <summary>
    ///     Validates that the notes on states, composite states, frames, pseudo-states and notes find the one of their
    ///     composite state when several have its name, before and after the declarations, and that the three readings make
    ///     no note and no state twice.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="ids">The expected ids, in order.</param>
    /// <param name="notes">The text of every note and what it is on, in order.</param>
    [Theory]
    [InlineData("note left of Order.Open : a\nstate Cart {\nstate Open\n}\nstate Order {\nstate Open\n}\nnote right of Cart.Open : b\nCart.Open --> Order.Open\nnote top of Order : c", "Cart|Cart.Open|Order|Order.Open", "a on Order.Open|b on Cart.Open|c on Order")]
    [InlineData("state Cart {\nframe Open {\nstate X\n}\n}\nCart.Open --> Order.Open\nframe Order {\nstate Open {\nstate Y\n}\nnote left of Open : a\n}\nnote right of Cart.Open : b", "Cart|Cart.Open|Cart.Open.X|Order|Order.Open|Cart.Open.Y", "a on Order.Open|b on Cart.Open")]
    [InlineData("state Cart {\nstate Way <<choice>>\n}\nstate Order {\nstate Way <<choice>>\nnote left : a\nnote right : b\n}\nCart.Way --> Order.Way\nnote right of Cart.Way : c", "Cart|Cart.Way|Order|Order.Way", "a on Order.Way|b on a|c on Cart.Way")]
    [InlineData("state Cart {\nstate Open\nnote \"m\" as N\nnote left of N : a\n}\nstate Order {\nstate Open {\nstate X\n}\nnote left of Open : b\nnote left : c\n}\nCart.N --> Order.Open", "Cart|Cart.Open|Order|Order.Open|Cart.Open.X", "m|a on m|b on Order.Open|c on b")]
    public void PlantUmlStateParser_Parse_NotesOnSharedNames_AreOnTheirOwn(string body, string ids, string notes)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(ids, string.Join('|', model.Elements.Select(e => e.Id)));
        Assert.Equal(notes, string.Join('|', model.Notes.Select(n => n.Target is null ? n.Text : $"{n.Text} on {(n.Target as StateNote)?.Text ?? n.Target.Id}")));
    }

    /// <summary>
    ///     Validates that the history of a composite state that only a dotted name makes gives it the title of a declared
    ///     one, as in PlantUML.
    /// </summary>
    /// <param name="history">The history.</param>
    [Theory]
    [InlineData("Work[H]")]
    [InlineData("Work[H*]")]
    public void PlantUmlStateParser_Parse_HistoryOfANameInADottedName_DeclaresTheCompositeState(string history)
    {
        // Act
        var model = Parse($"Start0 --> {history}\nstate Work.Run {{\nstate Fast\n}}");

        // Assert
        Assert.False(ElementOf(model, "Work").IsImplied);
    }

    /// <summary>
    ///     Validates that the notes are read last: a note finds a state and a floating note finds its links whatever their
    ///     order is, a note without a target goes to the state that a statement declared last, and a note on a link to
    ///     the last transition that is not one of a note.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_NotesBeforeADeclaration_FindTheirStates()
    {
        // Act
        var model = Parse("note right of B : early\nA --> B\nA --> N : go\nnote on link : first\nstate D\nB : text\nnote left : last\nnote \"floating\" as N\nstate P {\nstate B\n}");

        // Assert
        Assert.Equal(["A", "B", "D"], model.Elements.Where(e => e.Id != "P").Select(e => e.Id));
        Assert.Equal(["early", "first", "last", "floating"], model.Notes.Select(n => n.Text));
        Assert.Equal(["B", null, "D", null], model.Notes.Select(n => n.Target?.Id));
        Assert.Same(model.Transitions[0], model.Notes[1].OnLink);
        Assert.Same(model.Notes[3], model.Transitions[1].To);
    }

    /// <summary>
    ///     Validates the shown name of a second declaration: a state takes the one it gives, or its name; only the title
    ///     that a composite state has from its block stays.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="display">The expected shown name of the first state.</param>
    [Theory]
    [InlineData("state \"Long\" as A\nstate A", "A")]
    [InlineData("state A\nstate \"Long\" as A", "Long")]
    [InlineData("state \"Long\" as A\nA : text\nA --> B", "Long")]
    [InlineData("state \"Long\" as A {\nstate X\n}\nstate A", "Long")]
    [InlineData("state \"Long\" as A\nstate A {\nstate X\n}", "Long")]
    [InlineData("A --> B : go\nstate \"Long\" as A {\nstate X\n}", "Long")]
    [InlineData("state \"Long\" as A {\nstate X\n}\nstate \"Late\" as A", "Long")]
    [InlineData("state \"First\" as A\nstate A {\nstate X\n}\nstate A", "A")]
    [InlineData("frame \"Long\" as A {\nstate X\n}\nstate A", "A")]
    [InlineData("state \"Long\" as A {\nstate X\n}\nframe \"Late\" as A {\n}\nstate A", "Long")]
    public void PlantUmlStateParser_Parse_SecondDeclaration_GivesTheShownName(string body, string display)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(display, model.Elements[0].Display);
    }

    /// <summary>
    ///     Validates that a reason names a state and a note as they are written, also in a concurrent region, whose name
    ///     is not in the text.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the error.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("state P {\nstate A\n--\nnote \"x\" as N\nnote \"y\" as N\n}", 6, "the name 'N' is already used")]
    [InlineData("state P {\nstate A\n--\nstate B\nstate B.C\n}", 6, "the state 'B' is declared without states, so it cannot hold one")]
    [InlineData("state P {\nstate A\n--\nstate B\nB --> C.D\n}", 6, "'C' is not declared as a composite state, so it cannot hold 'D'")]
    [InlineData("C --> X\nC.D --> X", 3, "the state 'C' is declared without states, so it cannot hold one")]
    public void PlantUmlStateParser_Parse_StateInAReason_IsNamedAsWritten(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
        Assert.DoesNotContain('\n', ex.Hint!);
    }

    /// <summary>
    ///     Validates the common statements: <c>hide empty description</c>, page texts, the direction, <c>scale</c>, the
    ///     layout skin parameters, and the state skin parameters.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_CommonStatements_AreRead()
    {
        // Act
        var model = Parse("hide empty description\ntitle Door\nleft to right direction\nscale 2\nskinparam nodesep 50\nskinparam stateBackgroundColor #EEEEFF\nskinparam stateStartColor green\nA --> B");

        // Assert
        Assert.True(model.HideEmptyDescription);
        Assert.Equal("Door", model.Title);
        Assert.Equal((SvekRankDir.LeftToRight, 2.0, 50.0), (model.RankDir, model.Scale!.Factor!.Value, model.NodeSep!.Value));
        Assert.Equal(new Rgba32(0xEE, 0xEE, 0xFF, 255), model.Theme[SkinElement.State].Fill);
        Assert.Equal(new Rgba32(0, 0x80, 0, 255), model.Theme[SkinElement.StateStart].Fill);
    }

    /// <summary>
    ///     Validates that a transition may start with a cross, on both sides of the arrow, with a style, a direction, a
    ///     label and a pseudo-state, as in PlantUML: the cross, a small or a large letter, stands in a circle.
    /// </summary>
    /// <param name="transition">The transition.</param>
    /// <param name="expected">Its two ends.</param>
    /// <param name="label">The label.</param>
    [Theory]
    [InlineData("A x-> B", "A>B", null)]
    [InlineData("A x-left[bold]-> B : go", "A>B", "go")]
    [InlineData("A x-->B", "A>B", null)]
    [InlineData("[*] x-[#red]-> A", ".start.>A", null)]
    [InlineData("A <-x B", "B>A", null)]
    [InlineData("A <--x [*] : x", ".start.>A", "x")]
    [InlineData("A X--> B", "A>B", null)]
    [InlineData("A X-left[#red]-> B : go", "A>B", "go")]
    [InlineData("A <--X B", "B>A", null)]
    [InlineData("[*] X--> A", ".start.>A", null)]
    [InlineData("X X--> B", "X>B", null)]
    [InlineData("A x--> ==b==", "A>b", null)]
    [InlineData("==b== X--> A", "b>A", null)]
    [InlineData("==b== <--x A", "A>b", null)]
    [InlineData("A X-->==b==", "A>b", null)]
    [InlineData("state S {\nstate In <<entryPoint>>\n}\nA x--> In : go", "A>S.In", "go")]
    [InlineData("state S {\nstate Out <<outputPin>>\n}\nB <--X Out", "S.Out>B", null)]
    public void PlantUmlStateParser_Parse_CrossAtTheStart_StandsInACircle(string transition, string expected, string? label)
    {
        // Act
        var read = Parse($"state A\n{transition}").Transitions.Single();

        // Assert
        Assert.Equal((expected, label), ($"{read.From.Id}>{read.To.Id}", read.Label));
        Assert.Equal((LinkDecor.CircleCross, LinkDecor.Arrow), (read.TailDecor, read.HeadDecor));
    }

    /// <summary>
    ///     Validates that a statement that is not drawn is refused at its line: a circle at the end of a transition, a
    ///     <c>remove</c> with a regular expression, and what PlantUML leaves out: a description of a
    ///     frame, and every text of a symbol that shows none, in a declaration, before it, after it, or in a name.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A -->o B", 3, "the circle at the end of a transition is not drawn")]
    [InlineData("state J <<join>>\nJ : text", 4, "the text of the fork or join 'J' is not drawn; this symbol shows no text")]
    [InlineData("state C <<choice>> : text\nC : more", 3, "the text of the choice 'C' is not drawn; this symbol shows no text")]
    [InlineData("state \"text\" as C <<choice>>", 3, "the text of the choice 'C' is not drawn; this symbol shows no text")]
    [InlineData("state C as \"text\" <<end>>", 3, "the text of the end 'C' is not drawn; this symbol shows no text")]
    [InlineData("state C <<junction>>\nstate \"text\" as C", 4, "the text of the junction 'C' is not drawn; this symbol shows no text")]
    [InlineData("state \"some text\" <<history*>>", 3, "the text of the deep history 'some text' is not drawn; this symbol shows no text")]
    [InlineData("state S {\nstate C <<start>>\nC : text\n}", 5, "the text of the start 'S.C' is not drawn; this symbol shows no text")]
    [InlineData("state R <<sdlreceive>>\nR : text", 4, "the text of the received signal 'R' is not drawn; this symbol shows only its name")]
    [InlineData("R : text\nstate R <<sdlreceive>>", 3, "the text of the received signal 'R' is not drawn; this symbol shows only its name")]
    [InlineData("frame F {\nstate X\n}\nF : text", 6, "the description of the frame 'F' is not drawn")]
    [InlineData("F : text\nframe F {\nstate X\n}", 4, "the description of the frame 'F' is not drawn")]
    public void PlantUmlStateParser_Parse_UnsupportedStatement_IsRefused(string statement, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("[*] --> A\n" + statement));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that a blank text of a symbol that shows none is read: PlantUML leaves nothing out.
    /// </summary>
    /// <param name="statement">The statement.</param>
    [Theory]
    [InlineData("state \" \" as C <<choice>>")]
    [InlineData("state C as \" \" <<fork>>")]
    [InlineData("state \"\\n \\t\" as C <<end>>")]
    [InlineData("state C <<choice>> : ")]
    [InlineData("state C <<history>>\nC : \\n")]
    [InlineData("state C <<history>>\nC : \uE100\uE111")]
    [InlineData("state C <<sdlreceive>>\nC : ")]
    public void PlantUmlStateParser_Parse_BlankTextOfASymbol_IsRead(string statement)
    {
        // Act
        var model = Parse("[*] --> C\n" + statement);

        // Assert
        Assert.NotEqual(StateKind.State, model.Elements.Single(e => e.Id == "C").Kind);
    }

    /// <summary>
    ///     Validates that a text after a blank one is refused at its own line.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_TextAfterABlankOne_IsRefusedAtItsLine()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("state C <<choice>> : \nC : text"));

        // Assert
        Assert.Equal((3, "the text of the choice 'C' is not drawn; this symbol shows no text"), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates the located syntax errors: an arrow that is not a transition, an unclosed composite state, a
    ///     closing brace without a composite state, a transition between concurrent regions, also those at the top of the
    ///     diagram, a state of another one, a statement of another diagram, a bad color, a state without a name, a state
    ///     named like a floating note, a floating note named like a state, a frame that is not closed, one with something
    ///     else before its brace, one with the name of a note, and a point that is in no composite state.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the error.</param>
    [Theory]
    [InlineData("A --> B\nA ..> B", 3)]
    [InlineData("A --> B\nA --* B", 3)]
    [InlineData("state A {\nB --> C", 2)]
    [InlineData("A --> B\n}", 3)]
    [InlineData("state A {\nstate B\n--\nstate C\n}\nB --> C", 7)]
    [InlineData("state A {\nstate B\n--\nstate C\n}\nC --> D", 7)]
    [InlineData("state A\n--\nstate B\nB --> A", 5)]
    [InlineData("[*] --> ==b==\n--\n==b== --> C", 4)]
    [InlineData("state A\n--\nstate A", 4)]
    [InlineData("state A\n--\nstate B\n}", 5)]
    [InlineData("state A\n--\nstate B\n--\nnote right of B : x", 6)]
    [InlineData("state P <<entryPoint>>", 2)]
    [InlineData("state A\nstate P <<EXPANSIONOUTPUT>>", 3)]
    [InlineData("A --> B\nclass C", 3)]
    [InlineData("state A #notacolor", 2)]
    [InlineData("state \nA --> B", 2)]
    [InlineData("A --> B\nstate A junk", 3)]
    [InlineData("state A\nA \"1\" --> B : go", 3)]
    [InlineData("state A\nA --> \"1\" B", 3)]
    [InlineData("note \"x\" as N\nstate N", 3)]
    [InlineData("state A\nnote \"x\" as A\nnote \"y\" as A", 3)]
    [InlineData("state A {\nstate B\n}\nnote \"x\" as A", 5)]
    [InlineData("state B\nnote \"x\" as A\nstate A {\n}", 4)]
    [InlineData("state A\nstate A.B", 3)]
    [InlineData("state B\nA.C --> B", 3)]
    [InlineData("state A.", 2)]
    [InlineData("state A\nset separator ab", 3)]
    [InlineData("state A {\nstate B\n--\nstate B\n}", 5)]
    [InlineData("A --> B\nframe F {\nstate C", 3)]
    [InlineData("A --> B\nframe F $tag {\n}", 3)]
    [InlineData("A --> B\nframe begin", 3)]
    [InlineData("note \"x\" as N\nframe N {\n}", 3)]
    [InlineData("state A\ntogether {\nstate B\n}", 3)]
    public void PlantUmlStateParser_Parse_Errors_AreLocated(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.False(string.IsNullOrEmpty(ex.Hint));
    }

    /// <summary>
    ///     Validates the bars between two or more equals signs: a bar for each name, which a transition also finds by the
    ///     plain name; a name in use is not made a bar.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_Bars_AreMadeByTransitions()
    {
        // Act
        var model = Parse("[*] --> ==b==\n===b=== --> A : go\nb --> C\n==A== --> ==\u00C9t\u00E9_1==\nstate X {\n[*] -> ==in==\n}");

        // Assert
        Assert.Equal(["b", "\u00C9t\u00E9_1", "X.in"], model.Elements.Where(e => e.Kind == StateKind.ForkJoin).Select(e => e.Id));
        Assert.Equal([(".start.", "b"), ("b", "A"), ("b", "C"), ("A", "\u00C9t\u00E9_1"), ("X..start.X", "X.in")], model.Transitions.Select(t => (t.From.Id, t.To.Id)));
        Assert.Equal(StateKind.State, ElementOf(model, "A").Kind);
    }

    /// <summary>
    ///     Validates the regions at the top of the diagram: each has its own start, a state is in the region it is written
    ///     in, also after a composite state with regions, and one without states has an empty one.
    /// </summary>
    /// <param name="separator">The separator.</param>
    [Theory]
    [InlineData("--")]
    [InlineData("||")]
    [InlineData("----")]
    public void PlantUmlStateParser_Parse_RegionsAtTheTop_HoldTheirStates(string separator)
    {
        // Act
        var model = Parse($"[*] --> A\n{separator}\n[*] --> B\nstate C {{\nstate D\n--\nstate E\n}}\nstate F\n{separator}\n{separator}\nnote \"n\" as N");

        // Assert
        Assert.Equal([null, null, 1, 1, 1, 0, 1, 1, 2], model.Elements.Select(e => e.Region?.Index));
        Assert.Equal([".start.", "A", "CONC1..start.CONC1", "CONC1.B", "CONC1.C", "CONC1.C.D", "CONC1.C.CONC2.E", "CONC1.F", "CONC3"], model.Elements.Select(e => e.Id));
        Assert.Equal((3, null), (model.Notes[0].Region!.Index, model.Notes[0].Region!.Owner));
        Assert.Equal((0, true, false), (ElementOf(model, "CONC1.B").Depth, ElementOf(model, "CONC3").IsComposite, ElementOf(model, "CONC3").IsCluster));
        Assert.Contains(model.Layout(Context()).Items, i => i.Id == "CONC3" && i.Role == "state-separator");
    }

    /// <summary>
    ///     Validates that a region after a separator without states is a box without a name, as in PlantUML, also in a
    ///     frame, in a state in a state, and when another state's name or a note on a link is all that is written in it.
    ///     The part before the first separator has no box.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="boxes">The ids of the boxes without a name, in order.</param>
    [Theory]
    [InlineData("state O {\nstate I\n--\n}", "O.CONC1")]
    [InlineData("state O {\nstate I\n||\n}", "O.CONC1")]
    [InlineData("state O {\n--\nstate I\n}", "")]
    [InlineData("state O {\n--\n}", "O.CONC1")]
    [InlineData("state O {\n--\n--\n}", "O.CONC1 O.CONC2")]
    [InlineData("state O {\nstate I\n--\n--\nstate J\n--\n}", "O.CONC1 O.CONC3")]
    [InlineData("state O {\nstate I\n--\nnote \"x\" as N\n}", "")]
    [InlineData("state O {\nstate I\n--\nstate M {\n--\n}\n}", "O.CONC1.M.CONC2")]
    [InlineData("state O {\nstate I\nstate J\nI --> J\n--\nnote on link : x\n}", "O.CONC1")]
    [InlineData("state O {\nstate I\n--\n}\nstate O {\nstate J\n--\n}\nI --> P", "O.CONC1 O.CONC2")]
    [InlineData("frame F {\nstate I\n--\n}", "F.CONC1")]
    [InlineData("state I\n--\nstate O {\nstate J\n--\n}\n--", "CONC1.O.CONC2 CONC3")]
    public void PlantUmlStateParser_Parse_RegionWithoutStates_IsABoxWithoutAName(string body, string boxes)
    {
        // Act
        var model = Parse(body);

        // Assert
        var ids = boxes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(ids, model.Elements.Where(e => e.Display == " ").Select(e => e.Id));
        var items = model.Layout(Context()).Items;
        Assert.All(ids, id => Assert.Contains(items, i => i.Id == id && i.Role == "state-separator"));
    }

    /// <summary>
    ///     Validates that the box of a region without states counts as a state of the diagram.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_Parse_TooManyRegionsWithoutStates_AreRefused()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("state O {\n--\n--\n--\n}", new PlantUmlLimits { MaxNodes = 3 }));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 5), (ex.Code, ex.Line));
    }

    /// <summary>
    ///     Validates that a pseudo-state or a symbol becomes a state when a later block, a history or a frame opens it,
    ///     as in PlantUML, and shows its text then.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("state A <<choice>>\nstate A {\nstate B\n}")]
    [InlineData("state \"text\" as A <<fork>>\nA : more\nstate A {\nstate B\n}")]
    [InlineData("state A <<sdlreceive>> : text\nC --> A[H]")]
    [InlineData("state A <<join>>\nframe A {\nstate B\n}")]
    [InlineData("A --> C\nstate X {\nstate A {\nstate B\n}\n}")]
    [InlineData("state A <<choice>> {\nstate B\n}")]
    public void PlantUmlStateParser_Parse_LaterBlock_MakesACompositeState(string body)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal((StateKind.State, true), model.Elements.Where(e => e.Id is "A" or "X.A").Select(e => (e.Kind, e.IsCluster)).Single());
        Assert.NotEmpty(model.Layout(Context()).Items);
    }

    /// <summary>
    ///     Validates that a declaration with the stereotype of a pseudo-state leaves a composite state as it is, as in
    ///     PlantUML, also one of another composite state.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("state A {\n}\nstate A <<end>>")]
    [InlineData("state B {\nstate A {\nstate X\n}\n}\nstate C {\nstate A <<end>>\n}")]
    public void PlantUmlStateParser_Parse_PseudoStereotypeOfACompositeState_LeavesIt(string body)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal((StateKind.State, true), model.Elements.Where(e => e.Display == "A").Select(e => (e.Kind, e.IsComposite)).Single());
    }

    /// <summary>
    ///     Validates that a reason names a pseudo-state as it is written, not by its id, and a note by its text: a start,
    ///     an end, a history, a deep history and a note in another concurrent region than the state they are linked to.
    /// </summary>
    /// <param name="transition">The transition.</param>
    /// <param name="names">The names of its ends in the reason.</param>
    [Theory]
    [InlineData("[*] --> X", "'[*]' and 'X'")]
    [InlineData("X --> [*]", "'X' and '[*]'")]
    [InlineData("X --> [H]", "'X' and '[H]'")]
    [InlineData("X --> [H*]", "'X' and '[H*]'")]
    [InlineData("N --> X\nnote as N\none\ntwo\nend note", "'one two' and 'X'")]
    public void PlantUmlStateParser_Parse_PseudoStateInAReason_IsNamedAsWritten(string transition, string names)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("state C {\nstate X\n--\n" + transition + "\n}"));

        // Assert
        Assert.Equal((5, 1), (ex.Line, ex.Column));
        Assert.Equal(names + " are in different concurrent regions; a transition cannot leave a concurrent region", ex.Message);
    }

    /// <summary>
    ///     Validates that the limits fail closed at the statement that crosses them: the states and notes, the
    ///     transitions, a text length, and the nesting of composite states.
    /// </summary>
    /// <param name="limit">The limit.</param>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line that crosses the limit.</param>
    [Theory]
    [InlineData("MaxNodes", "state A\nstate B\nnote \"n\" as N", 4)]
    [InlineData("MaxEdges", "A --> B\nB --> A\nA --> A", 4)]
    [InlineData("MaxLabelLength", "state A\nA : a description far too long", 3)]
    [InlineData("MaxLabelLength", "state A\nframe F <<a stereotype far too long>> {\n}", 3)]
    [InlineData("MaxNestingDepth", "state A {\nstate B {\nstate C {\n}\n}\n}", 4)]
    [InlineData("MaxNestingDepth", "state X\nstate A.B.C.D", 3)]
    [InlineData("MaxNestingDepth", "state X\nX --> A.B.C.D.E", 3)]
    [InlineData("MaxNestingDepth", "frame A {\nstate B {\nframe C {\n}\n}\n}", 4)]
    public void PlantUmlStateParser_Limits_FailClosedAtTheLine(string limit, string body, int line)
    {
        // Arrange
        var limits = limit switch
        {
            "MaxNodes" => new PlantUmlLimits { MaxNodes = 2 },
            "MaxEdges" => new PlantUmlLimits { MaxEdges = 2 },
            "MaxLabelLength" => new PlantUmlLimits { MaxLabelLength = 10 },
            _ => new PlantUmlLimits { MaxNestingDepth = 2 },
        };

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body, limits));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.DoesNotContain("PlantUmlLimits", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates the concurrent separator test: two or more dashes or bars, nothing else.
    /// </summary>
    [Fact]
    public void PlantUmlStateParser_IsConcurrentSeparator_RecognizesDashesAndBars()
    {
        // Act / Assert
        Assert.True(StateParser.IsConcurrentSeparator("--"));
        Assert.True(StateParser.IsConcurrentSeparator("||||"));
        Assert.False(StateParser.IsConcurrentSeparator("-"));
        Assert.False(StateParser.IsConcurrentSeparator("-|"));
        Assert.False(StateParser.IsConcurrentSeparator("-->"));
    }
}
