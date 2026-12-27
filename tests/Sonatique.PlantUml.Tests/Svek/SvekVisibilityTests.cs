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
    ///     Validates what is left of a class diagram whose elements are in packages, in frames and in <c>together</c> blocks: groups have names,
    ///     tags and stereotypes too, an emptied one is still drawn, and a dotted name finds its element from everywhere.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("class A\ntogether {\nclass B\nclass C\n}\nA --> B\nremove B", "A C")]
    [InlineData("class A\ntogether {\nclass B\nclass C\n}\nA --> D\nremove B\nremove C", "A D")]
    [InlineData("package p {\ntogether {\nclass B\nclass C\n}\n}\nclass A\nA --> p\nremove p.B\nremove p.C", "A p")]
    [InlineData("node N {\ntogether {\nclass B\nclass C\n}\nclass D\n}\nhide N.B", "C D N")]
    [InlineData("class A\ntogether {\ntogether {\nclass B\nclass C\n}\nclass D\nclass E\n}\nremove B\nremove C\nremove D\nremove E", "A")]
    [InlineData("together {\nclass B\nclass C\n}\nclass A\nB --> A\nremove @unlinked", "A B")]
    [InlineData("node N $x {\nclass A\n}\nclass B\nA --> B\nhide $x", "B")]
    [InlineData("frame F <<s>> $x {\nclass A\n}\nclass B\nremove $x", "B")]
    [InlineData("frame F <<s>> {\nclass A\n}\nclass B\nremove <<s>>", "B")]
    [InlineData("node N {\nclass A\n}\nclass B\nB --> N\nremove N.A", "B N")]
    [InlineData("package empty $kept {\nclass Paper\n}\nclass B\nremove empty.Paper", "B empty")]
    [InlineData("package empty $kept {\nclass Paper\n}\nclass B\nremove *\nrestore B\nrestore empty", "B empty")]
    [InlineData("node {\nclass A\n}\nclass B\nhide *.A", "B")]
    [InlineData("node {\nclass A\n}\nclass B\nremove #*", "B")]
    [InlineData("node N {\nframe F {\nclass A\n}\n}\nclass B\nA --> B\nremove N.F", "B N")]
    [InlineData("node N $x $y {\nclass A\n}\nremove $y\nclass B", "B")]
    [InlineData("package p {\n}\nclass A\nA --> p\nclass B\nremove @unlinked", "A")]
    [InlineData("package p {\n}\nclass A\nA --> p\nclass B\nhide @unlinked", "A p")]
    [InlineData("package p {\nclass A\n}\npackage p {\nclass B\n}\nclass C\nB --> C\nremove p", "C")]
    [InlineData("package p {\nclass A\n}\npackage p $x {\nclass B\n}\nclass C\nhide $x", "C")]
    [InlineData("p.A --> B\nhide p", "B")]
    [InlineData("p.A --> B\nremove p", "B")]
    [InlineData("package p {\nclass A\n}\nclass B\nhide A", "A B p")]
    [InlineData("package p {\nclass A\n}\npackage q {\nclass A\n}\np.A --> q.A\nhide q.A", "A p q")]
    [InlineData("package p {\nclass A\n}\npackage q {\nclass A\n}\nremove *.A", "p q")]
    [InlineData("set separator ::\npackage p {\nclass A\n}\npackage q {\nclass A\n}\nhide p::A", "A p q")]
    [InlineData("set separator none\npackage p {\nclass A\n}\nclass p.B\nhide p.B", "A p")]
    [InlineData("package p {\nclass A\n}\nset separator ::\nclass p::B\nhide p::B", "A p")]
    [InlineData("package p {\nclass A\n}\nset separator ::\nclass p::B\nhide p.A", "B p")]
    [InlineData("class a.b.c.D\nclass E\nD --> E\nremove a.b", "E a")]
    [InlineData("set separator none\npackage a.b {\nset separator .\nclass C\n}\nclass D\nhide a.b.C", "D a.b")]
    [InlineData("class A\nclass B\nA --> B <<s>> : l\nremove <<s>>", "A B")]
    [InlineData("class A\nclass B\nA --> B <<s>> : l\nhide <<s>>", "A B l")]
    [InlineData("class A\nclass B\nA --> B <<s>> : l\nremove <<s>>\nrestore <<s*>>", "A B l")]
    public void PlantUmlSvekVisibility_ClassGroups_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates what is left of a description diagram whose elements are in containers and in <c>together</c> blocks.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("[A]\ntogether {\n[B]\n[C]\n}\n[A] --> [B]\nremove B\nremove C", "A")]
    [InlineData("node N {\ntogether {\n[B]\n[C]\n}\n}\n[A] --> N\nremove B\nremove C", "A N")]
    [InlineData("node N {\n}\n[A] --> N\n[B]\nremove @unlinked", "A")]
    [InlineData("node N {\n}\n[A] --> N\n[B]\nhide @unlinked", "A N")]
    [InlineData("node N\n[A] --> N\n[B]\nremove @unlinked", "A N")]
    [InlineData("node p {\n[A]\n}\nnode q {\n[A]\n}\nhide A", "p q")]
    [InlineData("set separator .\nnode p {\n[A]\n}\nnode q {\n[A]\n}\nhide q.A", "A p q")]
    [InlineData("set separator .\n[p.A] --> [B]\nremove p", "B")]
    [InlineData("set separator .\ncomponent p.A\n[B]\nhide p.A", "B p")]
    [InlineData("[A]\n[B]\nA --> B <<s>> : l\nremove <<s*>>\nrestore <<t>>", "A B")]
    public void PlantUmlSvekVisibility_DescriptionGroups_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates what is left of a state diagram whose states are in composite states, in regions and in frames, where a composite state that a
    ///     transition crosses is gone with its last state.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("state p.A\nstate B\np.A --> B\nhide p.A", "B p")]
    [InlineData("state p.A\nstate p.C\nstate B\np.A --> B\nremove p.A", "B C p")]
    [InlineData("state p {\nstate A\n}\nstate q {\nstate A\n}\nhide q.A", "A p q")]
    [InlineData("state p {\nstate A\nstate B\nhide A\n}\nstate A", "B p")]
    [InlineData("state p {\nstate X\nstate Z\n--\nstate Y\n}\np --> X\nremove p.X", "Y Z p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\np --> X\nremove p.CONC*.Y", "X p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\nremove p.X", "Y a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\nremove p.X\nremove p.CONC*.Y", "a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\nremove @unlinked", "X a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\nhide @unlinked", "X a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\nhide p", "a")]
    [InlineData("state p {\nstate X\n--\nstate Y\nstate W\n}\nstate a\na --> X\nhide p.CONC*.Y", "W X a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n}\nremove p.CONC*.Y", "X p")]
    [InlineData("state p {\nstate X\n--\nstate Y\nstate W\nY --> W\n}\nstate a\na --> X\nremove @unlinked", "X a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\nstate W\nY --> W\n}\nstate a\nX --> a\nhide p.CONC*.W", "X Y a p")]
    [InlineData("state p {\nstate X\n--\nstate Y\n--\nstate W\n}\nstate a\nX --> a\nremove p.CONC*.Y", "W X a p")]
    [InlineData("state o {\nstate p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\n}\nhide o.p.*Y", "X a o p")]
    [InlineData("state o {\nstate p {\nstate X\n--\nstate Y\n}\nstate a\na --> X\n}\nremove @unlinked", "")]
    [InlineData("state p {\nstate X $t\n--\nstate Y $t\n}\nstate a\na --> X\nhide $t", "a p")]
    [InlineData("frame F {\nstate A\n}\nstate B\nB --> A\nhide F", "B")]
    [InlineData("frame F {\nstate A\n}\nstate B\nB --> F\nremove F.A", "B F")]
    [InlineData("state p {\nframe F {\nstate A\n}\nstate C\n}\nremove p.F.A", "C F p")]
    [InlineData("frame F {\nstate A\n}\nstate B\nstate C\nB --> C\nremove @unlinked", "B C")]
    [InlineData("frame F {\n}\nstate B\nB --> F\nremove @unlinked", "B")]
    [InlineData("frame F {\nstate A\n--\nstate C\n}\nstate B\nremove F.*C", "A B F")]
    [InlineData("frame F {\nstate A\n--\nstate C\n}\nstate B\nA --> B\nremove @unlinked", "A B F")]
    [InlineData("frame F {\nstate p {\nstate A\n}\n}\nstate B\nremove F.p.A", "B F p")]
    [InlineData("frame F {\nstate p {\nstate A\nstate C\nA --> C\n}\n}\nstate B\nremove @unlinked", "")]
    [InlineData("state p $x {\nstate A\n}\nstate B\nremove $x", "B")]
    [InlineData("state p $x {\nstate A\n}\nstate p {\nstate C\n}\nstate B\nB --> p\nhide $x", "B p")]
    [InlineData("state p <<s>> {\nstate A\n}\nstate p {\nstate C\n}\nstate B\nB --> p\nhide <<s>>", "A B C p")]
    [InlineData("state B\nB --> p.X\nstate p {\nstate X $x\n}\nhide $x", "B p")]
    [InlineData("state p {\nstate A\nnote left of A : hello\nnote right of A : world\n}\nstate B\nremove p.A", "B p")]
    [InlineData("state p {\nstate A\nnote left of A : hello\n}\nstate B\nhide p.GMN*", "A B p")]
    [InlineData("state A\nnote left of A $t : hello\nhide $t", "A hello")]
    [InlineData("B --> p.X\nstate p {\nstate X\n}\nremove p.X", "B")]
    [InlineData("frame p0 {\nstate p5 {\nstate C21\n--\nstate C44\n--\nstate C45\nstate C46\nC45 --> C46\n}\n}\nnote left of p0.p5.C21 : ta0\nstate Z\n[*] --> Z\nremove @unlinked", "C21 Z p0 p5 ta0")]
    [InlineData("state p5 {\nstate C21\n--\nstate C44\n}\nstate Z\nC21 --> Z\nremove p5.*", "Z")]
    [InlineData("frame p1 {\nstate p2 {\nstate C2\n}\n}\nstate C0\nC0 --> C2\nremove p1.p2.C2", "C0")]
    public void PlantUmlSvekVisibility_StateGroups_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates that a group whose last element is removed is drawn as one that is written without elements, and a link
    ///     to it ends at the same place.
    /// </summary>
    /// <param name="group">The group, whose name is <c>F</c>.</param>
    /// <param name="element">The element.</param>
    [Theory]
    [InlineData("package F <<s>> #pink", "class A")]
    [InlineData("node F", "class A")]
    [InlineData("cloud F", "class A")]
    [InlineData("database F", "class A")]
    [InlineData("package F", "[A]")]
    [InlineData("frame F #pink", "[A]")]
    [InlineData("folder F", "[A]")]
    [InlineData("frame F <<s>>", "state A")]
    public void PlantUmlSvekVisibility_EmptiedGroup_IsAnEmptyGroup(string group, string element)
    {
        // Arrange
        var other = element.Replace("A", "B", StringComparison.Ordinal);

        // Act
        var emptied = Draw($"{group} {{\n{element}\n}}\n{other}\nB --> F : l\nremove *A");
        var empty = Draw($"{group} {{\n}}\n{other}\nB --> F : l");

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(empty), PlantUmlTestHelpers.Describe(emptied));
    }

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
