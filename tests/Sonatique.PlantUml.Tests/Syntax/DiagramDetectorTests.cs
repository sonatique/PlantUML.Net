using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Unit tests for the <c>DiagramDetector</c> unit: the type from the tag, from the statements in PlantUML's factory
///     order, the recognized types that are not drawn, and the errors.
/// </summary>
public class DiagramDetectorTests
{
    /// <summary>
    ///     Detects the type of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The detected type.</returns>
    private static DetectedDiagram Detect(string text) =>
        DiagramDetector.Detect(Preprocessor.Run(text, PlantUmlLimits.Default, CancellationToken.None), CancellationToken.None);

    /// <summary>
    ///     Validates that a diagram whose statements are all sequence statements is a sequence diagram.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_SequenceStatements_IsSequence()
    {
        // Arrange
        const string text = "@startuml\ntitle T\nactor User\nUser -> Web : go\nalt ok\nWeb --> User\nelse\nend\nnote over User\nclass is text here\nend note\n== x ==\n...\n|||\n@enduml\n";

        // Act
        var detected = Detect(text);

        // Assert
        Assert.Equal("sequence", detected.DiagramType);
        Assert.Equal(("actor", 3), (detected.Keyword, detected.Location.Line));
    }

    /// <summary>
    ///     Validates that a diagram of the new activity syntax is an activity diagram.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_ActivityStatements_IsActivity()
    {
        // Arrange
        const string text = "@startuml\nstart\n:read;\nif (ok?) then (yes)\n:go;\nelse (no)\nendif\n(A)\nstop\n@enduml\n";

        // Act
        var detected = Detect(text);

        // Assert
        Assert.Equal("activity", detected.DiagramType);
    }

    /// <summary>
    ///     Validates that the first statement with a keyword of another type names that type, which is not drawn.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("(*) --> First", "activity-legacy")]
    [InlineData("robust \"Web\" as W", "timing")]
    [InlineData("[Design] lasts 5 days", "gantt")]
    public void PlantUmlDiagramDetector_Detect_OtherTypeKeyword_IsRecognized(string statement, string type)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{statement}\n@enduml\n");

