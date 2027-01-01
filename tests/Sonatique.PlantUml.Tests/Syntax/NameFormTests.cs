using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Tests of the forms of names. The detector and the parsers read a name each on their own, so every form goes through
///     both here: the kind of the diagram and the words of its drawing are the ones of PlantUML's drawing.
/// </summary>
/// <remarks>
///     Two rows have a word less than PlantUML, which draws the name after <c>as</c> once more when a link uses it:
///     <c>package H &lt;&lt;s&gt;&gt; as Q &lt;&lt;t&gt;&gt; {</c> and <c>frame X &lt;&lt;e&gt;&gt; as Y &lt;&lt;s&gt;&gt; {</c>.
///     Nine rows are errors in PlantUML: the six of <see cref="PlantUml_NamesBesideClasses_StayInAClassDiagram"/>,
///     <c>package x=y</c> with its brace on the next line, <c>namespace x=y {</c>, and the frame with two stereotypes
///     before its <c>as</c>.
/// </remarks>
public class NameFormTests
{
    /// <summary>
    ///     Validates the names of a class diagram.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="words">The words of the drawing, in alphabetical order.</param>
    /// <param name="type">The kind of the diagram.</param>
    [Theory]
    [InlineData("entity order-item", "order-item")]
    [InlineData("entity order-item\nentity order", "order|order-item")]
    [InlineData("entity order-item\norder-item ||--o{ order", "order|order-item")]
    [InlineData("entity order-item\nA -> B", "A|B|order-item")]
    [InlineData("entity order-item <<s>> #red", "order-item|«s»")]
    [InlineData("entity order-item as \"O\"", "O")]
    [InlineData("class A\n() \"x y\" as \"S\" <<s>> #red", "A|x y\" as \"S|«s»")]
    [InlineData("allowmixing\nclass A\ncomponent \"x y\" as \"S\" <<s>> #red", "A|x y\" as \"S|«s»")]
    [InlineData("allowmixing\nclass A\nactor \"x y\" as \"S\"", "A|x y\" as \"S")]
    [InlineData("entity \"x\" as order-item", "x")]
    [InlineData("entity a/b.c", "a/b|c")]
    [InlineData("entity x+y", "x+y")]
    [InlineData("entity x:y", "x:y")]
    [InlineData("entity X=y", "X=y")]
    [InlineData("state X-ray\nclass A", "A|ay|state")]
    [InlineData("component C {\nportin X-ray\n}", "C|ay|portin")]
    [InlineData("entity : f", "entity|f")]
    [InlineData("entity (x)", "x")]
    [InlineData("entity [x]", "x")]
    [InlineData("entity x-\nclass C", "C|x-")]
    [InlineData("entity order-item {}\nentity order {}\norder-item --> order", "order|order-item")]
    [InlineData("interface \"Foo\" as F\nF <|-- B", "B|Foo")]
    [InlineData("interface F as \"Foo\"\nF <|-- B", "B|Foo")]
    [InlineData("interface x.y", "x|y")]
    [InlineData("interface order-item", "order-item")]
    [InlineData("interface :p:\nclass C", "C|p")]
    [InlineData("class x.y\nclass order-item", "order-item|x|y")]
    [InlineData("circle \"x\" as Z", "x")]
    [InlineData("package x=y", "package|y")]
    [InlineData("package x=y\nclass A", "A|package|y")]
    [InlineData("package x==y", "package|y")]
    [InlineData("package x=y {\nclass A\n}", "A|x=y")]
    [InlineData("package x=y\n{\nclass A\n}", "A|x=y")]
    [InlineData("package x.y {\nclass A\n}", "A|x|y")]
    [InlineData("package x.y {}\nclass A", "A|x|x.y")]
    [InlineData("package [H] {\nclass A\n}\nH --> B", "A|B|H")]
    [InlineData("package (H) as x {\nclass A\n}", "A|H")]
    [InlineData("package :a.b: #red {\nclass A\n}", "A|a|b")]
    [InlineData("package a:b {\nclass A\n}", "A|a:b")]
    [InlineData("package H <<s>> as Q <<t>> {\nclass A\n}\nQ --> B", "A|B|H|«s»|«t»")]
    [InlineData("package \"H i\" <<s>> as Q #red {\nclass A\n}\nQ --> B", "A|B|H i|«s»")]
    [InlineData("package a--b {\nclass A\n}", "A|a--b")]
    [InlineData("package a* {\nclass A\n}", "A|a*")]
    [InlineData("card c {\nclass A\n}\nhide \"c.A\"", "A|c")]
    [InlineData("A -> B\nhide \"a-b\"", "A|B")]
    [InlineData("A X--> B\nA : text", "A|B|text")]
    [InlineData("A X--> B\nobject O", "A|B|O", "object")]
    [InlineData("A --X\"1\" \"B c\"\nclass A", "1|A|B c")]
    [InlineData("class A\nhide \"a\" --> \"b.c\"", "A|a|b|c|hide")]
    [InlineData("class A $x: #red\nnote left of A $x:$y : b", "A|b")]
    [InlineData("class A\nnote left of A $x: #red : b", "A|b")]
    [InlineData("class A\nnote left of A $x: <<s>> : b", "A|b")]
    [InlineData("class A\nnote left of A $x:$y b", "$y b|A")]
    [InlineData("class A\nnote left of A $x: $y: b", "A|b")]
    [InlineData("class A\nnote left of A $x:y <<s>> b", "A|y «s» b")]
    [InlineData("class A\nnote left of A $x:b c : d", "A|b c : d")]
    [InlineData("namespace x=y", "namespace|y")]
    [InlineData("namespace x.y", "namespace|y")]
    [InlineData("namespace x.y #red\nclass A", "A|namespace|y")]
    [InlineData("namespace x.y {\nclass A\n}", "A|x|y")]
    [InlineData("namespace x=y {\nclass A\n}", "A|x=y")]
    [InlineData("object x.y", "x|y", "object")]
    [InlineData("object order-item", "order-item", "object")]
    public void PlantUml_NamesOfClasses_AreReadAsInPlantUml(string text, string words, string type = "class") => Check(text, words, type);

