namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Unit tests for <see cref="PlantUmlDocument"/>: the refusal of includes, the size limit and the argument contract.
/// </summary>
public class PlantUmlDocumentTests
{
    /// <summary>
    ///     Validates that every form of the include directive is refused at its line.
    /// </summary>
    /// <param name="line">The include directive.</param>
    [Theory]
    [InlineData("!include x.iuml")]
    [InlineData("!include <C4/C4_Context>")]
    [InlineData("!includeurl https://example.org/x.iuml")]
    [InlineData("!include_once x.iuml")]
    [InlineData("!include_many x.iuml")]
    [InlineData("!includesub x.iuml!PART")]
    [InlineData("!includedef x.iuml")]
    [InlineData("!import x.zip")]
    [InlineData("  !INCLUDE x.iuml")]
    public void Parse_AnyInclude_IsRefusedWithoutReading(string line)
    {
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{line}\nA -> B\n@enduml"));
        Assert.Equal(2, error.Line);
        Assert.Contains("a diagram reads no file", error.Message);
    }

    /// <summary>
    ///     Validates that a text longer than the size limit is refused before it is parsed.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Parse_TextOverLimit_IsRefused()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxTextSize = 10 };
        var text = "@startuml\n" + new string('A', 100) + " -> B\n@enduml\n";

