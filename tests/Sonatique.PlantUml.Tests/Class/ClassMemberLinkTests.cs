using System.Globalization;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;
using static Sonatique.PlantUml.Tests.PlantUmlTestHelpers;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Tests of the links to members (<c>A::member --> B</c>), of the links from the entries of a map, and of the roles at
///     the ends of a link: what is read, the row that a line ends at, and the place of every refusal.
/// </summary>
public class ClassMemberLinkTests
{
    /// <summary>
    ///     Validates that the end of a link is split at its last <c>::</c>, unless an element has the whole name or
    ///     <c>::</c> separates the parts of names; in quotes only when the diagram has the element before it, also when it
    ///     is declared later.
    /// </summary>
    /// <param name="body">The diagram body, whose last link is looked at.</param>
    /// <param name="ends">Its ends, with <c>|</c> before the member.</param>
    [Theory]
    [InlineData("A::x --> B", "A|x B")]
    [InlineData("A --> B::y", "A B|y")]
    [InlineData("A::x -- A::y", "A|x A|y")]
    [InlineData("class A\n\"A::f(int, int)\" --> B", "A|f(int, int) B")]
    [InlineData("\"A::x\" --> B\nclass A {\nx\n}", "A|x B")]
    [InlineData("package p {\nclass A {\nx\n}\n}\nB --> \"p.A::x\"", "B p.A|x")]
    [InlineData("class Baz\nBaz --> \"std::vector<int>\"", "Baz std::vector<int>")]
    [InlineData("class Baz\n\"boost::asio::ip\" <|-- Baz", "boost::asio::ip Baz")]
    [InlineData("class Baz\nBaz --> \"text with :: in it\"", "Baz text with :: in it")]
    [InlineData("\"A::x\" --> \"A::y\"", "A::x A::y")]
    [InlineData("\"A::x\" --> \"A::x::y\"", "A::x A::x|y")]
    [InlineData("A::b::x --> B", "A::b|x B")]
    [InlineData("B -up-> A::x", "A|x B")]
    [InlineData("class A::x\nA::x --> B", "A::x B")]
    [InlineData("set separator ::\nclass A::x\nA::x --> B", "A::x B")]
    [InlineData("set separator none\nA::x --> B", "A|x B")]
    [InlineData("note \"n\" as N\nN .. A::x", "N A|x")]
    [InlineData("package p {\nclass A {\nx\n}\n}\np.A::x --> B", "p.A|x B")]
    public void PlantUmlClass_LinkToMember_IsSplitAtTheEnd(string body, string ends)
    {
        // Act
        var link = Parse(body).Links[^1];

        // Assert
        static string End(string id, string? member) => member is null ? id : id + "|" + member;
        var (from, to) = (End(link.From.Id, link.FromMember), End(link.To.Id, link.ToMember));
        Assert.Contains(ends, new[] { $"{from} {to}", $"{to} {from}" });
    }