    /// <summary>
    ///     Validates the names at the ends of links to members, of association classes, and of small circles on a line, and
    ///     that a role is no part of a name. A name in quotes is a member only when the diagram has its class.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="words">The words of the drawing, in alphabetical order.</param>
    /// <param name="type">The kind of the diagram.</param>
    [Theory]
    [InlineData("class A {\nf\n}\nA::f --> order-item", "A|f|order-item")]
    [InlineData("class A {\nf\n}\n(5)B --> A::f", "(5)B|A|f")]
    [InlineData("class (5)B {\nf\n}\n(5)B::f --> C", "(5)B|C|f")]
    [InlineData("class [5]B {\nf\n}\nC --> [5]B::f", "C|[5]B|f")]
    [InlineData("entity order-item {\nf\n}\nA -> B\norder-item::f --> A", "A|B|f|order-item")]
    [InlineData("order-item::f --> B\nclass order-item {\nf\n}", "B|f|order-item")]
    [InlineData("class x.y {\nf\n}\nx.y::f --> C", "C|f|x|y")]
    [InlineData("class a/b {\nf\n}\nC --> a/b::f", "C|a/b|f")]
    [InlineData("class \"x y\" as z {\nf\n}\nz::f --> C", "C|f|x y")]
    [InlineData("class \"x y\" {\nf\n}\n\"x y::f\" --> C", "C|f|x y")]
    [InlineData("\"a-c::b\" --> C\nclass a-c {\nb\n}", "C|a-c|b")]
    [InlineData("\"a::b\" --> C\nA -> B\nclass a {\nb\n}", "A|B|C|a|b")]
    [InlineData("\"x.y::b\" --> C", "C|x.y::b", "sequence")]
    [InlineData("object a-b {\nf\n}\na-b::f --> C", "C|a-b|f", "object")]
    [InlineData("map M {\nk => v\n}\nM::k --> order-item", "M|k|order-item|v", "object")]
    [InlineData("class order-item\norder-item -- B\n(order-item, B) .. C", "B|C|order-item")]
    [InlineData("class A\nA -- B\n(5)C .. (A, B)", "(5)C|A|B")]
    [InlineData("class x.y\nx.y -- B\n(x.y, B) .. C", "B|C|x|y")]
    [InlineData("(A, B) .. C", "A, B|C", "usecase")]
    [InlineData("class order-item\norder-item -() x.y", "order-item|x.y")]
    [InlineData("class x.y\nb ()- x.y", "b|x|y")]
    [InlineData("A -() b", "A|b", "component")]
    [InlineData("() I - A", "A|I", "component")]
    [InlineData("A /r-- B", "A|B|r-")]
    [InlineData("order-item --/r x.y", "order-item|r|x|y")]
    [InlineData("A::f --/B\nclass A {\nf\n}", "/B|A|f")]
    public void PlantUml_NamesInLinksToMembers_AreReadAsInPlantUml(string text, string words, string type = "class") => Check(text, words, type);

