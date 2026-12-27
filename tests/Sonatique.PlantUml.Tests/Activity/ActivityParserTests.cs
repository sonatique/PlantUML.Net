using System.Globalization;
using Sonatique.PlantUml.Activity;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Activity;

/// <summary>
///     Unit tests for the <c>ActivityParser</c> unit: the statements of an activity diagram of the new syntax, their
///     errors, the refusal of what is not drawn, and their limits.
/// </summary>
public class ActivityParserTests
{
    /// <summary>
    ///     Validates the actions: one line, several lines, a color, and the start, stop and end nodes.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Actions_ReadTextColorAndNodes()
    {
        // Act
        var model = ActivityTestHelpers.Parse("start\n:one;\n#pink:two\nlines;\nstop\n:three;\nend");

        // Assert
        var items = model.Root.Items;
        Assert.IsType<ActivityStart>(items[0]);
        Assert.Equal("one", Assert.IsType<ActivityAction>(items[1]).Text);
        var two = Assert.IsType<ActivityAction>(items[2]);
        Assert.Equal("two\nlines", two.Text);
        Assert.Equal(new Rgba32(0xFF, 0xC0, 0xCB, 255), two.Colors!.Back);
        Assert.IsType<ActivityStop>(items[3]);
        Assert.IsType<ActivityEnd>(items[5]);
        Assert.Equal(4, items[2].Location.Line);
    }

    /// <summary>
    ///     Validates the outline that the stereotypes of an action choose: the case and hyphens do not matter, the first
    ///     name of an outline counts, and an icon is one only alone.
    /// </summary>
    /// <param name="statement">The action.</param>
    /// <param name="shape">The outline.</param>
    [Theory]
    [InlineData(":a; <<input>>", "Input")]
    [InlineData(":a; << Trigger >>", "Input")]
    [InlineData(":a; <<output>>", "Output")]
    [InlineData(":a; <<send-signal>>", "Output")]
    [InlineData(":a; <<procedure>>", "Procedure")]
    [InlineData(":a; <<load>>", "Load")]
    [InlineData(":a; <<SAVE>>", "Save")]
    [InlineData(":a; <<continuous>>", "Continuous")]
    [InlineData(":a; <<task>>", "Task")]
    [InlineData(":a; <<object>>", "Task")]
    [InlineData(":a; <<objectSignal>>", "ObjectSignal")]
    [InlineData(":a; <<acceptEvent>>", "AcceptEvent")]
    [InlineData(":a; <<timeEvent>>", "TimeEvent")]
    [InlineData(":a; <<icon>>", "Icon")]
    [InlineData(":a; <<x>> <<icon>>", "Box")]
    [InlineData(":a; <<in put>>", "Box")]
    [InlineData(":a; <<x>> <<save>><<load>> [[http://a.b]]", "Save")]
    [InlineData(":a\nb; <<input>>", "Input")]
    [InlineData("#red:a\nb; <<input>>", "Input")]
    [InlineData("<<input>> :a;", "Box")]
    [InlineData("#red <<x>> <<input>>:a;", "Box")]
    [InlineData("<<input>> :a; <<save>>", "Save")]
    [InlineData("<<x>> :a; <<icon>>", "Icon")]
    public void PlantUmlActivityParser_Stereotype_ChoosesTheOutline(string statement, string shape)
    {
        // Act
        var action = Assert.IsType<ActivityAction>(ActivityTestHelpers.Parse(statement).Root.Items.Single());

        // Assert
        Assert.Equal(shape, action.Shape.ToString());
        Assert.StartsWith("a", action.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates the colors in the stereotypes of an action: they win over the colors before the colon, and a later
    ///     one over an earlier one. A stereotype before the colon has no effect.
    /// </summary>
    /// <param name="statement">The action.</param>
    /// <param name="back">The fill.</param>
    /// <param name="line">The outline, or null for the theme's.</param>
    /// <param name="text">The text color, or null for the theme's.</param>
    [Theory]
    [InlineData("#blue:a; <<#red>>", "#red", null, null)]
    [InlineData("#blue;line:green:a; <<input>> <<#red>>", "#red", "#green", null)]
    [InlineData("#blue:a; <<##red>> <<###green>>", "#blue", "#red", "#green")]
    [InlineData("#blue <<#red;line:green>> :a;", "#blue", null, null)]
    public void PlantUmlActivityParser_ColorsInStereotypes_Win(string statement, string back, string? line, string? text)
    {
        // Act
        var colors = Assert.IsType<ActivityAction>(ActivityTestHelpers.Parse(statement).Root.Items.Single()).Colors!;

        // Assert
        static Rgba32? Color(string? name) => name is null ? null : SkinParams.TryParseColor(name, out var color) ? color : throw new ArgumentException(name);
        Assert.Equal((Color(back), Color(line), Color(text)), (colors.Back, colors.Line, colors.Text));
    }

    /// <summary>
    ///     Validates the ifs: the test, the labels, the elseif branches and the else branch.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_If_ReadsBranchesAndLabels()
    {
        // Act
        var model = ActivityTestHelpers.Parse("if (a?) then (yes)\n:x;\nelseif (b?) then (also)\n:y;\nelse (no)\n:z;\nendif\nif (c) is (on) then\nendif");

        // Assert
        var branches = Assert.IsType<ActivityIf>(model.Root.Items[0]);
        Assert.Equal(["a?", "b?"], branches.Thens.Select(t => t.Test));
        Assert.Equal(["yes", "also"], branches.Thens.Select(t => t.LabelPositive.Label));
        Assert.Equal("no", branches.Else!.LabelPositive.Label);
        Assert.Equal("z", Assert.IsType<ActivityAction>(branches.Else.List.Items.Single()).Text);
        var second = Assert.IsType<ActivityIf>(model.Root.Items[1]);
        Assert.Equal("on", second.Thens[0].LabelPositive.Label);
    }

    /// <summary>
    ///     Validates the loops: a while with its labels and backward action, and a repeat with its test, labels and
    ///     backward action.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Loops_ReadTestsLabelsAndBackward()
    {
        // Act
        var model = ActivityTestHelpers.Parse("while (more?) is (yes)\n:work;\nbackward :rest;\nendwhile (no)\nrepeat :first;\n:again;\nbackward :retry;\nrepeat while (fail?) is (yes) not (no)");

        // Assert
        var loop = Assert.IsType<ActivityWhile>(model.Root.Items[0]);
        Assert.Equal(("more?", "yes", "rest"), (loop.Test, loop.Yes, loop.Backward?.Text));
        Assert.Equal("no", loop.OutLink.Label);
        var repeat = Assert.IsType<ActivityRepeat>(model.Root.Items[1]);
        Assert.Equal(("first", "fail?", "yes", "no", "retry"), (repeat.Start?.Text, repeat.Test, repeat.Yes, repeat.Out, repeat.Backward?.Text));
    }

    /// <summary>
    ///     Validates the forks and splits: their branches, a merge, and the label of the end.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ForksAndSplits_ReadBranchesAndEnds()
    {
        // Act
        var model = ActivityTestHelpers.Parse("fork\n:a;\nfork again\n:b;\nfork again\n:c;\nend fork {all}\nfork\n:d;\nfork again\n:e;\nend merge\nsplit\n:f;\nsplit again\n:g;\nend split");

        // Assert
        var fork = Assert.IsType<ActivityFork>(model.Root.Items[0]);
        Assert.Equal(3, fork.Branches.Count);
        Assert.Equal(("{all}", ActivityForkStyle.Fork), (fork.Label, fork.Style));
        Assert.Equal(ActivityForkStyle.Merge, Assert.IsType<ActivityFork>(model.Root.Items[1]).Style);
        Assert.Equal(2, Assert.IsType<ActivitySplit>(model.Root.Items[2]).Branches.Count);
    }

    /// <summary>
    ///     Validates the arrows: a label, a color and a style lead into the next instruction.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Arrows_LeadIntoTheNextInstruction()
    {
        // Act
        var model = ActivityTestHelpers.Parse(":a;\n-> sent;\n:b;\n-[#blue,dashed]-> reply;\n:c;");

        // Assert
        var items = model.Root.Items;
        Assert.Equal("sent", items[1].InLink.Label);
        Assert.Equal("reply", items[2].InLink.Label);
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), items[2].InLink.Color);
        Assert.Equal(ActivityLinkStyle.Dashed, items[2].InLink.Style);
    }

