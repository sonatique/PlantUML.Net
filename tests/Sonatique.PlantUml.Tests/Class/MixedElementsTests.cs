using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Unit tests for the <c>MixedElements</c> unit: the elements of other kinds in a class diagram, and the maps and
///     tables of json in description and state diagrams.
/// </summary>
public class MixedElementsTests
{
    /// <summary>
    ///     Validates that a keyword declares its element after <c>allowmixing</c>, and also without it when it starts
    ///     with <c>mix_</c>.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    /// <param name="symbol">The expected symbol, or null for a state.</param>
    [Theory]
    [InlineData("person", "Person")]
    [InlineData("artifact", "Artifact")]
    [InlineData("actor", "Actor")]
    [InlineData("actor/", "BusinessActor")]
    [InlineData("folder", "Folder")]
    [InlineData("card", "Card")]
    [InlineData("file", "File")]
    [InlineData("package", "Package")]
    [InlineData("rectangle", "Rectangle")]
    [InlineData("hexagon", "Hexagon")]
    [InlineData("label", "Label")]
    [InlineData("node", "Node")]
    [InlineData("frame", "Frame")]
    [InlineData("cloud", "Cloud")]
    [InlineData("action", "Action")]
    [InlineData("process", "Process")]
    [InlineData("database", "Database")]
    [InlineData("queue", "Queue")]
    [InlineData("stack", "Stack")]
    [InlineData("storage", "Storage")]
    [InlineData("agent", "Agent")]
    [InlineData("usecase", "UseCase")]
    [InlineData("usecase/", "BusinessUseCase")]
    [InlineData("component", "Component")]
    [InlineData("boundary", "Boundary")]
    [InlineData("control", "Control")]
    [InlineData("collections", "Collections")]
    [InlineData("state", null)]
    public void PlantUmlMixedElements_Keyword_DeclaresItsElement(string keyword, string? symbol)
    {
        // Act
        var allowed = Parse($"AllowMixing\nclass A\n{keyword} \"Long name\" as B <<S>> #red\n{keyword.ToUpperInvariant()} C");
        var prefixed = Parse($"class A\nmix_{keyword} \"Long name\" as B <<S>> #red\nMIX_{keyword} C");

        // Assert
        var expected = (symbol is null ? ClassKind.State : ClassKind.Element, symbol is null ? (DescriptionSymbol?)null : Enum.Parse<DescriptionSymbol>(symbol));
        Assert.All(new[] { allowed, prefixed }, model =>
        {
            Assert.Equal(["A", "B", "C"], model.Entities.Select(e => e.Id));
            Assert.Equal(["A", "Long name", "C"], model.Entities.Select(e => e.Display));
            Assert.All(model.Entities.Skip(1), e => Assert.Equal(expected, (e.Kind, e.Symbol)));
            Assert.Equal(["S"], model.Entities[1].Stereotypes);
            Assert.Equal(new Rgba32(255, 0, 0, 255), model.Entities[1].Colors!.Back);
        });
    }

    /// <summary>
    ///     Validates that a keyword of a class diagram keeps its meaning after <c>allowmixing</c>, and that only
    ///     <c>mix_</c> gives it the one of a description diagram.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_KeywordOfAClassDiagram_StaysOne()
    {
        // Act
        var model = Parse("allow_mixing\ninterface I\nentity E\ncircle C\npackage P {\nmix_entity F\n}\nmix_interface J\nclass actor\nactor : text\nactor <<S>>\nactor --> I");

        // Assert
        Assert.Equal(
            [("I", ClassKind.Interface), ("E", ClassKind.Entity), ("C", ClassKind.Circle), ("P.F", ClassKind.Element), ("J", ClassKind.Element), ("actor", ClassKind.Class)],
            model.Entities.Select(e => (e.Id, e.Kind)));
        Assert.Equal(["text"], model.Entities[^1].Body);
        Assert.Equal(["S"], model.Entities[^1].Stereotypes);
        Assert.Single(model.Links);
    }