    /// <summary>
    ///     Validates the names of a description diagram: a class diagram refuses a package without a body, and a class
    ///     with two names without quotes. A sequence diagram refuses a name between colons and an alias after stereotypes.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="words">The words of the drawing, in alphabetical order.</param>
    /// <param name="type">The kind of the diagram.</param>
    [Theory]
    [InlineData("package P", "P", "deployment")]
    [InlineData("package P #red\nA --> B", "A|B|P", "deployment")]
    [InlineData("package P <<s>>\nP --> B : go", "B|P|go|«s»", "deployment")]
    [InlineData("package \"x.y\" as P\nnote left of P : n", "P|n|x.y", "deployment")]
    [InlineData("package P {\npackage Q\n}", "P|Q", "deployment")]
    [InlineData("package x.y", "package|y", "deployment")]
    [InlineData("package x..y", "package|y", "deployment")]
    [InlineData("package x~y\nA --> B", "A|B|package|y", "deployment")]
    [InlineData("package x.y\n[A]", "A|package|y", "component")]
    [InlineData("package x.y\ncomponent C [\nt\n]", "package|t|y", "component")]
    [InlineData("interface Foo as F", "Foo", "component")]
    [InlineData("interface \"Foo\" as \"F\"", "Foo\" as \"F", "component")]
    [InlineData("() \"Foo\" as \"F\" <<s>> #red\n[A]", "A|Foo\" as \"F|«s»", "component")]
    [InlineData("circle \"Foo\" <<s>> as F\nA --> F", "A|Foo|«s»", "deployment")]
    [InlineData("interface (Foo bar) as F", "Foo bar", "component")]
    [InlineData("entity [Foo bar]\nA --> B", "A|B|Foo bar", "deployment")]
    [InlineData("interface :Main Admin:", "Main Admin", "component")]
    [InlineData("circle :p: as Q\nA --> Q", "A|p", "deployment")]
    [InlineData("actor :p:", "p", "usecase")]
    [InlineData("actor :Main Admin:\nA --> B", "A|B|Main Admin", "usecase")]
    [InlineData("actor :Main Admin: <<s>>\nskinparam backgroundColor white", "Main Admin|«s»", "usecase")]
    [InlineData("database :Main Admin: as M\nM --> B", "B|Main Admin", "deployment")]
    [InlineData("control \"x\" as :p:", "x", "deployment")]
    [InlineData("usecase :p:", "p", "usecase")]
    [InlineData("port :p:", "p", "component")]
    [InlineData("actor P <<s>> as Q\nA -> Q", "A|P|«s»", "usecase")]
    [InlineData("interface Foo as F\nF <|-- B", "B|Foo", "component")]
    [InlineData("interface Foo as F <<s>> #red\ninterface Bar as B\nB ..> F : uses", "Bar|Foo|uses|«s»", "component")]
    [InlineData("package p {\ninterface x.y as Z\n}", "p|x.y", "component")]
    [InlineData("circle Foo as F\nF --> B", "B|Foo", "deployment")]
    [InlineData("entity x.y as Z\nA --> B\nhide Z", "A|B", "deployment")]
    [InlineData("() D$x", "D", "component")]
    [InlineData("() D$x$y #red\n() E", "D|E", "component")]
    [InlineData("() D$x\nD --> B\nhide $x", "B", "component")]
    [InlineData("interface E\ncomponent D\nhide \"f.D\"", "D|E", "component")]
    [InlineData("actor A\nhide \"a.b\"", "A", "usecase")]
    [InlineData("actor/ x", "x", "usecase")]
    [InlineData("actor/ x.y\nA -> B", "A|B|x.y", "usecase")]
    [InlineData("actor A\nhide [a-b]", "A", "usecase")]
    [InlineData("[A]\nnote left of [A] $x:$y : b", "A|b", "component")]
    [InlineData("node x.y", "node|y", "deployment")]
    [InlineData("node x=y\n[A]", "A|node|y", "component")]
    [InlineData("port x.y", "port|y", "component")]
    [InlineData("component C {\nport x.y\n}\nA --> x.y", "A|C|port|x.y|y", "component")]
    [InlineData("component C {\nport p$x\nport q\n}\nhide $x", "C|q", "component")]
    [InlineData("component C {\nport p $x$y\nport q\n}\nhide $y", "C|p|q", "component")]
    [InlineData("frame X as Y {\nport p\n}", "X|p", "component")]
    [InlineData("package x.y {\nportin a\n[X]\n}\na --> X", "X|a|x.y", "component")]
    [InlineData("package \"H i\" <<s>> as Q {\nportout a\n}\na --> B", "B|H i|a|«s»", "component")]
    [InlineData("actor x.y\n[A]", "A|actor|y", "usecase")]
    [InlineData("x.y as Z", "x.y", "usecase")]
    public void PlantUml_NamesOfElements_AreReadAsInPlantUml(string text, string words, string type) => Check(text, words, type);