    /// <summary>
    ///     Validates that a link to a member in quotes may stand before a statement about the element, and both before the
    ///     declaration: alone, in a package, on a later page (each page decides for itself), and in a diagram in a text.
    /// </summary>
    /// <param name="statement">What stands between the link <c>"A::x" --&gt; B</c> and <c>class A</c>.</param>
    [Theory]
    [InlineData("note right of A : t")]
    [InlineData("note right of A\nstd : x\nnewpage\n}\nend note")]
    [InlineData("hide A members")]
    [InlineData("A -() foo")]
    [InlineData("url of A is [[http://example.com]]")]
    [InlineData("(A, B) .. C")]
    public void PlantUmlClass_QuotedMember_BeforeItsElement_IsRead(string statement)
    {
        // Arrange
        const string Link = "\"A::x\" --> B";
        var body = $"{Link}\n{statement}\n\"D::z\" --> B\nclass A {{\nx\n}}\nclass D {{\nz\n}}";
        string[] texts = [body, $"package p {{\n{body}\n}}", $"class Z {{\n{{{{\n{body}\n}}}}\n}}", $"{Link}\nnewpage\n{body}"];

        // Act
        var names = texts.Select(t => PlantUmlDocument.Parse($"@startuml\n{t}\n@enduml").LayoutScene().Items.OfType<SceneText>().Select(TextOf).Where(n => n is "A" or "D" || n.Contains("::", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

        // Assert
        Assert.Equal(["A D", "A D", "A D", "A A::x D"], names.Select(n => string.Join(' ', n)));
    }

    /// <summary>
    ///     Validates that a name in quotes stays whole when only a later map or json table has the name before the
    ///     <c>::</c>: PlantUML draws both, and refuses such a table after a link to it.
    /// </summary>
    /// <param name="body">The diagram body after the link <c>"M::k" --&gt; B</c>.</param>
    /// <param name="entities">The elements.</param>
    [Theory]
    [InlineData("map M {\nk => v\n}", "M::k B M")]
    [InlineData("map \"Long\" as M {\nk => v\n}\n\"M::k\" --> C", "M::k B M C")]
    [InlineData("json M {\n\"k\": 1\n}", "M::k B M")]
    [InlineData("json M 1", "M::k B M")]
    [InlineData("package p {\nmap M {\nk => v\n}\n}", "M::k B p.M")]
    [InlineData("\"A::x\" --> B\nmap M {\nk => v\n}\nclass A {\nx\n}", "M::k B A M")]
    public void PlantUmlClass_QuotedName_BeforeATable_StaysWhole(string body, string entities)
    {
        // Act
        var model = Parse($"\"M::k\" --> B\n{body}");

        // Assert
        Assert.Equal(entities, string.Join(' ', model.Entities.Select(e => e.Id)));
        Assert.All(model.Links, l => Assert.True(l.FromMember is null || l.From.Id == "A"));
    }

    /// <summary>
    ///     Validates that the first mistake after such a link is reported when the text has another one, when nothing but
    ///     the link names the element, or when another name in quotes stays whole.
    /// </summary>
    /// <param name="body">The diagram body after the link <c>"A::x" --&gt; B</c>.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("note right of A : t\nclass A {\nx\n}\nno statement here", 3, "the note is on 'A', but nothing has this name")]
    [InlineData("note right of A : t\nclass A {\nx\n}\npackage q {", 3, "the note is on 'A', but nothing has this name")]
    [InlineData("hide A members\nno statement here\nclass C", 3, "there is no element 'A'")]
    [InlineData("\"p.A::x\" --> B\nnote right of p.A : t\npackage p #nocolor99 {\nclass A\n}", 4, "the note is on 'p.A', but nothing has this name")]
    [InlineData("A -() foo\nclass \"A {\nx\n}", 3, "there is no element 'A'")]
    [InlineData("\"p.A::x\" --> B\nnote right of p.A : t\npackage \"p {\nclass A\n}", 4, "the note is on 'p.A', but nothing has this name")]
    [InlineData("\"p.A::x\" --> B\n(p.A, B) .. C\nnamespace p foo {\nclass \"A {\n}\n}", 4, "there is no element 'p.A'")]
    [InlineData("hide A members\npackage q {\nclass C", 3, "there is no element 'A'")]
    [InlineData("\"std::x\" --> B\nnote right of A : t\nclass A {\nx\n}", 4, "the note is on 'A', but nothing has this name")]
    [InlineData("hide A members\npackage p {\nclass A {\nx\n}\n}", 3, "there is no element 'A'")]
    [InlineData("note \"n\" as B", 3, "the name 'B' is already used")]
    [InlineData("note \"n\" as B\nhide A members", 3, "the name 'B' is already used")]
    [InlineData("hide B members\nobject A", 4, "'A' is already an element")]
    public void PlantUmlClass_QuotedMember_BeforeItsElement_FirstMistakeIsGiven(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n\"A::x\" --> B\n{body}\n@enduml"));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a member that the element does not show is the reason, not the statement before the one that
    ///     makes the element.
    /// </summary>
    /// <param name="body">The diagram body after the link <c>"A::x" --&gt; B</c>.</param>
    [Theory]
    [InlineData("note right of A : t\nclass A")]
    [InlineData("hide A members\nA : y")]
    [InlineData("A -() foo\nA -- C")]
    [InlineData("A -() foo\nA::y -- C")]
    [InlineData("A -() foo\npackage A {\n}")]
    public void PlantUmlClass_QuotedMember_BeforeAnElementWithoutIt_IsRefusedAtTheLink(string body)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n\"A::x\" --> B\n{body}\n@enduml"));