        // Act / Assert
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, limits));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 0, 0), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a text whose names a class diagram refuses is read as the next kind of diagram that PlantUML
    ///     tries, here a description diagram, where a dot is a letter of a name.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="nodes">The expected number of nodes, without the packages and the notes.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("interface Store\npackage shop {\ninterface Store.Order\n}\nhide empty members", 2)]
    [InlineData("interface Store\npackage shop {\ninterface Store.Order\n}\nremove Store", 2)]
    [InlineData("interface Store\nStore.Order --> Bill", 3)]
    [InlineData("interface Store\nStore.Order }o--|{ Bill", 3)]
    [InlineData("interface Store\nStore.Order -[norank]-> Bill", 3)]
    [InlineData("interface Store\nStore.Order --(0)-- Bill", 3)]
    [InlineData("interface \"Wait...\"\ninterface Go", 2)]
    [InlineData("package \"Wait...\" {\ninterface Go\n}", 1)]
    [InlineData("package shop {\ninterface Store\ninterface Store.Order\n}", 2)]
    [InlineData("package shop {\ninterface Store\ncircle Store.Order\n}", 2)]
    [InlineData("interface Store.Order\ninterface Store.Order.Line", 2)]
    [InlineData("interface Go\nnote \"n\" as Store\nnote \"m\" as Store.Order", 1)]
    [InlineData("interface Go\n(Go, Store) .. Bill", 3, "usecase")]
    [InlineData("interface Go\nStore <<x>>", 2, "usecase")]
    [InlineData("card Go [\nx\n]\n\"a b\" <<x>>", 2, "usecase")]
    public void PlantUmlDocument_Parse_NameThatAClassDiagramRefuses_IsReadAsTheNextKind(string body, int nodes, string type = "component")
    {
        // Act
        var document = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n");

        // Assert
        Assert.Equal((type, nodes), (document.DiagramType, document.NodeCount));
    }

    /// <summary>
    ///     Validates that the reason of the class diagram is the one that is given when no other kind draws the text, and
    ///     that another reason than a name does not make the text another kind of diagram.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the reason.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("interface Store\npackage shop {\nclass Store.Order\n}", 4, "the name 'Store' is already used by an element; a package cannot have it")]
    [InlineData("interface Store\npackage shop {\ninterface Store.Order\n}\nremove Store*+", 4, "the name 'Store' is already used by an element; a package cannot have it")]
    [InlineData("interface Store\npackage shop {\ninterface Store.Order\n}\nStore [k] --> Store", 4, "the name 'Store' is already used by an element; a package cannot have it")]
    [InlineData("interface Store\nStore::x : Order", 3, "'Store::x' is a member, so it has no members")]
    [InlineData("class Store\n(Store, Order) .. Bill", 3, "there is no element 'Order'")]
    [InlineData("class Store\nOrder <<x>>", 3, "there is no class 'Order' to give a stereotype to")]
    [InlineData("allowmixing\n[Store]\nclass Order", 3, "'[Store]' is not a class diagram statement")]
    [InlineData("allowmixing\nactor Ann\n(Buy)", 4, "'(Buy)' is not a class diagram statement")]
    [InlineData("allowmixing\nstart\n:Buy;\nstop", 2, "'allowmixing' is not a statement of an activity diagram")]
    public void PlantUmlDocument_Parse_NoKindDrawsIt_GivesTheFirstReason(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that page texts, settings and comments before or after the mistake of a class diagram change neither
    ///     its reason nor its line, and make no other kind of diagram of it.
    /// </summary>
    /// <param name="other">The statements before the diagram, or after it.</param>
    [Theory]
    [InlineData("title Stock")]
    [InlineData("title\nStock\nof goods\nend title")]
    [InlineData("header [x] --> (y)")]
    [InlineData("caption Stock")]
    [InlineData("mainframe Stock")]
    [InlineData("legend\ncomponent c\nend legend")]
    [InlineData("scale 2")]
    [InlineData("skinparam classFontColor red")]
    [InlineData("skinparam{\nclassFontColor red\n}")]
    [InlineData("hide members")]
    [InlineData("' actor a")]
    [InlineData("/' actor a\nnode b '/")]
    public void PlantUmlDocument_Parse_PageTextsBesideAMistake_KeepTheFirstReason(string other)
    {
        foreach (var (body, line, reason) in new[]
        {
            ("interface Store\npackage shop {\nclass Store.Order\n}", 4, "the name 'Store' is already used by an element; a package cannot have it"),
            ("interface Go\nStore --> Store.Order", 3, "the name 'Store' is already used by an element; a package cannot have it"),
            ("interface Store\nStore::x : Order", 3, "'Store::x' is a member, so it has no members"),
        })
        {
            // Act
            var before = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{other}\n{body}\n@enduml\n"));
            var after = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{body}\n{other}\n@enduml\n"));

            // Assert
            Assert.Equal((line + 1 + other.Count(c => c == '\n'), reason), (before.Line, before.Message));
            Assert.Equal((line, reason), (after.Line, after.Message));
        }
    }

    /// <summary>
    ///     Validates that a name in an element is refused where PlantUML draws a class diagram without one of the two
    ///     elements: another kind of diagram would not be what PlantUML draws either.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the reason.</param>
    /// <param name="element">The element whose name the package has.</param>
    [Theory]
    [InlineData("interface Go\nStore --> Store.Order", 3, "Store")]
    [InlineData("package shop {\ninterface Store\nStore.Order --> Bill\n}", 4, "Store")]
    [InlineData("package shop {\ninterface Store\nStore.Order : total\n}", 4, "Store")]
    [InlineData("package shop {\ninterface Store\npackage Store.Order {\n}\n}", 4, "Store")]
    [InlineData("package shop {\ninterface Store\nnote \"n\" as Store.Order\n}", 4, "Store")]
    [InlineData("interface Store.Order\nGo --> Store.Order.Line", 3, "Order")]
    public void PlantUmlDocument_Parse_NameThatAClassDiagramLoses_IsRefused(string body, int line, string element)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, $"the name '{element}' is already used by an element; a package cannot have it"), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a mistake in a class diagram gives its reason: no other kind draws a note on a name or a member
    ///     that nothing declares.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the reason.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("Animal <|-- Duck\nAnimal <|-- Fish\nnote left of Duck.age : years", 4, "the note is on 'Duck.age', but nothing has this name")]
    [InlineData("Store *-- Bill\nhide members\nnote top of Bill.sum : in euros", 4, "the note is on 'Bill.sum', but nothing has this name")]
    [InlineData("note right of Store : x\nItem -- Store.Order", 2, "the note is on 'Store', but nothing has this name")]
    [InlineData("Animal <|-- Duck\nnote left of Duck::age\nyears\nend note", 3, "no member 'age' is drawn in 'Duck'")]
    [InlineData("Animal <|-- Duck\nnote left of Goose::age\nyears\nend note", 3, "the note is on 'Goose', but nothing has this name")]
    [InlineData("Animal <|-- Duck\nnote left of Duck::age : years", 3, "this is not a note on the member 'Duck::age'")]
    [InlineData("A --> B\nB --> C\nnote \"n\" as B\nnote right of A::x\nt\nend note", 4, "the name 'B' is already used")]
    [InlineData("frame Store {\ninterface Order\n}\ninterface Go\nGo -- Go.In\nnote right of Store.Bill : x", 6, "the name 'Go' is already used by an element; a package cannot have it")]
    [InlineData("A --> B\nB --> C\nnote \"n\" as B\nnote right of Bill : x", 4, "the name 'B' is already used")]
    public void PlantUmlDocument_Parse_NoteOnAnUndeclaredName_GivesTheFirstReason(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates the kind of a text with a link to a member, a small circle or an association class, alone and beside
    ///     what only some kinds have. What PlantUML reads as a message stays one, also with <c>::</c> in a name in quotes.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="type">The type.</param>
    [Theory]
    [InlineData("A -> B::x", "sequence")]
    [InlineData("participant A\nA -> B::x", "sequence")]
    [InlineData("state A\nA -> B::x", "state")]
    [InlineData("component A\nA -> B::x", "component")]
    [InlineData("class B {\nx\n}\nA -> B::x", "class")]
    [InlineData("A::x -> B\nclass A {\nx\n}", "class")]
    [InlineData("state A\nA::x -> B", "state")]
    [InlineData("\"A::x\" -> \"B::y\"", "sequence")]
    [InlineData("\"A::x\" -> B : t\nnote over \"A::x\" : n", "sequence")]
    [InlineData("actor A\n\"A::x\" -> B", "sequence")]
    [InlineData("component A\n\"A::x\" -> B", "component")]
    [InlineData("\"A::x\" -> B\nclass A {\nx\n}", "class")]
    [InlineData("A -() b", "component")]
    [InlineData("actor A\nA -() b", "usecase")]
    [InlineData("component A\nA -() b", "component")]
    [InlineData("A -> B\nA -() b", "class")]
    [InlineData("(A, B) .. C", "usecase")]
    [InlineData("actor A\n(A, B) .. C", "usecase")]
    [InlineData("component A\n(A, B) .. C", "usecase")]
    [InlineData("A -> B\n(A, B) .. C", "class")]
    public void PlantUmlDocument_Parse_LinksToMembersAndPoints_FollowTheOtherStatements(string body, string type)
    {
        // Act
        var document = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n");

        // Assert
        Assert.Equal(type, document.DiagramType);
        Assert.NotEmpty(document.LayoutScene().Items);
    }

    /// <summary>
    ///     Validates that a small circle, an association class and a link to a member are refused beside a participant.
    /// </summary>
    /// <param name="statement">The statement.</param>
    [Theory]
    [InlineData("A -() b")]
    [InlineData("A::x -> B")]
    [InlineData("(A, B) .. C")]
    public void PlantUmlDocument_Parse_LinksOfClassDiagramsBesideAParticipant_AreRefused(string statement) =>
        Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\nparticipant A\n{statement}\n@enduml\n"));

    /// <summary>
    ///     Validates that a class diagram whose package only a dotted name made is refused when an element takes its name:
    ///     PlantUML draws the element and loses what is in the package, so another kind of diagram would be wrong too.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("note \"n\" as Store.Item\ninterface Store")]
    [InlineData("package Store.Item {\n}\ninterface Store")]
    public void PlantUmlDocument_Parse_NameOfAPackageThatAClassDiagramLoses_IsRefused(string body)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal("'Store' is already a package", ex.Message);
    }

    /// <summary>
    ///     Validates that a missing text is refused.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Parse_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PlantUmlDocument.Parse(null!));
    }

    /// <summary>
    ///     Validates that a canceled token stops the layout.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_LayoutScene_Canceled_Throws()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nA -> B\n@enduml\n");
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(source.Token));
    }
}