    /// <summary>
    ///     Validates the names of a sequence diagram: <c>activate x.y</c> and <c>A--#red</c> also read as links, which
    ///     they are where a sequence diagram has no such statement.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="words">The words of the drawing, in alphabetical order and each one once.</param>
    /// <param name="type">The kind of the diagram.</param>
    [Theory]
    [InlineData("activate x.y", "x.y")]
    [InlineData("activate x..y #red", "x..y")]
    [InlineData("A -> x.y\nactivate x.y\nx.y --> A\ndeactivate x.y", "A|x.y")]
    [InlineData("participant x.y\nA -> B\ndestroy x.y", "A|B|x.y")]
    [InlineData("activate x.y\ndeactivate x.y", "x.y")]
    [InlineData("create x.y", "x.y")]
    [InlineData("A -> B\ncreate x.y #red\nnote over A : n\nA -> x.y", "A|B|n|x.y")]
    [InlineData("create x.y\nx.y <- A", "A|x.y")]
    [InlineData("create x.y\n-> x.y", "x.y")]
    [InlineData("A -> B\ncreate x.y\ncreate z.w\nA -> z.w", "A|B|x.y|z.w")]
    [InlineData("A -> B\nA--#red", "A|B")]
    [InlineData("A -> B\nA++#red\nA--#BBB", "A|B")]
    [InlineData("activate A\nA--#B", "A")]
    [InlineData("deactivate x.y", "deactivate|y", "class")]
    [InlineData("participant x.y\ndestroy x.y", "destroy|participant|y", "class")]
    [InlineData("activate x=y", "activate|y", "class")]
    [InlineData("activate x.y\nclass A", "A|activate|y", "class")]
    [InlineData("create x.y\nA -> B", "A|B|create|y", "class")]
    [InlineData("create x.y\nx.y -> x.y", "create|x|y|y", "class")]
    [InlineData("A--#red", "A|red", "class")]
    [InlineData("A -> B\nA--#zz", "A|B|zz", "class")]
    [InlineData("A -> B\nA--#red\nA--B", "A|B|red", "class")]
    public void PlantUml_NamesOfParticipants_AreReadAsInPlantUml(string text, string words, string type = "sequence") => Check(text, words, type);

