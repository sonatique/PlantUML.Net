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
    [InlineData("node p {\nclass A <<t>>\nclass B <<s>>\nhide <<s>> stereotype\n}", "A B p")]
    [InlineData("class A {\n-a\n-f()\n}\nhide A private methods", "-a A f()")]
    [InlineData("class A {\n-a\n-f()\n}\nhide Foo methods", "-a A f()")]
    [InlineData("package p {\nclass A {\n-a\n}\n}\nhide A members", "A p")]
    [InlineData("package p {\nclass A {\n-a\n}\n}\nhide p members", "-a A p")]
    [InlineData("package p {\nclass A {\n-a\n}\nhide A members\n}", "A p")]
    [InlineData("class A {\n-a\n}\nhide \"A\" members", "A")]
    [InlineData("class A {\n-a\n}\nhide Foo A members", "A")]
    [InlineData("class A <<s>>\nclass B <<t>>\nhide << s >> stereotype", "A B «s» «t»")]
    [InlineData("class A <<(S,red) s>>\nclass B <<t>>\nhide <<s>> stereotype", "A B «s» «t»")]
    [InlineData("[A] <<s>>\n[B] <<t>>\nhide << s >> stereotype", "A B «s» «t»")]
    [InlineData("class A << s >>\nclass B <<t>>\nhide <<s>> stereotype", "A B «s» «t»")]
    [InlineData("class A << s >>\nclass B <<t>>\nhide << s >> stereotype", "A B «t»")]
    [InlineData("class A <<(S,red) s>>\nclass B <<t>>\nhide <<s>>", "B «t»")]
    [InlineData("class A <<(S,red) s>>\nclass B <<t>>\nhide <<(S,red) s>>", "A B «s» «t»")]
    [InlineData("class A <<s>> {\n-a\n}\nclass B <<t>> {\n-b\n}\nhide << s >> members", "-a -b A B «s» «t»")]
    [InlineData("class A <<(S,red) s>> {\n-a\n}\nclass B <<t>> {\n-b\n}\nhide <<s>> members", "-a -b A B «s» «t»")]
    [InlineData("class A << s >>\nclass B <<t>>\nhide << s >>", "B «t»")]
    [InlineData("class A <<a b>>\nclass B <<t>>\nhide <<a b>> stereotype", "A B «t»")]
    [InlineData("class A <<(S,red) s>>\nclass B <<t>>\nhide << s>> stereotype", "A B «t»")]
    [InlineData("class A <<(S,red) s>> {\n-a\n}\nhide << s>> members", "A «s»")]
    [InlineData("[A] << s >>\nhide << s >> stereotype\n[B]", "A B")]
    [InlineData("package P << s >> {\nclass A\n}\nhide <<s>> stereotype", "A P «s»")]
    [InlineData("package P << s >> {\nclass A\n}\nhide << s >> stereotype", "A P")]
    [InlineData("class A\nA << s >>\nhide << s >> stereotype\nclass B <<s>>", "A B «s»")]
    [InlineData("class A << s >> <<s>>\nhide << s >> stereotype", "A «s»")]
    public void PlantUmlSvekVisibility_Portions_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates the stereotypes of a package without members: as in PlantUML, it has all of them or none, by the last
    ///     rule about the package itself. A package with members, and one in the shape of an element, has its own rule.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("package P <<s>> {\n}\nhide class empty stereotype\nclass A", "A P «s»")]
    [InlineData("package P <<s>> {\n}\npackage D {\nclass A <<t>>\nhide stereotype\n}", "A D P «s»")]
    [InlineData("package P <<s>> {\n}\npackage D {\nclass A <<t>>\nhide A stereotype\n}", "A D P «s»")]
    [InlineData("package D {\npackage P <<s>> {\n}\nclass A\nhide stereotype\n}", "A D P")]
    [InlineData("package D {\npackage P <<s>> {\n}\nclass A\n}\nhide D stereotype", "A D P «s»")]
    [InlineData("package P <<s>> {\n}\nclass A <<t>>\nhide P stereotype", "A P «t»")]
    [InlineData("package P <<s>> {\n}\nclass A <<t>>\nhide empty stereotype", "A P")]
    [InlineData("package P <<s>> <<u>> {\n}\nclass A <<s>>\nhide <<s>> stereotype", "A P")]
    [InlineData("package P <<s>> <<u>> {\n}\nclass A <<s>>\nhide stereotype\nshow <<u>> stereotype", "A P «s» «u»")]
    [InlineData("package P <<s>> {\nclass C\n}\nclass A\nremove P.C\nhide class empty stereotype", "A P «s»")]
    [InlineData("package P <<s>> {\nclass C\n}\nclass A\nremove P.C\nhide P stereotype", "A P")]
    [InlineData("package P <<s>> {\nclass C\n}\nclass A\nhide P stereotype", "A C P «s»")]
    [InlineData("class P\nclass A\nhide P stereotype\npackage P <<s>> {\n}", "A P")]
    [InlineData("node P <<s>> {\n}\nclass A <<t>>\nhide P stereotype", "A P «s» «t»")]
    public void PlantUmlSvekVisibility_StereotypesOfAnEmptyPackage_DrawsWhatPlantUmlDraws(string statements, string expected) =>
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
    [InlineData("node p {\n[A] <<t>>\n[B] <<s>>\nhide <<s>> stereotype\n}", "A B p «t»")]
    [InlineData("[A] <<t>>\n[B] <<s>>\nhide A stereotype", "A B «s» «t»")]
    [InlineData("node p {\n[A] <<t>>\n[B] <<s>>\nhide class stereotype\n}", "A B p «s» «t»")]
    [InlineData("[A] <<t>>\n[B] <<s>>\nhide A empty stereotype", "A B «s» «t»")]
    [InlineData("[A] <<t>>\n[B] <<s>>\nhide class empty stereotype", "A B «s» «t»")]
    [InlineData("[A] <<t>>\n[B] <<s>>\nhide <<s>> empty stereotype", "A B «t»")]
    [InlineData("hide stereotype\nnode p {\n[A] <<t>>\n[B] <<s>>\nshow <<s>> stereotype\n}", "A B p «s»")]
    [InlineData("node p {\n[A] <<t>>\n[B] <<s>>\nhide stereotype\n}", "A B p")]
    [InlineData("node p {\n[A] <<t>>\nhide A stereotype\n}\n[B] <<s>>", "A B p «s» «t»")]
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
    [InlineData("state o {\nstate B\n}\nstate C\nC --> o.B\nhide *.B", "C o")]
    [InlineData("state o {\nstate B\n}\nstate C\nC --> o.B\nhide o.B", "C o")]
    [InlineData("state o {\nstate B\n}\nstate C\nC --> o.B\nhide x.B", "B C o")]
    [InlineData("hide --> A\nstate B", "A B hide")]
    [InlineData("state hide\nhide --> A\nhide A", "hide")]
    [InlineData("state A\nstate B\nshow .B\nhide *.", "")]
    [InlineData("state A\nhide ..A", "A")]
    [InlineData("remove --> A\nstate B", "B")]
    [InlineData("state A\nhide --> [*]", "A hide")]
    [InlineData("state A\nstate B\nhide -->A", "A B hide")]
    [InlineData("state A\nstate B\nhide A-->B", "A B")]
    [InlineData("state hide\nhide :x", "hide x")]
    [InlineData("state A\nhide --> A : go there", "A go there hide")]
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
    [InlineData("state p {\nstate A <<s>>\n}\nstate q {\nstate A <<s>>\n}\nstate r {\nstate A <<s>>\n}\np.A --> q.A\nremove <<s>>", "A A q r")]
    [InlineData("state p {\nstate A <<s>>\n}\nstate q {\nstate A <<s>>\n}\nstate r {\nstate A <<s>> {\nstate B\n}\n}\np.A --> q.A\nremove <<s>>", "A q r")]
    [InlineData("state p {\nstate F {\np.A --> B\n}\n}\nframe F {\nstate F {\nstate A <<s>>\n}\n}\nremove <<s>>", "A A B F F F F p")]
    [InlineData("state p {\nstate A <<entryPoint>>\n}\nstate q {\nstate A <<entryPoint>>\n}\nstate r {\nstate A <<entryPoint>>\n}\np.A --> q.A\nremove <<entryPoint>>", "A A q r")]
    [InlineData("state p {\nstate A <<inputPin>>\n}\nstate q {\nstate A <<inputPin>>\n}\nstate r {\nstate A <<exitPoint>>\nstate B\n}\np.A --> q.A\nremove <<exitPoint>>\nremove <<inputPin>>", "A A B q r")]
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
    [InlineData("state p $x {\nstate i <<entryPoint>>\nstate A\n}\nstate B\nhide $x", "B")]
    [InlineData("state p {\nstate i <<entryPoint>>\nstate A\n}\nstate B\nhide p.i", "A B p")]
    [InlineData("state p {\nstate i <<entryPoint>>\nstate A\n}\nstate B\nremove p.i\nremove p.A", "B")]
    [InlineData("state p {\nstate i <<inputPin>>\nstate A\n--\nstate C\n}\nstate B\nhide p", "B")]
    [InlineData("state o {\nstate p {\nstate i <<exitPoint>>\n}\nstate C\n}\nstate B\nremove o.p.i", "B C o")]
    [InlineData("state o {\nstate p {\nstate i <<expansionInput>>\n}\n}\nstate B\nhide o.p", "B o")]
    [InlineData("state o {\nstate p {\nstate i <<entryPoint>>\nstate A\n}\nstate C\n}\nstate B\nhide @unlinked", "o")]
    public void PlantUmlSvekVisibility_StateGroups_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates that a note on a link stays with its link when the group around it is removed.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("class A\nclass B\npackage p {\nA --> B\nnote on link : t\nclass C\n}\nremove p", "A B t")]
    [InlineData("class A\nclass B\npackage p $x {\nA --> B\nnote on link : t\nclass C\n}\nremove $x", "A B t")]
    [InlineData("class A\nclass B\npackage p {\nA --> B\nnote on link : t\nclass C\n}\nremove @unlinked", "A B t")]
    [InlineData("class A\nclass B\npackage p {\npackage q {\nA --> B\nnote on link : t\nclass C\n}\nclass D\n}\nremove p.q", "A B D p t")]
    [InlineData("[A]\n[B]\nnode p {\nA --> B\nnote on link : t\n[C]\n}\nremove p", "A B t")]
    [InlineData("state A\nstate B\nstate p {\nA --> B\nnote on link : t\nstate C\n}\nremove p", "A B t")]
    [InlineData("state A\nstate B\nstate p {\nstate C\nA --> B\nnote on link : t\nC --> A\n}\nremove p.C", "A B t")]
    [InlineData("class A\nclass B\npackage p {\nA --> B\nnote on link : t\nclass C\n}\nhide p", "A B t")]
    [InlineData("class A\nclass B\ntogether {\nA --> B\nnote on link : t\nclass C\n}\nremove C", "A B t")]
    public void PlantUmlSvekVisibility_NoteOnALinkInAGroup_StaysWithTheLink(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates the notes on elements, members, groups and other notes that are hidden or removed. A note on a member
    ///     stays when its element is hidden, and goes with the member.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    /// <param name="lines">The count of the lines there; a note with a pointer has none.</param>
    [Theory]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide members", "A B", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nnote right of A::m1\nnote2\nend note\nhide A fields", "A B m1() note2", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide private members", "A B f2 m1()", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f2\nnote1\nend note\nhide private members", "A B f2 m1() note1", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide A", "B note1", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nremove A", "B", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide A*", "B", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nremove *\nrestore A\nrestore B", "A B f1 f2 m1()", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide @unlinked", "A B f1 f2 m1()", 1)]
    [InlineData("class A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nremove @unlinked", "", 0)]
    [InlineData("class A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nhide @unlinked", "", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nremove *LEFT", "A B f1 f2 m1()", 1)]
    [InlineData("left to right direction\nclass A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nremove *TOP", "A B f1 f2 m1()", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1 $x\nnote1\nend note\nremove $x", "A B f1 f2 m1() note1", 1)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nnote left : note2\nremove A", "B note2", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nnote left : note2\nhide A", "B note1 note2", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide A members", "A B", 1)]
    [InlineData("package P {\nclass A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\n}\nnote left of P.A::f1\nnote1\nend note\nremove P", "", 0)]
    [InlineData("package P {\nclass A {\nf1\n}\nnote left of A::f1\nnote1\nend note\n}\nclass C\nhide P", "C", 0)]
    [InlineData("package P {\nclass A {\nf1\n}\nnote left of A::f1\nnote1\nend note\n}\nclass C\nhide A", "A C P f1 note1", 0)]
    [InlineData("class A {\n-f1\n+f2\n+m1()\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide fields\nshow A fields", "A B f1 f2 m1() note1", 1)]
    [InlineData("enum A {\nX1\n}\nnote left of A::X1\nnote1\nend note\nhide enum members", "A", 0)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A : note1\nnote right : note2\nremove A", "B note1 note2", 1)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A : note1\nnote right : note2\nhide A", "B note1 note2", 1)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A $x : note1\nnote right $y : note2\nremove $y", "A B note1", 2)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A $x : note1\nnote right $y : note2\nhide $y", "A B note1", 2)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A $x : note1\nnote right $y : note2\nhide $x", "A B note2", 1)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A $x : note1\nnote right $y : note2\nremove $x", "A B note2", 1)]
    [InlineData("class A\nclass B\nA --> B\nnote right of A : note1\nnote right : note2\nnote right : note3\nremove A", "B note1 note2 note3", 2)]
    [InlineData("package P {\nclass A\n}\nclass B\nB --> A\nnote right of P : note1\nremove A", "A B P note1", 2)]
    [InlineData("package P {\nclass A\n}\nclass B\nnote right of P : note1\nremove A", "A B P note1", 1)]
    [InlineData("package P $x {\nclass A\n}\nclass B\nnote right of P $y : note1\nnote right : note2\nremove $x", "B note1 note2", 1)]
    [InlineData("package P {\nclass A\nclass D\n}\nclass B\nnote right of P : note1\nremove A", "A B D P note1", 1)]
    [InlineData("package P {\npackage Q {\nclass A\n}\n}\nclass B\nnote right of P : note1\nremove Q", "A B P Q note1", 1)]
    [InlineData("node P {\n[A]\n}\n[B]\nB --> A\nnote right of P : note1\nremove A", "B P note1", 0)]
    [InlineData("node P {\n[A]\n}\n[B]\nnote right of P : note1\nremove A", "B P note1", 0)]
    [InlineData("[A] $x\n[B]\nA --> B\nnote right of A $y : note1\nnote right $z : note2\nremove $z", "A B note1", 2)]
    [InlineData("[A] $x\n[B]\nA --> B\nnote right of A $y : note1\nnote right $z : note2\nremove $x", "B note1 note2", 1)]
    [InlineData("node P {\n[A]\nnote right of P : note1\n}\n[B]\nremove A", "B P note1", 1)]
    [InlineData("state P {\nstate A\n}\nstate B\nnote right of P : note1\nremove A", "A B P note1", 0)]
    [InlineData("state P {\nstate A\n}\nstate B\nB --> A\nnote right of P : note1\nremove B", "A P note1", 1)]
    [InlineData("state A $x\nstate B\nA --> B\nnote right of A $y : note1\nnote right $z : note2\nremove $z", "A B note1", 2)]
    [InlineData("state A $x\nstate B\nA --> B\nnote right of A $y : note1\nnote right $z : note2\nremove $x", "B note1 note2", 1)]
    [InlineData("state P {\nstate A\n}\nnote right of A : note1\nstate B\nremove A", "A B P note1", 0)]
    [InlineData("frame P {\nstate A\n}\nnote right of P : note1\nstate B\nremove A", "A B P note1", 1)]
    [InlineData("class A\nclass B\nclass C\nA -[hidden]- B\nhide @unlinked", "A B", 0)]
    [InlineData("object A {\nf1 = 2\n}\nobject B\nA --> B\nnote left of A::f1\nnote1\nend note\nhide A", "B note1", 0)]
    [InlineData("class A {\n-f1\n+f2\n}\nclass B\nA --> B\nnote left of A::f1\nnote1\nend note\nnote left : note2\nhide members", "A B note2", 1)]
    [InlineData("package P {\nclass A {\nf1\n}\nnote left of A::f1\nnote1\nend note\n}\nclass C\nremove P.A", "C P", 0)]
    [InlineData("package P {\nclass A {\nf1\n}\n}\nnote left of P.A::f1\nnote1\nend note\nclass C\nhide P.A", "C P note1", 0)]
    [InlineData("package P {\nclass A {\nf1\n}\n}\nnote left of P.A::f1\nnote1\nend note\nclass C\nhide *LEFT", "A C P f1", 0)]
    [InlineData("package P {\nclass A {\nf1\n}\nclass D\nA --> D\n}\npackage Q {\nnote left of P.A::f1\nnote1\nend note\nclass C\n}\nremove Q", "A D P f1 note1", 1)]
    [InlineData("package P {\nclass A {\nf1\n}\nclass D\nA --> D\n}\npackage Q {\nnote left of P.A::f1\nnote1\nend note\nclass C\n}\nremove P", "C Q", 0)]
    [InlineData("node P {\n[A]\n}\n[B]\nB --> P\nnote right of P : note1\nremove A", "B P note1", 1)]
    [InlineData("state P {\nstate A\n}\nstate B\nnote right of P : note1\nremove P.A", "B P note1", 0)]
    [InlineData("class A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nnote \"note2\" as N\nN .. A\nhide A", "B note1", 0)]
    [InlineData("state P {\nstate A\n--\nstate C\n}\nstate B\nB --> P.A\nnote right of P : note1\nremove B", "A C P note1", 1)]
    [InlineData("package P {\nclass A {\nf1\n}\nclass D\nA --> D\n}\npackage Q {\nnote left of P.A::f1\nnote1\nend note\nclass C\n}", "A C D P Q f1 note1", 1)]
    [InlineData("class A\nclass B\nnote right of A : note1\nnote \"note2\" as N\nN .[norank]. A\nN .. B\nhide B", "A note1 note2", 1)]
    [InlineData("class A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nnote right : note2\nnote right : note3\nremove A", "B note2 note3", 2)]
    [InlineData("class A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nnote right : note2\nhide *RIGHT", "A B f1", 0)]
    [InlineData("class A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nnote right : note2\nremove *RIGHT", "A B f1", 0)]
    [InlineData("together {\nclass A {\nf1\n}\nclass B\n}\nnote right of A::f1\nnote1\nend note\nnote left of B : note2\nremove A", "B note2", 0)]
    [InlineData("left to right direction\nclass A {\nf1\n}\nclass B\nnote right of A::f1\nnote1\nend note\nnote right : note2\nhide *BOTTOM", "A B f1", 0)]
    [InlineData("class A {\nf1\nf2\n}\nclass B\nnote right of A::f1\nnote1\nend note\nleft to right direction\nhide *RIGHT", "A B f1 f2", 0)]
    [InlineData("class A {\nf1\nf2\n}\nclass B\nnote right of A::f1\nnote1\nend note\nleft to right direction\nhide *BOTTOM", "A B f1 f2 note1", 0)]
    [InlineData("left to right direction\nclass A {\nf1\nf2\n}\nclass B\nnote left of A::f1\nnote1\nend note\ntop to bottom direction\nremove *TOP", "A B f1 f2", 0)]
    [InlineData("class A {\nf1\nf2\n}\nclass B\nnote right of A::f1\nnote1\nend note\nleft to right direction\nnote right of A::f2\nnote2\nend note\nhide *BOTTOM", "A B f1 f2 note1", 0)]
    [InlineData("class A {\nf1\nf2\n}\nclass B\nnote right of A::f1\nnote1\nend note\nclass C\nleft to right direction\nnote right of A::f2\nnote2\nend note\nnote left : note3\nhide *BOTTOM", "A B C f1 f2 note1", 0)]
    [InlineData("class A {\nf1\nf2()\n}\nclass A::f1\nnote right of A::f1\nnote1\nend note\n", "A A::f1 f1 f2() note1", 0)]
    [InlineData("class A {\nf1\nf2()\n}\nclass A::f1\nnote right of A::f1\nnote1\nend note\nhide fields", "A A::f1 f2()", 0)]
    [InlineData("class A {\nf1\nf2()\n}\nclass A::f1\nnote right of A::f1\nnote1\nend note\nhide A members", "A A::f1", 0)]
    [InlineData("class A {\nf1\nf2()\n}\nclass A::f1\nnote right of A::f1\nnote1\nend note\nhide methods", "A A::f1 f1 note1", 0)]
    [InlineData("set separator none\nclass A.B {\nf1\n}\nclass C\nnote right of A.B::f1\nnote1\nend note\nremove A.B", "C", 0)]
    [InlineData("state p3 {\nstate p4 {\nstate C17\n}\n}\nstate B\nnote bottom of p3 : tx1\nnote left of p3.p4 : tx2\nremove p3.p4.C17", "B p3 p4 tx1 tx2", 1)]
    [InlineData("state p3 {\nstate p4 {\nstate C17\n}\n}\nstate B\nB --> p3.p4.C17\nnote bottom of p3 : tx1\nnote left of p3.p4 : tx2\nremove p3.p4.C17", "B p3 p4 tx1 tx2", 2)]
    [InlineData("state p3 {\nstate p4 {\nstate C17\n}\n}\nstate B\nnote \"tf0\" as N0\nN0 --> p3.p4.C17\nremove p3.p4.C17", "B", 0)]
    [InlineData("state p3 {\nstate p4 {\nstate C17\n}\n}\nstate B\nnote \"tf0\" as N0 $x\nN0 --> p3.p4.C17\nnote bottom of p3 : tx1\nremove p3.p4.C17\nrestore *1", "B p3 tx1", 1)]
    [InlineData("state p1 {\nstate p2 {\nstate C1\n}\n||\nstate C36\nstate C37\nC36 --> C37\n}\nstate B\nnote left of p1 : tx\nremove p1.p2", "B C36 C37 p1 tx", 1)]
    [InlineData("state p1 {\nstate p2 {\nstate C1\n}\n||\nstate C36\nstate C37\nC36 --> C37\n}\nstate B\nB --> p1.p2.C1\nremove p1.p2", "B C36 C37 p1", 1)]
    [InlineData("state p1 {\nframe p2 {\nstate p3 {\nstate A\n}\n}\n}\nstate B\nB --> p1.p2.p3.A\nremove p1.p2.p3.A\nnote left of p1.p2 : t", "B p1 p2 t", 1)]
    [InlineData("frame p2 {\nstate p3 {\nstate A\n}\n}\nstate B\nB --> p2.p3.A\nremove p2.p3.A\nnote left of p2 : t", "B p2 t", 1)]
    [InlineData("frame p2 {\nstate p3 {\nstate A\n}\n}\nstate B\nB --> p2.p3.A\nremove p2.p3.A\nnote \"t\" as N\nN --> p2", "B p2 t", 1)]
    [InlineData("state p3 {\nstate A\n}\nstate B\nB --> p3.A\nremove p3.A\nnote right of p3 $x : t\nremove $x", "B p3 t", 1)]
    [InlineData("state p3 {\nstate A\n}\nstate B\nB --> p3.A\nremove p3.A\nnote right of p3 $x : t\nhide $x", "B p3 t", 1)]
    [InlineData("state p3 {\nstate p4 {\nstate C17\n}\n}\nstate B\nB --> p3.p4.C17\nB --> p3.p4\nremove p3.p4.C17", "B p3 p4", 1)]
    public void PlantUmlSvekVisibility_Notes_DrawsWhatPlantUmlDraws(string statements, string expected, int lines)
    {
        // Act
        var scene = Draw(statements);

        // Assert
        Assert.Equal(expected, TextsOf(scene));
        Assert.Equal(lines, scene.Items.Count(i => i.Role == "link"));
    }

    /// <summary>
    ///     Validates the statements beside stereotypes, addresses, colors, comments, and the statements about the page.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("class A <<s>> $x [[http://a.b]] #red\nclass B <<t>>\nA --> B\nremove $x", "B «t»")]
    [InlineData("class A $x <<s>> [[http://a.b]] #red\nclass B <<t>>\nA --> B\nhide <<s>> stereotype", "A B «t»")]
    [InlineData("class A <<(C,red) s>> $x\nclass B <<t>>\nhide <<s>> stereotype", "A B «s» «t»")]
    [InlineData("class A <<(C,red) s>>\nclass B <<t>>\nhide <<(C,red) s>> stereotype", "A B «s» «t»")]
    [InlineData("class A <<(C,red) s>>\nclass B <<t>>\nhide circle\nremove <<s>>", "B «t»")]
    [InlineData("class A <<s>> <<t>>\nclass A <<u>>\nremove <<s>>", "A «u»")]
    [InlineData("class A <<s>> <<t>>\nclass A <<u>>\nclass B\nremove <<u>>", "B")]
    [InlineData("class A\nurl of A is [[http://a.b]]\nclass B\nremove A", "B")]
    [InlineData("class A [[http://a.b]] {\nx\n}\nclass B\nhide A members", "A B")]
    [InlineData("package P $x [[http://a.b]] #red {\nclass A\n}\nclass B\nremove $x", "B")]
    [InlineData("package P <<s>> $x [[http://a.b]] {\nclass A\n}\nclass B\nhide $x", "B")]
    [InlineData("package P <<node>> $x {\nclass A\n}\nclass B\nremove <<node>>", "A B P")]
    [InlineData("class A <<#red>>\nclass B\nremove <<#red>>", "B")]
    [InlineData("class A << s t >>\nclass B\nhide <<s t>>", "B")]
    [InlineData("class A <<s>>\nclass B\nA --> B <<u>> : x\nremove <<u>>", "A B «s»")]
    [InlineData("class A\nclass B\nA --> B [[http://a.b]] : x\nremove B", "A")]
    [InlineData("class A << s >>\nclass B <<s>>\nhide << s >> stereotype", "A B «s»")]
    [InlineData("component A <<s>> $x [[http://a.b]] #red\n[B]\nremove $x", "B")]
    [InlineData("component A $x <<s>> [[http://a.b]] #red\n[B] <<t>>\nhide <<s>> stereotype", "A B «t»")]
    [InlineData("component C <<s>> [\ntext\nmore\n]\n[B]\nhide <<s>> stereotype", "B more text")]
    [InlineData("node N $x [[http://a.b]] #red {\n[A]\n}\n[B]\nremove $x", "B")]
    [InlineData("node N <<s>> $x {\n[A]\n}\n[B]\nhide <<s>> stereotype", "A B N")]
    [InlineData("actor A <<(C,red) s>> $x\nactor B\nhide <<s>> stereotype", "A B «s»")]
    [InlineData("actor A <<(C,red) s>> $x\nactor B\nremove <<s>>", "B")]
    [InlineData("usecase (U) <<s>> as V $x\nactor B\nB --> V\nremove $x", "B")]
    [InlineData("state A <<#red>>\nstate B\nremove <<#red>>", "B")]
    [InlineData("state A\nurl of A is [[http://a.b]]\nstate B\nremove A", "B")]
    [InlineData("state A $x ##[dashed]red\nstate B\nhide $x", "B")]
    [InlineData("title T\nclass A\nclass B\nhide B\nfooter F", "A F T")]
    [InlineData("class title\nclass B\nremove title", "B")]
    [InlineData("class hide\nclass B\nhide hide", "B")]
    [InlineData("class remove\nclass B\nremove remove", "B")]
    [InlineData("scale 2\nclass A\nclass B\nremove A", "B")]
    [InlineData("class scale\nclass B\nremove scale\nscale 2", "B")]
    [InlineData("' c\nclass A\nclass B\n' remove B\nremove A ' x", "A B")]
    [InlineData("class A\nclass B\nremove A /' x '/", "B")]
    [InlineData("class A\nclass B\n/' remove A '/\nremove B", "A")]
    [InlineData("class A\nclass B\nremove /' x '/ A", "A B")]
    [InlineData("[A]\n[B]\nremove [A] /' x '/", "A B")]
    [InlineData("state A\nstate B\nhide A /' x '/", "B")]
    [InlineData("class A\nclass B\nhide A\n/' x\ny '/\nshow A", "A B")]
    [InlineData("class A\nclass B\nskinparam classBackgroundColor red\nremove B", "A")]
    [InlineData("class skinparam\nclass B\nremove skinparam", "B")]
    [InlineData("skinparam {\nclassBackgroundColor red\n}\nclass A <<s>>\nclass B\nhide stereotype\nremove B", "A")]
    [InlineData("class footbox\nclass B\nhide footbox", "B footbox")]
    [InlineData("[footbox]\n[B]\nhide footbox", "B footbox")]
    [InlineData("state footbox\nstate B\nhide footbox", "B footbox")]
    [InlineData("class unlinked\nclass B\nhide unlinked", "B")]
    [InlineData("state unlinked\nstate B\nhide unlinked", "B")]
    [InlineData("[unlinked]\n[B]\nhide unlinked", "B")]
    [InlineData("class A\nclass B\nHide A\nREMOVE B", "")]
    [InlineData("class A\nclass B\nmainframe M\nremove B", "A M")]
    [InlineData("class A\nclass B\nheader\nx\nend header\nremove B\nlegend\nremove A\nend legend", "A remove A x")]
    [InlineData("class A {\nremove A\nhide A\n}\nclass B", "A B hide A remove A")]
    [InlineData("state A : remove A\nstate B", "A B remove A")]
    [InlineData("component A [\nremove A\n]\n[B]", "B remove A")]
    [InlineData("class A\nclass B\nA : hide x\nhide A\nshow A", "A B hide x")]
    [InlineData("!$x = \"A\"\nclass A\nclass B\nremove $x", "B")]
    [InlineData("class A $x\nclass B\nremove $x", "B")]
    [InlineData("left to right direction\nclass A\nclass B\nA --> B\nhide A", "B")]
    [InlineData("class A\nremove --> A", "A")]
    [InlineData("class A\nhide --> A", "A hide")]
    [InlineData("class A\nremove : x", "A remove x")]
    [InlineData("state A\nhide : x", "A hide x")]
    [InlineData("state A\nremove : x", "A")]
    [InlineData("[A]\nremove : x", "A")]
    [InlineData("[A]\nremove --> [A]", "A remove")]
    [InlineData("class A\nhide footbox", "A")]
    [InlineData("class A\nclass B\nremove A;", "A B")]
    [InlineData("database C10\ninterface C11\nhide *R", "C10 C11")]
    [InlineData("database C10\nhide *R", "C10")]
    [InlineData("interface C10\n[A]\nhide *1", "A C10")]
    [InlineData("card p {\nclass C1\n}\nhide *1", "p")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide _x", "A B p")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide \"A\"", "A B p")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide (A)", "A B p")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide *", "")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide *A", "B p")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide **", "")]
    [InlineData("card p {\nclass A\n}\nclass B\nhide #A", "A B p")]
    [InlineData("database A\n[B]\nhide *--A", "A B hide")]
    [InlineData("database A\n[B]\nhide *A", "B")]
    [InlineData("Bob -> Alice\nhide *", "")]
    [InlineData("Bob -> Alice\nhide *A", "Alice Bob")]
    [InlineData("class hide\nhide *-- A", "A hide")]
    [InlineData("class A\nhide [q]-->A", "A")]
    [InlineData("interface hide\n[A]\nhide #red", "A hide")]
    [InlineData("card p {\nclass C1\n}\nhide <<s>>", "C1 p")]
    public void PlantUmlSvekVisibility_BesideOtherParts_DrawsWhatPlantUmlDraws(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates where the tags and the stereotypes of states, notes and circles start and end: a tag ends the name
    ///     before it, but not in a class diagram, and ends before the colon of a text.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="expected">The texts of PlantUML's drawing, in the order of their signs.</param>
    [Theory]
    [InlineData("component a$x\nnote left of a$x : t", "a t")]
    [InlineData("state a$x\nnote left of a$x : t", "a t")]
    [InlineData("usecase a$x\nnote left of a$x : t", "a t")]
    [InlineData("class a$x\nnote left of a$x : t", "a$x t")]
    [InlineData("[a]\n[b]\nnote left of a$x : t\nhide $x", "a b t")]
    [InlineData("actor a$x\nnote right of a$x\nt\nend note", "a t")]
    [InlineData("state A $x: text", "A text")]
    [InlineData("component a\nnote right of a $x: t", "a t")]
    [InlineData("state a\nnote right of a $x: t", "a t")]
    [InlineData("state A $x: text\nstate B\nhide $x", "B")]
    [InlineData("state A $x:text\nstate B\nhide $x*", "B")]
    [InlineData("state A $x:text\nstate B\nhide $x", "A B")]
    [InlineData("class a\nclass b\nnote right of a $x: t\nhide $x", "a b t")]
    [InlineData("component a\ncomponent b\nnote right of a $x:y: t\nhide $x", "a b t")]
    [InlineData("state a\nstate b\nnote right of a $x:t\nhide $x", "a b t")]
    [InlineData("() D $x\nhide $x", "")]
    [InlineData("() D\n() E\nhide $x", "D E")]
    [InlineData("() D $x", "D")]
    [InlineData("class a\nclass b\nnote left of a <<s>> $x : t", "a b t")]
    [InlineData("component a\ncomponent b\nnote left of a <<s>> $x : t\nhide $x", "a b t")]
    [InlineData("state a\nstate b\nnote left of a <<s>> $x : t\nhide $x", "a b t")]
    [InlineData("class a\nclass b\nnote left of a <<s>> : t\nhide <<s>>", "a b t")]
    [InlineData("class a\nclass b\nnote left of a $x <<s>> $y : t\nhide $y", "a b t")]
    [InlineData("class a\nclass b\nnote left of a <<s>> $x\nt\nend note\nhide $x", "a b t")]
    [InlineData("class a\nnote \"t\" as N $x <<s>>\nhide $x", "a")]
    [InlineData("class a\nnote \"t\" as N $x <<s>> #red", "a t")]
    [InlineData("class a\nnote \"t\" as N <<s>>\nhide <<s>>", "a")]
    [InlineData("class a\nnote as N <<s>>\nt\nend note\nhide <<s>>", "a")]
    [InlineData("class a\nnote as N $x <<s>>\nt\nend note\nhide $x", "a")]
    [InlineData("class a\nnote left of a $x:y", "a y")]
    [InlineData("class a\nnote left of a $x: <<s>> b", "a «s» b")]
    [InlineData("class a\nnote left of a $x $y: b\nhide $x", "a b")]
    [InlineData("class a\nnote left $x: b", "a b")]
    [InlineData("class a\nnote left <<s>>: b", "a b")]
    [InlineData("class a\nnote left of a <<s>> {\nt\n}", "a t")]
    [InlineData("state a\nnote \"t\" as N <<s>>\nhide <<s>>", "a")]
    [InlineData("actor \"a\" as b$x\nactor B\nhide $x", "B")]
    [InlineData("state A $x:y text", "A y text")]
    [InlineData("state \"a b\" as A $x: text", "a b text")]
    [InlineData("state A $x $y: text\nhide $y\nstate B", "B")]
    [InlineData("state A $x:a: b\nhide $x:a\nstate B", "B")]
    [InlineData("() D <<s>> $x", "D «s»")]
    [InlineData("() \"D e\" as D $x\nhide $x", "")]
    [InlineData("state A $x:a$y$z", "A a$y$z")]
    [InlineData("state A $x:$y$z : f", "$y$z : f A")]
    [InlineData("state A $x:a$y:z f", "A z f")]
    [InlineData("state A $x:a$y b", "A a$y b")]
    [InlineData("class A\nnote left of A $x:a <<s>> $y:z b", "A z b")]
    public void PlantUmlSvekVisibility_TagsAndStereotypes_EndWherePlantUmlEndsThem(string statements, string expected) =>
        Assert.Equal(expected, TextsOf(Draw(statements)));

    /// <summary>
    ///     Validates that a tag with another one right after it is the last one that an element has, as in PlantUML:
    ///     <c>$x$y $z</c> is the tag <c>x</c>.
    /// </summary>
    /// <param name="statements">The statements, with <c>@</c> where the tags of the element A stand.</param>
    [Theory]
    [InlineData("class A@\nclass B")]
    [InlineData("interface A@\nclass B")]
    [InlineData("state A@\nstate B")]
    [InlineData("node A@\nnode B")]
    [InlineData("[A]@\n[B]")]
    [InlineData("(A)@\nactor B")]
    [InlineData("actor/ A@\nactor B")]
    [InlineData("() A@\n() B")]
    [InlineData("package A@ {\nclass C\n}\nclass B")]
    [InlineData("frame A@ {\nclass C\n}\nclass B")]
    public void PlantUmlSvekVisibility_TagsWithoutASpaceBetween_OnlyTheFirstCounts(string statements)
    {
        bool Hides(string tags, string tag) =>
            !TextsOf(Draw(statements.Replace("@", " " + tags, StringComparison.Ordinal) + "\nhide $" + tag)).Contains('A', StringComparison.Ordinal);

        Assert.Equal((true, false), (Hides("$x$y", "x"), Hides("$x$y", "y")));
        Assert.Equal((true, false), (Hides("$x$y $z", "x"), Hides("$x$y $z", "z")));
        Assert.Equal((true, true, false), (Hides("$z $x$y", "z"), Hides("$z $x$y", "x"), Hides("$z $x$y", "y")));
    }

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
    [InlineData("class A\nhide A*+", 3, 6, "'A*+' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("class A\nshow $a*(b)", 3, 6, "'$a*(b)' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("[A]\nhide [A*]", 3, 6, "'[A*]' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("state A\nremove <<a|b*>>", 3, 8, "'<<a|b*>>' has other signs of a pattern beside '*', which is not supported")]
    [InlineData("[A] <<s>>\nhide component stereotype", 3, 1, "there is no element 'component'")]
    [InlineData("[A] <<s>>\nnode B\nhide node stereotype", 4, 1, "there is no element 'node'")]
    [InlineData("class A\nclass B\nA --> B\nnote on link $x : t", 5, 14, "'note on link $x : t' is not a note")]
    [InlineData("class B\n() A $x", 3, 6, "'$x' cannot follow the declaration of 'A'")]
    [InlineData("state A\nrestore  --> [*]", 3, 10, "'restore' starts a statement about elements, so '--> [*]' is no link here")]
    [InlineData("class A {\n-a\n}\nhide A private members", 5, 1, "there is no element 'private'")]
    [InlineData("class A {\n-a\n}\nhide private empty members", 5, 1, "there is no element 'private'")]
    [InlineData("class A <<s>>\nhide private stereotype", 3, 1, "there is no element 'private'")]
    [InlineData("class A\nhide Foo members", 3, 1, "there is no element 'Foo'")]
    [InlineData("class A\nhide Foo circle", 3, 1, "there is no element 'Foo'")]
    [InlineData("class \"Long name\" as A\nhide \"Long name\" fields", 3, 1, "there is no element 'Long name'")]
    [InlineData("class B\nhide A members\nclass A", 3, 1, "there is no element 'A'")]
    [InlineData("class A\nhide A Foo members", 3, 1, "there is no element 'Foo'")]
    [InlineData("state a$x\na$x --> c", 3, 1, "'a$x' has a tag, which only a declaration may have")]
    [InlineData("state a\nc --> a$x", 3, 1, "'a$x' has a tag, which only a declaration may have")]
    [InlineData("state a$x\na$x : text", 3, 1, "'a$x' has a tag, which only a declaration may have")]
    [InlineData("component a $x: text", 2, 17, "'text' cannot follow the component 'a'")]
    [InlineData("class a\nnote as N <<s>> $x\nt\nend note", 3, 17, "'note as N <<s>> $x' is not a note")]
    [InlineData("class a\nnote as N foo\nt\nend note", 3, 11, "'note as N foo' is not a note")]
    [InlineData("class A $x$y$z", 2, 13, "'$z' cannot follow the declaration of 'A'")]
    [InlineData("class A $x$y <<s>>", 2, 14, "'<<s>>' cannot follow the declaration of 'A'")]
    [InlineData("state A $x$y$z", 2, 13, "'$z' cannot follow the state 'A'")]
    [InlineData("node A <<s>> $x$y", 2, 16, "'$y' cannot follow the node 'A'")]
    [InlineData("package A $x$y$z {\nclass B\n}", 2, 15, "'$z {' cannot follow the package 'A'")]
    [InlineData("class A\nnote \"x\" as N $x$y", 3, 17, "'note \"x\" as N $x$y' is not a note")]
    [InlineData("class A\nnote left of A $x$y$z : b", 3, 20, "'note left of A $x$y$z : b' is not a note")]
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
    [InlineData("actor A$x\nA -> A", "usecase")]
    [InlineData("actor A\nactor B\nhide @unlinked", "usecase")]
    [InlineData("actor A\nshow @unlinked\nhide unlinked", "usecase")]
    [InlineData("database A\nhide @unlinked", "deployment")]
    [InlineData("() D $x\nhide $x", "component")]
    [InlineData("actor \"A\" as B #red\nA -> B : $5", "sequence")]
    [InlineData("card p {\nclass C1\n}\nhide *1", "class")]
    [InlineData("database C10\nhide *R", "deployment")]
    [InlineData("interface C10\n[A]\nhide *1", "component")]
    [InlineData("A -> B\nhide *", "class")]
    [InlineData("actor A\nhide [A]", "usecase")]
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
