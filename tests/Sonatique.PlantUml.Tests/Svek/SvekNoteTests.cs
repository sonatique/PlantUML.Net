using System.Globalization;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Tests.Class;
using Sonatique.PlantUml.Tests.Description;
using Sonatique.PlantUml.Tests.State;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Tests of the notes of the graph diagrams: what a note is on, the row it points at, how the layout ties it to a
///     frame or to another note, and the place of every refusal.
/// </summary>
public class SvekNoteTests
{
    /// <summary>
    ///     Validates what a note without <c>of</c> is on in a class diagram: the class declared last, or the element or
    ///     note created last, also one that <c>extends</c> made.
    /// </summary>
    /// <param name="body">The diagram body, whose last note is looked at.</param>
    /// <param name="target">The id of its target, or the text of the note it is on.</param>
    [Theory]
    [InlineData("class A\nclass B\nclass A\nnote left : x", "A")]
    [InlineData("class A extends P\nnote left : x", "P")]
    [InlineData("class A\nA --> B\nnote left : x", "B")]
    [InlineData("class A\nnote left : first\nnote right : x", "first")]
    [InlineData("class A\nnote \"free\" as N\nnote right : x", "free")]
    [InlineData("class A\npackage P {\n}\nnote right : x", "A")]
    [InlineData("class A\nnote right : x\npackage A {\nclass B\n}", "A")]
    public void PlantUmlSvekNotes_WithoutOf_ClassDiagram_AreOnTheLastNode(string body, string target)
    {
        // Act
        var model = ClassTestHelpers.Parse(body);

        // Assert
        var on = model.Notes.Single(n => n.Text == "x").Target!;
        Assert.Equal(target, on is ClassNote note ? note.Text : on.Id);
        Assert.Equal(body.Contains("package A", StringComparison.Ordinal), on is ClassPackage);
    }

    /// <summary>
    ///     Validates what a note without <c>of</c> is on in a description diagram: the element that is no container, or
    ///     the note, created last; a second declaration and a known end of a link change nothing.
    /// </summary>
    /// <param name="body">The diagram body, whose last note is looked at.</param>
    /// <param name="target">The id of its target, or the text of the note it is on.</param>
    [Theory]
    [InlineData("[A]\n[B]\ncomponent A\nnote left : x", "B")]
    [InlineData("[A]\n[B]\n[B] --> [A]\nnote left : x", "B")]
    [InlineData("[A]\nnode N {\nnote right : x\n}", "A")]
    [InlineData("[A]\nnote left : first\nnote right : x", "first")]
    public void PlantUmlSvekNotes_WithoutOf_DescriptionDiagram_AreOnTheLastNode(string body, string target)
    {
        // Act
        var model = DescriptionTestHelpers.Parse(body);

        // Assert
        var on = model.Notes.Single(n => n.Text == "x").Target!;
        Assert.Equal(target, on is DescriptionNote note ? note.Text : on.Id);
    }

    /// <summary>
    ///     Validates what a note without <c>of</c> is on in a state diagram: the state that a statement without a block
    ///     declared last, or the note after it.
    /// </summary>
    /// <param name="body">The diagram body, whose last note is looked at.</param>
    /// <param name="target">The id of its target, or the text of the note it is on.</param>
    [Theory]
    [InlineData("state A\nstate B {\nstate C\n}\nA --> D\nnote left : x", "C")]
    [InlineData("state A\nnote left : first\nnote right : x", "first")]
    public void PlantUmlSvekNotes_WithoutOf_StateDiagram_AreOnTheLastState(string body, string target)
    {
        // Act
        var model = StateTestHelpers.Parse(body);

        // Assert
        var on = model.Notes.Single(n => n.Text == "x").Target!;
        Assert.Equal(target, on is StateNote note ? note.Text : on.Id[(on.Id.LastIndexOf('.') + 1)..]);
    }