    /// <summary>
    ///     Validates the names of a state diagram, where a colon can belong to a tag or start a text.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="words">The words of the drawing, in alphabetical order.</param>
    [Theory]
    [InlineData("state A $x: #red", "A")]
    [InlineData("state A $x: ##[dashed]red : f", "A|f")]
    [InlineData("state A $x:$y", "A")]
    [InlineData("state A $x: $y: f", "A|f")]
    [InlineData("state A $x: [[http://a.example]]", "A")]
    [InlineData("state A $x:y", "A")]
    [InlineData("state A $x:y #red f", "A|y #red f")]
    [InlineData("state A $x: <<s>> f", "A|«s» f")]
    [InlineData("state A $x:$y f", "$y f|A")]
    [InlineData("frame X <<e>> as Y <<s>> {\nstate A\n}\nB --> Y", "A|B|X|«e»|«s»")]
    [InlineData("frame X <<e>> <<f>> as Y #red {\nstate A\n}\nB --> Y", "A|B|X|«e»|«f»")]
    [InlineData("frame F <<e>> as Y <<s>> {\nstate In <<entryPoint>>\n}\nB x--> In", "B|F|In|«e»|«s»")]
    [InlineData("state S {\nstate a.b <<exitPoint>>\n}", "S|a|b")]
    [InlineData("state S {\nstate \"i n\" as In <<entryPoint>>\n}\nA X--> In", "A|S|i n")]
    [InlineData("A X--> ==b==", "A")]
    public void PlantUml_NamesOfStates_AreReadAsInPlantUml(string text, string words) => Check(text, words, "state");

    /// <summary>
    ///     Validates that a class diagram draws these names where a description diagram refuses what stands beside them.
    /// </summary>
    /// <param name="text">The statements, which PlantUML refuses in every kind.</param>
    /// <param name="words">The words of the drawing, in alphabetical order.</param>
    [Theory]
    [InlineData("package P\nclass A", "A|P")]
    [InlineData("package x.y\nclass A", "A|x|y")]
    [InlineData("interface Foo as F\nclass A", "A|Foo")]
    [InlineData("interface Foo as F\nF : f()", "Foo|f()")]
    [InlineData("() D$x\nclass A", "A|D$x")]
    [InlineData("namespace P", "P")]
    [InlineData("package P\ncard c [\nt\n]\nclass A", "A|P|t")]
    public void PlantUml_NamesBesideClasses_StayInAClassDiagram(string text, string words) => Check(text, words, "class");

    /// <summary>
    ///     Validates that a page text of one word that starts with an <c>X</c> or an <c>O</c> and a sign is drawn, alone and beside a
    ///     class. PlantUML reads a link with a cross (<c>title X-ray</c> links <c>ay</c> to the class <c>title</c>), and the
    ///     text would be lost.
    /// </summary>
    /// <param name="keyword">The keyword of the page text.</param>
    [Theory]
    [InlineData("title")]
    [InlineData("header")]
    [InlineData("footer")]
    [InlineData("caption")]
    [InlineData("legend")]
    [InlineData("mainframe")]
    public void PlantUml_PageTextWithAnXOrAnO_IsNoLink(string keyword)
    {
        foreach (var text in new[] { "X-ray", "X.509", "X=y", "X--> B", "X.509 #zz", "x-ray", "o-ring", "O.K" })
        {
            Check($"{keyword} {text}", text, "class");
            Check($"{keyword} {text}\nclass A", $"A|{text}", "class");
        }
    }