    /// <summary>
    ///     Validates the name, the shown text, and the symbol of a declaration: the marks around a name choose the
    ///     symbol, those around a shown text only inside its quotes or with a slash after them, and a point makes a
    ///     package.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="id">The expected id.</param>
    /// <param name="display">The expected text.</param>
    /// <param name="symbol">The expected symbol.</param>
    [Theory]
    [InlineData("component (Buy it)", "Buy it", "Buy it", "UseCase")]
    [InlineData("usecase [A b] as C", "C", "A b", "UseCase")]
    [InlineData("usecase \"[A b]\" as C", "C", "[A b]", "Component")]
    [InlineData("component (A b)/ as C", "C", "(A b)/", "UseCase")]
    [InlineData("component :Ann:", "Ann", "Ann", "Actor")]
    [InlineData("component :Ann:/", ":Ann:/", ":Ann:/", "Actor")]
    [InlineData("component () I", "I", "I", "Interface")]
    [InlineData("actor \"x\\ny\" <<S>> as B <<T>> $tag [[http://a.example]]", "B", "x\ny", "Actor")]
    [InlineData("actor p.q", "p.q", "p.q", "Actor")]
    [InlineData("actor o.B", "o.B", "o.B", "Actor")]
    [InlineData("package \"Old parts\" as old", "old", "Old parts", "Package")]
    public void PlantUmlMixedElements_Name_IsReadAsInPlantUml(string declaration, string id, string display, string symbol)
    {
        // Act
        var model = Parse($"allowmixing\n{declaration}\nclass Z");

        // Assert
        var entity = model.Entities[0];
        Assert.Equal((id, display, Enum.Parse<DescriptionSymbol>(symbol)), (entity.Id, entity.Display.Replace("\\n", "\n", StringComparison.Ordinal), entity.Symbol));
        Assert.Equal(id.Contains('.', StringComparison.Ordinal) ? 1 : 0, model.Packages.Count);
    }

    /// <summary>
    ///     Validates that a second declaration keeps the element and its symbol, and changes its text, and its color and
    ///     stereotypes only when it has some.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_SecondDeclaration_ChangesTheElement()
    {
        // Act
        var model = Parse("allowmixing\nactor A <<S>> #red\ncomponent \"X\" as A\nclass B {\n+ x\n}\ncomponent \"Y\" as B <<(X,red) T>> #blue\npackage P #red {\n}\nactor \"Z\" as P");

        // Assert
        var (a, b, p) = (model.Entities[0], model.Entities[1], Assert.Single(model.Packages));
        var red = new Rgba32(255, 0, 0, 255);
        Assert.Equal((DescriptionSymbol.Actor, "X", red), (a.Symbol, a.Display, a.Colors!.Back));
        Assert.Equal(["S"], a.Stereotypes);
        Assert.Equal((ClassKind.Class, "Y", new Rgba32(0, 0, 255, 255), 'X', red), (b.Kind, b.Display, b.Colors!.Back, b.SpotCharacter, b.SpotColor));
        Assert.Equal([" T"], b.Stereotypes);
        Assert.Equal(["+ x"], b.Body);
        Assert.Equal(("Z", red), (p.Title, p.Colors!.Back));
    }

    /// <summary>
    ///     Validates that a class diagram draws an element with a text over several lines without <c>allowmixing</c>, and
    ///     that a text of such elements alone is a class diagram, where a point makes a package.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_TextOverSeveralLines_NeedsNoAllowMixing()
    {
        // Act
        var model = Parse("component a.C <<S>> [[http://a.example]] #red;line:blue [one\ntwo\n]\nusecase U as \"\nthree\n\"\nU --> D");

        // Assert
        Assert.Equal([("a.C", "one\ntwo"), ("U", "three"), ("D", "D")], model.Entities.Select(e => (e.Id, e.Display)));
        Assert.Equal([DescriptionSymbol.Component, DescriptionSymbol.UseCase, null], model.Entities.Select(e => e.Symbol));
        Assert.Equal(["S"], model.Entities[0].Stereotypes);
        Assert.Equal(new Rgba32(0, 0, 255, 255), model.Entities[0].Colors!.Line);
        Assert.Equal("a", Assert.Single(model.Packages).Id);
    }

    /// <summary>
    ///     Validates that a member of a state is a line of its description, and that <c>layout_new_line</c> changes
    ///     nothing, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_StateAndNewLine_AreRead()
    {
        // Act
        var model = Parse("allowmixing\nstate S\nlayout_new_line\nS : one\nLayout_New_Line\nS : two");

        // Assert
        Assert.Equal(["one", "two"], Assert.Single(model.Entities).Body);
    }