        // Assert
        Assert.Equal((2, "no member 'x' is drawn in 'A'"), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a text with a whole name in quotes is drawn as a component or a use case diagram when a class
    ///     diagram refuses a name in it.
    /// </summary>
    /// <param name="body">The diagram body after the link <c>"std::vector" --&gt; Cache</c>.</param>
    [Theory]
    [InlineData("Shop -() api\nTill <<service>>")]
    [InlineData("(Shop, Cache) .. Till")]
    [InlineData("(Shop, Cache) .. Till\nhide Till members")]
    [InlineData("std <<service>>\n(Shop, Cache) .. Till")]
    [InlineData("Shop -() api\nTill <<service>>\nhide Till members")]
    [InlineData("Shop -() api\nTill <<service>>\nurl of Till is [[http://example.com]]")]
    public void PlantUmlClass_QuotedName_InAComponentDiagram_IsDrawn(string body)
    {
        // Act
        var document = PlantUmlDocument.Parse($"@startuml\n\"std::vector\" --> Cache\n{body}\n@enduml");

        // Assert
        Assert.NotEqual("class", document.DiagramType);
        Assert.All(["std::vector", "Cache", "Till"], name => Assert.Contains(document.LayoutScene().Items.OfType<SceneText>(), i => TextOf(i) == name));
    }

    /// <summary>
    ///     Validates that a limit that the first reading exceeds is reported: the elements after it are not known, so
    ///     <c>"A::x"</c> would be drawn beside its element without a word.
    /// </summary>
    [Fact]
    public void PlantUmlClass_QuotedMember_LimitBeforeItsElement_IsRefused()
    {
        // Arrange: 5 elements, and 2 more as long as both names are read as whole ones
        const string Text = "@startuml\n\"A::x\" --> B\n\"E::y\" --> B\nclass E {\ny\n}\nclass C\nclass D\nclass A {\nx\n}\n@enduml";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(Text, new PlantUmlLimits { MaxNodes = 6 }));
        var drawn = PlantUmlDocument.Parse(Text, new PlantUmlLimits { MaxNodes = 7 });

        // Assert
        Assert.Equal((9, PlantUmlDiagnosticCodes.LimitExceeded), (ex.Line, ex.Code));
        Assert.DoesNotContain(drawn.LayoutScene().Items.OfType<SceneText>(), i => TextOf(i) == "A::x");
    }