    /// <summary>
    ///     Validates that the text of an arrow runs to the next line with a semicolon, also over an action, that the
    ///     indent of its lines goes, and that a double semicolon leaves one.
    /// </summary>
    /// <param name="arrow">The lines between two actions.</param>
    /// <param name="label">The label of the arrow into the second action.</param>
    [Theory]
    [InlineData("  -> one\n    two\n  lines;", "one\n  two\nlines")]
    [InlineData("-> one\n:x;", "one\n:x")]
    [InlineData("-> one\n\ntwo;", "one\n\ntwo")]
    [InlineData("-> a\\nb;", "a\\nb")]
    [InlineData("-> a;;", "a;")]
    [InlineData("->;", null)]
    public void PlantUmlActivityParser_ArrowText_RunsToTheSemicolon(string arrow, string? label)
    {
        var model = ActivityTestHelpers.Parse(":a;\n" + arrow + "\n:b;");

        Assert.Equal(["a", "b"], model.Root.Items.Cast<ActivityAction>().Select(a => a.Text));
        Assert.Equal(label, model.Root.Items[1].InLink.Label);
    }

    /// <summary>
    ///     Validates that an arrow keeps each of its colors with its own style, and that of two colors in one part the
    ///     last counts.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ArrowWithSeveralColors_KeepsEachWithItsStyle()
    {
        var link = ActivityTestHelpers.Parse(":a;\n-[#red;#lime,#blue,DASHED;hidden]-> t;\n:b;").Root.Items[1].InLink;

        Assert.Equal((new Rgba32(0xFF, 0, 0, 255), ActivityLinkStyle.Normal, "t"), (link.Color, link.Style, link.Label));
        Assert.Equal([(new Rgba32(0, 0, 0xFF, 255), ActivityLinkStyle.Dashed), (null, ActivityLinkStyle.Hidden)], link.MoreColors);
    }