    /// <summary>
    ///     Validates mixed elements beside links to members, hidden and removed elements, and pages.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="expected">The texts of each page in their alphabetical order, without the letters in the circles, and the number of its links.</param>
    [Theory]
    [InlineData("class A {\nx\ny\n}\nactor B\nA::x --> B\nB --> A::y", "A B x y 2")]
    [InlineData("class A {\nx\n}\nactor B $t\nA::x --> B\nnode N\nremove $t", "A N x 0")]
    [InlineData("class A {\nx\n}\nactor B\nA::x --> B\nhide B", "A x 0")]
    [InlineData("class A {\nx\n}\nactor B\nB --> A::x\nhide A members", "A B 1")]
    [InlineData("class A {\nx\n}\nstate S <<s>>\nusecase U\nS --> A::x\nremove <<s>>\nhide U", "A x 0")]
    [InlineData("map M {\nk => 1\n}\nactor B\nM::k --> B\nB [q] --> M\nB -[norank]-> M", "1 B M k q 3")]
    [InlineData("class A {\nx\n}\ncomponent K {\nportin p\nportout q\nclass B {\ny\n}\n}\nA::x --> p\nB::y --> q\nq --> A", "A B K p q x y 3")]
    [InlineData("class A {\nx\n}\nnode N {\nport p $t\nportout q\nclass B\n}\nA::x --> p\nB --> q\nremove $t", "A B N q x 1")]
    [InlineData("class A {\nx\n}\nnode N {\nport p $t\nportout q\nclass B\n}\nA::x --> p\nB --> q\nhide $t", "A B N q x 1")]
    [InlineData("class A {\nx\n}\nnode N {\nport p\n}\nA::x --> p\nhide N", "A x 0")]
    [InlineData("class A {\nx\n}\nnode N {\nport p\n}\nA::x --> p\nhide A members", "A N p 1")]
    [InlineData("class A\nnode N {\nport p\nport q\n}\nA --> p\nremove @unlinked", "A N p 1")]
    [InlineData("class A {\nx\n}\nnode N {\nport p\nclass B {\ny\n}\n}\nnote left of A::x\non x\nend note\nnote right of p : on p\nA::x --> p\np --> B::y", "A B N on p on x p x y 2")]
    [InlineData("class A\nactor B\nA --> B\nnewpage\nallowmixing\nclass E {\nx\n}\nnode D\nE::x --> D\nD --> E", "A B 1|D E x 2")]
    [InlineData("class A\nnewpage\nallowmixing\nclass E {\nx\n}\nnode D {\nport p\n}\nE::x --> p", "A 0|D E p x 1")]
    public void PlantUmlMixedElements_MembersVisibilityAndPages_AreRight(string body, string expected)
    {
        // Act
        var pages = PlantUmlDocument.Parse($"@startuml\nallowmixing\n{body}\n@enduml\n").LayoutPages();

        // Assert
        Assert.Equal(expected, string.Join('|', pages.Select(p => string.Join(' ', p.Items.OfType<SceneText>().Select(t => t.Text).Where(t => t != "C").Order(StringComparer.Ordinal).Append($"{p.Items.OfType<ScenePath>().Count(i => i.Role == "link")}")))));
    }

    /// <summary>
    ///     Validates that a port stands on the border of its container, a package or an element, on the side of its
    ///     keyword, also with its declaration in a <c>together</c> block and after <c>mix_</c>.
    /// </summary>
    /// <param name="container">The opener of the container.</param>
    [Theory]
    [InlineData("package P")]
    [InlineData("namespace N")]
    [InlineData("component C")]
    [InlineData("together {\n}\nnode N")]
    public void PlantUmlMixedElements_Port_StandsOnTheBorder(string container)
    {
        foreach (var direction in new[] { "top to bottom direction", "left to right direction" })
        {
            // Act
            var scene = PlantUmlDocument.Parse(
                $"@startuml\nallowmixing\n{direction}\n{container} {{\nport p\ntogether {{\nmix_portout \"Out\" as q #red\nclass B {{\ny\n}}\n}}\n}}\nclass A {{\nx\n}}\nA::x --> p\np --> B::y\nB --> q\n@enduml\n").LayoutScene();

            // Assert
            SceneRect Box(string id) => Scene.BoundsOf([scene.Items.OfType<ScenePath>().First(i => i.Id?.EndsWith(id, StringComparison.Ordinal) == true) with { Stroke = null }])!.Value;
            var (frame, input, output) = (Box(container[^1..]), Box("p"), Box("q"));
            Assert.Equal((12, 12), (input.Width, input.Height));
            Assert.Equal(
                direction[0] == 't' ? (frame.Y, frame.Bottom) : (frame.X, frame.Right),
                direction[0] == 't' ? (input.Y + 6, output.Y + 6) : (input.X + 6, output.X + 6));
            Assert.Contains(scene.Items.OfType<ScenePath>(), i => i.Id?.EndsWith('q') == true && i.Fill == new Rgba32(255, 0, 0, 255));
            Assert.Equal(3, scene.Items.Count(i => i.Role == "link"));
        }
    }