    /// <summary>
    ///     Validates that a text with a mistake in nearly every line after such a link is refused without reading its rest
    ///     again for each of them. (It counts the memory: the time depends on what else the machine does.)
    /// </summary>
    /// <param name="line">The line that is repeated.</param>
    /// <param name="filler">The lines up to the largest text.</param>
    /// <param name="end">The last lines.</param>
    /// <param name="reason">The reason, at the first of the lines.</param>
    [Theory]
    [InlineData("}", "}\n", "class A", "'}' closes no package")]
    [InlineData("enum C{", "\n", "", "the body of 'C' is not closed")]
    [InlineData("class C{", "x\n", "", "the body of 'C' is not closed")]
    [InlineData("class C\n{", "x\n", "", "the body of 'C' is not closed")]
    [InlineData("+class C{", "x\n", "", "the body of 'C' is not closed")]
    [InlineData("note right of A", "x\n", "", "the note is not closed")]
    [InlineData("note right of \"A: b\"", "class C\n", "", "the note is not closed")]
    public void PlantUmlClass_QuotedMember_ManyMistakes_AreNotReadAgain(string line, string filler, string end, string reason)
    {
        // Arrange
        var start = "\"A::x\" --> B\n" + string.Concat(Enumerable.Repeat(line + "\n", 2_200));
        var body = start + string.Concat(Enumerable.Repeat(filler, (49_900 - start.Length) / filler.Length)) + end;

        // Act
        var (error, bytes) = OnSmallStack(token => PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml", cancellationToken: token));

        // Assert
        var ex = Assert.IsType<PlantUmlException>(error);
        Assert.Equal((3, reason), (ex.Line, ex.Message));
        Assert.InRange(bytes, 0, 200_000_000);
    }

    /// <summary>
    ///     Validates that a member that the element does not show, and that <c>hide</c> did not take, is refused at the
    ///     link: PlantUML links the whole element without a word.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("class A {\nx\n}\nA::nope --> B", 5, 1, "no member 'nope' is drawn in 'A'")]
    [InlineData("class A {\nx\n}\nhide A members\nB --> A::nope", 6, 1, "no member 'nope' is drawn in 'A'")]
    [InlineData("class std\n\"std::string\" --> B", 3, 1, "no member 'string' is drawn in 'std'")]
    [InlineData("\"std::string\" --> B\nclass std", 2, 1, "no member 'string' is drawn in 'std'")]
    [InlineData("std::string --> B", 2, 1, "no member 'string' is drawn in 'std'")]
    [InlineData("class A\n\"A::\" --> B", 3, 1, "no member '' is drawn in 'A'")]
    [InlineData("package p {\nclass Q\n}\np::Q --> B", 5, 1, "no member 'Q' is drawn in 'p'")]
    [InlineData("class C\njson J {\n\"a\": 1\n}\nJ::a --> C", 6, 1, "no member 'a' is drawn in 'J'")]
    [InlineData("class A\nnote \"n\" as N\nN::x --> A", 4, 1, "no member 'x' is drawn in 'N'")]
    [InlineData("class A {\n|_ x\n}\nA::x --> B", 5, 1, "no member 'x' is drawn in 'A'")]
    [InlineData("class A {\nx\n}\nA::x : text", 5, 1, "'A::x' is a member, so it has no members")]
    [InlineData("map M {\na => 1\n}\nM::b --> B", 5, 1, "no member 'b' is drawn in 'M'")]
    [InlineData("map M {\n a *-> Z\n}", 3, 2, "there is no element 'Z'")]
    [InlineData("class A\nmap M {\na => 1\n}\nM : b *-> A", 6, 5, "a link from a map entry is only drawn when the entry is inside the braces of the map")]
    [InlineData("map M {\nb -> A\n}", 3, 1, "'b -> A' is not a map entry")]
    [InlineData("class A {\nx\n}\n\"A\"::x --> B", 5, 1, "'\"A\"::x --> B' is not a class diagram statement")]
    [InlineData("object A {\nx = 1\n}\nobject B\nA::y --> B", 6, 1, "no member 'y' is drawn in 'A'")]
    public void PlantUmlClass_LinkToMember_NotDrawn_IsRefusedAtItsPlace(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates PlantUML's choice of the row (<c>MethodsOrFieldsArea.getPorts</c>): a row stands for the longest name in
    ///     its text, a whole word wins over a part of one, and then the first row; the visibility character and the
    ///     modifiers are not part of the text.
    /// </summary>
    /// <param name="members">The members that links name, separated by <c>|</c>.</param>
    /// <param name="lines">The texts of their rows, or empty for no row.</param>
    [Theory]
    [InlineData("count", "count : int")]
    [InlineData("coun", "discount")]
    [InlineData("total", "total")]
    [InlineData("place", "place(item)")]
    [InlineData("place(item)", "place(item)")]
    [InlineData("item", "place(item)")]
    [InlineData("int", "count : int")]
    [InlineData("static", "")]
    [InlineData("-subtotal", "")]
    [InlineData("place|item", "place(item)|setCount(item : int)")]
    [InlineData("setCount|item", "setCount(item : int)|place(item)")]
    [InlineData("Count|setCount", "setCount(item : int)|setCount(item : int)")]
    public void PlantUmlClass_RowsOfLinks_AreThoseOfPlantUml(string members, string lines)
    {
        // Arrange
        var image = Image(Parse("class A {\n-subtotal\n+discount\n+total\n{static} count : int\n--\nplace(item)\nsetCount(item : int)\n}"), "A");
        var texts = image.Draw(0, 0).OfType<SceneText>().ToList();

        // Act
        var rows = ((ISvekRows)image).RowsOfLinks(members.Split('|'));

        // Assert
        var expected = members.Split('|').Zip(lines.Split('|')).Where(e => e.Second.Length > 0).ToList();
        Assert.Equal(expected.Count, rows.Count);
        Assert.All(expected, e =>
        {
            var baseline = texts.Single(t => TextOf(t) == e.Second).Baseline;
            var row = rows[e.First];
            Assert.InRange(baseline, row.Y, row.Bottom);
            Assert.Equal((0, image.Width), (row.X, row.Width));
        });
    }

    /// <summary>
    ///     Validates that every line at a member ends at the left or right border of the element in front of its row and
    ///     comes from outside, also when the row is in a wide class, in a package, or beside a note, for both directions
    ///     of the diagram, and that a line to the whole element ends at its border.
    /// </summary>
    /// <param name="direction">The direction of the diagram.</param>
    /// <param name="link">The link between the members.</param>
    [Theory]
    [InlineData("top to bottom direction", "A::x --> B::v")]
    [InlineData("top to bottom direction", "A::x -> B::v")]
    [InlineData("top to bottom direction", "B::v <-up- A::y : text")]
    [InlineData("top to bottom direction", "A::y *-- B")]
    [InlineData("top to bottom direction", "A \"1\"/role -- \"2\"/other B::u")]
    [InlineData("top to bottom direction", "A::x -[norank]-> B::u")]
    [InlineData("left to right direction", "A::x --> B::v")]
    [InlineData("left to right direction", "A::x -> B::v")]
    [InlineData("left to right direction", "A::y [key] --> [k] B::u : text")]
    [InlineData("top to bottom direction", "A::x --> A::y")]
    [InlineData("left to right direction", "A::y -> A::x : text")]
    [InlineData("top to bottom direction", "A::x --> A")]
    [InlineData("top to bottom direction", "A::x -up-> A::y")]
    [InlineData("top to bottom direction", "A::x -left-> A::y")]
    [InlineData("top to bottom direction", "A::x <-up- A::y")]
    [InlineData("top to bottom direction", "A::y \"x\" -up-|> \"y\" A")]
    [InlineData("top to bottom direction", "A::y [key] -left-> [k] A::x")]
    [InlineData("left to right direction", "A::x -up-> A::y : text")]
    [InlineData("left to right direction", "A::x -left-> A::y")]
    public void PlantUmlClass_LineToMember_EndsAtItsRow(string direction, string link)
    {
        foreach (var around in new[] { "", "\nA --> B\nB --> C\nnote right of A : a note", "\nA::x --> C\nA::x --> D\nA::y --> C\nD --> B::u" })
        {
            // Arrange
            var model = Parse(direction + "\npackage p {\nclass A {\nx\ny\n}\n}\nclass B {\na long field that makes the class wide\nu\nv\n}\n" + link + around);
            var diagram = model.Lower(ClassTestHelpers.Context());

            // Act
            var placement = Place(diagram);

            // Assert
            Assert.All(placement.Links.Where(l => l.Route.Count > 0), l =>
            {
                AssertEnd(placement, l.Link.From, l.Link.FromRow, l.TailQualifier, l.Route[0], l.Route[1]);
                AssertEnd(placement, l.Link.To, l.Link.ToRow, l.HeadQualifier, l.Route[^1], l.Route[^2]);
            });
            Assert.Contains(placement.Links, l => (l.Link.FromRow ?? l.Link.ToRow) is not null);
        }
    }

    /// <summary>
    ///     Validates that the lines at one row, and at the rows of one side, do not lie on each other, and that no line
    ///     crosses an element when there is a way beside it.
    /// </summary>
    [Fact]
    public void PlantUmlClass_LinesToMembers_KeepApart()
    {
        // Arrange
        var model = Parse("class A {\nx\ny\nz\n}\nclass B {\nu\nv\nw\n}\nA::x --> B::w\nA::y --> B::v\nA::z --> B::u\nA::x --> B::w\nA::x --> C\nA::x --> D\nB::v --> C");

        // Act
        var placement = Place(model.Lower(ClassTestHelpers.Context()));

        // Assert
        var curves = placement.Links.Select(l => SvekGeometry.Flatten(l.Route, 32)).ToList();
        for (var i = 0; i < curves.Count; i++)
        {
            for (var k = i + 1; k < curves.Count; k++)
            {
                var (a, b) = (curves[i], curves[k]);
                Assert.True(a.Any(p => b.All(q => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) > 4)), $"the lines {i} and {k} lie on each other");
            }
        }

        Assert.All(placement.Links.Zip(curves), l => Assert.All(
            placement.Entities.Where(e => e.Entity != l.First.Link.From && e.Entity != l.First.Link.To),
            e => Assert.DoesNotContain(l.Second, p => p.X > e.Box.X + 1 && p.X < e.Box.Right - 1 && p.Y > e.Box.Y + 1 && p.Y < e.Box.Bottom - 1)));
    }

    /// <summary>
    ///     Validates that a link to a member that <c>hide</c> took ends at the element, as in PlantUML, and that one to a
    ///     hidden element is not drawn.
    /// </summary>
    /// <param name="hide">The statement.</param>
    /// <param name="links">The number of links drawn.</param>
    [Theory]
    [InlineData("hide A members", 1)]
    [InlineData("hide fields", 1)]
    [InlineData("hide A", 0)]
    [InlineData("remove A", 0)]
    public void PlantUmlClass_LinkToHiddenMember_EndsAtTheElement(string hide, int links)
    {
        // Act
        var diagram = Parse($"class A {{\nx\n}}\nA::x --> B\n{hide}").Lower(ClassTestHelpers.Context());
        var placement = Place(diagram);

        // Assert
        Assert.Equal(links, SvekRenderer.Render(diagram, placement).Items.Count(i => i.Role == "link"));
        Assert.All(placement.Links.Where(l => links == 1), l => Assert.Null(l.Link.FromRow));
    }

    /// <summary>
    ///     Validates that a link ends at the row of its member when the element has a nested diagram, which stands below the
    ///     members.
    /// </summary>
    [Fact]
    public void PlantUmlClass_LinkToMemberBesideANestedDiagram_EndsAtItsRow()
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nclass Z {\nv\n{{\nclass A {\nw\n}\nA::w --> B\n}}\nw\n--\nm()\n}\nZ::w --> Y\nZ::m --> Y\n@enduml").LayoutScene();

        // Assert
        var starts = scene.Items.OfType<ScenePath>().Where(i => i.Role == "link").Select(i => i.Segments[0].Y).ToList();
        var rows = new[] { "w", "m()" }.Select(text => scene.Items.OfType<SceneText>().First(t => TextOf(t) == text).Box).ToList();
        Assert.Equal(2, starts.Count);
        Assert.All(rows, row => Assert.Single(starts, y => y >= row.Y && y <= row.Bottom));
    }