    /// <summary>
    ///     Validates that <c>link</c> colors the next arrow, also the one out of a loop just before.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Link_ColorsTheNextArrow()
    {
        var items = ActivityTestHelpers.Parse("while (a)\n:x;\nendwhile (no)\nlink #red\n:b;\nlink #blue;\n:c;").Root.Items;

        Assert.Equal((new Rgba32(0xFF, 0, 0, 255), "no"), (((ActivityWhile)items[0]).OutLink.Color, ((ActivityWhile)items[0]).OutLink.Label));
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), items[2].InLink.Color);
    }

    /// <summary>
    ///     Validates that a line with a dash or a star is an action, also when it looks like an arrow that PlantUML does
    ///     not read, and that a stereotype gives it its colors and no other shape.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="text">The text of the action.</param>
    [Theory]
    [InlineData("- one", "one")]
    [InlineData("* two", "two")]
    [InlineData("** three", "* three")]
    [InlineData("-four", "four")]
    [InlineData("- five;", "five;")]
    [InlineData("-", "")]
    [InlineData("--> go;", "-> go;")]
    [InlineData("-down-> go;", "down-> go;")]
    [InlineData("-[red]-> go;", "[red]-> go;")]
    [InlineData("-[wavy]->", "[wavy]->")]
    [InlineData("- a : b -> c", "a : b -> c")]
    [InlineData("- six <<input>>", "six")]
    [InlineData("- seven <<#red>>", "seven")]
    public void PlantUmlActivityParser_ListLine_IsAnAction(string line, string text)
    {
        var action = Assert.IsType<ActivityAction>(ActivityTestHelpers.Parse(":a;\n" + line).Root.Items[1]);

        Assert.Equal(text, action.Text);
        Assert.Equal(line.Contains("#red", StringComparison.Ordinal) ? new Rgba32(0xFF, 0, 0, 255) : null, action.Colors?.Back);
    }

    /// <summary>
    ///     Validates the tests that have several lines, with their labels. Such a test has no <c>is</c>.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_TestsOfSeveralLines_KeepTheirLines()
    {
        var items = ActivityTestHelpers.Parse(
            "if (one\ntwo?) then (yes\nsir)\n:x;\n(in\nto) elseif (b\n  c) is (d) then\n:y;\nelse (n\no)\nendif\nrepeat\n:z;\nrepeat while (more\n  work?) is (yes\nplease)").Root.Items;

        var block = Assert.IsType<ActivityIf>(items[0]);
        Assert.Equal(["one\ntwo?", "b\n  c) is (d"], block.Thens.Select(t => t.Test));
        Assert.Equal(["yes\nsir", null], block.Thens.Select(t => t.LabelPositive.Label));
        Assert.Equal(("in\nto", "n\no"), (block.Thens[1].InLabel.Label, block.Else!.LabelPositive.Label));
        var loop = Assert.IsType<ActivityRepeat>(items[1]);
        Assert.Equal(("more\nwork?", "yes\nplease"), (loop.Test, loop.Yes));
    }

    /// <summary>
    ///     Validates that a test has at most 50 lines after its first. The second line of a longer one is no statement.
    /// </summary>
    /// <param name="lines">The number of lines after the first.</param>
    /// <param name="isRead">Whether the test is read.</param>
    [Theory]
    [InlineData(50, true)]
    [InlineData(51, false)]
    public void PlantUmlActivityParser_TestOfManyLines_EndsWithin50(int lines, bool isRead)
    {
        var body = "start\nif (a\n" + string.Concat(Enumerable.Repeat("x\n", lines - 1)) + "b) then\nendif";

        var refused = Record.Exception(() => ActivityTestHelpers.Parse(body)) as PlantUmlException;

        Assert.Equal(isRead ? null : 4, refused?.Line);
    }

    /// <summary>
    ///     Validates <c>elseif</c> with a value, and the arrows in the parentheses of its labels.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ElseIfWithAValue_ReadsTheValueAndTheArrow()
    {
        var block = Assert.IsType<ActivityIf>(ActivityTestHelpers.Parse("if (a) then\n(-[#red]->in) elseif (b?) is (2) then (-[#blue]->)\nelseif (c) then (-[#lime]-> x)\nendif").Root.Items[0]);

        Assert.Equal(["a", "b?", "c"], block.Thens.Select(t => t.Test));
        Assert.Equal(("in", new Rgba32(0xFF, 0, 0, 255)), (block.Thens[1].InLabel.Label, block.Thens[1].InLabel.Color));
        Assert.Equal(("2", new Rgba32(0, 0, 0xFF, 255)), (block.Thens[1].LabelPositive.Label, block.Thens[1].LabelPositive.Color));
        Assert.Equal((" x", new Rgba32(0, 0xFF, 0, 255)), (block.Thens[2].LabelPositive.Label, block.Thens[2].LabelPositive.Color));
    }

    /// <summary>
    ///     Validates a switch: its test, the labels of its cases, their instructions, and the arrows out of them. A case
    ///     may be empty, and a note goes to the switch when its case has no instruction yet.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Switch_ReadsCases()
    {
        // Act
        var model = ActivityTestHelpers.Parse("switch (which?)\nnote right: n\ncase (one\\ntwo)\n:x;\n-> out;\ncase (b)c)\ncase ()\n:y;\n:z;\nendswitch\n:end;");

        // Assert
        var block = Assert.IsType<ActivitySwitch>(model.Root.Items[0]);
        Assert.Equal("which?", block.Test);
        Assert.Equal(["one\\ntwo", "b)c", null], block.Cases.Select(c => c.LabelPositive.Label));
        Assert.Equal([1, 0, 2], block.Cases.Select(c => c.List.Items.Count));
        Assert.Equal(["out", null, null], block.Cases.Select(c => c.Special!.Label));
        Assert.Equal("n", Assert.Single(block.Notes).Text);
        Assert.Equal((1 + 3 + 1, 1 + (3 * 2) + 1), (model.NodeCount, model.EdgeCount));
    }

    /// <summary>
    ///     Validates break, label and goto: they are instructions without a node of their own, and a break anywhere in a
    ///     while loop is known to it.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_BreakLabelAndGoto_AreRead()
    {
        // Act
        var model = ActivityTestHelpers.Parse("label again.1;\nwhile (a)\nfork\nbreak;\nend fork\nendwhile\nstop\nwhile (b)\nendwhile\nstop\ngoto again.1");

        // Assert
        var items = model.Root.Items;
        Assert.Equal([typeof(ActivityLabel), typeof(ActivityWhile), typeof(ActivityStop), typeof(ActivityWhile), typeof(ActivityGoto)], items.Select(i => i.GetType()));
        Assert.Equal(("again.1", "again.1"), (((ActivityLabel)items[0]).Name, ((ActivityGoto)items[4]).Name));
        Assert.Null(((ActivityWhile)items[1]).SpecialOut);
        Assert.NotNull(((ActivityWhile)items[3]).SpecialOut);
        Assert.Equal(4, model.NodeCount);
    }

    /// <summary>
    ///     Validates the end of a backward: on its line, the first semicolon with only a stereotype or the text of the
    ///     arrow after it; without one, the next line that ends an action.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="label">The label.</param>
    /// <param name="outgoing">The text of the arrow out of it, or null.</param>
    [Theory]
    [InlineData("backward :a;", "a", null)]
    [InlineData("backward :a;b;", "a;b", null)]
    [InlineData("backward :a; (out)", "a", "out")]
    [InlineData("backward :a;(b;c)", "a", "b;c")]
    [InlineData("backward :a;(out);", "a;(out)", null)]
    [InlineData("backward :a; <<x>> (-> o (p))", "a", " o (p)")]
    [InlineData("backward :a; <<x>> b;", "a; <<x>> b", null)]
    [InlineData("(in) backward :a; ()", "a", " ")]
    [InlineData("backward : a\n  b\n\n    c;", "a\n  b\n\n    c", null)]
    [InlineData("backward :\nrepeat\nend;", "\nrepeat\nend", null)]
    public void PlantUmlActivityParser_Backward_EndsAsInPlantUml(string statement, string label, string? outgoing)
    {
        // Act
        var model = ActivityTestHelpers.Parse($"repeat\n:x;\n{statement}\nrepeat while (a)");

        // Assert
        var repeat = Assert.IsType<ActivityRepeat>(Assert.Single(model.Root.Items));
        Assert.Equal((label, outgoing), (repeat.Backward?.Text, repeat.Incoming2.Label));
    }

    /// <summary>
    ///     Validates the texts of a repeat while that hold parentheses: the form with the most labels counts.
    /// </summary>
    /// <param name="statement">What follows <c>repeat while</c>.</param>
    /// <param name="test">The test.</param>
    /// <param name="yes">The text of the arrow back, or null.</param>
    /// <param name="exit">The text of the arrow out, or null.</param>
    /// <param name="back">The text after an arrow at the end, or null.</param>
    [Theory]
    [InlineData("(a) is (b (c))", "a", "b (c)", null, null)]
    [InlineData("(a (b)) is (c (d)) not (e (f))", "a (b)", "c (d)", "e (f)", null)]
    [InlineData("(a) not (b (c)) -> d (e)", "a", null, "b (c)", "d (e)")]
    [InlineData("(a) not (b) is (c)", "a", null, "b) is (c", null)]
    [InlineData("(a) not (b) is (c) not (d)", "a) not (b", "c", "d", null)]
    [InlineData("(a) is (b) (c)", "a", "b) (c", null, null)]
    [InlineData("(a) is ()", "a) is (", null, null, null)]
    [InlineData("(a) -> (b)", "a) -> (b", null, null, null)]
    [InlineData("(a (b)) -> c", "a (b)", null, null, "c")]
    public void PlantUmlActivityParser_RepeatWhile_ReadsParenthesesAsInPlantUml(string statement, string test, string? yes, string? exit, string? back)
    {
        // Act
        var model = ActivityTestHelpers.Parse($"repeat\n:x;\nrepeat while {statement}");

        // Assert
        var repeat = Assert.IsType<ActivityRepeat>(Assert.Single(model.Root.Items));
        Assert.Equal((test, yes, exit, back), (repeat.Test, repeat.Yes, repeat.Out, repeat.Incoming1.Label));
    }

    /// <summary>
    ///     Validates that the text before a backward or an elseif may hold parentheses.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_TextBeforeAKeyword_MayHoldParentheses()
    {
        // Act
        var items = ActivityTestHelpers.Parse("repeat\n:x;\n(a (b))backward :c;\nrepeat while (d)\nif (e) then\n(f (g)) elseif (h) then\n(i (j)) else if (k) then\nendif").Root.Items;

        // Assert
        Assert.Equal("a (b)", ((ActivityRepeat)items[0]).Incoming1.Label);
        Assert.Equal(["f (g)", "i (j)"], ((ActivityIf)items[1]).Thens.Skip(1).Select(t => t.InLabel.Label));
    }

    /// <summary>
    ///     Validates that a color in a stereotype after a test, a loop or an end colors that part.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ColorInAStereotype_ColorsThePart()
    {
        var red = new Rgba32(0xFF, 0, 0, 255);
        var items = ActivityTestHelpers.Parse(
            "if (a) then (b) <<#red>>\nelseif (c) <<#blue>> <<#red>>\nendif <<x>> <<#red>>\nwhile (d) <<#red;line:blue>>\nendwhile\nrepeat <<#red>>\nrepeat while (e) <<x>>\nrepeat\nrepeat while (f) <<#red>>\nswitch (g) <<#red>>\ncase (h)\ncase (i)\nendswitch <<#red>>\n#red:switch (j)\ncase (k)\nendswitch").Root.Items;

        var branches = (ActivityIf)items[0];
        Assert.All(branches.Thens.Append(branches.Else!), then => Assert.Equal(red, then.Color));
        Assert.Equal(red, ((ActivityWhile)items[1]).Color);
        Assert.Equal((red, null), (((ActivityRepeat)items[2]).Color, ((ActivityRepeat)items[2]).ExitColor));
        Assert.Equal((null, red), (((ActivityRepeat)items[3]).Color, ((ActivityRepeat)items[3]).ExitColor));
        Assert.Equal((red, red), (((ActivitySwitch)items[4]).Color, ((ActivitySwitch)items[4]).EndColor));
        Assert.Equal((red, null), (((ActivitySwitch)items[5]).Color, ((ActivitySwitch)items[5]).EndColor));
    }

    /// <summary>
    ///     Validates that a color before a test, a loop or a connector stays with it, and that any other colored line is
    ///     an action, also one that ends like an action.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ColorBeforeAKeyword_StaysWithIt()
    {
        var red = new Rgba32(0xFF, 0, 0, 255);
        var items = ActivityTestHelpers.Parse(
            "#red:if (a) then\n#red:elseif (b) then\nendif\n#red:while (c)\nendwhile\n#red:repeat\nrepeat while (d)\n#red:(B)\n#red:a;\n#red:if (e);\n#red:start\nx;").Root.Items;

        Assert.All(((ActivityIf)items[0]).Thens, then => Assert.Equal(red, then.Color));
        Assert.Equal(red, ((ActivityWhile)items[1]).Color);
        Assert.Equal(red, ((ActivityRepeat)items[2]).Color);
        Assert.Equal(red, ((ActivitySpot)items[3]).Fill);
        Assert.Equal(["a", "if (e)", "start\nx"], items.Skip(4).Cast<ActivityAction>().Select(a => a.Text));
        Assert.All(items.Skip(4).Cast<ActivityAction>(), a => Assert.Equal(red, a.Colors!.Back));
    }

    /// <summary>
    ///     Validates that only a semicolon ends an action, whatever its other lines end with.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ActionLineWithAnyEnd_GoesOn()
    {
        var items = ActivityTestHelpers.Parse(":x\n<code>\ny **b**\n</code>\nz;\n:List<S>\nb|\nc];").Root.Items;

        Assert.Equal(["x\n<code>\ny **b**\n</code>\nz", "List<S>\nb|\nc]"], items.Cast<ActivityAction>().Select(a => a.Text));
    }

    /// <summary>
    ///     Validates the new keywords in capitals with the line ends of Windows, on a computer that is set to Turkish,
    ///     where the small letter of I is not i.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_CapitalsInTurkish_AreRead()
    {
        const string Body = "IF (a\nb) THEN (c)\nELSEIF (d) IS (e) THEN\nENDIF\nLINK #WHITE\n:f;\n-[#INDIGO;HIDDEN]->\nSPLIT\nSPLITAGAIN\nSPLITEND\nREPEAT\nREPEATWHILE (g\nh) IS (i)\n#INDIGO:IF (j) THEN\nENDIF\n" +
            "LABEL İi\n#INDIGO:SWITCH (k)\nCASE (l)\nWHILE (m)\nBREAK\nBACKWARD :n\no;\nENDWHILE\nENDSWITCH\nGOTO İi";
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            var items = ActivityTestHelpers.Parse(Body.Replace("\n", "\r\n", StringComparison.Ordinal)).Root.Items;

            Assert.Equal(["a\nb", "d"], ((ActivityIf)items[0]).Thens.Select(t => t.Test));
            Assert.Equal(new Rgba32(0xFF, 0xFF, 0xFF, 255), items[1].InLink.Color);
            Assert.Equal(ActivityLinkStyle.Hidden, items[2].InLink.MoreColors[0].Style);
            Assert.Equal(("g\nh", "i"), (((ActivityRepeat)items[3]).Test, ((ActivityRepeat)items[3]).Yes));
            Assert.Equal(new Rgba32(0x4B, 0, 0x82, 255), ((ActivityIf)items[4]).Thens[0].Color);
            Assert.Equal((((ActivityLabel)items[5]).Name, new Rgba32(0x4B, 0, 0x82, 255)), (((ActivityGoto)items[7]).Name, ((ActivitySwitch)items[6]).Color));
            Assert.Equal((true, "n\no"), (((ActivityWhile)((ActivitySwitch)items[6]).Cases[0].List.Items[0]).HasBreak, ((ActivityWhile)((ActivitySwitch)items[6]).Cases[0].List.Items[0]).Backward?.Text));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates the keywords of two words that are written in one.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_KeywordsInOneWord_AreRead()
    {
        var items = ActivityTestHelpers.Parse(
            "fork\nforkagain\nendfork\nfork\nforkend\nfork\nendmerge\nsplit\nsplitagain\nendsplit\nsplit\nsplitend\nwhile (a)\nwhileend\nrepeat\nrepeatwhile (b)\ngroup g\n:a;\nendgroup").Root.Items;

        Assert.Equal(
            [typeof(ActivityFork), typeof(ActivityFork), typeof(ActivityFork), typeof(ActivitySplit), typeof(ActivitySplit), typeof(ActivityWhile), typeof(ActivityRepeat), typeof(ActivityGroup)],
            items.Select(i => i.GetType()));
        Assert.Equal(2, ((ActivityFork)items[0]).Branches.Count);
    }

    /// <summary>
    ///     Validates the swimlanes: their order, their colors, and the swimlane of each instruction.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Swimlanes_ReadOrderColorsAndPlacement()
    {
        // Act
        var model = ActivityTestHelpers.Parse("|A|\nstart\n:one;\n|#AntiqueWhite|B|\n:two;\n|A|\n:three;");

        // Assert
        Assert.Equal(["A", "B"], model.Lanes.Select(l => l.Name));
        Assert.Equal(new Rgba32(0xFA, 0xEB, 0xD7, 255), model.Lanes[1].Fill);
        Assert.Equal(["A", "A", "B", "A"], model.Root.Items.Select(i => i.Lane!.Name));
    }

    /// <summary>
    ///     Validates the notes, the connectors, the groups, and the end of a flow.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_NotesConnectorsGroupsAndKill_AreRead()
    {
        // Act
        var model = ActivityTestHelpers.Parse("partition Work {\n:a;\nnote right: hi\nfloating note left\nfree\nend note\n}\n(A)\n:b;\nkill");

        // Assert
        var group = Assert.IsType<ActivityGroup>(model.Root.Items[0]);
        Assert.Equal("Work", group.Title);
        var notes = group.Body.Items[0].Notes;
        Assert.Equal([ActivityNotePosition.Right, ActivityNotePosition.Left], notes.Select(n => n.Position));
        Assert.Equal([false, true], notes.Select(n => n.Floating));
        Assert.Equal("A", Assert.IsType<ActivitySpot>(model.Root.Items[1]).Text);
        Assert.True(Assert.IsType<ActivityAction>(model.Root.Items[2]).Killed);
    }

    /// <summary>
    ///     Validates the head of a group: its frame, its title, and its color. A color may stand before the title or
    ///     after it, a stereotype is not shown, and the title may be missing.
    /// </summary>
    /// <param name="head">The first line of the group.</param>
    /// <param name="frame">The expected frame.</param>
    /// <param name="title">The expected title.</param>
    /// <param name="fill">The expected color, or null.</param>
    [Theory]
    [InlineData("partition Work {", "Partition", "Work", null)]
    [InlineData("group Work", "Group", "Work", null)]
    [InlineData("package \"My work\" {", "Package", "My work", null)]
    [InlineData("Rectangle Work {", "Rectangle", "Work", null)]
    [InlineData("card Work #red {", "Card", "Work", "#FF0000")]
    [InlineData("partition #red Work {", "Partition", "Work", "#FF0000")]
    [InlineData("partition #red Work #blue {", "Partition", "Work", "#FF0000")]
    [InlineData("partition #red #blue Work {", "Partition", "#blue Work", "#FF0000")]
    [InlineData("partition #1 Work {", "Partition", "#1 Work", null)]
    [InlineData("partition Work <<x>> {", "Partition", "Work", null)]
    [InlineData("group \"a << b\" #red <<x>> <<y>> {", "Group", "a << b", "#FF0000")]
    [InlineData("card Work <<>> {", "Card", "Work <<>>", null)]
    [InlineData("package <<x>> {", "Package", "", null)]
    [InlineData("partition ##red x {", "Partition", "##red x", null)]
    [InlineData("card ##red {", "Card", "##red", null)]
    [InlineData("partition #red ##blue x {", "Partition", "##blue x", "#FF0000")]
    [InlineData("rectangle #red {", "Rectangle", "", "#FF0000")]
    [InlineData("partition {", "Partition", "", null)]
    [InlineData("package (Work) {", "Package", "Work", null)]
    [InlineData("partition :Work: {", "Partition", "Work", null)]
    [InlineData("card [Work] #red {", "Card", "Work", "#FF0000")]
    [InlineData("card ((Work)) {", "Card", "(Work)", null)]
    [InlineData("card (Work] {", "Card", "(Work]", null)]
    [InlineData("rectangle \"[Work]\" {", "Rectangle", "[Work]", null)]
    public void PlantUmlActivityParser_Group_ReadsFrameTitleAndColor(string head, string frame, string title, string? fill)
    {
        // Act
        var model = ActivityTestHelpers.Parse($"start\n{head}\n:a;\nend group");

        // Assert
        var group = Assert.IsType<ActivityGroup>(model.Root.Items[1]);
        Assert.Equal((frame, title, fill), (group.Frame.ToString(), group.Title, group.Fill is { } c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : null));
    }

    /// <summary>
    ///     Validates that a group without a brace is drawn as one with braces, whatever closes it.
    /// </summary>
    /// <param name="end">The last line of the group.</param>
    [Theory]
    [InlineData("end group")]
    [InlineData("endgroup")]
    [InlineData("groupend")]
    [InlineData("end partition")]
    [InlineData("end group;")]
    [InlineData("}")]
    public void PlantUmlActivityParser_GroupWithoutABrace_IsDrawnAsOneWithBraces(string end) =>
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\ngroup one {\n:a;\n}\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\ngroup one\n:a;\n{end}\n@enduml"));

    /// <summary>
    ///     Validates that blanks belong to the name and to the title of a swimlane, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_BlanksInASwimlane_BelongToIt()
    {
        // Act
        var model = ActivityTestHelpers.Parse("|A| Sales\n:a;\n| A |\n:b;\n| |\n:c;");

        // Assert
        Assert.Equal([("A", " Sales"), (" A ", " A "), (" ", " ")], model.Lanes.Select(l => (l.Name, l.Display)));
    }

    /// <summary>
    ///     Validates the settings: the page texts, the skin parameters, and the scale.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Settings_ReadPageTextsSkinParamsAndScale()
    {
        // Act
        var model = ActivityTestHelpers.Parse("title Flow\nheader Draft\nfooter Page\ncaption Fig\nlegend\nKey\nendlegend\nscale 1.5\nskinparam activityBackgroundColor #00FF00\nstart");

        // Assert
        Assert.Equal(("Flow", "Draft", "Page", "Fig", "Key"), (model.Page.Title!.Text, model.Page.Header!.Text, model.Page.Footer!.Text, model.Page.Caption!.Text, model.Page.Legend!.Text));
        Assert.Equal(1.5, model.Scale!.Factor);
        Assert.Equal(new Rgba32(0, 0xFF, 0, 255), model.Theme[SkinElement.Activity].Fill);
    }

    /// <summary>
    ///     Validates that a statement that is not drawn is refused at its line, with what to do.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="hint">The start of what to do.</param>
    [Theory]
    [InlineData("hide x", 3, "'hide x' is not drawn", "")]
    [InlineData("-> x;\nlabel here", 3, "no arrow is drawn for the text 'x'", "write it after the label")]
    [InlineData("-> x;\nstop\n-> y;", 5, "no arrow is drawn for the text 'y'", "remove the text")]
    [InlineData("-> x\n:b;\n-> y;", 3, "no arrow is drawn for the text 'x...'", "the text goes on to the first line that ends with a semicolon")]
    [InlineData("switch (a)\ncase (b)\n-> x;\n:c;\nendswitch", 5, "an arrow has room for one text: 'x' comes after 'b'", "remove one")]
    public void PlantUmlActivityParser_UnsupportedStatement_IsRefused(string statement, int line, string reason, string hint)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Draw(":a;\n" + statement + "\n:d;"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
        Assert.StartsWith(hint, ex.Hint ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a jump and a break that go nowhere, and a note at one of them, are refused at their line with
    ///     the reason.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData(":a;\ngoto b", 3, "there is no label 'b' to go to")]
    [InlineData("label B\n:a;\ngoto b\n:c;\ngoto B", 4, "there is no label 'b' to go to")]
    [InlineData(":a;\nbreak\n:b;", 3, "'break' is outside a loop")]
    [InlineData("while (a)\nendwhile\nif (b) then\nbreak\nendif", 5, "'break' is outside a loop")]
    [InlineData("fork\n:a;\nbreak\nfork again\n:b;\nend fork", 4, "'break' is outside a loop")]
    [InlineData("partition p {\nbreak\n}", 3, "'break' is outside a loop")]
    [InlineData("switch (a)\ncase (b)\n:c;\nbreak\nendswitch\nnote right: n", 7, "the 'break' in line 5 takes no note")]
    [InlineData("fork\n:a;\nfork again\nlabel b\nnote right: n\nend fork", 6, "the 'label' in line 5 takes no note")]
    [InlineData(":a;\nlabel b\ngoto b\nnote right\nn\nend note", 5, "the 'goto' in line 4 takes no note")]
    public void PlantUmlActivityParser_JumpWithoutAnAim_IsRefused(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse(body));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, reason), (ex.Code, ex.Line, ex.Message));
        Assert.False(string.IsNullOrEmpty(ex.Hint));
    }

    /// <summary>
    ///     Validates that a break inside a loop or a switch is read, also in a block within it.
    /// </summary>
    /// <param name="body">The statements.</param>
    [Theory]
    [InlineData("while (a)\nif (b) then\nbreak\nendif\nendwhile")]
    [InlineData("repeat\nfork\n:a;\nbreak\nfork again\n:b;\nend fork\nrepeat while (c)")]
    [InlineData("switch (a)\ncase (b)\n:c;\nbreak\nendswitch")]
    [InlineData("switch (a)\ncase (b)\npartition p {\n:c;\nbreak\n}\nendswitch")]
    public void PlantUmlActivityParser_BreakInALoopOrASwitch_IsRead(string body) =>
        Assert.Null(Record.Exception(() => ActivityTestHelpers.Draw(body)));

    /// <summary>
    ///     Validates that only a semicolon ends an action: a line before it may end with a sign that chose a shape in
    ///     older versions of PlantUML, or with an address, a stereotype or a table.
    /// </summary>
    /// <param name="line">The first line of the action.</param>
    /// <param name="text">Its text in the drawing.</param>
    [Theory]
    [InlineData("a|", "a|")]
    [InlineData("a<", "a<")]
    [InlineData("a >", "a >")]
    [InlineData("a/", "a/")]
    [InlineData("a]", "a]")]
    [InlineData("a }", "a }")]
    [InlineData("a <b>b</b>", "a b")]
    [InlineData("see [[http://a.b x]]", "see x")]
    [InlineData("| a |", "a")]
    [InlineData("a <<x>>", "a \u00ABx\u00BB")]
    [InlineData("a; <<x>> c", "a; \u00ABx\u00BB c")]
    [InlineData("a; <<x>> [[http://a.b]] <<y>>", "a; \u00ABx\u00BB http://a.b \u00ABy\u00BB")]
    public void PlantUmlActivityParser_LineBeforeTheLast_MayEndWithAnySign(string line, string text)
    {
        foreach (var start in new[] { ":", "#pink:", "start\n:" })
        {
            var scene = ActivityTestHelpers.Draw($"{start}{line}\nb; <<input>>\n:c;");
            Assert.Equal([text, "b", "c"], ActivityTestHelpers.Texts(scene, "activity-text").Select(t => t.Text.Trim()));
        }
    }

    /// <summary>
    ///     Validates that a stereotype before the colon of an action ends at the first brackets before a colon, as in
    ///     PlantUML, and changes nothing.
    /// </summary>
    /// <param name="stereotype">The stereotype.</param>
    [Theory]
    [InlineData("<<x>>")]
    [InlineData("<<a>> <<b>>")]
    [InlineData("<<a>>>")]
    [InlineData("<<<b>x</b>>>")]
    [InlineData("#pink <<a>> >>")]
    public void PlantUmlActivityParser_StereotypeBeforeTheColon_IsIgnored(string stereotype)
    {
        var scene = ActivityTestHelpers.Draw(stereotype + " :a;");
        Assert.Equal(["a"], ActivityTestHelpers.Texts(scene, "activity-text").Select(t => t.Text));
        Assert.Equal("activity", PlantUmlDocument.Parse($"@startuml\n{stereotype} :a;\n@enduml").DiagramType);
    }

    /// <summary>
    ///     Validates that a table, a tag and an icon at the end of a line of an action are its text.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_ActionThatEndsWithATableOrATag_IsRead()
    {
        var scene = ActivityTestHelpers.Draw(":| a |\n| b |;\n:c <&star>;\n:<b>d</b>;");
        Assert.Equal(["a", "b", "c", "d"], ActivityTestHelpers.Texts(scene, "activity-text").Select(t => t.Text.Trim()));
    }

    /// <summary>
    ///     Validates that a malformed or misplaced statement fails with a located syntax error and a hint.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the error (the diagram starts at line 2).</param>
    [Theory]
    [InlineData(":a;\nelse\n:b;", 3)]
    [InlineData("if (x) then\n:a;", 2)]
    [InlineData(":a;\nendwhile", 3)]
    [InlineData(":never closed\nstop", 2)]
    [InlineData("fork again", 2)]
    [InlineData(":a;\n|Late|\n:b;", 3)]
    [InlineData("package P\n:a;", 2)]
    [InlineData("card P {\n:a;\nend group now", 4)]
    [InlineData("card P {\n:a;\ngroupend now", 4)]
    [InlineData(":a;\nrectangle", 3)]
    [InlineData(":a;\npartition{\n:b;\n}", 3)]
    [InlineData(":a;\ncase (b)", 3)]
    [InlineData(":a;\nendswitch", 3)]
    [InlineData(":a;\nswitch b", 3)]
    [InlineData("switch (a)\ncase b\nendswitch", 3)]
    [InlineData("switch (a)\nendswitch", 3)]
    [InlineData("switch (a)\n:b;\ncase (c)\nendswitch", 3)]
    [InlineData("start\nswitch (a)\ncase (b)\n:c;", 3)]
    [InlineData(":a;\nlabel", 3)]
    [InlineData(":a;\nlabel two words", 3)]
    [InlineData(":a;\ngoto a-b", 3)]
    [InlineData("while (a)\nbreak now\nendwhile", 3)]
    [InlineData("repeat\nbackward :a\nrepeat while (b)", 3)]
    [InlineData("repeat\n(a) backward b;\nrepeat while (b)", 3)]
    [InlineData("repeat\nbackward :a;\nbackward :b;\nrepeat while (c)", 4)]
    [InlineData(":a;\nbackward :b\nc;", 3)]
    public void PlantUmlActivityParser_InvalidStatements_FailLocated(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse(body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.False(string.IsNullOrEmpty(ex.Hint));
    }

    /// <summary>
    ///     Validates that the limits of nodes, edges, nesting and label length are enforced while reading.
    /// </summary>
    [Fact]
    public void PlantUmlActivityParser_Limits_AreEnforced()
    {
        // Act
        var nodes = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse(":a;\n:b;\n:c;", new PlantUmlLimits { MaxNodes = 2 }));
        var edges = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse(":a;\n:b;\n:c;", new PlantUmlLimits { MaxEdges = 1 }));
        var notes = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse("note left: a\nnote left: b\n:c;", new PlantUmlLimits { MaxEdges = 1 }));
        var depth = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse("if (a) then\nif (b) then\nendif\nendif", new PlantUmlLimits { MaxNestingDepth = 1 }));
        var label = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Parse(":" + new string('x', 40) + ";", new PlantUmlLimits { MaxLabelLength = 10 }));

        // Assert
        Assert.All([nodes, edges, notes, depth, label], e => Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, e.Code));
        Assert.Equal(4, nodes.Line);
        Assert.Equal(3, depth.Line);
        Assert.Equal("the diagram has more than 1 arrows", edges.Message);
    }
}