    /// <summary>
    ///     Validates that a statement that PlantUML refuses, or whose text it leaves out, is refused at its place.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("class A\nactor B\nallowmixing", 3, 1, "'actor' is not an element of a class diagram")]
    [InlineData("class A\nallowmixing all", 3, 1, "'allowmixing all' is not a class diagram statement")]
    [InlineData("class A\nlayout_new_line 2", 3, 1, "'layout_new_line 2' is not a class diagram statement")]
    [InlineData("class A\nmix_actor", 3, 1, "'mix_actor' is not a class diagram statement")]
    [InlineData("class A\nmix_thing B", 3, 1, "'mix_thing B' is not a class diagram statement")]
    [InlineData("class A\nmix_circle B", 3, 1, "a circle is an element of a class diagram")]
    [InlineData("class A\nmix_port B", 3, 1, "a port outside a container is not drawn; declare it inside one, such as 'component C {' ... '}'")]
    [InlineData("allowmixing\ntogether {\nportout B\n}", 4, 1, "a port outside a container is not drawn; declare it inside one, such as 'component C {' ... '}'")]
    [InlineData("allowmixing\nnode N {\nport p <<s>>\n}", 4, 1, "the stereotype of the port 'p' is not drawn; a port shows only its name")]
    [InlineData("allowmixing\nnode N {\nport p\np : text\n}", 5, 1, "'p' is not a class, so its member is not drawn")]
    [InlineData("class A\nnode N {\nport p\n}", 4, 1, "'port' is not an element of a class diagram")]
    [InlineData("class A\nactor :Main Admin:", 3, 1, "'actor' is not an element of a class diagram")]
    [InlineData("actor :p: as Q\nclass A", 3, 1, "'class' is not an element of a usecase diagram, which line 2 makes this")]
    [InlineData("allowmixing\nactor B as \"Long\"", 3, 9, "'as \"Long\"' cannot follow the declaration of 'B'")]
    [InlineData("allowmixing\nstate S {\n}", 3, 9, "'{' cannot follow the declaration of 'S'")]
    [InlineData("allowmixing\nnode B #line:red", 3, 8, "an element of another kind has only a background color here")]
    [InlineData("allowmixing\nnode B ##red", 3, 8, "an element of another kind has only a background color here")]
    [InlineData("allowmixing\nnode #red B", 3, 6, "the element needs a name")]
    [InlineData("allowmixing\nnode a-b", 3, 6, "the element needs a name")]
    [InlineData("allowmixing\nnode B\nclass B", 4, 1, "'B' is already an element")]
    [InlineData("allowmixing\nnote \"n\" as B\nnode B", 4, 1, "'B' is already a note")]
    [InlineData("allowmixing\nnode B\nB : text", 4, 1, "'B' is not a class, so its member is not drawn")]
    [InlineData("class C\ncomponent C [\nx\n]", 3, 1, "'C' is already an element")]
    [InlineData("class A\ncomponent C [\nx", 3, 1, "the multi-line description is not closed")]
    [InlineData("class A\nactor/ C [\nx\n]", 3, 1, "'actor/ C [' is not a class diagram statement")]
    [InlineData("allowmixing\nclass A {\nx\n}\nactor B\nA::z --> B", 7, 1, "no member 'z' is drawn in 'A'")]
    [InlineData("allowmixing\nclass A {\nx\n}\nactor B\nB::x --> A", 7, 1, "no member 'x' is drawn in 'B'")]
    [InlineData("allowmixing\nclass A\nactor B\nnewpage\nclass C\nactor D", 7, 1, "'actor' is not an element of a class diagram")]
    [InlineData("[C]\nmap M {\nk *-> C\n}", 4, 1, "a link from a map entry is only drawn in a class diagram")]
    [InlineData("state C\nmap M {\nk *-> C\n}", 4, 1, "a link from a map entry is only drawn in a class diagram")]
    public void PlantUmlMixedElements_Mistake_IsRefusedAtItsPlace(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n").LayoutPages());

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
        Assert.False(string.IsNullOrEmpty(ex.Hint) && ex.Code == PlantUmlDiagnosticCodes.SyntaxError);
    }