    /// <summary>
    ///     Validates that a color before the name of an element is refused, because PlantUML draws the element without it.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="column">The column of the color.</param>
    [Theory]
    [InlineData("#red q", 1)]
    [InlineData("#red [q r]\n[A]", 1)]
    [InlineData("#red;line:blue (q) as z\nA -> B", 1)]
    [InlineData("node #red n", 6)]
    [InlineData("actor #red A", 7)]
    [InlineData("[A]\ncomponent #red \"C\" as c", 11)]
    public void PlantUml_ColorBeforeTheName_IsRefused(string text, int column)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n"));

        Assert.Equal("the color before the name of an element would be lost", ex.Message);
        Assert.Equal((text.StartsWith("[A]", StringComparison.Ordinal) ? 3 : 2, column), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that two names in quotes are refused at the second one, because PlantUML draws nothing for them, and
    ///     the first would be lost.
    /// </summary>
    /// <param name="text">The statements, where the second name is <c>S</c>.</param>
    [Theory]
    [InlineData("class \"x y\" as \"S\"")]
    [InlineData("class \"x<T>\" as \"S\" <<s>> #red {\na\n}")]
    [InlineData("class “x y” as “S”")]
    [InlineData("abstract class \"x y\" as \"S\"")]
    [InlineData("class A\ninterface \"x y\" as \"S\"")]
    [InlineData("class A\ncircle \"x y\" as \"S\"")]
    [InlineData("class A\ndiamond \"x y\" as \"S\"")]
    [InlineData("enum \"x y\" as \"S\" {\nA\n}")]
    [InlineData("object \"x y\" as \"S\"")]
    [InlineData("map \"x y\" as \"S\" {\na => 1\n}")]
    [InlineData("json \"x y\" as \"S\" {\n\"a\": 1\n}")]
    [InlineData("namespace \"x y\" as \"S\" {\nclass A\n}")]
    [InlineData("[A]\nmap \"x y\" as \"S\" {\na => 1\n}")]
    [InlineData("[A]\njson \"x y\" as \"S\" {\n\"a\": 1\n}")]
    [InlineData("state \"x y\" as \"S\"")]
    [InlineData("state A {\nstate \"x y\" as \"S\" : d\n}")]
    [InlineData("state A\nframe \"x y\" as \"S\" {\nstate B\n}")]
    [InlineData("state A\nmap \"x y\" as \"S\" {\na => 1\n}")]
    [InlineData("state A\njson \"x y\" as \"S\" {\n\"a\": 1\n}")]
    public void PlantUml_TwoNamesInQuotes_AreRefusedAtTheSecond(string text)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n"));

        var second = text.IndexOf(" as ", StringComparison.Ordinal) + " as ".Length;
        Assert.Equal("of two names in quotes the first would be lost", ex.Message);
        Assert.Equal((text[..second].Count(c => c == '\n') + 2, second - text.LastIndexOf('\n', second)), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that the refusal of an element of another diagram names the statement that decided the kind.
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="message">The message.</param>
    [Theory]
    [InlineData("node x.y\nclass A", "'class' is not an element of a deployment diagram, which line 2 makes this")]
    [InlineData("A -> B\n[C]\nobject O", "'object' is not an element of a component diagram, which line 3 makes this")]
    public void PlantUml_ElementOfAnotherDiagram_NamesWhatDecidedTheKind(string text, string message)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n"));

        Assert.Equal((message, text.Count(c => c == '\n') + 2), (ex.Message, ex.Line));
    }

    /// <summary>
    ///     Reads and draws a diagram, and compares its kind and its words (without the letters of the class spots).
    /// </summary>
    /// <param name="text">The statements.</param>
    /// <param name="words">The words of the drawing, in alphabetical order.</param>
    /// <param name="type">The kind of the diagram.</param>
    private static void Check(string text, string words, string type)
    {
        var document = PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n");
        var found = document.LayoutScene().Items.OfType<SceneText>().Where(t => t.Role != "class-spot-text").Select(t => t.Text.Trim()).Order(StringComparer.Ordinal);

        Assert.Equal((type, words), (document.DiagramType, string.Join('|', type == "sequence" ? found.Distinct() : found)));
    }
}