    /// <summary>
    ///     Validates the row of a map entry that only a link leaves, by the numbers of PlantUML's <c>TextBlockMap</c>: the
    ///     key is in the middle of the whole row, no line divides the row, and the second column is at least 7 wide; and
    ///     the link starts at that row and has an arrow at its end.
    /// </summary>
    [Fact]
    public void PlantUmlClass_MapLinks_HaveThePlantUmlRow()
    {
        // Arrange
        var model = Parse("class A\nmap M {\nkey *--> A\n+k *-> A\nk => value\n}\nmap N {\none key *-> A\n}\nM::k --> A");

        // Act
        var image = Image(model, "M");
        var items = image.Draw(0, 0);
        var alone = Image(model, "N");
        var placement = Place(model.Lower(ClassTestHelpers.Context()));

        // Assert
        var texts = items.OfType<SceneText>().ToDictionary(TextOf);
        Assert.Equal(image.Width / 2, texts["key"].Box.X + (texts["key"].Box.Width / 2), 3);
        Assert.Single(items.OfType<ScenePath>(), p => p.Role == "map-separator" && p.Segments[0].X == p.Segments[1].X);
        Assert.DoesNotContain(alone.Draw(0, 0).OfType<ScenePath>(), p => p.Role == "map-separator" && p.Segments[0].X == p.Segments[1].X);
        Assert.Equal(alone.Draw(0, 0).OfType<SceneText>().Single(t => t.Role == "map-key").Box.Width + 10 + 7, alone.Width, 3);
        Assert.Equal([("key", 2), ("+k", 1), ("one key", 1), ("k", 2)], model.Links.Select(l => (l.FromMember!, l.Length)));
        Assert.All(model.Links, l => Assert.Equal((LinkDecor.None, LinkDecor.Arrow), (l.TailDecor, l.HeadDecor)));
        Assert.All(placement.Links, l => AssertEnd(placement, l.Link.From, l.Link.FromRow, null, l.Route[0], l.Route[1]));
        Assert.Equal(4, placement.Links.Select(l => l.Link.FromRow).OfType<SceneRect>().Count());
    }