    /// <summary>
    ///     Validates that the elements of other kinds are bounded like classes: their number, and the length of their
    ///     texts and stereotypes.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_Limits_Hold()
    {
        // Arrange
        var nodes = new PlantUmlLimits { MaxNodes = 2 };
        var labels = new PlantUmlLimits { MaxLabelLength = 10 };

        // Act / Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, Assert.Throws<PlantUmlException>(() => Parse("allowmixing\nactor A\nstate B\nnode C", nodes)).Code);
        foreach (var body in new[] { "allowmixing\nactor \"12345678901\" as A", "allowmixing\nactor A <<12345678901>>", "component A [\n12345\n678901\n]", "component A <<12345678901>> [\nx\n]" })
        {
            Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, Assert.Throws<PlantUmlException>(() => Parse(body, labels)).Code);
        }
    }

    /// <summary>
    ///     Validates that maps and tables of json are elements of description and state diagrams, also in a frame, with
    ///     their stereotypes, colors, and rows, and that links find them.
    /// </summary>
    /// <param name="type">The type of the diagram.</param>
    /// <param name="first">The statement that makes it one.</param>
    /// <param name="frame">The opener of a frame.</param>
    [Theory]
    [InlineData("component", "[A]", "node N {")]
    [InlineData("state", "state A", "state N {")]
    public void PlantUmlMixedElements_Tables_AreElementsOfOtherDiagrams(string type, string first, string frame)
    {
        // Act
        var document = PlantUmlDocument.Parse(
            $"@startuml\n{first}\njson J <<S>> #red {{\n\"a\": [1, 2]\n}}\n{frame}\nmap \"Long name\" as M {{\nk => v\n}}\n}}\njson one true\nA --> J\nA --> M\none <-- A\n@enduml\n");

        // Assert
        Assert.Equal(type, document.DiagramType);
        var tables = document.Diagram switch
        {
            DescriptionModel model => model.Elements.Select(e => e.Table),
            StateModel model => model.Elements.Select(e => e.Table),
            _ => [],
        };
        var (j, m, one) = tables.OfType<ClassEntity>().ToList() is [var x, var y, var z] ? (x, y, z) : throw new InvalidOperationException("not three tables");
        Assert.Equal(("J", ClassKind.Json, new Rgba32(255, 0, 0, 255)), (j.Display, j.Kind, j.Colors!.Back));
        Assert.Equal(["S"], j.Stereotypes);
        Assert.NotNull(j.Json);
        Assert.Equal(("Long name", ClassKind.Map), (m.Display, m.Kind));
        Assert.Equal([("k", "v")], m.Entries);
        Assert.Equal(("one", ClassKind.Json), (one.Display, one.Kind));
        Assert.Equal(3, document.LayoutScene().Items.Count(i => i.Role == "link"));
    }

    /// <summary>
    ///     Validates the kind of a text of plain links and tables of json, as PlantUML chooses it: a class diagram when
    ///     the table comes first, a state diagram when a link names it before.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("json J {\n\"a\": 1\n}\nA --> J", "class")]
    [InlineData("A --> J\njson J {\n\"a\": 1\n}", "state")]
    [InlineData("json K 1\nK --> J\njson J {\n\"a\": 1\n}", "state")]
    [InlineData("A --> M\nmap M {\na => b\n}", "state")]
    public void PlantUmlMixedElements_LinksAndTables_ChooseTheKind(string body, string type)
    {
        // Act
        var document = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n");

        // Assert
        Assert.Equal(type, document.DiagramType);
    }

    /// <summary>
    ///     Validates that a table whose name a link of a class diagram used already is refused, and the hint says what to
    ///     do.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_TableAfterItsLink_IsRefusedWithAHint()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nclass A\nA --> J\njson J {\n\"a\": 1\n}\n@enduml\n"));

        // Assert
        Assert.Equal((4, "'J' is already an element"), (ex.Line, ex.Message));
        Assert.StartsWith("write the table before the links that use it", ex.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates what a state diagram does with a table that a later statement names: a map gets an entry, a state
    ///     statement changes the title, and a description or states inside are refused, since PlantUML leaves them out.
    /// </summary>
    [Fact]
    public void PlantUmlMixedElements_StatementsOnATableOfAStateDiagram_AreReadOrRefused()
    {
        // Act
        var model = Assert.IsType<StateModel>(PlantUmlDocument.Parse("@startuml\n[*] --> A\nmap M {\n}\nM : a => b\nstate \"Title\" as M #red\n@enduml\n").Diagram);

        // Assert
        var map = model.Elements.Single(e => e.Id == "M").Table!;
        Assert.Equal([("a", "b")], map.Entries);
        Assert.Equal(("Title", new Rgba32(255, 0, 0, 255)), (map.Display, map.Colors!.Back));
        foreach (var (statement, line, column, reason) in new[]
        {
            ("map M {\n}\nM :  text", 5, 6, "'text' is not a map entry"),
            ("json J 1\nJ : text", 4, 1, "'J' is a table, so it has no description"),
            ("json J 1\nstate J {\nstate B\n}", 4, 1, "'J' is a table; it cannot hold states"),
        })
        {
            var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n[*] --> A\n{statement}\n@enduml\n"));
            Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
        }
    }
}