    /// <summary>
    ///     Validates that a note that cannot be drawn is refused at its place, and never goes to an element that the
    ///     text does not have.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("class Duck {\nage\n}\nnote left of Duck.age : t", 5, 1, "the note is on 'Duck.age', but nothing has this name")]
    [InlineData("class Duck {\nage\n}\nnote right of Duck::nope\nt\nend note", 5, 1, "no member 'nope' is drawn in 'Duck'")]
    [InlineData("class Duck {\nage\n}\nhide fields\nnote right of Duck::age\nt\nend note", 6, 1, "no member 'age' is drawn in 'Duck'")]
    [InlineData("class Duck {\nage\n}\nnote right of Duck::age : t", 5, 1, "this is not a note on the member 'Duck::age'")]
    [InlineData("class Duck {\nage\n}\nnote top of Duck::age\nt\nend note", 5, 1, "this is not a note on the member 'Duck::age'")]
    [InlineData("class Duck {\nage\n}\nnote right of Duck::\"age\" : t", 5, 1, "this is not a note on the member 'Duck::\"age\" : t'")]
    [InlineData("state A\nnote right of A::\"x\" : t", 3, 1, "this is not a note on the member 'A::\"x\" : t'")]
    [InlineData("class Duck\nnote right of Goose::age\nt\nend note", 3, 1, "the note is on 'Goose', but nothing has this name")]
    [InlineData("package P {\nclass A\n}\nnote right of P::x\nt\nend note", 5, 1, "no member 'x' is drawn in 'P'")]
    [InlineData("class A\nnote \"n\" as N\nnote right of N::x\nt\nend note", 4, 1, "no member 'x' is drawn in 'N'")]
    [InlineData("class A {\nx\n}\nnote right of A::x\nt\nend note\nnote left : u", 8, 1, "a note on a note beside a member is not drawn")]
    [InlineData("class A\nnote right of A ##[bold]red : t", 3, 17, "'note right of A ##[bold]red : t' is not a note")]
    [InlineData("class A\nnote right of A #red <<st>> : t", 3, 22, "'note right of A #red <<st>> : t' is not a note")]
    [InlineData("class A\nnote as M {\nt\n}", 3, 11, "'note as M {' is not a note")]
    [InlineData("class A\nnote \"x\" as N [[http://a.b]]", 3, 15, "'note \"x\" as N [[http://a.b]]' is not a note")]
    [InlineData("node N {\n[A]\n}\nnote bottom of M : t", 5, 1, "the note is on 'M', but nothing has this name")]
    [InlineData("[A]\nnote right of A::x\nt\nend note", 3, 1, "the elements of this diagram have no member 'x'")]
    [InlineData("state A {\nstate B\n}\nnote right of C : t", 5, 1, "the note is on 'C', but nothing has this name")]
    [InlineData("state A\nnote right of A::x\nt\nend note", 3, 1, "the elements of this diagram have no member 'x'")]
    [InlineData("state S {\nstate A\n--\nstate B\nnote right of A : t\n}", 6, 1, "the note and 'A' are in different concurrent regions")]
    [InlineData("class A\nA --> B\nnote on link : t\nnote \"n\" as N\nN .. A\nnote on link : u", 7, 1, "a second note on the same link is not drawn")]
    [InlineData("[A] --> [B]\nnote on link : t\nnote left on link : u", 4, 1, "a second note on the same link is not drawn")]
    [InlineData("state A\nA --> B\nnote on link : t\nnote on link : u", 5, 1, "a second note on the same link is not drawn")]
    public void PlantUmlSvekNotes_NotDrawn_AreRefusedAtTheirPlace(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that a note on a member points at the row of the member that is most like the text, as PlantUML
    ///     chooses it, and that nothing is found for another text.
    /// </summary>
    /// <param name="member">The member as written in the note.</param>
    /// <param name="line">The text of the row, or null.</param>
    [Theory]
    [InlineData("count", "count : int")]
    [InlineData("coun", "count : int")]
    [InlineData("total", "total")]
    [InlineData("place(item)", "place(item)")]
    [InlineData("place", "place(item)")]
    [InlineData("Count", "setCount(count : int)")]
    [InlineData("nope", null)]
    public void PlantUmlSvekNotes_RowOfAMember_IsTheBestMatch(string member, string? line)
    {
        // Arrange
        var model = ClassTestHelpers.Parse("class A {\n-subtotal\n+total\n{static} count : int\n--\nplace(item)\nsetCount(count : int)\n}");
        var image = ClassTestHelpers.Image(model, "A");
        var text = image.Draw(0, 0).OfType<SceneText>().SingleOrDefault(t => ClassTestHelpers.TextOf(t) == line);

        // Act
        var found = ((ISvekRows)image).TryGetRow(member, out var top, out var bottom);

        // Assert
        Assert.Equal(line is not null, found);
        Assert.Equal(found, text is not null && text.Baseline > top && text.Baseline < bottom);
        Assert.InRange(bottom - top, found ? 10 : 0, 25);
    }

    /// <summary>
    ///     Validates that the fields of an object, the keys of a map, and the keys of a JSON object are found in their
    ///     order, and other texts are not.
    /// </summary>
    /// <param name="body">The declaration of <c>A</c>.</param>
    [Theory]
    [InlineData("object A {\none = 1\ntwo = 2\n}")]
    [InlineData("map A {\none => 1\ntwo => 2\n}")]
    [InlineData("class C\njson A {\n\"one\": 1,\n\"two\": 2\n}")]
    public void PlantUmlSvekNotes_RowsOfObjects_AreFound(string body)
    {
        // Arrange
        var image = ClassTestHelpers.Image(ClassTestHelpers.Parse(body), "A");
        var rows = (ISvekRows)image;

        // Act / Assert
        Assert.True(rows.TryGetRow("one", out var firstTop, out var firstBottom));
        Assert.True(rows.TryGetRow("two", out var secondTop, out var secondBottom));
        Assert.False(rows.TryGetRow("three", out _, out _));
        Assert.True(firstTop > 10 && firstTop < firstBottom && firstBottom <= secondTop && secondTop < secondBottom && secondBottom <= image.Height);
    }

    /// <summary>
    ///     Validates that every note on a member points from its side at its own row, and that the notes of a side are
    ///     stacked in the order of the text without covering each other.
    /// </summary>
    /// <param name="direction">The direction of the diagram.</param>
    [Theory]
    [InlineData("top to bottom direction")]
    [InlineData("left to right direction")]
    public void PlantUmlSvekNotes_OnMembers_PointAtTheirRows(string direction)
    {
        // Arrange
        var model = ClassTestHelpers.Parse(
            $"{direction}\nclass A {{\none\ntwo\nthree\n}}\nnote right of A::one\nn1\nend note\nnote right of A::three\nn2\nend note\nnote right of A : n3\nnote left of A::two\nn4\nend note");
        var image = (ISvekRows)ClassTestHelpers.Image(model, "A");

        // Act
        var placement = Place(model.Lower(Context()));

        // Assert
        var box = BoxOf(placement, "A");
        foreach (var (text, member) in new[] { ("n1", "one"), ("n2", "three"), ("n4", "two") })
        {
            var note = placement.Notes.Single(n => n.Note.Text == text);
            Assert.True(image.TryGetRow(member, out var top, out var bottom));
            Assert.InRange(note.PointerTip.Y, box.Y + top, box.Y + bottom);
            Assert.InRange(note.PointerTip.X, box.X, box.Right);
            Assert.True(OnBorder(note.Box, note.PointerBase));
        }

        var boxes = placement.Notes.Select(n => n.Box).ToList();
        Assert.All(boxes, b => Assert.False(Overlap(b, box)));
        Assert.All(boxes.SelectMany((a, i) => boxes.Skip(i + 1).Select(b => (a, b))), pair => Assert.False(Overlap(pair.a, pair.b)));
    }

    /// <summary>
    ///     Validates how a note is joined to what is no element beside it: with a dashed line to the border of a package,
    ///     of a composite state that a link or another note crosses, and to a note, and with a pointer to another composite state and to
    ///     an element outside the frame of the note.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body, whose note <c>x</c> is looked at.</param>
    /// <param name="points">Whether the note has a pointer.</param>
    [Theory]
    [InlineData("class", "package P {\nclass A\n}\nnote right of P : x", false)]
    [InlineData("class", "class A\nnote right of A : y\nnote right : x", false)]
    [InlineData("class", "class A\npackage P {\nclass B\nnote left of A : x\n}", true)]
    [InlineData("description", "node N {\n[A]\n}\nnote bottom of N : x", false)]
    [InlineData("description", "node N {\n[A]\nnote bottom of N : x\n}", false)]
    [InlineData("state", "state S {\nstate A\n}\nnote left of S : x", true)]
    [InlineData("state", "state S {\nstate A\n}\nstate B\nB --> A\nnote left of S : x", false)]
    [InlineData("state", "state S {\nstate A\n}\nnote right of A : y\nnote left of S : x", false)]
    [InlineData("state", "state S {\nstate A\nnote right of A : y\n}\nnote left of S : x", true)]
    [InlineData("state", "state S {\nstate A\n--\nstate B\n}\nnote bottom of S : x", true)]
    [InlineData("state", "frame S {\nstate A\n}\nnote left of S : x", false)]
    public void PlantUmlSvekNotes_NotBesideAnElement_HaveALineOrAPointer(string type, string body, bool points)
    {
        // Act
        var placement = Place(Lower(type, body));

        // Assert
        var note = placement.Notes.Single(n => n.Note.Text == "x");
        Assert.Equal(points, note.PointerSide is not null);
        var tie = placement.Links.Single(l => ReferenceEquals(l.Link.From, note.Note) || ReferenceEquals(l.Link.To, note.Note));
        Assert.Equal((!points, LinkStyle.Dashed), (tie.Drawn, tie.Link.Style));
        if (!points)
        {
            var atStart = ReferenceEquals(tie.Link.From, note.Note);
            Assert.True(OnBorder(note.Box, atStart ? tie.Route[0] : tie.Route[^1]));
            var other = atStart ? tie.Link.To : tie.Link.From;
            var box = placement.Clusters.FirstOrDefault(c => ReferenceEquals(c.Cluster, other))?.Box ?? placement.Notes.Single(n => ReferenceEquals(n.Note, other)).Box;
            Assert.True(OnBorder(box, atStart ? tie.Route[^1] : tie.Route[0]));
        }
    }

    /// <summary>
    ///     Validates that the link between a note and an element or a composite state is drawn as a link when it has a label
    ///     or labels at its ends, which a pointer would lose, and that the texts are beside the line and cover neither the note nor the element.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body, with the note <c>x</c> and one link.</param>
    /// <param name="texts">The texts of the link.</param>
    [Theory]
    [InlineData("class", "class A\nnote \"x\" as N\nN .. A : why", "why")]
    [InlineData("class", "class A\nnote \"x\" as N\nA --> N : > why", "why")]
    [InlineData("class", "class A\nnote \"x\" as N\nN \"0..1\" .. A", "0..1")]
    [InlineData("class", "class A\nnote \"x\" as N\nN \"1\" .. \"*\" A : why", "1|*|why")]
    [InlineData("class", "left to right direction\nclass A\nnote \"x\" as N\nN .. \"*\" A", "*")]
    [InlineData("class", "class A\nnote \"x\" as N\nN . A : why", "why")]
    [InlineData("description", "[A]\nnote \"x\" as N\nN .. A : why", "why")]
    [InlineData("description", "[A]\nnote \"x\" as N\nA \"1\" -- \"*\" N", "1|*")]
    [InlineData("state", "state A\nnote \"x\" as N\nN --> A : why", "why")]
    [InlineData("state", "state A {\nstate B\n}\nnote \"x\" as N\nA --> N : why", "why")]
    [InlineData("state", "state A {\nstate B\n--\nstate C\n}\nnote \"x\" as N\nN --> A : why", "why")]
    [InlineData("state", "state S {\nstate A\n--\nstate C\n}\nnote \"x\" as N\nN --> A : why", "why")]
    [InlineData("state", "state S {\nnote \"x\" as N\nstate A\n}\nN --> S : why", "why")]
    public void PlantUmlSvekNotes_LinkWithTexts_IsNoPointer(string type, string body, string texts)
    {
        // Act
        var placement = Place(Lower(type, body));
        var svg = PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml");

        // Assert
        var note = placement.Notes.Single(n => n.Note.Text == "x");
        var link = placement.Links.Single(l => ReferenceEquals(l.Link.From, note.Note) || ReferenceEquals(l.Link.To, note.Note));
        Assert.Equal((true, null), (link.Drawn, note.PointerSide));
        Assert.All(texts.Split('|'), text => Assert.Contains($">{text}</text>", svg, StringComparison.Ordinal));
        foreach (var label in new[] { link.TailLabel, link.Label, link.HeadLabel }.OfType<PlacedLabel>())
        {
            Assert.Contains(link.Route.Zip(link.Route.Skip(1)), p => Overlap(label.Box, Between(p.First, p.Second)));
            Assert.False(Overlap(label.Box, note.Box));
            Assert.All(placement.Entities, e => Assert.False(Overlap(label.Box, e.Box)));
        }
    }

    /// <summary>
    ///     Validates that a note is in the frame that it is written in, also when its element is outside.
    /// </summary>
    [Fact]
    public void PlantUmlSvekNotes_InAnotherFrameThanTheirElement_AreDrawnInIt()
    {
        // Act
        var placement = Place(ClassTestHelpers.Parse("class A\npackage P {\nnote left of A : x\n}").Lower(Context()));

        // Assert
        Assert.True(Contains(placement.Clusters.Single().Box, placement.Notes.Single().Box));
        Assert.False(Overlap(placement.Clusters.Single().Box, BoxOf(placement, "A")));
    }

    /// <summary>
    ///     Validates the texts whose kind of diagram depends on how a note is read: an address and a member hold colons
    ///     that start no text, and only a graph has names in brackets.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="type">The kind of diagram.</param>
    [Theory]
    [InlineData("class A {\nx\n}\nnote right of A::x\nA -> B\nend note", "class")]
    [InlineData("class A\nnote right of A [[http://a.b/c:d]]\nstart\nend note", "class")]
    [InlineData("actor A\nnote right of (A) : x", "usecase")]
    [InlineData("database A\nnote left of [A]\nx\nend note", "deployment")]
    [InlineData("actor A\nnote right of A : x", "sequence")]
    public void PlantUmlSvekNotes_Detection_FindsTheKind(string body, string type) =>
        Assert.Equal(type, PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml").DiagramType);

    /// <summary>
    ///     Validates that the keywords of a note are read in any case, also in Turkish, where the letter i has another
    ///     capital, and with Windows line ends.
    /// </summary>
    [Fact]
    public void PlantUmlSvekNotes_KeywordsInCapitals_InTurkishWithWindowsLineEnds_SameDrawing()
    {
        // Arrange
        const string Text = "@startuml\nclass A {\nx\n}\npackage P {\nclass B\n}\nnote right of A::x\nt\nend note\nnote bottom of P {\nu\n}\n@enduml";
        var expected = PlantUmlDiagram.ToSvg(Text);
        var capitals = Text.Replace("note right of", "NOTE RIGHT OF", StringComparison.Ordinal)
            .Replace("end note", "END NOTE", StringComparison.Ordinal)
            .Replace("note bottom of", "NOTE BOTTOM OF", StringComparison.Ordinal)
            .ReplaceLineEndings("\r\n");
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

        // Act / Assert
        try { Assert.Equal(expected, PlantUmlDiagram.ToSvg(capitals)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    /// <summary>
    ///     Validates that hundreds of notes on members, on a frame, and on each other are laid out within the default
    ///     limits, that a small limit of work ends them with a reason, and that a cancellation stops them.
    /// </summary>
    /// <param name="head">What the notes are on.</param>
    /// <param name="note">One note, with <c>#</c> for its number.</param>
    [Theory]
    [InlineData("class A {\n@}", "note right of A::m#\nt\nend note")]
    [InlineData("package P {\nclass A\n}", "note right of P : t")]
    [InlineData("class A", "note right : t")]
    [InlineData("state S {\nstate A\n}", "note top of S : t")]
    public void PlantUmlSvekNotes_Hundreds_StayWithinTheLimits(string head, string note)
    {
        // Arrange
        var members = string.Concat(Enumerable.Range(0, 400).Select(i => $"m{i}\n"));
        var notes = string.Join('\n', Enumerable.Range(0, 400).Select(i => note.Replace("#", i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)));
        var text = $"@startuml\n{head.Replace("@", members, StringComparison.Ordinal)}\n{notes}\n@enduml";
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        // Act
        var scene = PlantUmlDocument.Parse(text).LayoutScene();
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 300 }).LayoutScene());

        // Assert
        Assert.Equal(400, scene.Items.OfType<SceneText>().Count(t => ClassTestHelpers.TextOf(t) == "t"));
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.ThrowsAny<OperationCanceledException>(() => PlantUmlDocument.Parse(text).LayoutScene(canceled.Token));
    }

    /// <summary>
    ///     Gets the rectangle around two points, 10 larger on each side.
    /// </summary>
    /// <param name="a">The first point.</param>
    /// <param name="b">The second point.</param>
    /// <returns>The rectangle.</returns>
    private static SceneRect Between(SvekPoint a, SvekPoint b) =>
        new(Math.Min(a.X, b.X) - 10, Math.Min(a.Y, b.Y) - 10, Math.Abs(a.X - b.X) + 20, Math.Abs(a.Y - b.Y) + 20);

    /// <summary>
    ///     Reads and lowers a diagram.
    /// </summary>
    /// <param name="type">The kind of diagram: <c>class</c>, <c>state</c>, or <c>description</c>.</param>
    /// <param name="body">The diagram body.</param>
    /// <returns>The lowered diagram.</returns>
    private static SvekDiagram Lower(string type, string body) => type switch
    {
        "class" => ClassTestHelpers.Parse(body).Lower(Context()),
        "state" => StateTestHelpers.Parse(body).Lower(Context()),
        _ => DescriptionTestHelpers.Parse(body).Lower(Context()),
    };
}