    /// <summary>
    ///     Validates that a role stands near its end: alone in the place of the cardinality, and with one on the other
    ///     side of the line, at the same height; a visibility character is its icon.
    /// </summary>
    [Fact]
    public void PlantUmlClass_Roles_StandAtTheirEnds()
    {
        // Arrange
        var model = Parse("A \"1\"/+owner --> \"0..*\"/\"two words\" B\nC /plain -- /-other D");

        // Act
        var placement = Place(model.Lower(ClassTestHelpers.Context()));
        var items = SvekRenderer.Render(model.Lower(ClassTestHelpers.Context()), placement).Items;

        // Assert
        Assert.Equal([("+owner", "two words"), ("plain", "-other")], model.Links.Select(l => (l.TailRole!, l.HeadRole!)));
        var both = placement.Links[0];
        var line = both.Route[0].X;
        Assert.True(both.TailLabel!.Box.Right < line == both.TailRole!.Box.X > line);
        Assert.Equal(both.TailLabel.Box.Y, both.TailRole!.Box.Y, 3);
        Assert.Equal(both.HeadLabel!.Box.Y, both.HeadRole!.Box.Y, 3);
        Assert.Null(placement.Links[1].TailLabel);
        Assert.NotNull(placement.Links[1].TailRole);
        Assert.Equal(["owner", "two words", "plain", "other"], items.OfType<SceneText>().Where(t => t.Role is "link-tail-role" or "link-head-role").Select(TextOf));
        Assert.Equal(2, items.OfType<ScenePath>().Count(p => p.Role == "link-label-icon"));
    }

