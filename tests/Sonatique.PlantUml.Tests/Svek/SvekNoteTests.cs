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
    ///     note created last, also one that <c>extends</c> made; of the notes on members of one side, only the first counts.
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
    [InlineData("class A {\nm\nn\n}\nnote left of A::m\nfirst\nend note\nnote left of A::n\nsecond\nend note\nnote left : x", "first")]
    [InlineData("class A {\nm\nn\n}\nnote left of A::m\nfirst\nend note\nnote right of A::n\nsecond\nend note\nnote left of A::n\nthird\nend note\nnote left : x", "second")]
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
    [InlineData("class Duck {\nage\n}\nhide fields\nnote right of Duck::nope\nt\nend note", 6, 1, "no member 'nope' is drawn in 'Duck'")]
    [InlineData("class Duck {\nage\n}\nnote right of Duck::age : t", 5, 1, "this is not a note on the member 'Duck::age'")]
    [InlineData("class Duck {\nage\n}\nnote top of Duck::age\nt\nend note", 5, 1, "this is not a note on the member 'Duck::age'")]
    [InlineData("class Duck {\nage\n}\nnote right of Duck::\"age\" : t", 5, 1, "this is not a note on the member 'Duck::\"age\" : t'")]
    [InlineData("state A\nnote right of A::\"x\" : t", 3, 1, "this is not a note on the member 'A::\"x\" : t'")]
    [InlineData("class Duck\nnote right of Goose::age\nt\nend note", 3, 1, "the note is on 'Goose', but nothing has this name")]
    [InlineData("package P {\nclass A\n}\nnote right of P::x\nt\nend note", 5, 1, "no member 'x' is drawn in 'P'")]
    [InlineData("class A\nnote \"n\" as N\nnote right of N::x\nt\nend note", 4, 1, "no member 'x' is drawn in 'N'")]
    [InlineData("class A\nnote right of A::B::x\nt\nend note", 3, 1, "no member 'B::x' is drawn in 'A'")]
    [InlineData("class A::B {\nx\n}\nnote right of A::B::x\nt\nend note", 5, 1, "the note is on 'A', but nothing has this name")]
    [InlineData("class A::B\nnote right of A::C : t", 3, 1, "this is not a note on the member 'A::C'")]
    [InlineData("set separator ::\nclass A::B\nnote right of A::C : t", 4, 1, "the note is on 'A::C', but nothing has this name")]
    [InlineData("class A\nnote right of A ##[bold]red : t", 3, 17, "'note right of A ##[bold]red : t' is not a note")]
    [InlineData("class A\nnote right of A #red <<st>> : t", 3, 22, "'note right of A #red <<st>> : t' is not a note")]
    [InlineData("class A\nnote as M {\nt\n}", 3, 11, "'note as M {' is not a note")]
    [InlineData("class A\nnote \"x\" as N [[http://a.b]]", 3, 15, "'note \"x\" as N [[http://a.b]]' is not a note")]
    [InlineData("node N {\n[A]\n}\nnote bottom of M : t", 5, 1, "the note is on 'M', but nothing has this name")]
    [InlineData("[A]\nnote right of A::x\nt\nend note", 3, 1, "the elements of this diagram have no member 'x'")]
    [InlineData("state A {\nstate B\n}\nnote right of C : t", 5, 1, "the note is on 'C', but nothing has this name")]
    [InlineData("state A\nnote right of A::x\nt\nend note", 3, 1, "the elements of this diagram have no member 'x'")]
    [InlineData("state S {\nstate A\n--\nstate B\nnote right of A : t\n}", 6, 1, "the note and 'A' are in different concurrent regions")]
    [InlineData("state S {\nstate T {\nstate A\n--\nstate B\n}\nnote right of B : t\n}", 8, 1, "the note and 'B' are in different concurrent regions")]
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
    [InlineData("state", "state S {\nstate A\n}\nnote right of S : x\nnote left of A : y", false)]
    [InlineData("state", "state S {\nstate A\nstate B\n}\nnote right of A : y\nnote left of B : z\nnote right of S : x", false)]
    [InlineData("state", "state S {\nstate A\n--\nstate B\n}\nnote right of A : y\nnote left of A : z\nnote left of S : x", false)]
    [InlineData("state", "state S {\nstate T {\nstate A\n}\n}\nnote right of A : y\nnote left of S : x", false)]
    [InlineData("state", "state S {\nstate T {\nstate A\n}\n}\nnote right of T : y\nnote left of S : x", false)]
    [InlineData("state", "state S {\nstate A\nnote right of A : y\n}\nnote left of S : x", true)]
    [InlineData("class", "class A {\nm\n}\nnote left of A::m\ny\nend note\nnote left : x", true)]
    [InlineData("class", "class A {\nm\n}\nnote right of A::m\ny\nend note\nnote bottom : x", true)]
    [InlineData("class", "class A {\nm\n}\nnote right of A::m\ny\nend note\nnote right : x\nnote top : z", false)]
    [InlineData("state", "state S {\nstate A\n--\nstate B\n}\nnote bottom of S : x", true)]
    [InlineData("state", "frame S {\nstate A\n}\nnote left of S : x", false)]
    public void PlantUmlSvekNotes_NotBesideAnElement_HaveALineOrAPointer(string type, string body, bool points)
    {
        // Act
        var placement = Place(Lower(type, body));

        // Assert
        var note = placement.Notes.Single(n => n.Note.Text == "x");
        Assert.Equal(points, note.PointerSide is not null);
        var tie = placement.Links.First(l => ReferenceEquals(l.Link.From, note.Note) || ReferenceEquals(l.Link.To, note.Note));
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
    ///     Validates that a floating note with one link points at an element and at a package without content, and keeps the
    ///     link to a package or a frame with content, whether links cross it or not.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body, whose <c>P</c> gets a link from a note.</param>
    /// <param name="points">Whether the note has a pointer.</param>
    [Theory]
    [InlineData("class", "package P {\nclass A\n}", false)]
    [InlineData("class", "class B\npackage P {\nclass A\n}\nB --> A", false)]
    [InlineData("class", "namespace P {\nclass A\n}", false)]
    [InlineData("class", "package P {\n}\nclass B", true)]
    [InlineData("description", "node P {\n[A]\n}", false)]
    [InlineData("description", "frame P {\n[A]\n}", false)]
    [InlineData("description", "node P {\n}\n[B]", true)]
    [InlineData("state", "frame P {\nstate A\n}", false)]
    [InlineData("state", "state P {\nstate A\n}", true)]
    public void PlantUmlSvekNotes_FloatingNote_PointsAtNoFrameWithContent(string type, string body, bool points)
    {
        // Act
        var plain = Place(Lower(type, $"{body}\nnote \"x\" as N\nN --> P"));
        var labeled = PlantUmlDiagram.ToSvg($"@startuml\n{body}\nnote \"x\" as N\nN --> P : ab\n@enduml");

        // Assert
        var note = plain.Notes.Single();
        Assert.Equal(points, note.PointerSide is not null);
        Assert.Equal(!points, plain.Links.Single(l => ReferenceEquals(l.Link.From, note.Note)).Drawn);
        Assert.Contains(">ab</text>", labeled, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that two colons can be a part of a name: a note is on the element that has the whole name, except
    ///     when the element before the colons shows such a member.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body, with one note.</param>
    /// <param name="target">The id of the element the note is on.</param>
    /// <param name="onRow">Whether the note is on a row of it.</param>
    [Theory]
    [InlineData("class", "class std::string {\n+size()\n}\nnote right of std::string : x", "std::string", false)]
    [InlineData("class", "class std::string {\n+size()\n}\nnote bottom of std::string #red : x", "std::string", false)]
    [InlineData("class", "class std::string {\n+size()\n}\nnote right of std::string\nx\nend note", "std::string", false)]
    [InlineData("class", "set separator none\nclass std::string\nnote right of std::string : x", "std::string", false)]
    [InlineData("class", "set separator none\nclass std::string\nnote top of std::string\nx\nend note", "std::string", false)]
    [InlineData("class", "set separator ::\nclass std::string\nnote right of std::string : x", "std::string", false)]
    [InlineData("class", "set separator ::\nclass std::string\nnote right of std::string\nx\nend note", "std::string", false)]
    [InlineData("class", "class A {\nm\n}\nclass A::B\nnote right of A::B\nx\nend note", "A::B", false)]
    [InlineData("class", "class A {\nm\n}\nclass A::m\nnote right of A::m\nx\nend note", "A", true)]
    [InlineData("class", "class A {\nm\n}\nclass A::m\nnote right of A::m : x", "A::m", false)]
    [InlineData("description", "component a::b\nnote right of a::b\nx\nend note", "a::b", false)]
    [InlineData("state", "state a::b\nnote right of a::b\nx\nend note", "a::b", false)]
    public void PlantUmlSvekNotes_NamesWithColons_AreFoundWhole(string type, string body, string target, bool onRow)
    {
        // Act
        var note = Lower(type, body).Notes.Single();

        // Assert
        Assert.Equal((target, onRow, "x"), (((SvekEntity)note.Target!).Id, note.Row is not null, note.Text));
    }

    /// <summary>
    ///     Validates that a note stands next to its element in the row, before the neighbors that links put there; that of
    ///     several notes on one side the last one is the nearest, as in PlantUML; and that the pointer of a note covers
    ///     neither an element nor the text of another note.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body.</param>
    /// <param name="order">The row: the ids of the elements and the first words of the notes.</param>
    [Theory]
    [InlineData("class", "class A\nclass B\nB -> A\nnote left of A : x", "B x A")]
    [InlineData("class", "class A\nnote left of A : x\nclass B\nB -> A", "B x A")]
    [InlineData("class", "class A {\nm\n}\nclass B\nB -> A\nnote left of A::m\nx\nend note", "B x A")]
    [InlineData("class", "class A\nclass B\nB -> A\nnote right of B : x\nnote left of A : y", "B x y A")]
    [InlineData("class", "class A\nnote right of A : x\nnote right of A : y\nnote right of A : z", "A z y x")]
    [InlineData("class", "class A\nnote left of A : x\nnote left of A : y\nnote left of A : z", "x y z A")]
    [InlineData("class", "class A\nnote right of A : x\nnote right of A : y\\ny\\ny\\ny\\ny", "A y x")]
    [InlineData("class", "class A\nnote right of A : x\\nx\\nx\\nx\\nx\nnote right of A : y", "A y x")]
    [InlineData("class", "class A\nnote left of A : x\\nx\\nx\\nx\\nx\nnote left of A : y\\ny\\ny\\ny\\ny", "x y A")]
    [InlineData("class", "class A\nclass B\nclass C\nB -> A\nA -> C\nnote left of A : x\nnote right of A : y\nnote left of A : z\nnote right of A : w", "B x z A w y C")]
    [InlineData("class", "left to right direction\nclass A\nclass B\nB -> A\nnote top of A : x\nnote top of A : y\nnote bottom of A : z\nnote bottom of A : w", "B x y A w z")]
    [InlineData("class", "left to right direction\nclass A\nnote bottom of A : x\nnote bottom of A : y is much wider than the other", "A y x")]
    [InlineData("class", "class A\nnote \"x\" as N\nnote \"y\" as M\nA . N\nA . M", "A y x")]
    [InlineData("class", "class A {\nm\n}\nnote left of A::m\nx\nend note\nnote left : y", "y x A")]
    [InlineData("class", "class A {\nm\n}\nnote left of A::m\nx\nend note\nnote right : y", "x y A")]
    [InlineData("class", "class A\nnote right of A : x\nnote right : y\nnote right of A : z", "A z x y")]
    [InlineData("class", "class A\nnote left of A : x\nnote right : y\nnote left of A : z", "x y z A")]
    [InlineData("state", "state A\nnote right of N : x\nnote \"n\" as N\nnote right of N : y", "A n y x")]
    [InlineData("description", "() A\nnote right of A : x\nnote right of A : y", "A y x")]
    [InlineData("state", "state A\nnote right of A : x\nnote right of A : y", "A y x")]
    [InlineData("state", "state A {\nstate B\n}\nnote right of A : x\nnote right of A : y\nnote left of A : z\nnote left of A : w", "z w A y x")]
    public void PlantUmlSvekNotes_InARow_AreNextToTheirElement(string type, string body, string order)
    {
        // Act
        var placement = Place(Lower(type, body));

        // Assert
        var stacked = body.StartsWith("left", StringComparison.Ordinal);
        var row = placement.Entities.Where(e => e.Entity.Parent is null).Select(e => (Name: e.Entity.Id, e.Box))
            .Concat(placement.Clusters.Select(c => (Name: c.Cluster.Id, c.Box)))
            .Concat(placement.Notes.Select(n => (Name: n.Note.Text[..1], n.Box)))
            .OrderBy(n => stacked ? n.Box.Y : n.Box.X)
            .ToList();
        Assert.Equal(order, string.Join(' ', row.Select(n => n.Name)));
        Assert.All(row.Zip(row.Skip(1)), p => Assert.False(Overlap(p.First.Box, p.Second.Box)));
        for (var i = 0; i < placement.Notes.Count; i++)
        {
            // (a note with another one on it has a dashed line, and so has the one on it)
            var note = placement.Notes[i];
            if (note.PointerSide is null)
            {
                Assert.Matches("note right (:|of N)", body);
                continue;
            }

            Assert.True(OnBorder(note.Box, note.PointerBase));
            Assert.Equal(note.Note.Row?.Y + (note.Note.Row?.Height / 2), note.Note.Row is null ? null : note.PointerTip.Y - BoxOf(placement, "A").Y);
            var pointer = Enumerable.Range(1, 199)
                .Select(k => new SceneRect(note.PointerBase.X + ((note.PointerTip.X - note.PointerBase.X) * k / 200), note.PointerBase.Y + ((note.PointerTip.Y - note.PointerBase.Y) * k / 200), 0.01, 0.01))
                .ToList();

            // (a note that is drawn later covers the pointer; the pointer itself stays out of its own text)
            Assert.All(placement.Notes.Take(i), n => Assert.DoesNotContain(pointer, p => Overlap(p, n.Box)));
            Assert.DoesNotContain(pointer, p => Overlap(p, note.Box));
            Assert.All(
                row.Where(n => n.Name[0] is >= 'A' and <= 'Z' && !Overlap(n.Box, Between(note.PointerTip, note.PointerTip))),
                n => Assert.True(note.Note.Row is not null || !pointer.Exists(p => Overlap(p, n.Box))));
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
    ///     Validates the texts whose kind of diagram depends on how a note is read: an address, a member, and an actor
    ///     hold colons that start no text, and only a graph has names in brackets.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="type">The kind of diagram.</param>
    [Theory]
    [InlineData("class A {\nx\n}\nnote right of A::x\nA -> B\nend note", "class")]
    [InlineData("class A\nnote right of A [[http://a.b/c:d]]\nstart\nend note", "class")]
    [InlineData("actor A\nnote right of (A) : x", "usecase")]
    [InlineData("actor :A:\nnote right of :A:\nstart\nend note", "usecase")]
    [InlineData(":A: --> (B)\nnote left of :A:\nx : y\nend note", "usecase")]
    [InlineData(":A b: --> (B)\nnote top of :A b: #red\nx\nend note", "usecase")]
    [InlineData("actor :A:\nnote bottom of :A:\nx\nend note", "usecase")]
    [InlineData("actor :A:\nnote top of :A: : x", "usecase")]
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
    ///     Validates that thousands of notes on one node, whose links count for no other limit, are refused before the layout
    ///     spends seconds on them.
    /// </summary>
    /// <param name="head">What the notes are on.</param>
    /// <param name="note">One note.</param>
    [Theory]
    [InlineData("package P {\nclass A\n}", "note right of P : t")]
    [InlineData("package P {\nclass A\n}", "note bottom of P : t")]
    [InlineData("class A", "note top of A : t")]
    [InlineData("state S {\nstate A\n}", "note left of S : t")]
    public void PlantUmlSvekNotes_ThousandsOnOneNode_AreRefusedEarly(string head, string note)
    {
        // Arrange
        var document = PlantUmlDocument.Parse($"@startuml\n{head}\n{string.Join('\n', Enumerable.Repeat(note, 1_900))}\n@enduml");
        var before = GC.GetAllocatedBytesForCurrentThread();

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => document.LayoutScene());

        // Assert (memory in place of time, which depends on the machine: the layout itself needs hundreds of megabytes)
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000_000);
    }

    /// <summary>
    ///     Validates that a link past a note ends on the outline of a wide element or frame, not over what is in it, that
    ///     its arrow points into the outline, and that the line and the label keep clear of the note and of the elements.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body, with one link and a note <c>t</c>; <c>WIDE</c> stands for four long members.</param>
    [Theory]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA -> B\nnote right of A : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nB -> A\nnote right of B : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA <- B\nnote right of A : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA -left-> B : go\nnote right of B : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\nm\n}\nA -> B\nnote left of B::m\nt\nend note")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA \"1\" *-> \"many\" B : go\nnote right of A : t")]
    [InlineData("class", "class B {\nWIDE\n}\nnote \"one\" as N\nN -> B : go\nnote left of B : t")]
    [InlineData("class", "left to right direction\nclass A\nclass B {\nWIDE\nWIDE\nWIDE\nWIDE\n}\nA -> B\nnote bottom of A : t")]
    [InlineData("class", "left to right direction\nclass A\nclass B {\nWIDE\nWIDE\nWIDE\nWIDE\n}\nB -> A\nnote bottom of B : t")]
    [InlineData("class", "left to right direction\nclass A\nclass B\nA -> B : first\nnote on link : on the link\nnote top of B : t")]
    [InlineData("class", "left to right direction\nclass A\nclass B\nA -> B\nnote on link : on the link\nnote bottom of A : t")]
    [InlineData("class", "package F {\nclass A\n}\npackage X {\nclass B {\nWIDE\n}\nclass C {\nWIDE\n}\n}\nF -> X\nnote left of X : t")]
    [InlineData("description", "node F {\n[A]\n}\nnode X {\n[B]\n[C]\n[D]\n[E]\n[G]\n}\nF -> X\nnote left of X : t")]
    [InlineData("state", "state F {\nstate A\n}\nstate X {\nstate B\nstate C\nstate D\nstate E\nB --> G\n}\nF -> X\nnote left of X : t")]
    [InlineData("state", "state F {\nstate A\nstate B\nstate C\nstate D\nA --> E\n}\nstate X\nF -> X : go\nnote right of F : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA [key] -> B : go\nnote right of A : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nB \"1\" <|-0- \"many\" [key] A : go\nnote right of B : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA [key] *-(0)-> [other] B : go\nnote left of B : t")]
    [InlineData("class", "class A\nclass B {\nWIDE\n}\nA \"1\" -[norank]-> \"many\" [key] B : go\nnote right of A : t")]
    [InlineData("class", "class A {\nx\ny\nz\n}\nclass B {\nWIDE\n}\nA::y -> B : go\nnote right of A : t")]
    [InlineData("class", "class A {\nx\ny\nz\n}\nclass B {\nWIDE\n}\nA::z \"1\" -[norank]-> \"many\" B::Member2 : go\nnote left of B : t")]
    [InlineData("class", "left to right direction\nclass A {\nx\ny\nz\n}\nclass B {\nWIDE\n}\nA::x --> B::Member3 : go\nnote right of A : t")]
    [InlineData("class", "class A {\nx\ny\nz\n}\nclass B {\nWIDE\n}\nA::x --> B::Member3 : go\nnote right of A : t")]
    [InlineData("class", "left to right direction\nclass A\nclass B {\nWIDE\nWIDE\nWIDE\nWIDE\n}\nA [key] o-0)-> B : go\nnote bottom of A : t")]
    [InlineData("class", "left to right direction\nclass A\nclass B {\nWIDE\nWIDE\nWIDE\nWIDE\n}\nA \"1\" -> [key] B : go\nnote on link : on the link\nnote top of B : t")]
    [InlineData("class", "package F {\nclass A\n}\npackage X {\nclass B {\nWIDE\n}\nclass C {\nWIDE\n}\n}\nF [key] -0-> X : go\nnote left of X : t")]
    [InlineData("description", "node F {\n[A]\n}\nnode X {\n[B]\n[C]\n[D]\n[E]\n[G]\n}\nF \"1\" 0-(0-> \"many\" X : go\nnote left of X : t")]
    [InlineData("description", "node F {\n[A]\n}\nnode X {\n[B]\n[C]\n[D]\n[E]\n[G]\n}\nF -[norank]-> X : go\nnote left of X : t")]
    [InlineData("state", "state F {\nstate A\n}\nstate X {\nstate B\nstate C\nstate D\nstate E\nB --> G\n}\nF -[norank]-> X : go\nnote left of X : t")]
    public void PlantUmlSvekNotes_LinkPastANote_EndsOnTheOutline(string type, string body)
    {
        // Act
        var wide = string.Join('\n', Enumerable.Range(1, 4).Select(k => $"+aRatherLongNameOfAMember{k} : Text"));
        var placement = Place(Lower(type, body.Replace("WIDE", wide, StringComparison.Ordinal)));

        // Assert
        var link = placement.Links.Single(l => l.Drawn && l.Link.Style != LinkStyle.Dashed && l.Link.From.Parent is null);
        AssertEndsOutside(placement, link);
        var curve = SvekGeometry.Flatten(link.Route, 40);
        var beside = placement.Notes.Single(n => n.Note.Text == "t").Box;
        Assert.DoesNotContain(curve, p => SvekGeometry.Contains(ClipShape.Rectangle, beside, p));
        Assert.DoesNotContain(placement.Notes, n => n.Note.Text != "t" && Overlap(beside, n.Box));
        Assert.Null(SvekLayoutRandomTests.HiddenEnd(link));
        var boxes = placement.Entities.Select(e => e.Box).Concat(placement.Notes.Select(n => n.Box)).ToList();

        // (half the outline of a qualifier is on its element)
        var qualifiers = new[] { link.TailQualifier, link.HeadQualifier }.OfType<PlacedLabel>()
            .Select(q => new SceneRect(q.Box.X + 1, q.Box.Y + 1, q.Box.Width - 2, q.Box.Height - 2)).ToList();
        Assert.All(qualifiers, q => Assert.DoesNotContain(boxes, b => Overlap(q, b)));
        if (link.Label is { } label)
        {
            Assert.All(qualifiers, q => Assert.False(Overlap(label.Box, q)));
            Assert.All(placement.Entities, e => Assert.False(Overlap(label.Box, e.Box)));
            Assert.All(placement.Notes, n => Assert.False(Overlap(label.Box, n.Box)));
        }
    }

    /// <summary>
    ///     Validates that a row keeps the room of what is hidden and none for what is removed, notes and elements with notes:
    ///     everything stands where it stands without the statement, or without the lines of what is removed.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="name">What is hidden or removed.</param>
    /// <param name="body">The diagram body; a <c>~</c> is before every line of what is hidden or removed.</param>
    [Theory]
    [InlineData("class", "*RIGHT", "class A {\nm\n}\nclass B {\nWIDE\n}\nA -> B : go\n~note right of A::m\n~t\n~end note\nnote right of A : u\nnote left of B : v")]
    [InlineData("class", "B", "left to right direction\nclass A\n~class B\nclass C\nA -> C : go\nnote on link : w\n~A -> B\n~note top of B : t\n~note bottom of B : u\nnote top of C : v")]
    [InlineData("class", "B", "class A\n~class B {\n~m\n~}\nclass C {\nWIDE\n}\nA -> C : go\n~A -> B\n~note left of B : t\n~note right of B : u\nnote right of A : v")]
    [InlineData("class", "P", "class A\nclass C\nA -> C\n~package P {\n~class B\n~note right of B : t\n~}\n~note left of P : u\nnote right of A : v")]
    [InlineData("description", "B", "left to right direction\n[A]\n~[B]\n[C]\nA -> C : go\n~B -> A\n~note top of B : t\n~note bottom of B : u\nnote bottom of A : v")]
    [InlineData("state", "B", "state A\n~state B {\n~state D\n~}\nstate C\nA -> C : go\n~A -> B\n~note left of B : t\n~note right of B : u\nnote right of A : v")]
    public void PlantUmlSvekNotes_HiddenOrRemovedInARow_KeepsItsRoomOrNone(string type, string name, string body)
    {
        // Arrange
        var wide = string.Join('\n', Enumerable.Range(1, 4).Select(k => $"+aRatherLongNameOfAMember{k} : Text"));
        var lines = body.Replace("WIDE", wide, StringComparison.Ordinal).Split('\n');
        var whole = string.Join('\n', lines.Select(l => l.TrimStart('~')));
        List<string> Places(string text)
        {
            var placement = Place(Lower(type, text));
            return
            [
                .. placement.Entities.Select(e => $"{e.Entity.Id} {e.Box}"),
                .. placement.Clusters.Select(c => $"{c.Cluster.Id} {c.Box}"),
                .. placement.Notes.Select(n => $"{n.Note.Text} {n.Box} {n.PointerTip}"),
                .. placement.Links.Where(l => l.Drawn).Select(l => $"{string.Join(' ', l.Route)} {l.Label?.Box}"),
            ];
        }

        // Act
        var hidden = Places($"{whole}\nhide {name}");
        var removed = Places($"{whole}\nremove {name}");

        // Assert
        Assert.Equal(Places(whole), hidden);
        Assert.Equal(Places(string.Join('\n', lines.Where(l => !l.StartsWith('~')))), removed);
        Assert.True(removed.Count < hidden.Count);
    }

    /// <summary>
    ///     Validates that the note of a link in a row stands on no other note, element or label, and that no line goes
    ///     through it, where the place beside the middle of the line is taken.
    /// </summary>
    /// <param name="type">The kind of diagram.</param>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("class", "left to right direction\nclass A\nclass B\nA --> C\nA -left-> B : go\nnote on link\non the link\nsecond line\nend note\nnote left of A : one\nnote top of A : two\nnote left of B : three")]
    [InlineData("class", "class A\nclass B\nA -left-> B : go\nnote on link : on the link\nnote right of B : one\nA -> B : again\nnote on link : second")]
    [InlineData("state", "left to right direction\nstate A\nstate B\nA -left-> B\nnote on link\non the link\nsecond line\nend note\nnote left of A : one\nnote top of A : two\nnote left of B : three")]
    public void PlantUmlSvekNotes_OnALinkOfARow_StandsWhereNothingIs(string type, string body)
    {
        // Act
        var placement = Place(Lower(type, body));

        // Assert
        foreach (var note in placement.Notes.Where(n => n.Note.Link is not null))
        {
            Assert.DoesNotContain(placement.Notes, n => n != note && Overlap(n.Box, note.Box));
            Assert.DoesNotContain(placement.Entities, e => Overlap(e.Box, note.Box));
            Assert.DoesNotContain(placement.Links, l => l.Label is { } label && Overlap(label.Box, note.Box));
            Assert.DoesNotContain(placement.Links.Where(l => l.Drawn), l => SvekGeometry.Flatten(l.Route, 40).Exists(p => SvekGeometry.Contains(ClipShape.Rectangle, note.Box, p)));
        }
    }

    /// <summary>
    ///     Validates that the second link between two elements ends on their outlines when the middle between their centers
    ///     is in the wider one, or exactly on its border.
    /// </summary>
    /// <param name="width">The extent of the wider element along the row; with 288 the middle is on its border.</param>
    /// <param name="leftToRight">Whether the diagram runs from left to right.</param>
    [Theory]
    [InlineData(288, false)]
    [InlineData(500, false)]
    [InlineData(288, true)]
    [InlineData(500, true)]
    public void PlantUmlSvekNotes_SecondLinkToAWideElement_EndsOnTheOutline(double width, bool leftToRight)
    {
        // Arrange
        var (a, b) = leftToRight ? (Entity("A", 118, 218), Entity("B", 213, width)) : (Entity("A", 218, 118), Entity("B", width, 213));
        var links = Enumerable.Range(0, 3).Select(k => new SvekLink("l" + k, a, b) { Length = 1 }).ToList();

        // Act
        var placement = Place(new SvekDiagram { Entities = [a, b], Links = links, RankDir = leftToRight ? SvekRankDir.LeftToRight : SvekRankDir.TopToBottom });

        // Assert
        Assert.All(placement.Links, l => AssertEndsOutside(placement, l));
    }

    /// <summary>
    ///     Validates that every link without a rank to a package reaches it from outside, also when it goes round others.
    /// </summary>
    [Fact]
    public void PlantUmlSvekNotes_LinksWithoutRankToAPackage_ComeFromOutside()
    {
        // Act
        var placement = Place(Lower("class", "class A {\n+aRatherLongNameOfAMember : Text\n}\nclass B {\n+aRatherLongNameOfAMember : Text\n}\npackage P {\nclass C\nclass D\n}\nA --> C\nB --> D\nA -[norank]-> P\nA -[norank]-> P\nA -[norank]-> P"));

        // Assert
        var links = placement.Links.Where(l => l.Link.NoRank).ToList();
        Assert.Equal(3, links.Count);
        Assert.All(links, l => AssertEndsOutside(placement, l));
    }

    /// <summary>
    ///     Validates on random diagrams that no link ends inside the outline of the element, frame or note it goes to, and
    ///     that it comes from outside there: with every shape at its ends, signs in its middle and qualifiers too, and
    ///     without a rank (<c>norank</c>).
    /// </summary>
    /// <param name="seed">The seed of the diagrams.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PlantUmlSvekNotes_RandomDiagrams_LinksEndOnTheOutline(int seed)
    {
        var random = new Random(seed);
        for (var round = 0; round < 100; round++)
        {
            // Arrange
            var clusters = Enumerable.Range(0, random.Next(4)).Select(k => new SvekCluster("P" + k)).ToList();
            var entities = Enumerable.Range(0, random.Next(2, 7)).Select(k =>
            {
                var (width, height) = (random.Next(20, 500), random.Next(20, 300));
                var clip = new SvekClip((ClipShape)random.Next(3), new SceneRect(0, 0, width, height));
                return Entity("E" + k, width, height, clusters.Count > 0 && random.Next(2) == 0 ? clusters[random.Next(clusters.Count)] : null, clip);
            }).ToList();
            var notes = Enumerable.Range(0, random.Next(5)).Select(k => new SvekNote("N" + k, string.Concat(Enumerable.Repeat("note\n", random.Next(1, 8))) + "end")
            {
                Target = random.Next(4) switch
                {
                    0 => null,
                    1 when clusters.Count > 0 => clusters[random.Next(clusters.Count)],
                    _ => entities[random.Next(entities.Count)],
                },
                Position = (NotePosition)random.Next(4),
            }).ToList();
            var ends = entities.Concat<SvekNode>(clusters.Where(c => entities.Any(e => e.Parent == c))).Concat(notes.Where(n => n.Target is null)).ToList();
            var links = Enumerable.Range(0, random.Next(1, 7))
                .Select(k => new SvekLink("l" + k, ends[random.Next(ends.Count)], ends[random.Next(ends.Count)])
                {
                    Length = random.Next(1, 4),
                    Label = random.Next(3) == 0 ? "go" : null,
                    HeadDecor = random.Next(2) == 0 ? LinkDecor.Arrow : (LinkDecor)random.Next((int)LinkDecor.HalfArrowDown + 1),
                    TailDecor = random.Next(2) == 0 ? LinkDecor.None : (LinkDecor)random.Next((int)LinkDecor.HalfArrowDown + 1),
                    Middle = random.Next(3) == 0 ? (LinkMiddle)random.Next((int)LinkMiddle.CircleBoth + 1) : LinkMiddle.None,
                    TailQualifier = random.Next(4) == 0 ? "a key" : null,
                    HeadQualifier = random.Next(4) == 0 ? "a key" : null,
                    NoRank = random.Next(5) == 0,
                })
                .Where(l => l.From.Parent != l.To && l.To.Parent != l.From)
                .ToList();
            var diagram = new SvekDiagram { Entities = entities, Clusters = clusters, Notes = notes, Links = links, RankDir = (SvekRankDir)random.Next(2) };

            // Act
            var placement = Place(diagram);

            // Assert
            foreach (var link in placement.Links.Where(l => l.Drawn && !ReferenceEquals(l.Link.From, l.Link.To)))
            {
                var what = $"seed {seed}, round {round}, {link.Link.Id}";
                AssertEndsOutside(placement, link, what);
                Assert.False(SvekLayoutRandomTests.HiddenEnd(link) == "the line", $"{what} is behind a qualifier");
            }
        }
    }

    /// <summary>
    ///     Asserts that both ends of a link are on the outlines they go to, and that the line comes from outside.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <param name="link">The link.</param>
    /// <param name="what">What the message names.</param>
    private static void AssertEndsOutside(SvekPlacement placement, PlacedLink link, string what = "the link")
    {
        foreach (var (node, end, before) in new[] { (link.Link.From, link.Route[0], link.Route[1]), (link.Link.To, link.Route[^1], link.Route[^2]) })
        {
            var box = placement.Entities.FirstOrDefault(e => ReferenceEquals(e.Entity, node))?.Box
                ?? placement.Clusters.FirstOrDefault(c => ReferenceEquals(c.Cluster, node))?.Box
                ?? placement.Notes.Single(n => ReferenceEquals(n.Note, node)).Box;
            var shape = node is SvekEntity entity ? entity.Image.Clip.Shape : ClipShape.Rectangle;
            var inner = new SceneRect(box.X + 0.1, box.Y + 0.1, box.Width - 0.2, box.Height - 0.2);
            Assert.False(SvekGeometry.Contains(shape, inner, end), $"{what} ends in {node.Id}");
            Assert.False(SvekGeometry.Contains(shape, inner, before), $"{what} comes from inside {node.Id}");
        }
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