        // Assert
        Assert.Equal(type, detected.DiagramType);
    }

    /// <summary>
    ///     Validates that the class family and the state diagram are detected and drawn: a class, an interface, or a
    ///     class relationship is a class diagram, an object or a map declared first is an object diagram, and a state, a
    ///     composite state with regions, or a transition from the start is a state diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("class Car", "class")]
    [InlineData("interface Shape", "class")]
    [InlineData("Foo <|-- Bar", "class")]
    [InlineData("A ..> B", "class")]
    [InlineData("a::b --> c", "class")]
    [InlineData("A : field", "class")]
    [InlineData("package P {\nclass C\n}", "class")]
    [InlineData("object order", "object")]
    [InlineData("map M {\nk => v\n}", "object")]
    [InlineData("json J {\n\"a\": {\n\"b\": \"x -> y {\"\n},\n\"c\": [\n{\n}\n]\n}\nclass C", "class")]
    [InlineData("object O\njson J {\n\"a\": \"\\\"}\",\n\"b\": {\n}\n}", "object")]
    [InlineData("json J {\n\"a\": {\n\"b\": \"no end\n}\n}\nclass C", "class")]
    [InlineData("class C {\n+ field : int\n--\n}\nC --> D", "class")]
    [InlineData("[*] --> Idle", "state")]
    [InlineData("state Idle", "state")]
    [InlineData("state A {\n[*] --> B\n--\n[*] --> C\n}", "state")]
    [InlineData("A --> B\nA : entered\n[*] --> A", "state")]
    public void PlantUmlDiagramDetector_Detect_ClassFamily_IsDrawn(string text, string type)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal(type, detected.DiagramType);
    }

    /// <summary>
    ///     Validates that a component diagram is detected and drawn: a component declared with its keyword or in
    ///     brackets, an interface written <c>() name</c>, or a component in a container.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("[Web] --> [Db]")]
    [InlineData("component Web")]
    [InlineData("() HTTP - Web")]
    [InlineData("node N {\n[C]\n}\n[C] --> D")]
    public void PlantUmlDiagramDetector_Detect_ComponentDiagram_IsDrawn(string text)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("component", detected.DiagramType);
    }

    /// <summary>
    ///     Validates that a use case diagram is detected and drawn: a use case declared with its keyword or in
    ///     parentheses (with what follows it), an actor written <c>:name:</c> (which opens no multi-line action, as its
    ///     ending <c>;</c> never comes), or a use case in a boundary.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("usecase Buy")]
    [InlineData("actor A $tag\nA --> B")]
    [InlineData("actor \"A b\" as A <<s>> $tag")]
    [InlineData("actor A\nurl of A is [[http://a.b]]\n(Buy)")]
    [InlineData("(Buy) --> (Pay)")]
    [InlineData(":Guest:\n:Account Owner: as AO\nGuest --> (Pay)")]
    [InlineData("actor A\nrectangle R {\n(Pay) #back:white;line:green\n}")]
    public void PlantUmlDiagramDetector_Detect_UseCaseDiagram_IsDrawn(string text)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("usecase", detected.DiagramType);
    }

    /// <summary>
    ///     Validates that a deployment diagram (a description diagram without a use case or component construct) is
    ///     detected: nodes, artifacts, and the other deployment symbols, also as containers, a queue
    ///     before a symbol that no sequence diagram has, and an archimate element.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("node Server")]
    [InlineData("artifact App\nnode Host\nApp --> Host")]
    [InlineData("queue Jobs\nstorage Disk {\nfile Data\n}\nJobs --> Data")]
    [InlineData("person P\nhexagon H\nP --> H")]
    [InlineData("archimate #Business \"Biz\" as biz")]
    [InlineData("node Host\narchimate #Technology \"Tech\" as tech\ntech --> Host")]
    [InlineData("action Pack\nPack --> Send")]
    [InlineData("archimate #Business Sales [\nfirst\nA -> B\n]")]
    [InlineData("Process P {\nACTION a\n}")]
    public void PlantUmlDiagramDetector_Detect_DeploymentDiagram_IsDrawn(string text)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("deployment", detected.DiagramType);
    }
    /// <summary>
    ///     Validates that an activity diagram whose action is never closed stays an activity diagram when no graph
    ///     family reads its text, so the activity parser locates the unclosed action.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_UnclosedActionOfActivity_IsActivity()
    {
        // Arrange / Act
        var detected = Detect("@startuml\nstart\n:never closed\nstill text\n@enduml\n");

        // Assert
        Assert.Equal("activity", detected.DiagramType);
    }

    /// <summary>
    ///     Validates that a text without a declaration is of the kind that PlantUML draws: what no message has (an arrow
    ///     without a head, end labels at the arrow, a thickness, ...) makes a class diagram, and several styles with a
    ///     semicolon a description diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("A -- B : x", "class")]
    [InlineData("A o-- B", "class")]
    [InlineData("A \"1\" --> \"0..*\" B : has", "class")]
    [InlineData("A \"1:n\" --> B", "class")]
    [InlineData("\"A b\" --> \"1\" \"C d\"", "class")]
    [InlineData("A -[thickness=4]> B : a", "class")]
    [InlineData("A -[plain]> B", "class")]
    [InlineData("A -[norank]> B", "class")]
    [InlineData("A -0-> B", "class")]
    [InlineData("A [H] --> B", "class")]
    [InlineData("A --> [*] : done:", "state")]
    [InlineData("[*] --> \"A b\"", "state")]
    [InlineData("A -up> B", "class")]
    [InlineData("A }|--o{ B", "class")]
    [InlineData("A ~> B", "deployment")]
    [InlineData("A ~-> B", "deployment")]
    [InlineData("A x-~x B", "deployment")]
    [InlineData("@2 A -> B", "class")]
    [InlineData("A -[#red;dashed]> B", "deployment")]
    [InlineData("A -[#red,dashed]> B", "sequence")]
    [InlineData("A -[hidden]> B", "sequence")]
    [InlineData("A x-- B", "sequence")]
    [InlineData("A x- B", "sequence")]
    [InlineData("A -_> B", "sequence")]
    [InlineData("A <_- B", "sequence")]
    [InlineData("A o-_> B", "sequence")]
    [InlineData("A <-:|> B", "sequence")]
    [InlineData("A -o B", "class")]
    [InlineData("class C\nA -_> B", "class")]
    [InlineData("[A] x- [B]", "component")]
    [InlineData("A -x B\nC -(0)- D", "class")]
    [InlineData("A--xB", "class")]
    [InlineData("A--xB: x", "class")]
    [InlineData("C -> D : m\nA--xB", "class")]
    [InlineData("actor U\nA--xB", "usecase")]
    [InlineData("A$x -> B", "class")]
    [InlineData("$x --> B : m", "class")]
    [InlineData("A -> B\nA -> C$x", "class")]
    [InlineData("participant x.y\nx.y -> B", "sequence")]
    [InlineData("actor x.y #red", "sequence")]
    [InlineData("participant x.y <<$s>>", "sequence")]
    [InlineData("participant \"a -- b\"", "sequence")]
    [InlineData("participant x.y$t", "class")]
    [InlineData("participant x=y", "class")]
    [InlineData("participant x.y #red;line:blue", "class")]
    [InlineData("actor o--B\nA -> B", "class")]
    [InlineData("entity x.y : m", "class")]
    [InlineData("participant x.@y", "sequence")]
    [InlineData("node x.@y", "class")]
    [InlineData("node x=y", "class")]
    [InlineData("node x.y$t", "deployment")]
    [InlineData("state x=y", "class")]
    [InlineData("A -/ B", "sequence")]
    [InlineData("A -\\ B", "sequence")]
    [InlineData("\"A b\" --> \"C d\"", "sequence")]
    [InlineData("\"a:b\" -> C : x", "sequence")]
    [InlineData("A -> B : \"1\" x \"2\"", "sequence")]
    [InlineData("[-> A : x", "sequence")]
    [InlineData("A -> B\ntitle \"a\" -> \"b\"", "sequence")]
    [InlineData("loop \"a\" -- \"b\"\nA -> B\nend", "sequence")]
    [InlineData("A -> B\nreturn \"a\" --> \"b\"", "sequence")]
    [InlineData("Bob++", "sequence")]
    [InlineData("Bob -- #red", "sequence")]
    [InlineData("create actor Bob", "sequence")]
    [InlineData("\u2026 5 min \u2026", "sequence")]
    [InlineData("start\nnote right\nBob --\nend note", "activity")]
    [InlineData("Class x<- B : y", "sequence")]
    [InlineData("Object o<- B", "sequence")]
    [InlineData("Map x-> B ++ : x", "sequence")]
    [InlineData("Enum o-->o B : y", "sequence")]
    [InlineData("Object x->B", "sequence")]
    [InlineData("Class o-- B", "class")]
    [InlineData("class o.B", "class")]
    [InlineData("class x--y", "sequence")]
    [InlineData("class x--y {\na\n}", "class")]
    [InlineData("-class x--y {\na\n}", "class")]
    [InlineData("# abstract class A\n{\na\n}", "class")]
    [InlineData("class A\nA <<s>>", "class")]
    [InlineData("class A\n() a.b", "class")]
    [InlineData("state A.B\nA.B : text", "state")]
    [InlineData("Switch -> Router : packet", "sequence")]
    [InlineData("Start x-> B", "sequence")]
    [InlineData("Switch *-- Port", "class")]
    [InlineData("Group *-- User", "class")]
    [InlineData("Box \"1\" *-- \"many\" Item", "class")]
    [InlineData("Loop \"1\" *-- \"many\" Item\nA -> B\nend", "sequence")]
    [InlineData("loop \"a\" -[wavy]-> \"b\"\nA -> B\nend", "sequence")]
    [InlineData("A -> \"Shop b\" : Order:", "sequence")]
    [InlineData("A <- \"Shop b\" : Order:", "sequence")]
    [InlineData("actor A\nA --> \"Shop b\" : Order:", "sequence")]
    [InlineData("A -- \"Shop b\" : Order:", "class")]
    [InlineData("class A\nA --> \"Shop b\" : Order:", "class")]
    [InlineData("(a) --> \"Shop b\" : Order:", "usecase")]
    [InlineData("[a] --> :u:", "usecase")]
    [InlineData("A -- :u:", "usecase")]
    [InlineData("process -> action : x", "sequence")]
    [InlineData("Process -> B ++ : x\nB --> Process --", "sequence")]
    [InlineData("archimate <- B", "sequence")]
    [InlineData("A -> B : process [\nB -> A", "sequence")]
    [InlineData("participant process\nprocess -> B", "sequence")]
    [InlineData("class Action\nAction : run()", "class")]
    [InlineData("Process <|-- Action", "class")]
    [InlineData("state process\nprocess --> [*]", "state")]
    [InlineData("frame F {\nstate B\n}", "state")]
    [InlineData("Frame F Begin\n[*] --> B\nend state", "state")]
    [InlineData("frame F {\n[B]\n}", "component")]
    [InlineData("frame F {\nclass B\n}", "class")]
    [InlineData("start\n:one\nprocess two\naction three;", "activity")]
    public void PlantUmlDiagramDetector_Detect_LinksAlone_FollowTheirArrow(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that an element may have the name of a keyword that takes no text at its place: the links make a class
    ///     diagram, alone and beside other links. (PlantUML says class for each of these texts.)
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("Return")]
    [InlineData("Create")]
    [InlineData("Destroy")]
    [InlineData("Activate")]
    [InlineData("Deactivate")]
    [InlineData("Autonumber")]
    [InlineData("Also")]
    [InlineData("Ignore")]
    [InlineData("End")]
    [InlineData("Else")]
    public void PlantUmlDiagramDetector_Detect_LinkFromKeywordName_IsClass(string name)
    {
        Assert.Equal("class", Detect($"@startuml\n{name} *-- User\nUser --> Role\n@enduml\n").DiagramType);
        Assert.Equal("class", Detect($"@startuml\n{name} \"1\" *-- \"0..*\" User\n@enduml\n").DiagramType);
        Assert.Equal("class", Detect($"@startuml\n{name} -- User\n@enduml\n").DiagramType);
        Assert.Equal("class", Detect($"@startuml\nUser *-- {name}\n{name} --> Role\n@enduml\n").DiagramType);
    }

    /// <summary>
    ///     Validates that a keyword that takes a text keeps it where it can stand: <c>return</c> after a message,
    ///     <c>else</c>, <c>also</c> and <c>end</c> in a group, a link of a class diagram or not.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("A -> B\nreturn *-- User", "sequence")]
    [InlineData("Return *-- User\nUser -> Role\nReturn *-- Admin", "class")]
    [InlineData("alt a\nA -> B\nelse \"a\" -- \"b\"\nB -> A\nend", "sequence")]
    [InlineData("par a\nA -> B\nalso \"a\" -- \"b\"\nB -> A\nend", "sequence")]
    [InlineData("loop a\nA -> B\nend \"a\" -- \"b\"", "sequence")]
    [InlineData("A -> B\nElse *-- User", "class")]
    [InlineData("A -> B\nCreate *-- User", "class")]
    [InlineData("A -> B\nnewpage \"a\" -- \"b\"\nB -> A", "sequence")]
    [InlineData("Group *-- User\nUser --> Role", "sequence")]
    [InlineData("Loop -> B\nEnd -- B", "class")]
    [InlineData("alt a\nA -> B\nelse (x)\nB -> A\nend", "sequence")]
    [InlineData("partition a\nA -> B\nelse == b\nB -> A\nend", "sequence")]
    [InlineData("partition a\nA -> B\nelse (x) -- (y)\nB -> A\nend", "sequence")]
    [InlineData("partition a\nA -> B\nalso \"a\" -- \"b\"\nB -> A\nend", "sequence")]
    [InlineData("partition == a\nA -> B\nend", "sequence")]
    [InlineData("partition .. a\nA -> B\nend", "sequence")]
    [InlineData("partition <|-- a\nA -> B\nend", "sequence")]
    [InlineData("partition <|-- a\na -- b", "class")]
    [InlineData("partition a -- b {\n:c;\n}", "activity")]
    [InlineData("partition a {\nif (b) then (c)\n:d;\nelse (e) -- (f)\n:g;\nendif\n}", "activity")]
    public void PlantUmlDiagramDetector_Detect_TextOfKeyword_IsNoLink(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that a partition is part of a sequence diagram when another statement is one of it, also when only a
    ///     note names a participant. Alone it makes an activity diagram, as in PlantUML.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("partition one\nA -> B : x\nend", "sequence")]
    [InlineData("partition#red #blue one {\nA -> B : x\nend", "sequence")]
    [InlineData("partition one\nparticipant A\nend", "sequence")]
    [InlineData("partition one\nnote over A : t\nend", "sequence")]
    [InlineData("partition -> B : x\nend -> partition", "sequence")]
    [InlineData("partition one\nend", "activity")]
    [InlineData("partition one {\n:a;\n}", "activity")]
    [InlineData("partition one {\nnote left : t\n}", "activity")]
    public void PlantUmlDiagramDetector_Detect_Partition_FollowsTheStatementsInIt(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that what a text says does not decide the kind: the marks of other kinds (<c>(*)</c>, <c>[*]</c>,
    ///     an arrow, an opening brace) in an action, a test, a note, a title, a lane, a label, or a quoted name.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("start\n:read count(*) of rows;\nstop", "activity")]
    [InlineData("start\nif (count(*) > 0?) then (yes)\n:a;\nendif\nstop", "activity")]
    [InlineData("start\nif (a --> (*)) then (yes)\n:a;\nendif\nstop", "activity")]
    [InlineData("start\n:a;\nnote right: count(*)\nstop", "activity")]
    [InlineData("title count(*) of rows\nstart\n:a;\nstop", "activity")]
    [InlineData("title a --> (*)\nstart\n:a;\nstop", "activity")]
    [InlineData("|count(*)|\nstart\n:a;\nstop", "activity")]
    [InlineData("start\n:read\nb --> (*)\nc;\nstop", "activity")]
    [InlineData("start\n:a;\n-> (*);\n:b;\nstop", "activity")]
    [InlineData("start\n:a;\n(*)\n:b;\nstop", "activity")]
    [InlineData("start\npartition --Init--> {\n:a;\n}\nstop", "activity")]
    [InlineData("[Web] --> [Db] : select(*)", "component")]
    [InlineData("component \"count(*)\" as A\nA --> [Db]", "component")]
    [InlineData("actor B\nB \"(*)\" --> C", "usecase")]
    [InlineData("(*)\nactor B", "usecase")]
    [InlineData("state A\nA : count(*)", "state")]
    [InlineData("[*] --> A\nnote right of A : (*) --> x", "state")]
    [InlineData("Object --> A : open {\nA --> (u)", "usecase")]
    [InlineData("usecase U as \"one\\n--\\ntwo\"", "usecase")]
    [InlineData("participant \"a\\n--\\nb\" as A\nA -> B : x", "sequence")]
    [InlineData("component C as \"a --> b\"", "component")]
    [InlineData("(*) --> a", "activity-legacy")]
    [InlineData("(*top) --> a", "activity-legacy")]
    [InlineData("a -->[x] (*)", "activity-legacy")]
    [InlineData("(*)-down->a : x", "activity-legacy")]
    [InlineData("a -> b\nb --> (*)", "activity-legacy")]
    [InlineData("component A\nA --> (*)", "activity-legacy")]
    [InlineData("node x.y\nx.y --> G", "deployment")]
    [InlineData("state x.y\nx.y --> G", "deployment")]
    [InlineData("archimate x.y\nx.y --> G", "class")]
    [InlineData("frame F <<s>> #pink {\ntogether {\nnode x.y #khaki\n}\n}\nframe F2 {\n}\nx.y --> F2", "deployment")]
    [InlineData("class x.y\nx.y --> G", "class")]
    [InlineData("Node o-- B\nclass B", "class")]
    [InlineData("A --> ==b==\n==b== -[#red]-> \"C d\"\nnote left : x\ntitle T", "activity-legacy")]
    [InlineData("a -> b : x\n==c== --> a", "activity-legacy")]
    [InlineData("A --> ==b==\nnote right of A : x", "state")]
    [InlineData("A --> ==b== : x", "state")]
    [InlineData("==b== <-- A", "state")]
    [InlineData("[*] --> ==b==\n==b== --> ==c==", "state")]
    [InlineData("a -> b\n==c==\nb --> a : ==d==\n==e== --> ==f==", "sequence")]
    [InlineData("a -> b\n|||\n||45||\nb -> a", "sequence")]
    [InlineData("a --> b\n||\nc --> d", "state")]
    [InlineData("a --> b\n----\nc --> d", "state")]
    [InlineData("class a {\n==b==\n--c--\n}\na ==> d", "class")]
    [InlineData("(5)B --> C", "class")]
    [InlineData("C -> (5)B", "class")]
    [InlineData("A||-/B", "class")]
    [InlineData("A -> B\n(5)B -- B", "class")]
    public void PlantUmlDiagramDetector_Detect_MarksInsideTexts_DoNotDecide(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that an entity with what only a class has is a class, as in PlantUML: a body, a generic, a class that
    ///     it extends or implements, or a line style, whose bracket opens no text. Other entities are participants.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("entity x {}", "class")]
    [InlineData("entity x.y <<s>> { }", "class")]
    [InlineData("entity \"x y\" as x #red {}", "class")]
    [InlineData("entity x<T>", "class")]
    [InlineData("entity x.y <T> <<s>>", "class")]
    [InlineData("entity x extends Z", "class")]
    [InlineData("entity x.y <<s>> implements A.b", "class")]
    [InlineData("A -> B\nentity \"x y\" as x extends A, B {}", "class")]
    [InlineData("entity x ##red", "class")]
    [InlineData("entity x ##[dotted]blue", "class")]
    [InlineData("entity x <<s>> #red ##[dotted]blue", "class")]
    [InlineData("entity x ##[dotted]blue {\ny\n}", "class")]
    [InlineData("entity x <<s>> ##[bold]blue {\ny\n}\nA -> x", "class")]
    [InlineData("interface x ##[dotted]blue", "class")]
    [InlineData("interface x <<s>> ##[dashed]blue {\ny\n}", "class")]
    [InlineData("class A\ninterface x ##[dotted]blue {\ny()\n}\nx <|.. A", "class")]
    [InlineData("entity \"x ## y\" as x", "sequence")]
    [InlineData("entity x <<a ## b>>", "sequence")]
    [InlineData("entity x [[http://a.b y ## z]]", "sequence")]
    [InlineData("entity x [[http://a.b y extends z]]\nA -> x", "sequence")]
    [InlineData("entity x [[http://a.b y]] ##red", "class")]
    [InlineData("entity x<<s>>", "sequence")]
    [InlineData("entity extends", "sequence")]
    [InlineData("entity \"a extends b\"", "sequence")]
    [InlineData("entity x <<a extends b>>\nA -> x", "sequence")]
    public void PlantUmlDiagramDetector_Detect_EntityWithPartsOfAClass_IsClass(string text, string type)
    {
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);
        Assert.StartsWith("<svg", PlantUmlDiagram.ToSvg($"@startuml\n{text}\n@enduml\n"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a text is a use case or deployment diagram when each of its lines is a statement of one, also
    ///     when an actor <c>:x:</c> could open an action of several lines: PlantUML tries the activity diagram later.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("rectangle R {\n:User: as u\n}\nshop as \"Web shop\"")]
    [InlineData(":User: as u\nnode N {\n[A]\n}\nshop as \"Web shop\"\nfolder F {\n[B]\n}")]
    [InlineData("\"a:b\" as shop #lightblue\n:b c: as c\nnode N {\n}")]
    [InlineData(":User: #red\nnote1 as (Buy it) <<st>>")]
    [InlineData(":User:\n\"Web shop\"")]
    [InlineData(":User:\nshop <<st>> #red;line:blue")]
    [InlineData("link #red")]
    [InlineData("link #red\nlink --> (Buy)")]
    [InlineData("together {\n:P: as p << H >>\n}\nrectangle T {\n}\nq as \"M B\" << As >>")]
    [InlineData(":P: as p\nrectangle R\nq as \"M B\"")]
    public void PlantUmlDiagramDetector_Detect_OnlyElements_IsNoActivityDiagram(string text)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("usecase", detected.DiagramType);
        Assert.StartsWith("<svg", PlantUmlDiagram.ToSvg($"@startuml\n{text}\n@enduml\n"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that an action without its end hides no element of another diagram, and that it is still named when
    ///     nothing else says what the diagram is.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("rectangle R {\n:User: as u\n}\nwhat is this", "deployment")]
    [InlineData("start\n:a;\n:b\nstop", "activity")]
    [InlineData("start\npartition P {\n:a\n}\nstop", "activity")]
    [InlineData("link #red\n:a;", "activity")]
    [InlineData("start\nlink #red", "activity")]
    public void PlantUmlDiagramDetector_Detect_OpenAction_KeepsTheLikelyKind(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that a statement of no kind is refused at its place, and that marks inside a text do not name the
    ///     kind.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_NoKind_ThrowsAtTheStatement()
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Detect("@startuml\na -> b : x[*] (*)\nwhat is this\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3), (ex.Code, ex.Line));
        Assert.EndsWith("is not a statement of a sequence diagram", ex.Message.Split('\n')[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a mistake is named where PlantUML names it: at the first statement that is refused by the kind
    ///     that reads the most lines, whatever a line further on declares; and that the reason names this kind. An action
    ///     without its end is a mistake where it starts.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line that PlantUML names.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A -> B\nbogus\nactivate B", 3, "'bogus' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nbogus\nclass C", 3, "'bogus' is not a class diagram statement")]
    [InlineData("A -> B\nbogus\njson J {\n\"a\": 1\n}", 3, "'bogus' is not a class diagram statement")]
    [InlineData("start\n:a;\n(A)\nstpo", 5, "'stpo' is not a statement of an activity diagram")]
    [InlineData("start\nif (x) then (yes)\n:a;\nendif\nstpo", 6, "'stpo' is not a statement of an activity diagram")]
    [InlineData("left to right direction\nAlice -> Bob : x\nactivate Alice", 4, "'activate Alice' is not a class diagram statement")]
    [InlineData("actor Customer\nCustomer -> (Buy)\nwrong line", 4, "'wrong line' is not a usecase diagram statement")]
    [InlineData(":User: --> (Buy)\nstpo\n(Buy) --> (Pay)", 3, "'stpo' is not a usecase diagram statement")]
    [InlineData("Order --> clock\nclock : tick()\nbogus", 4, "'bogus' is not a class diagram statement")]
    [InlineData("class A\nobject O\nbogus\ncomponent C", 4, "'bogus' is not a class diagram statement")]
    [InlineData("[*] --> A\nbogus\nclass B", 3, "'bogus' is not a state diagram statement")]
    [InlineData("start\n:a;\n:b\nstop", 4, "the action is not closed")]
    [InlineData(":a\nstop", 2, "the action is not closed")]
    [InlineData("allowmixing\nstart", 2, "'allowmixing' is not a statement of an activity diagram")]
    public void PlantUmlDiagramDetector_Detect_Mistake_IsNamedByTheKindThatReadsTheMost(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that the mistake is the same when the lines of the statements go backwards, or are one line: a loop, a
    ///     procedure and an included file make such statements.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="mistake">The index of the statement that is named.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A -> B\nbogus\nactivate B", 1, "'bogus' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nbogus\nclass C", 1, "'bogus' is not a class diagram statement")]
    [InlineData("start\n:a;\n(A)\nstpo", 3, "'stpo' is not a statement of an activity diagram")]
    [InlineData("actor Customer\nCustomer -> (Buy)\nwrong line", 2, "'wrong line' is not a usecase diagram statement")]
    [InlineData("[*] --> A\nbogus\nclass B", 1, "'bogus' is not a state diagram statement")]
    [InlineData("allowmixing\nstart", 0, "'allowmixing' is not a statement of an activity diagram")]
    [InlineData("start\nif (x\ny) then (yes)\n:a;\nendif\nstpo", 5, "'stpo' is not a statement of an activity diagram")]
    [InlineData("Project starts 2020-01-01\n[Task] lasts 3 days", 1, "'gantt' diagrams are not drawn by this version")]
    [InlineData("A -> B\nbogus\nbogus\n[Task] lasts 3 days", 1, "'bogus' is not a statement of a sequence diagram")]
    [InlineData("class A\nbogus\nrobust \"Web\" as W", 1, "'bogus' is not a class diagram statement")]
    public void PlantUmlDiagramDetector_Detect_LinesWithoutAnOrder_GiveTheSameMistake(string body, int mistake, string reason)
    {
        var texts = body.Split('\n');
        foreach (var lineOf in new Func<int, int>[] { i => i + 1, i => texts.Length - i, _ => 1 })
        {
            // Act
            var ex = Assert.Throws<PlantUmlException>(() => PlantUmlTestHelpers.ParseStatements(null, [.. texts.Select((text, i) => (lineOf(i), text))]));

            // Assert
            Assert.Equal((lineOf(mistake), reason), (ex.Line, ex.Message));
        }
    }

    /// <summary>
    ///     Validates that a text of a kind that is not drawn says so, but not when only a later line is one of such a
    ///     kind; and that a macro of a library names no kind.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the reason.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("[Task] lasts 3 days\n[Other] lasts 2 days", 2, "'gantt' diagrams are not drawn by this version")]
    [InlineData("Project starts 2020-01-01\n[Task] lasts 3 days", 3, "'gantt' diagrams are not drawn by this version")]
    [InlineData("A -> B\nbogus\nbogus\n[Task] lasts 3 days", 3, "'bogus' is not a statement of a sequence diagram")]
    [InlineData("robust \"Web\" as W\n@0\nW is Idle", 2, "'timing' diagrams are not drawn by this version")]
    [InlineData("nwdiag {\nnetwork n {\n}\n}", 2, "'nwdiag' diagrams are not drawn by this version")]
    [InlineData("json\n{ \"a\": 1 }", 2, "'json' diagrams are not drawn by this version")]
    [InlineData("class A\nbogus\nrobust \"Web\" as W", 3, "'bogus' is not a class diagram statement")]
    [InlineData("Person(a, \"A\")\nSystem(b, \"B\")", 2, "'Person(a, \"A\")' is not a statement of any kind of diagram")]
    public void PlantUmlDiagramDetector_Detect_KindThatIsNotDrawn_IsNamedWhereItStarts(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that an action without its colon is refused at its place, also when it starts with a word that
    ///     declares an element of a deployment diagram.
    /// </summary>
    /// <param name="text">The action.</param>
    [Theory]
    [InlineData("process the order")]
    [InlineData("Action needed")]
    public void PlantUmlDiagramDetector_Detect_ActionWithoutColon_ThrowsAtTheStatement(string text)
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Detect($"@startuml\nstart\n:a;\n{text}\nstop\n@enduml\n"));

        // Assert
        Assert.Equal((4, $"'{text}' is not a statement of an activity diagram"), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates the kind that a note gives a text: a note at a participant is part of a sequence diagram, also
    ///     alone; one with a name, on a link, in braces, above an element, or with a color of several parts is not.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("note over A : t", "sequence")]
    [InlineData("hnote over A\nt\nendhnote", "sequence")]
    [InlineData("title x\nnote left of A\nt\nend note", "sequence")]
    [InlineData("A -> B\nnote right : t", "sequence")]
    [InlineData("set namespaceSeparator none\nA -> B : x", "sequence")]
    [InlineData("scale 0.5\nA -> B : x", "sequence")]
    [InlineData("scale -> B : x", "sequence")]
    [InlineData("page -> B : x", "sequence")]
    [InlineData("title->B : x", "sequence")]
    [InlineData("mainframe -> B\nA -> B : x", "sequence")]
    [InlineData("mainframe m\nhide stereotype", "class")]
    [InlineData("legend class A\nstart\n:a;", "activity")]
    [InlineData("set separator none\nclass A", "class")]
    [InlineData("rotate --|> page", "class")]
    [InlineData("page.x -> B : x", "sequence")]
    [InlineData("minwidth.x -> B : x", "sequence")]
    [InlineData("rotate.x -> B : x", "sequence")]
    [InlineData("footbox.x -> B : x", "sequence")]
    [InlineData("set.x -> B : x", "sequence")]
    [InlineData("page\u00E9 -> B : x", "sequence")]
    [InlineData("end.x -> B : x", "sequence")]
    [InlineData("note.x -> B : x", "sequence")]
    [InlineData("header.Nav --> [B]", "component")]
    [InlineData("A --> B\npage : x", "class")]
    [InlineData("A -> B\nnote right #aqua : t", "sequence")]
    [InlineData("A -> B\nnote right of A #aqua;line:red : t", "sequence")]
    [InlineData("A -> B\nnote left : t {", "sequence")]
    [InlineData("note \"t\" as N", "class")]
    [InlineData("note as N\nt\nend note", "class")]
    [InlineData("A -> B\nnote \"t\" as N", "class")]
    [InlineData("A -> B\nnote on link : t", "class")]
    [InlineData("A -> B\nnote right on link : t", "class")]
    [InlineData("A -> B\nnote right {\nt\n}", "class")]
    [InlineData("A -> B\nnote right of A {\nt\n}", "class")]
    [InlineData("A -> B\nnote right #aqua;line:red : t", "class")]
    [InlineData("A -> B\nnote top of A : t", "class")]
    [InlineData("A -> B\nnote right $x : t", "class")]
    [InlineData("A -> B\nnote right <<s>> $x\nt\nend note", "class")]
    [InlineData("A -> B\nnote right of A <<s>> $x : t", "class")]
    [InlineData("actor A\nnote left of A $x #pink : t", "usecase")]
    [InlineData("A -> B\nnote right : $x", "sequence")]
    [InlineData("A -> B\nnote right of A : $x", "sequence")]
    [InlineData("(a)\nnote right of (a) {\nt\n}", "usecase")]
    [InlineData("[*] --> S\nnote right of S {\nt\n}", "state")]
    public void PlantUmlDiagramDetector_Detect_Notes_FollowTheirForm(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that a line between colons is an actor where the statements are of a graph, and an action where
    ///     they are of an activity diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("rectangle sys {\n(a)\n:u: --> (a)\n}", "usecase")]
    [InlineData(":u:", "usecase")]
    [InlineData(":u: as U <<s>>\nU --> (a)", "usecase")]
    [InlineData("rectangle sys {\n:a;\n}", "activity")]
    [InlineData(":a: b;", "activity")]
    [InlineData(":a: b: c;", "activity")]
    [InlineData(":a : b\nc;", "activity")]
    [InlineData(":a -> b;", "activity")]
    [InlineData(":a;\n(A)", "activity")]
    [InlineData("start\n:a --> b\nc;", "activity")]
    [InlineData("#red:a;", "activity")]
    [InlineData("#red:if (a) then\n:b;\nendif", "activity")]
    [InlineData("- one\n* two", "activity")]
    [InlineData("group one\n:a;\nend group", "activity")]
    [InlineData("group one\nA -> B\nend", "sequence")]
    [InlineData(":x\n<code>\ny **b**\n</code>\nz;", "activity")]
    [InlineData(":a;\n-> one\nA -> B : two;\n:b;", "activity")]
    [InlineData("if (A -> B\nC -> D) then\n:b;\nendif", "activity")]
    [InlineData("-> go, then stop", "activity")]
    [InlineData("-> Bob;", "activity")]
    [InlineData("link -> B", "sequence")]
    [InlineData("endfork -> forkagain", "sequence")]
    public void PlantUmlDiagramDetector_Detect_Colons_AreActorsOrActions(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that a source of messages without a sender is a sequence diagram, as in PlantUML, and that an arrow
    ///     with a text that is no message belongs to an activity diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The type.</param>
    [Theory]
    [InlineData("-> Bob", "sequence")]
    [InlineData("--> Bob : hello;", "sequence")]
    [InlineData("-[#red]>> \"Bob B\" ++ : hello", "sequence")]
    [InlineData("->x Bob\n-> Eve", "sequence")]
    [InlineData("-> Bob/x", "activity")]
    [InlineData("-[plain]> Bob", "activity")]
    [InlineData("-> Bob <<st>> : x", "activity")]
    public void PlantUmlDiagramDetector_Detect_MessagesWithoutSender_AreSequence(string text, string type) =>
        Assert.Equal(type, Detect(text).DiagramType);

    /// <summary>
    ///     Validates that colors of several parts, which no message and no participant has, make another kind of diagram,
    ///     and that a hash in a quoted name does not.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="type">The type.</param>
    [Theory]
    [InlineData("A -> B #red : x", "sequence")]
    [InlineData("A -> B #red;text:blue : x", "class")]
    [InlineData("A -> B #line:red", "class")]
    [InlineData("A -> B #line.dashed : x", "class")]
    [InlineData("actor A #red\nA -> B", "sequence")]
    [InlineData("queue A #red;line:blue\nnode B\nA -> B", "deployment")]
    [InlineData("actor \"x #b;c\"\nA -> B", "sequence")]
    public void PlantUmlDiagramDetector_Detect_ColorsOfSeveralParts_AreNoMessage(string text, string type) =>
        Assert.Equal(type, Detect(text).DiagramType);

    /// <summary>
    ///     Validates the kinds of texts with circles, diamonds, and frames: with classes or plain names they are class
    ///     diagrams, with a component, a node, or an actor description diagrams.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("circle A\n() \"x\" as B\nclass C", "class")]
    [InlineData("() A\nA --> B", "class")]
    [InlineData("diamond A\nclass B\nA -- B", "class")]
    [InlineData("<> A\nA -- B", "class")]
    [InlineData("class A\n{\n:x\n}", "class")]
    [InlineData("node N {\nclass A\n}", "class")]
    [InlineData("rectangle R {\nA --> B\n}", "class")]
    [InlineData("circle A\n[B]", "component")]
    [InlineData("() A\nnode B", "component")]
    [InlineData("() A -- [B]", "component")]
    [InlineData("rectangle R {\nactor A\n}", "usecase")]
    [InlineData("node N {\n[A]\n}", "component")]
    [InlineData("object \"1\" --> B\nmap M {\n}", "object")]
    public void PlantUmlDiagramDetector_Detect_CirclesAndFrames_FollowTheOtherElements(string text, string type) =>
        Assert.Equal(type, Detect($"@startuml\n{text}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates PlantUML's factory order for texts that several families could read: a plain message is a sequence
    ///     diagram, a class relationship a class diagram, a link to a use case or a component a description diagram, a
    ///     state declaration a state diagram, and a class mixed with an actor is still a class diagram (whose parser
    ///     refuses the actor).
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("A --> B\nB --> C : x", "sequence")]
    [InlineData("A o-> B", "sequence")]
    [InlineData("Foo <|-- Bar", "class")]
    [InlineData("actor User\nUser --> (Login)", "usecase")]
    [InlineData("A -> B\nB -> (U)", "usecase")]
    [InlineData("actor Guest as g\npackage P {\nusecase UC1\n}\ng --> UC1", "usecase")]
    [InlineData("DataAccess - [First Component]", "component")]
    [InlineData("[A] --> B", "component")]
    [InlineData("node N\ncloud C", "deployment")]
    [InlineData("state A\nA --> B : go", "state")]
    [InlineData("class A\nactor B", "class")]
    [InlineData("(*) --> A", "activity-legacy")]
    public void PlantUmlDiagramDetector_Detect_GraphFamilies_FollowPlantUmlOrder(string text, string type)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal(type, detected.DiagramType);
    }

    /// <summary>
    ///     Validates that a skin parameter block (<c>skinparam element {</c>, its lines, nested blocks, and its closing
    ///     brace) is one statement that every type accepts, so it keeps the type the other statements give: a sequence
    ///     diagram with or without a participant declaration, and every graph family.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("skinparam participant {\n  BackgroundColor #DBEAFE\n}\nparticipant A\nA -> B : x", "sequence")]
    [InlineData("skinparam participant {\n  BackgroundColor #DBEAFE\n}\nA -> B : x", "sequence")]
    [InlineData("skinparam sequence {\n  ArrowColor red\n  participant {\n    FontSize 18\n  }\n}\nA -> B : x", "sequence")]
    [InlineData("skinparam activity {\n  BackgroundColor #DBEAFE\n}\nstart\n:a;\nstop", "activity")]
    [InlineData("skinparam class {\n  BackgroundColor #DBEAFE\n}\nclass A\nA --> B", "class")]
    [InlineData("skinparam object {\n  BackgroundColor #DBEAFE\n}\nobject O", "object")]
    [InlineData("skinparam state {\n  BackgroundColor #DBEAFE\n}\n[*] --> S", "state")]
    [InlineData("skinparam usecase {\n  BackgroundColor #DBEAFE\n}\nactor A\nA --> (U)", "usecase")]
    [InlineData("skinparam component {\n  BackgroundColor #DBEAFE\n}\n[C] --> [D]", "component")]
    [InlineData("skinparam node {\n  BackgroundColor #DBEAFE\n}\nnode N", "deployment")]
    public void PlantUmlDiagramDetector_Detect_SkinParamBlock_KeepsTheType(string text, string type)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal(type, detected.DiagramType);
        Assert.NotEqual("skinparam", detected.Keyword);
    }

    /// <summary>
    ///     Validates that the text of an element over several lines is no statement of a graph diagram, and no line of an
    ///     action: a link that starts with an actor opens no action there. With statements of a class diagram alone, such
    ///     an element is in a class diagram; but a package without a brace, and a name or an alias that PlantUML's class
    ///     diagram does not read, make it a description diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    /// <param name="line">The line of the first statement that is not common to all types.</param>
    [Theory]
    [InlineData(":User: --> [a]\nrectangle R [\nx\n]", "usecase", 2)]
    [InlineData(":User: --> (a)\nrectangle R [\nx\n]", "usecase", 2)]
    [InlineData(":User: --> (a) : t >\ncomponent R [\nx\n]", "usecase", 2)]
    [InlineData(":User: -> [Comp]\nrectangle R [\nx\n]", "usecase", 2)]
    [InlineData("title t\n:User: --> [Web shop] : uses >\nnode Server <<a>> [[http://a.example]] #red [first\nstart\nlast]", "usecase", 3)]
    [InlineData("rectangle R as \"x\nstart\ny\"\n:User: --> [a]", "usecase", 2)]
    [InlineData("usecase/ U as \"\nx\n\"\n:User:/ --> U", "usecase", 2)]
    [InlineData("archimate #Business R [\nx\n]\n[a] --> R", "component", 2)]
    [InlineData("node N [\nnote left\n]\nnode M", "deployment", 2)]
    [InlineData("actor A [\nx\n]\n[a] --> A", "usecase", 2)]
    [InlineData("queue Q as \"one\nnote left\nx\"", "class", 2)]
    [InlineData("process Send [\nfirst\nA -> B\n]", "class", 2)]
    [InlineData("action Pack as \"\nfirst\nlast\"", "class", 2)]
    [InlineData("process P [\nstart\n:x;\n]", "class", 2)]
    [InlineData("process P [\nstart\n]\nprocess Q", "deployment", 2)]
    [InlineData("card E [\nx\n]\nfile :Ann:\nC --> A", "deployment", 2)]
    [InlineData("card c [\nx\n]\npackage P", "deployment", 2)]
    [InlineData("package P <<x>> #red\ncard c [\nx\n]", "deployment", 2)]
    [InlineData("card c [\nx\n]\nnode N {\ncard d [\ny\n]\npackage P\n}", "deployment", 2)]
    [InlineData("card c [\nx\n]\ninterface K as L", "component", 2)]
    [InlineData("card c [\nx\n]\nentity \"K\" as \"L\"", "deployment", 2)]
    [InlineData("card c [\nx\n]\ncircle K <<x>> as L", "deployment", 2)]
    [InlineData("card c [\nx\n]\ninterface K as [L]", "component", 2)]
    [InlineData("card c [\nx\n]\ninterface [I]", "class", 2)]
    [InlineData("card c [\nx\n]\nentity (E) #red", "class", 2)]
    [InlineData("card c [\nx\n]\ncircle :C:", "class", 2)]
    [InlineData("card c [\nx\n]\ndiamond [D]", "class", 2)]
    [InlineData("card c [\nx\n]\nclass [A] {\nx\n}", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface [K] as \"L\"", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface \"K\" as [L]", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface [I J]", "component", 2)]
    [InlineData("card c [\nx\n]\ninterface : x :", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface : x", "class", 2)]
    [InlineData("card c [\nx\n]\npackage : x", "class", 2)]
    [InlineData("card c [\nx\n]\n\"c\" <<x>>", "class", 2)]
    [InlineData("card c [\nx\n]\npackage P as Q {\n}", "class", 2)]
    [InlineData("card c [\nx\n]\npackage \"P\" as \"Q\"\n{\n}", "class", 2)]
    [InlineData("card c [\nx\n]\npackage P as Q <<x>> {\nclass A\n}", "class", 2)]
    [InlineData("card c [\nx\n]\npackage [P] {\n}", "deployment", 2)]
    [InlineData("card c [\nx\n]\npackage P <<x>> as Q {\n}", "deployment", 2)]
    [InlineData("card c [\nx\n]\npackage P {\n}", "class", 2)]
    [InlineData("card c [\nx\n]\npackage P\n{\n}", "class", 2)]
    [InlineData("card c [\nx\n]\npackage P {}", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface \"K\" as L", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface K as \"L\"", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface \"a b\"", "class", 2)]
    [InlineData("card c [\nx\n]\nclass A as \"B\"", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface as", "class", 2)]
    [InlineData("package P [\nx\n]", "class", 2)]
    [InlineData("package I [\nx\n]\nI --> B", "class", 2)]
    [InlineData("package P <<s>> #red [\nx\n]\npackage Q {\n}", "class", 2)]
    [InlineData("frame F ##[dashed]blue [\nx\n]", "class", 2)]
    [InlineData("package P as \"\nx\n\"", "class", 2)]
    [InlineData("card c [\nx\n]\ninterface I as \"\ny\n\"\nclass A", "class", 2)]
    [InlineData("interface I <<s>> as \"\nx\n\"\nI --> B", "class", 2)]
    [InlineData("entity I as \"\nx\n\"", "class", 2)]
    [InlineData("circle I as \"\nx\n\"", "class", 2)]
    [InlineData("package P [\nx\n]\ninterface I", "class", 2)]
    [InlineData("package P [\nx\n]\n[C]", "component", 2)]
    [InlineData("allowmixing\npackage P\ncard c [\nx\n]", "class", 2)]
    [InlineData("package P\nclass A", "class", 2)]
    [InlineData("package P\ninterface I", "component", 2)]
    public void PlantUmlDiagramDetector_Detect_ElementsWithTextOverSeveralLines_IsAGraph(string text, string type, int line)
    {
        // Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal((type, line), (detected.DiagramType, detected.Location.Line));
    }

    /// <summary>
    ///     Validates that an activity diagram stays one when a line of an action looks like an element with a text over
    ///     several lines.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("start\n:a\nrectangle R [\nx\n]\nb;\nstop")]
    [InlineData(":a\nrectangle R [\nx\n];")]
    [InlineData(":User: --> [a]\nrectangle R [\nx\n]\nb;")]
    [InlineData(":User: --> [a]\nrectangle R [\nx\n];")]
    [InlineData(":a: b\nrectangle R [\nx\n]\nc;\n:d;")]
    [InlineData(":User: --> (a)\nrectangle R as \"\nx;")]
    [InlineData("|A|\n:User: --> [a]\nrectangle R [\nx\n]\nb;")]
    [InlineData("rectangle P {\n:User: --> [a]\nrectangle R [\nx\n]\nb;\n}")]
    [InlineData("switch (q)\ncase (a)\n:User: --> [a]\nrectangle R [\nx\n]\nb;\nendswitch")]
    [InlineData("repeat\n:a;\nbackward :User: --> [a]\nrectangle R [\nx\n]\nb;\nrepeat while (q)")]
    [InlineData("if (a\nrectangle R [\nx\n] b) then\n:c;\nendif\n-> d\nrectangle R [\nx\n];\n:e;")]
    public void PlantUmlDiagramDetector_Detect_ElementInAnAction_IsActivity(string text)
    {
        // Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("activity", detected.DiagramType);
    }

    /// <summary>
    ///     Validates that a line <c>:a</c> opens a multi-line action only where the diagram has actions: without them,
    ///     2,000 such lines are 2,000 statements; with them, all lines after the first are its text.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_OuterStatements_UnclosedActions_AreStatementsWithoutActions()
    {
        // Arrange
        var source = Preprocessor.Run("@startuml\n" + string.Join('\n', Enumerable.Repeat(":a", 2000)) + "\n@enduml\n", PlantUmlLimits.Default, CancellationToken.None);
        var statements = source.Block.Statements.Where(s => s.Text.Length > 0).ToList();

        // Act
        var without = DiagramDetector.OuterStatements(statements, withActions: false, CancellationToken.None);
        var with = DiagramDetector.OuterStatements(statements, withActions: true, CancellationToken.None);

        // Assert
        Assert.Equal(2000, without.Count);
        Assert.Single(with);
    }

    /// <summary>
    ///     Validates that the scans of the statements stop when the time is up after their first statement.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Scans_TimeIsUpBetweenStatements_Stop()
    {
        // Arrange
        var statements = Preprocessor.Run("@startuml\nclass A\nclass B\n@enduml\n", PlantUmlLimits.Default, CancellationToken.None).Block.Statements;
        Func<IReadOnlyList<SourceStatement>, CancellationToken, object>[] scans =
        [
            (list, token) => DiagramDetector.Each(list, token).Count(),
            (list, token) => DiagramDetector.OuterStatements(list, withActions: true, token),
        ];

        // Act / Assert
        Assert.All(scans, scan =>
        {
            using var time = new CancellationTokenSource();
            Assert.Throws<OperationCanceledException>(() => scan(new CancelingStatements(statements, time), time.Token));
        });
    }

    /// <summary>
    ///     Validates that a diagram with messages to or from the diagram border (found and lost messages, with a circle,
    ///     a cross, a reversed arrow, or a color at the border end, or with an end left out, where the colon of
    ///     <c>A --&gt; :x:</c> starts a label and is not an actor) is a sequence diagram, as in PlantUML.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("participant A\n[-> A : in\nA ->] : out")]
    [InlineData("A -> B\n[o-> A")]
    [InlineData("A ->] : out")]
    [InlineData("[x-> A : x\nA ->x] : y\nA ->o] : z")]
    [InlineData("?-> A : q\nA ->? : r\nA ->o? : s\n?o-> A")]
    [InlineData("A -> B\nA o->o] : k\n[<- A\nA <-] : u\n[<-> A")]
    [InlineData("A -> B\nA -[#red]>] : c")]
    [InlineData("actor A\nA --> :x:")]
    [InlineData("A -> B\nA <- :x: : y")]
    [InlineData("-> A")]
    public void PlantUmlDiagramDetector_Detect_BorderMessages_IsSequence(string text)
    {
        // Arrange / Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("sequence", detected.DiagramType);
    }

    /// <summary>
    ///     Validates the hint of a type that is not drawn: it lists the drawn types.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_UnsupportedHint_ListsDrawnTypes()
    {
        // Arrange
        var detected = Detect("@startuml\n(*) --> A\n@enduml\n");

        // Act
        var hint = DiagramDetector.UnsupportedHint(detected);

        // Assert
        Assert.Contains("only activity, class, component, deployment, object, sequence, state, and usecase diagrams", hint, StringComparison.Ordinal);
        Assert.Contains("activity-legacy", hint, StringComparison.Ordinal);
        Assert.Equal("a, b, and c", DiagramDetector.JoinTypes(["a", "b", "c"]));
        Assert.Equal("a and b", DiagramDetector.JoinTypes(["a", "b"]));
    }

    /// <summary>
    ///     Validates that a tag other than <c>uml</c> names its type.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_OtherTag_NamesType()
    {
        // Arrange / Act
        var detected = Detect("@startmindmap\n* root\n@endmindmap\n");

        // Assert
        Assert.Equal(("mindmap", "@startmindmap"), (detected.DiagramType, detected.Keyword));
    }

    /// <summary>
    ///     Validates that an unknown tag is a located error whose hint names the nearest known tag.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_UnknownTag_ThrowsWithNearestTag()
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Detect("\n@startMindMaps\n* x\n@endMindMaps\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.UnknownDiagram, ex.Code);
        Assert.Equal(2, ex.Line);
        Assert.Contains("@startmindmap", ex.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a diagram without a statement is a syntax error, and that page texts and settings alone are a
    ///     class diagram, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_EmptyDiagram_Throws()
    {
        // Arrange / Act
        var empty = Assert.Throws<PlantUmlException>(() => Detect("@startuml\n@enduml\n"));
        var titleOnly = Detect("@startuml\n\ntitle Only\nhide footbox\n@enduml\n");

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, empty.Code);
        Assert.Equal(("class", "title", 3), (titleOnly.DiagramType, titleOnly.Keyword, titleOnly.Location.Line));
    }

    /// <summary>
    ///     Validates that a statement no type accepts is a syntax error at that statement.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_Detect_UnknownStatement_ThrowsAtStatement()
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Detect("@startuml\nAlice -> Bob\n   what is this\n@enduml\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal((3, 4), (ex.Line, ex.Column));
        Assert.Contains("sequence", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that an unreadable message from a participant named like a declaration keyword of another type
    ///     (deployment, component, class, object, state, use case) is a sequence syntax error at the message, not a
    ///     diagram of that type whose parser refuses the participant declaration.
    /// </summary>
    /// <param name="name">The participant name.</param>
    [Theory]
    [InlineData("Agent")]
    [InlineData("Node")]
    [InlineData("File")]
    [InlineData("Card")]
    [InlineData("Person")]
    [InlineData("Stack")]
    [InlineData("Cloud")]
    [InlineData("Component")]
    [InlineData("Interface")]
    [InlineData("Class")]
    [InlineData("Object")]
    [InlineData("Package")]
    [InlineData("State")]
    [InlineData("Usecase")]
    public void PlantUmlDiagramDetector_Detect_BadMessageFromKeywordNamedParticipant_IsSequenceErrorAtTheMessage(string name)
    {
        // Arrange
        var text = $"@startuml\nactor User\nparticipant {name}\nUser -> {name} : request\n{name} -> (B : call tool\n{name} --> User : answer\n@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Detect(text));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal((5, 1), (ex.Line, ex.Column));
        Assert.Contains($"'{name} -> (B : call tool' is not a statement of a sequence diagram", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that readable messages from participants named like declaration keywords are a sequence diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    [Theory]
    [InlineData("actor User\nparticipant Agent\nUser -> Agent : request\nAgent -> User : call tool\nAgent --> User : answer")]
    [InlineData("Agent -> Bob : hi")]
    [InlineData("Node -> Card : x\nCard --> Node")]
    public void PlantUmlDiagramDetector_Detect_MessagesFromKeywordNamedParticipants_AreSequence(string text)
    {
        // Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert
        Assert.Equal("sequence", detected.DiagramType);
    }

    /// <summary>
    ///     Validates that declarations by keyword followed by links keep naming their type, so the rule that a word an
    ///     arrow starts from is a name leaves real declarations alone.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="type">The expected type.</param>
    [Theory]
    [InlineData("agent A\nnode N\nA --> N", "deployment")]
    [InlineData("node A\nnode B\nA -> B", "deployment")]
    [InlineData("agent X\nX --> Y", "deployment")]
    [InlineData("component C\nC --> D", "component")]
    [InlineData("class A\nA -> B", "class")]
    [InlineData("state S\nS -> T", "state")]
    [InlineData("object o\no --> p", "object")]
    public void PlantUmlDiagramDetector_Detect_KeywordDeclarationsWithLinks_KeepTheirType(string text, string type)
    {
        // Act
        var detected = Detect($"@startuml\n{text}\n@enduml\n");

        // Assert: the drawn type of the declarations, recognized by the declaration keyword on line 2
        Assert.Equal((type, 2), (detected.DiagramType, detected.Location.Line));
    }

    /// <summary>
    ///     Validates which statements start with an arrow from their first word: a message from a keyword-named
    ///     participant does, a declaration followed by more words, a statement without an arrow, and an arrow without
    ///     a left end do not.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="expected">Whether the first word is the left end of an arrow.</param>
    [Theory]
    [InlineData("Agent -> : call tool", true)]
    [InlineData("node --> db", true)]
    [InlineData("State ..> Next : x", true)]
    [InlineData("Class x<- B : y", true)]
    [InlineData("Class o->B", true)]
    [InlineData("x->B", true)]
    [InlineData("class ox->B", false)]
    [InlineData("agent A --> B", false)]
    [InlineData("node Server", false)]
    [InlineData("-> A : x", false)]
    [InlineData("\"Agent\" -> B", false)]
    public void PlantUmlDiagramDetector_StartsWithArrowFromFirstWord_ReadsTheLeftEnd(string text, bool expected)
    {
        // Act
        var starts = DiagramDetector.StartsWithArrowFromFirstWord(text);

        // Assert
        Assert.Equal(expected, starts);
    }

    /// <summary>
    ///     Validates the edit distance of the nearest-tag hint.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_EditDistance_CountsEdits()
    {
        // Arrange / Act / Assert
        Assert.Equal(0, DiagramDetector.EditDistance("uml", "uml"));
        Assert.Equal(1, DiagramDetector.EditDistance("chat", "chart"));
        Assert.Equal(3, DiagramDetector.EditDistance("abc", string.Empty));
    }

    /// <summary>
    ///     Validates the block closers of text blocks: a legend closed with <c>end legend</c> or <c>endlegend</c>, an
    ///     aligned footer alone on its line, and an aligned header with text on one line.
    /// </summary>
    [Fact]
    public void PlantUmlDiagramDetector_BlockClosers_AreRecognized()
    {
        // Act and Assert
        Assert.Equal("endlegend", DiagramDetector.BlockCloser("legend right"));
        Assert.Equal("endlegend", DiagramDetector.BlockCloser("Legend top left"));
        Assert.Null(DiagramDetector.BlockCloser("legend right of it"));
        Assert.True(DiagramDetector.IsCloser("end \t legend", "endlegend"));
        Assert.True(DiagramDetector.IsCloser("endlegend", "endlegend"));
        Assert.False(DiagramDetector.IsCloser("end legends", "endlegend"));
        Assert.Equal("endfooter", DiagramDetector.BlockCloser("left footer"));
        Assert.Null(DiagramDetector.BlockCloser("right header text"));
        Assert.Equal(DiagramDetector.StatementFamily.Common, DiagramDetector.Classify("center header text"));
        Assert.Equal(DiagramDetector.StatementFamily.Sequence, DiagramDetector.Classify("endbox"));
    }

    /// <summary>
    ///     Validates which notes, references and participants go on over the next lines: those without a text after a
    ///     colon, where the colon of a look (<c>#red;line:blue</c>) starts no text, and those with an open bracket.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="closer">The closing keyword, or null for a statement of one line.</param>
    [Theory]
    [InlineData("note left", DiagramDetector.NoteAtStatementCloser)]
    [InlineData("note left #red;line:blue", DiagramDetector.NoteAtStatementCloser)]
    [InlineData("note left #line:blue;red", DiagramDetector.NoteAtStatementCloser)]
    [InlineData("hnote left of A #red;line:blue", "end note")]
    [InlineData("ref over A #red;line:blue", "end ref")]
    [InlineData("note left : see #red;line:blue", null)]
    [InlineData("note left #red : x", null)]
    [InlineData("note left #red;line: x", null)]
    [InlineData("note left #red;line:blue : x", null)]
    [InlineData("note left #red;line:blue:x", null)]
    [InlineData("note \"x #back:red\" as N", null)]
    [InlineData("note \"x\" as N", null)]
    [InlineData("note right {", DiagramDetector.NoteBraceCloser)]
    [InlineData("note right of A #red;line:blue {", DiagramDetector.NoteBraceCloser)]
    [InlineData("note right : {", null)]
    [InlineData("note as N {", "end note")]
    [InlineData("participant A [", DiagramDetector.ParticipantCloser)]
    [InlineData("participant -> B : x [", null)]
    public void PlantUmlDiagramDetector_BlockCloser_ReadsTheLookOfANote(string text, string? closer) =>
        Assert.Equal(closer, DiagramDetector.BlockCloser(text));

    /// <summary>
    ///     Validates which lines end an action: a semicolon after which only stereotypes and one address follow.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="expected">Whether it does.</param>
    [Theory]
    [InlineData("a;", true)]
    [InlineData("a; <<x>> <<y>> [[http://a.b]] ", true)]
    [InlineData("a; <<b>> [[http://a.b]]", true)]
    [InlineData("a <<b>> c;", true)]
    [InlineData("a; <<b <c>> ;", true)]
    [InlineData("a; [[http://a.b]] <<x>>", false)]
    [InlineData("a; <<x>> c", false)]
    [InlineData("c; <<a<b>> / d;", true)]
    [InlineData("a|", false)]
    [InlineData("a>", false)]
    [InlineData("a]", false)]
    [InlineData("", false)]
    public void PlantUmlDiagramDetector_EndsAction_OnlyWithASemicolon(string text, bool expected) =>
        Assert.Equal(expected, DiagramDetector.EndsAction(text));

    /// <summary>
    ///     Validates the end of the text of a statement without a semicolon: stereotypes, which hold no angle bracket,
    ///     and one address after them are no text.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="end">The text.</param>
    /// <param name="stereotypes">The stereotypes, with a comma between.</param>
    [Theory]
    [InlineData("a <<b>> [[http://x.y]]", "a", "b")]
    [InlineData("a <<b>> << c >>", "a", "b,c")]
    [InlineData("a [[http://x.y]] <<b>>", "a [[http://x.y]]", "b")]
    [InlineData("a [[http://x.y]] [[http://x.y]]", "a [[http://x.y]]", "")]
    [InlineData("<<b>>", "", "b")]
    [InlineData("cout << vector<vector<int>>", "cout << vector<vector<int>>", "")]
    [InlineData("Map<<K, List<V>>", "Map<<K, List<V>>", "")]
    [InlineData("a <<>>", "a <<>>", "")]
    [InlineData("a <<b>> c ", "a <<b>> c", "")]
    public void PlantUmlDiagramDetector_EndOfAction_WithoutASemicolon_IsBeforeTheDecorations(string text, string end, string stereotypes)
    {
        Assert.Equal(end.Length, DiagramDetector.EndOfAction(text, out var names, withSemicolon: false));
        Assert.Equal(stereotypes, string.Join(',', names));
    }

    /// <summary>
    ///     Validates which lines are an element without a keyword: an address may follow its name, and only a color the
    ///     address; a line that gives an element an address is none.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="expected">Whether it is.</param>
    [Theory]
    [InlineData(":User:", true)]
    [InlineData(":User: <<a>> [[http://a.b x]]", true)]
    [InlineData(":User: [[http://a.b]] #red", true)]
    [InlineData(":User: [[http://a.b]] is here", false)]
    [InlineData(":User: [[http://a.b", false)]
    [InlineData("url as [[http://a.b]]", false)]
    public void PlantUmlDiagramDetector_IsActor_ReadsItsAddress(string text, bool expected) =>
        Assert.Equal(expected, DiagramDetector.IsActor(text));

    /// <summary>Statements whose time is up once the first one is handed out.</summary>
    private sealed class CancelingStatements(IReadOnlyList<SourceStatement> statements, CancellationTokenSource time) : IReadOnlyList<SourceStatement>
    {
        public int Count => statements.Count;

        public SourceStatement this[int index]
        {
            get
            {
                time.Cancel();
                return statements[index];
            }
        }

        public IEnumerator<SourceStatement> GetEnumerator() => Enumerable.Range(0, Count).Select(i => this[i]).GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