    /// <summary>
    ///     Validates that a role that touches the arrow is drawn with all of the arrow but its last sign, as in PlantUML,
    ///     and that one letter after an arrow is the class, also at a link to a member.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="texts">The roles drawn, and the names of the classes.</param>
    [Theory]
    [InlineData("A /r-- B", "r-|A|B")]
    [InlineData("A /r-->/s B", "r-|s|A|B")]
    [InlineData("A::x /r-- \"1\" B : text", "r-|A|B")]
    [InlineData("A::x --/B", "A|/B")]
    [InlineData("(5)B --/r A::x", "r|A|(5)B")]
    public void PlantUmlClass_RoleAtTheArrow_IsDrawnAsInPlantUml(string link, string texts)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\nclass A {{\nx\n}}\n{link}\n@enduml").LayoutScene();

        // Assert
        IEnumerable<string> Texts(params string[] roles) => scene.Items.OfType<SceneText>().Where(t => roles.Contains(t.Role)).Select(TextOf);
        Assert.Equal(texts, string.Join('|', Texts("link-tail-role", "link-head-role").Concat(Texts("class-name"))));
    }

    /// <summary>
    ///     Validates that a <c>/</c> without a role behind it is refused, as in PlantUML: it is not left out.
    /// </summary>
    /// <param name="link">The link.</param>
    [Theory]
    [InlineData("A / --> B")]
    [InlineData("A --> / B")]
    [InlineData("A \"1\" / --> B")]
    [InlineData("A --> \"1\" / B")]
    [InlineData("A --> /\"\" B")]
    [InlineData("(A, B) / .. C")]
    [InlineData("C .. / (A, B)")]
    public void PlantUmlClass_EmptyRole_IsRefused(string link)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\nclass A\nclass B\n{link}\n@enduml"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 4), (ex.Code, ex.Line));
    }

    /// <summary>
    ///     Validates that thousands of links to members are drawn or refused with the limit, with little work.
    /// </summary>
    /// <param name="classes">The number of classes.</param>
    /// <param name="links">The number of links.</param>
    [Theory]
    [InlineData(1, 1500)]
    [InlineData(2, 1500)]
    [InlineData(400, 1500)]
    public void PlantUmlClass_ManyLinksToMembers_StayInTheLimits(int classes, int links)
    {
        // Arrange
        var random = new Random(1);
        var text = new System.Text.StringBuilder();
        for (var i = 0; i < classes; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"class C{i} {{\n").AppendJoin('\n', Enumerable.Range(0, 20).Select(m => $"member{m} : int")).Append("\n}\n");
        }

        for (var i = 0; i < links; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"C{random.Next(classes)}::member{random.Next(20)} --> C{random.Next(classes)}::member{random.Next(20)}\n");
        }

        // Act
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var before = GC.GetAllocatedBytesForCurrentThread();
        var ex = Record.Exception(() => PlantUmlDiagram.ToSvg($"@startuml\n{text}@enduml", limit.Token));

        // Assert
        Assert.True(ex is null or PlantUmlException { Code: PlantUmlDiagnosticCodes.LimitExceeded }, ex?.ToString());
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000_000);
    }

    /// <summary>
    ///     Validates that a large diagram whose links to members all have a label is within the work of the layout.
    /// </summary>
    /// <param name="seed">The seed of the links.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void PlantUmlClass_ManyLabelledLinksToMembers_AreDrawn(int seed)
    {
        // Arrange
        var random = new Random(seed);
        string End() => $"C{random.Next(200)}::m{random.Next(4)}";
        var classes = Enumerable.Range(0, 200).Select(i => $"class C{i} {{\nm0 : int\nm1 : int\nm2 : int\nm3 : int\n}}");
        var links = Enumerable.Range(0, 300).Select(i => $"{End()} --> {End()} : label {i}");

        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{string.Join('\n', classes.Concat(links))}\n@enduml").LayoutScene();

        // Assert
        Assert.Equal((300, 300), (scene.Items.Count(i => i.Role == "link"), scene.Items.Count(i => i.Role == "link-label")));
    }

    /// <summary>
    ///     Validates the end of a line: in front of the row, or of the qualifier in front of it, and from outside; without
    ///     a row, at the border of the box. Beside a qualifier at the same row, a line is not at the middle of the row.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <param name="node">The node.</param>
    /// <param name="row">The row, or null.</param>
    /// <param name="qualifier">The qualifier at the end, or null.</param>
    /// <param name="end">The end of the line.</param>
    /// <param name="next">The point after it.</param>
    private static void AssertEnd(SvekPlacement placement, SvekNode node, SceneRect? row, PlacedLabel? qualifier, SvekPoint end, SvekPoint next)
    {
        var box = placement.Entities.Single(e => ReferenceEquals(e.Entity, node)).Box;
        if (row is not { } r)
        {
            Assert.True(OnBorder(qualifier?.Box ?? box, end, 0.5));
            return;
        }

        Assert.InRange(end.Y, box.Y + r.Y - 2, box.Y + r.Bottom + 2);
        var atRight = end.X > box.X + (box.Width / 2);
        Assert.Equal(atRight ? qualifier?.Box.Right ?? box.Right : qualifier?.Box.X ?? box.X, end.X, 0.6);
        Assert.True(atRight ? next.X > end.X : next.X < end.X);
    }
}
