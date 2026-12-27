using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Tests of <see cref="SvekVisibility"/> and <see cref="SvekPortionStatement"/>: which elements, links, notes, members
///     and stereotypes of the graph diagrams are left when a text hides, shows, removes and restores some.
/// </summary>
public class SvekVisibilityTests
{
    /// <summary>
    ///     Validates what is left of a class diagram.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("class A\nclass B\nhide A", "B")]
    [InlineData("hide A\nclass A\nclass B", "B")]
    [InlineData("class A\nclass B\nhide A\nshow A", "A B")]
    [InlineData("class A\nclass B\nhide *\nshow B", "B")]
    [InlineData("class A\nclass B\nshow B\nhide *", "")]
    [InlineData("class A\nclass B\nhide-class A", "B")]
    [InlineData("class A\nclass B\nHIDE A", "B")]
    [InlineData("A --> B : l\nhide A", "B")]
    [InlineData("A --> B : l\nremove A", "B")]
    [InlineData("class A\nclass B\nremove *\nrestore B", "B")]
    [InlineData("class A\nclass B\nremove A\nhide B\nshow *", "B")]
    [InlineData("A --> B : l\nB --> C : m\nnote on link : t\nremove C", "A B l")]
    [InlineData("class A $x\nclass B $y\nhide $x", "B")]
    [InlineData("class A $x $y\nclass B $y\nhide $y\nshow $x", "A")]
    [InlineData("class \"Long name\" as A $x\nclass B\nhide $x", "B")]
    [InlineData("class A <<s>> $x\nclass B $x <<s>>\nclass C\nhide $x", "C")]
    [InlineData("class A $x #red {\n+f\n}\nclass B\nremove $x", "B")]
    [InlineData("class A$x\nclass B\nhide $x", "A$x B")]
    [InlineData("class A $xy\nclass B $y\nhide $x*", "B")]
    [InlineData("class Ab\nclass Bb\nclass Bc\nhide *b", "Bc")]
    [InlineData("class Ab\nclass Bb\nclass Bc\nhide A*b", "Bb Bc")]
    [InlineData("class Ab\nclass Bb\nclass Bc\nhide *b*", "Bc")]
    [InlineData("class A <<s>>\nclass B <<t>>\nclass C\nhide <<s>>", "B C «t»")]
    [InlineData("class A <<s>> <<t>>\nclass B <<t>>\nclass C\nremove <<t*>>", "C")]
    [InlineData("class A <<two words>>\nclass B\nhide <<two words>>", "B")]
    [InlineData("A --> B\nclass C\nhide @unlinked", "A B")]
    [InlineData("A --> B\nclass C\nhide @UNLINKED\nshow C", "A B C")]
    [InlineData("A --> B\nclass C\nremove B\nremove @unlinked", "")]
    [InlineData("A -[hidden]-> B\nclass C\nremove @unlinked", "A B")]
    [InlineData("package p {\nclass A\n}\nclass B\nhide p", "B")]
    [InlineData("package p {\nclass A\n}\nclass B\nhide p.A", "B p")]
    [InlineData("package p {\nclass A\n}\nclass B\nhide A", "A B p")]
    [InlineData("package p {\nclass A\nhide A\n}\nclass B\nhide B", "p")]
    [InlineData("package p {\nclass A $x\nhide $x\n}\nclass B", "A B p")]
    [InlineData("package p {\nclass A\nclass C\n}\nclass B\nremove p.*\nrestore p.C", "B C p")]
    [InlineData("package p $x {\nclass A\n}\nclass B\nremove $x", "B")]
    [InlineData("package p {\nclass A\n}\nA2 --> p.A\nclass B\nhide @unlinked", "A A2 p")]
    [InlineData("class A\nclass B\nhide [A]", "A B")]
    [InlineData("class A\nclass B\nhide [*]", "A B")]
    [InlineData("class A\nclass B\nhide C", "A B")]
    [InlineData("class A\nnote left of A : t\nclass B\nhide A", "B")]
    [InlineData("class A\nnote left of A $x : t\nclass B\nhide $x", "A B t")]
    [InlineData("class A\nclass B\nnote \"t\" as N\nN .. A\nN .. B\nremove A", "B t")]
    [InlineData("class A\nnote \"t\" as N\nN .. A\nhide N", "A t")]
    [InlineData("class A\nnote \"t\" as N $x\nclass B\nhide $x", "A B")]
    [InlineData("class A\nnote as N $x\nt\nend note\nclass B\nhide N", "A B")]
    [InlineData("class A\nnote \"t\" as N$x\nhide $x", "A")]
    [InlineData("class A\nclass B\nnote left of A : t\nremove G*", "A B t")]
    public void PlantUmlSvekVisibility_Class_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates which members and stereotypes are left of the classes.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("class A {\n+a\n-b\n#c\n~d\n+f()\n-g()\n}\nhide private members", "#c +a -b A f() ~d")]
    [InlineData("class A {\n+a\n-b\n#c\n~d\n+f()\n-g()\n}\nhide public fields", "#c +a -b A f() g() ~d")]
    [InlineData("class A {\n+a\n-b\n#c\n~d\n+f()\n-g()\n}\nhide public private methods", "#c +a -b A ~d")]
    [InlineData("class A {\n+a\n-b\n#c\n~d\n+f()\n-g()\n}\nhide protected package attributes", "#c +a -b A f() g() ~d")]
    [InlineData("class A {\n+a\n-b\n#c\n~d\n+f()\n-g()\n}\nhide members\nshow public methods", "A")]
    [InlineData("class A {\n+a\n-b\n#c\n~d\n+f()\n-g()\n}\nhide private members\nshow private methods", "#c +a -b A f() g() ~d")]
    [InlineData("class A {\n+a\n+f()\n}\nclass B {\n+c\n}\nhide A members", "+c A B")]
    [InlineData("class A {\n+a\n+f()\n}\nclass B {\n+c\n}\nhide A methods\nhide B fields", "+a A B")]
    [InlineData("interface A {\n+a\n+f()\n}\nclass B {\n+c\n}\nhide interface fields", "+c A B f()")]
    [InlineData("class A <<s>> {\n+a\n+f()\n}\nclass B {\n+c\n}\nhide <<s>> fields", "+c A B f() «s»")]
    [InlineData("class A <<s>>\nclass B <<t>>\nhide stereotype", "A B")]
    [InlineData("class A <<s>>\nclass B <<t>>\nhide <<s>> stereotype", "A B «t»")]
    [InlineData("class A <<s>>\nclass B <<t>>\nhide stereotype\nshow <<t>> stereotype", "A B «t»")]
    [InlineData("class A <<s>>\nclass B\nhide <<s>> stereotype\nhide <<s>>", "B")]
    public void PlantUmlSvekVisibility_Portions_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates what is left of a use case, component or deployment diagram.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("[A]\n[B]\nhide A", "B")]
    [InlineData("[A]\n[B]\nhide [A]", "A B")]
    [InlineData("[A]\n[B]\nhide B\nshow B", "A B")]
    [InlineData("actor A\nusecase U\nA --> U : l\nremove U", "A")]
    [InlineData("[A] $x\n[B] $y\nhide $x", "B")]
    [InlineData("[A]$x\n[B]\nhide $x", "B")]
    [InlineData("component C$x\n[B]\nhide $x", "B")]
    [InlineData("component C$x\n[B]\nhide C", "B")]
    [InlineData("actor \"Long name\" as A $x\n[B]\nhide $x", "B")]
    [InlineData("() A $x\n[B]\nhide $x", "B")]
    [InlineData("database D <<s>> $x\ncloud C $x <<s>>\n[B]\nhide $x", "B")]
    [InlineData("node n $x {\n[A]\n}\n[B]\nhide $x", "B")]
    [InlineData("node n {\n[A]\n[C]\n}\n[B]\nremove A", "B C n")]
    [InlineData("node n {\n[A]\nhide A\n}\n[B]", "B n")]
    [InlineData("node n {\n[A]\n}\n[B]\nremove n", "B")]
    [InlineData("node n {\n[A]\n}\n[B]\nremove A", "B n")]
    [InlineData("[A] <<s>>\n[B]\nhide <<s>>", "B")]
    [InlineData("[A] <<s>>\n[B] <<t>>\nhide stereotype", "A B")]
    [InlineData("[A] <<s>>\n[B] <<t>>\nhide <<s>> stereotype", "A B «t»")]
    [InlineData("[A]\n[B]\n[C]\nA --> B\nremove @unlinked", "A B")]
    [InlineData("[A]\n[B]\nnote left of A : t\nhide A", "B")]
    [InlineData("[A]\n[B]\nnote left of A $x : t\nhide $x", "A B t")]
    [InlineData("[A]\nnote as N$x\nt\nend note\nhide $x", "A")]
    [InlineData("rectangle p {\n}\n[A]\n[C]\nA --> C\nhide @unlinked", "A C")]
    public void PlantUmlSvekVisibility_Description_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates what is left of a state diagram. The frame of a composite state that no transition crosses stays.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("state A\nstate B\nhide A", "B")]
    [InlineData("state A $x\nstate B\nhide $x", "B")]
    [InlineData("state A$x\nstate B\nhide A", "B")]
    [InlineData("state \"Long name\" as A $x\nstate B\nhide $x", "B")]
    [InlineData("state \"Long name\" as A$x\nstate B\nhide $x", "B")]
    [InlineData("state A $x #red\nstate B $x : text\nstate C\nhide $x", "C")]
    [InlineData("state A $x $y {\nstate D\n}\nstate B\nremove $y", "B")]
    [InlineData("state A <<s>>\nstate B\nhide <<s>>", "B")]
    [InlineData("A --> B : l\nB --> C : m\nhide A", "B C m")]
    [InlineData("A --> B : l\nB --> C : m\nremove A\nremove @unlinked", "B C m")]
    [InlineData("A --> B\nstate C\nhide @unlinked", "A B")]
    [InlineData("[*] --> A\nA --> [*]\nstate B\nhide A", "B")]
    [InlineData("state p {\nstate A\nstate C\n}\nstate B\nhide p", "B p")]
    [InlineData("state p {\nstate A\nstate C\n}\nstate B\nhide A", "A B C p")]
    [InlineData("state p {\nstate A\nstate C\n}\nstate B\nremove p.A", "B C p")]
    [InlineData("state p {\nstate A\nstate C\n}\nstate B\nremove p.*", "B p")]
    [InlineData("state p {\nstate A\nstate C\n}\nstate B\nremove p", "B")]
    [InlineData("state p {\nstate A\nA --> A\nstate C\n}\nstate B\nremove @unlinked", "")]
    [InlineData("state p {\nstate A\n--\nstate C\n}\nstate B\nremove p.A", "B C p")]
    [InlineData("state p {\nstate A\n--\nstate C\n}\nstate B\nhide p.*", "B p")]
    [InlineData("state p {\nstate A\n--\nstate C\n}\nstate B\nremove p.*", "B p")]
    [InlineData("state p {\nstate A\nstate q {\nstate C\n}\n}\np.A --> B : l\nremove p.*", "B")]
    [InlineData("state A\nstate B\nnote left of A : t\nhide A", "B")]
    [InlineData("state A\nstate B\nnote left of A $x : t\nremove $x", "A B t")]
    [InlineData("state A\nnote \"t\" as N$x\nhide N", "A")]
    [InlineData("state A\nhide [*]", "A")]
    [InlineData("state remove\nstate B\nremove : text", "B remove")]
    [InlineData("state hide\nstate B\nhide : text", "B hide text")]
    [InlineData("state remove\nremove --> B : l", "remove")]
    [InlineData("state A\nstate B\nhide members", "A B")]
    public void PlantUmlSvekVisibility_State_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates that a diagram of which nothing is left is an empty picture of PlantUML's size, with its title when it
    ///     has one, and no error.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="width">The width of the picture.</param>
    /// <param name="height">The height of the picture.</param>
    /// <param name="texts">The texts that are left.</param>
    [Theory]
    [InlineData("hide *", 10, 10, "")]
    [InlineData("remove *", 10, 10, "")]
    [InlineData("class A\nremove *", 10, 10, "")]
    [InlineData("package p {\nclass A\n}\nclass B\np.A --> B : l\nnote left of B : t\nremove *", 10, 10, "")]
    [InlineData("[A]\nremove A", 10, 10, "")]
    [InlineData("actor A\nremove *", 10, 10, "")]
    [InlineData("state A\nremove A", 10, 10, "")]
    [InlineData("[*] --> A\nremove @unlinked\nremove *", 10, 10, "")]
    [InlineData("title T\nclass A\nremove A", 0, 0, "T")]
    public void PlantUmlSvekVisibility_NothingIsLeft_IsAnEmptyPicture(string statements, int width, int height, string texts)
    {
        // Act
        var scene = Draw(statements);

        // Assert
        Assert.Equal(texts, TextsOf(scene));
        Assert.DoesNotContain(scene.Items, i => i is ScenePath);
        if (width > 0)
        {
            Assert.Equal((width, height), ((int)scene.ViewBox.Width, (int)scene.ViewBox.Height));
        }
    }

    /// <summary>
    ///     Validates that a hidden element keeps its place, and a removed one leaves none.
    /// </summary>
    /// <param name="statements">The statements before the last one.</param>
    [Theory]
    [InlineData("class A\nclass B\n")]
    [InlineData("[A]\n[B]\n")]
    [InlineData("state A\nstate B\n")]
    public void PlantUmlSvekVisibility_Hide_KeepsThePlace_RemoveDoesNot(string statements)
    {
        // Act
        var (all, hidden, removed) = (Draw(statements), Draw(statements + "hide A"), Draw(statements + "remove A"));

        // Assert
        Assert.Equal(all.ViewBox, hidden.ViewBox);
        Assert.True(removed.ViewBox.Width < all.ViewBox.Width);
        Assert.Equal(all.Items.Where(i => i.Id == "B").Select(i => (i.Role, i.Id)), hidden.Items.Select(i => (i.Role, i.Id)));
    }

    /// <summary>
    ///     Validates that a note with several links keeps them as lines when one link is left, and that the note of a
    ///     removed element stands alone, both as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSvekVisibility_NoteOfSeveralLinks_KeepsItsLine()
    {
        // Act
        var pointer = Draw("class B\nnote \"t\" as N\nN .. B");
        var line = Draw("class A\nclass B\nnote \"t\" as N\nN .. A\nN .. B\nremove A");

        // Assert
        Assert.DoesNotContain(pointer.Items, i => i.Role == "link");
        Assert.Single(line.Items, i => i.Role == "link");
    }

    /// <summary>
    ///     Validates that a pattern with other signs than the star, and a statement that hides nothing PlantUML knows, are
    ///     refused at their place, and so is a tag where PlantUML knows none.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="line">The line of the refusal, where the first statement is on line 2.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="message">The reason.</param>
    [Theory]
    [InlineData("class A\nhide A*+", 3, 1, "'A*+' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("class A\nshow $a*(b)", 3, 1, "'$a*(b)' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("[A]\nhide [A*]", 3, 1, "'[A*]' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("state A\nremove <<a|b*>>", 3, 1, "'<<a|b*>>' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("[A] <<s>>\nhide component stereotype", 3, 1, "there is no element 'component'")]
    [InlineData("[A] <<s>>\nnode B\nhide node stereotype", 4, 1, "there is no element 'node'")]
    [InlineData("class A\nclass B\nA --> B\nnote on link $x : t", 5, 14, "'note on link $x : t' is not a note")]
    [InlineData("class B\n() A $x", 3, 6, "'$x' cannot follow the declaration of 'A'")]
    public void PlantUmlSvekVisibility_Refusal_NamesItsPlace(string statements, int line, int column, string message)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Draw(statements));

        // Assert
        Assert.Equal((line, column, message), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates the kind of diagram a text is when it hides or removes elements, which no sequence diagram can, and that
    ///     a name like the keywords changes nothing.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="type">The type.</param>
    [Theory]
    [InlineData("A -> B\nhide A", "class")]
    [InlineData("A -> B\nhide A->B", "class")]
    [InlineData("A -> B\nremove A", "class")]
    [InlineData("A -> B\nhide $x", "class")]
    [InlineData("A --> B\nhide A", "class")]
    [InlineData("hide A", "class")]
    [InlineData("hide members", "class")]
    [InlineData("actor A\nhide A", "usecase")]
    [InlineData("actor A $x\nA -> B", "usecase")]
    [InlineData("[A]\nremove A", "component")]
    [InlineData("[*] --> A\nhide A", "state")]
    [InlineData("A -> B\nhide footbox", "sequence")]
    [InlineData("hide ->Beta", "sequence")]
    [InlineData("actor \"cost $x\" as A\nA -> B", "sequence")]
    public void PlantUmlSvekVisibility_Detection_FollowsPlantUml(string statements, string type) =>
        Assert.Equal(type, PlantUmlDocument.Parse($"@startuml\n{statements}\n@enduml\n").DiagramType);

    /// <summary>
    ///     Validates that names, members and texts that are words of these statements are drawn as before.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of the drawing.</param>
    [Theory]
    [InlineData("class hide\nclass remove\nhide --> remove : show", "hide remove show")]
    [InlineData("class A {\nhide\nremove x\nshow members\n$tag\n}", "$tag A hide remove x show members")]
    [InlineData("class A\nA : hide members", "A hide members")]
    [InlineData("class hide\nhide : x", "hide x")]
    [InlineData("[hide] --> [remove]", "hide remove")]
    [InlineData("[A] --> [B] : $x", "$x A B")]
    [InlineData("state show\nshow --> hide : $x", "$x hide show")]
    [InlineData("state A : hide $x", "A hide $x")]
    [InlineData("class A\nnote left of A : hide A", "A hide A")]
    [InlineData("class A\nnote left of A\nhide A\nremove *\nend note", "A hide A remove *")]
    public void PlantUmlSvekVisibility_WordsOfTheStatements_AreTextsElsewhere(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates that the statements count against the layout work, whose limit is reported at the diagram, and that a
    ///     canceled call stops in them.
    /// </summary>
    [Fact]
    public void PlantUmlSvekVisibility_WorkLimitAndCancellation_StopTheStatements()
    {
        // Arrange
        var rules = new SvekVisibility();
        Assert.True(rules.TryRead(SvekTestHelpers.Statements("remove *a*b")[0], string.Empty));
        SvekDiagram Diagram() => new()
        {
            Entities = [new SvekEntity("a", new FakeImage("a", 10, 10)) { Handle = new SvekHandle(new string('a', 500), [], []) }],
        };
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => rules.Apply(Diagram(), SvekTestHelpers.Context(new PlantUmlLimits { MaxLayoutWork = 200 })));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Single(rules.Apply(Diagram(), SvekTestHelpers.Context()).Entities);
        Assert.ThrowsAny<OperationCanceledException>(() => rules.Apply(Diagram(), new DiagramRenderContext(PlantUmlLimits.Default, new TextLayout(), canceled.Token)));
    }

    /// <summary>
    ///     Validates that a parsed document is not changed by a drawing: two drawings at the same time are the same.
    /// </summary>
    [Fact]
    public void PlantUmlSvekVisibility_TwoDrawingsOfOneDocument_AreTheSame()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nstate p {\nstate A\n--\nstate C $x\n}\nstate B\np --> B\nnote left of B : t\nremove p.*\nhide B\n@enduml\n");
        var first = PlantUmlTestHelpers.Describe(document.LayoutScene());

        // Act
        var others = Enumerable.Range(0, 8).AsParallel().Select(_ => PlantUmlTestHelpers.Describe(document.LayoutScene())).ToList();

        // Assert
        Assert.All(others, o => Assert.Equal(first, o));
    }

    /// <summary>
    ///     Lays a diagram out.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <returns>The scene.</returns>
    private static Scene Draw(string statements) => PlantUmlDocument.Parse($"@startuml\n{statements}\n@enduml\n").LayoutScene();

    /// <summary>
    ///     Gets the texts of a scene without the letters in the circles of the classes.
    /// </summary>
    /// <param name="scene">The scene.</param>
    /// <returns>The texts in the order of their signs, with a blank between two.</returns>
    private static string TextsOf(Scene scene) => string.Join(' ', PlantUmlReferenceShapeTests.Texts(scene.Items)
        .Where(t => t.Runs[0].Font is not { Size: 17, Bold: true }).Select(t => t.Text).Order(StringComparer.Ordinal));
}
