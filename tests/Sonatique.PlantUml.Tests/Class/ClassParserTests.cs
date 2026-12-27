using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Unit tests for the <c>ClassParser</c> unit: declarations, bodies and members, qualified names and packages,
///     relationships, notes, hide and show, the refusal of what is not drawn, the located errors, and the limits.
/// </summary>
public class ClassParserTests
{
    /// <summary>
    ///     Validates that every declaration keyword gives its kind.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    /// <param name="kind">The expected kind.</param>
    [Theory]
    [InlineData("class", "Class")]
    [InlineData("abstract class", "AbstractClass")]
    [InlineData("abstract", "AbstractClass")]
    [InlineData("static class", "Class")]
    [InlineData("interface", "Interface")]
    [InlineData("enum", "Enum")]
    [InlineData("annotation", "Annotation")]
    [InlineData("entity", "Entity")]
    [InlineData("exception", "Exception")]
    [InlineData("struct", "Struct")]
    [InlineData("protocol", "Protocol")]
    [InlineData("metaclass", "Metaclass")]
    [InlineData("stereotype", "Stereotype")]
    [InlineData("record", "Record")]
    [InlineData("dataclass", "DataClass")]
    [InlineData("object", "Object")]
    public void PlantUmlClassParser_Declaration_ReadsTheKind(string keyword, string kind)
    {
        // Act
        var model = Parse($"{keyword} Thing");

        // Assert
        var entity = Assert.Single(model.Entities);
        Assert.Equal(("Thing", "Thing", Enum.Parse<ClassKind>(kind)), (entity.Id, entity.Display, entity.Kind));
    }

    /// <summary>
    ///     Validates a declaration with every part: a display with <c>as</c>, generic parameters, stereotypes with a
    ///     spot, colors, and an empty body; and the other order of the display and the name.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Declaration_ReadsDisplayGenericStereotypesAndColors()
    {
        // Act
        var model = Parse("class \"Long name\" as L<K, List<V>> << (S,#FF7700) special >> <<other>> #pink;line:red;text:blue {}\nclass R as \"Right\"");

        // Assert
        var entity = model.Entities[0];
        Assert.Equal(("L", "Long name", "K, List<V>"), (entity.Id, entity.Display, entity.Generic));
        Assert.Equal([" special ", "other"], entity.Stereotypes);
        Assert.Equal(('S', new Rgba32(0xFF, 0x77, 0x00, 255)), (entity.SpotCharacter, entity.SpotColor));
        Assert.Equal((new Rgba32(0xFF, 0xC0, 0xCB, 255), new Rgba32(0xFF, 0, 0, 255), new Rgba32(0, 0, 0xFF, 255)), (entity.Colors!.Back, entity.Colors.Line, entity.Colors.Text));
        Assert.Equal(("R", "Right"), (model.Entities[1].Id, model.Entities[1].Display));
    }

    /// <summary>
    ///     Validates that a body keeps its member and separator lines in order, that <c>Name : text</c> adds a member
    ///     (creating the class), and that an object reads its fields the same way.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Body_KeepsMembersAndSeparators()
    {
        // Act
        var model = Parse("class A {\n  - x : int\n  --\n  + run() : void\n}\nA : # y : long\nB : field\nobject o {\n  k = 1\n}\no : j = 2");

        // Assert
        Assert.Equal(["- x : int", "--", "+ run() : void", "# y : long"], model.Entities.Single(e => e.Id == "A").Body);
        Assert.Equal(["field"], model.Entities.Single(e => e.Id == "B").Body);
        Assert.Equal(["k = 1", "j = 2"], model.Entities.Single(e => e.Id == "o").Body);
    }

    /// <summary>
    ///     Validates the blanks of a body: a class loses those that its first line has, and an object loses all of them and
    ///     its empty lines.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Body_KeepsBlanksOfClasses()
    {
        // Act
        const string Body = "{\n  a\n    |_ b\n\n --\n\t\t\t|_ c\n}";
        var model = Parse($"class A {Body}\nobject o {Body}\nclass B {{\n\n  --\n}}\nclass C {{\n  \n  --\n}}\nclass D {{\n  /' x '/ a\n  --\n}}");

        // Assert
        Assert.Equal(["a", "  |_ b", "", "--", "\t|_ c"], model.Entities[0].Body);
        Assert.Equal(["a", "|_ b", "--", "|_ c"], model.Entities[1].Body);
        Assert.Equal(["", "  --"], model.Entities[2].Body);
        Assert.Equal(["", "--"], model.Entities[3].Body);

        // The blanks before a comment do not count
        Assert.Equal(["a", " --"], model.Entities[4].Body);
    }

    /// <summary>
    ///     Validates that a line of a class with blanks after its marks is a text and no line between two parts, as in
    ///     PlantUML, and that a line of an object is one.
    /// </summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData("--  ")]
    [InlineData("-- /' x '/")]
    public void PlantUmlClassParser_Body_SeparatorWithBlanksAtItsEnd_IsAText(string line)
    {
        // Act
        var model = Parse($"class A {{\na\n{line}\nb\n}}\nobject o {{\na\n{line}\nb\n}}");

        // Assert
        Assert.False(ClassBody.IsSeparator(model.Entities[0].Body[1]));
        Assert.Equal("--", model.Entities[0].Body[1].Trim());
        Assert.Equal(["a", "--", "b"], model.Entities[1].Body);
    }

    /// <summary>
    ///     Validates that a map reads its entries, and the links that leave them: an entry keeps its value whether its link
    ///     comes before or after it.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Map_ReadsEntriesAndTheirLinks()
    {
        // Act
        var model = Parse("object target\nmap M {\n  a => 1\n  +b => two words\n  c *--> target\n  d *-> target\n  a *-> target\n  d => 4\n}");

        // Assert
        var map = model.Entities.Single(e => e.Id == "M");
        Assert.Equal(ClassKind.Map, map.Kind);
        Assert.Equal([("a", "1"), ("+b", "two words"), ("c", null), ("d", "4")], map.Entries);
        Assert.Equal([("c", 2, 6), ("d", 1, 7), ("a", 1, 8)], model.Links.Select(l => (l.FromMember!, l.Length, l.Location.Line)));
        Assert.All(model.Links, l => Assert.Equal(("M", "target"), (l.From.Id, l.To.Id)));
    }

    /// <summary>
    ///     Validates qualified names: a dotted name creates its packages, a name in a package is relative to it (unless
    ///     it starts with a package at the top), a short name finds its entity, and <c>set namespaceSeparator none</c>
    ///     keeps dots in names.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_QualifiedNames_CreateAndResolvePackages()
    {
        // Act
        var model = Parse("class a.b.C\npackage p {\n  class x.Q\n  Q --> R\n}\npackage p.s {\n}\nC --> D");
        var flat = Parse("set namespaceSeparator none\nclass a.b.C");

        // Assert
        Assert.Equal(["a", "a.b", "p", "p.x", "p.s"], model.Packages.Select(p => p.Id));
        Assert.Equal(["a.b.C", "p.x.Q", "p.R", "D"], model.Entities.Select(e => e.Id));
        Assert.Equal(("C", "a.b"), (model.Entities[0].Display, model.Entities[0].Package!.Id));
        Assert.Equal([("p.x.Q", "p.R"), ("a.b.C", "D")], model.Links.Select(l => (l.From.Id, l.To.Id)));
        Assert.Equal(("a.b.C", 0), (flat.Entities.Single().Id, flat.Packages.Count));
    }

    /// <summary>
    ///     Validates the separators of names: any of PlantUML's, also in quoted names and changed in the middle; a name
    ///     that starts with the separator starts at the top; and without a separator a name is one class in the whole
    ///     diagram.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Separators_SplitNames()
    {
        // Act
        var quoted = Parse("A --> \"v1.0 server\"\nclass \"p.q\"");
        var changed = Parse("set separator ::\nclass a::B\npackage a {\nclass ::C\n}\nset namespaceSeparator \\\\\nclass a\\\\D\nset separator /\nclass a/E.F");
        var none = Parse("set separator none\npackage p {\nclass X\n}\npackage q {\nclass X\nclass p.X\n}");

        // Assert
        Assert.Equal(["A", "v1.0 server", "p.q"], quoted.Entities.Select(e => e.Id));
        Assert.Equal(["A", "0 server", "q"], quoted.Entities.Select(e => e.Display));
        Assert.Equal(["v1", "p"], quoted.Packages.Select(p => p.Id));
        Assert.Equal([("a::B", "a"), ("C", null), ("a\\\\D", "a"), ("a/E.F", "a")], changed.Entities.Select(e => (e.Id, e.Package?.Id)));
        Assert.Equal([("X", "p"), ("p.X", "q")], none.Entities.Select(e => (e.Display, e.Package?.Id)));
        Assert.Equal(none.Entities.Count + none.Packages.Count, none.Entities.Select(e => e.Id).Concat(none.Packages.Select(p => p.Id)).Distinct().Count());
    }

    /// <summary>
    ///     Validates which characters the name of a declared class may hold, also in a declaration with a body that would
    ///     read as a link, and that a pair of marks around the name is not a part of it.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="id">The expected id.</param>
    /// <param name="display">The expected shown name.</param>
    [Theory]
    [InlineData("class Ready?", "Ready?", "Ready?")]
    [InlineData("class Stop! {\nx\n}", "Stop!", "Stop!")]
    [InlineData("class Turn(left)", "Turn(left)", "Turn(left)")]
    [InlineData("class (Plain)", "Plain", "Plain")]
    [InlineData("class [Plain]", "Plain", "Plain")]
    [InlineData("class x--y {\nx\n}", "x--y", "x--y")]
    [InlineData("class \"\u00ABRoom\u00BB\"", "Room", "Room")]
    [InlineData("class class", "class", "class")]
    [InlineData("class extends", "extends", "extends")]
    [InlineData("class \"a \"\"b\"\" c\" as A", "A", "a \"\"b\"\" c")]
    [InlineData("class A as \"a \"\"b\"\" c\" <<s>>", "A", "a \"\"b\"\" c")]
    [InlineData("object Ready?", "Ready?", "Ready?")]
    [InlineData("map m.n {\na => 1\n}", "m.n", "m.n")]
    public void PlantUmlClassParser_DeclaredName_HoldsAnyCharacter(string declaration, string id, string display)
    {
        // Act
        var entity = Parse("class First\n" + declaration).Entities[1];

        // Assert
        Assert.Equal((id, display), (entity.Id, entity.Display));
    }

    /// <summary>
    ///     Validates that the generic parameters at the end of a shown name are the ones of the class, and that other
    ///     angle brackets stay in the name.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="display">The expected shown name.</param>
    /// <param name="generic">The expected generic parameters.</param>
    [Theory]
    [InlineData("class \"Shelf<T>\" as A", "Shelf", "T")]
    [InlineData("class A as \"Shelf<K, V<T>>\"", "Shelf", "K, V<T>")]
    [InlineData("class A<T>", "A", "T")]
    [InlineData("class \"a < b\" as A", "a < b", null)]
    [InlineData("class \"<b>a</b>\" as A", "<b>a</b>", null)]
    [InlineData("class \"a<>\" as A", "a<>", null)]
    public void PlantUmlClassParser_GenericInTheShownName_IsRead(string declaration, string display, string? generic)
    {
        // Act
        var entity = Parse(declaration).Entities.Single();

        // Assert
        Assert.Equal((display, generic), (entity.Display, entity.Generic));
    }

    /// <summary>
    ///     Validates the visibility before a declaration: each character, with and without white space after it, and that
    ///     a second declaration without one takes it away.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_VisibilityOfAClass_IsRead()
    {
        // Act
        var model = Parse("-class A {\n- x\n}\n# abstract class B\n~interface C\n+enum D\n{\nx\n}\n+class E\nclass E\nclass F");

        // Assert
        Assert.Equal(
            [MemberVisibility.Private, MemberVisibility.Protected, MemberVisibility.Package, MemberVisibility.Public, MemberVisibility.None, MemberVisibility.None],
            model.Entities.Select(e => e.Visibility));
        Assert.Equal((ClassKind.AbstractClass, "- x"), (model.Entities[1].Kind, model.Entities[0].Body.Single()));
    }

    /// <summary>
    ///     Validates the parents of a class: several, also in one quoted text, the kind of a new parent, and the dashed
    ///     line from a class to an interface.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="parents">The expected parents, each with its kind and style.</param>
    [Theory]
    [InlineData("class A extends B, C", "B Class Solid|C Class Solid")]
    [InlineData("class A extends B,C", "B Class Solid|C Class Solid")]
    [InlineData("class A extends \"B, C\" implements D", "B Class Solid|C Class Solid|D Interface Dashed")]
    [InlineData("interface A extends B", "B Interface Solid")]
    [InlineData("interface A implements B", "B Interface Solid")]
    [InlineData("class A extends p.B<T> {\nx\n}", "p.B Class Solid")]
    [InlineData("class A extends \"\u00ABB\u00BB, (C)\"", "B Class Solid|C Class Solid")]
    [InlineData("class extends extends implements", "implements Class Solid")]
    public void PlantUmlClassParser_Parents_AreLinked(string declaration, string parents)
    {
        // Act
        var model = Parse(declaration);

        // Assert
        Assert.Equal(parents, string.Join('|', model.Links.Select(l => $"{l.From.Id} {((ClassEntity)l.From).Kind} {l.Style}")));
        Assert.All(model.Links, l => Assert.Equal((LinkDecor.Extends, model.Entities[0]), (l.TailDecor, l.To)));
    }

    /// <summary>
    ///     Validates that stereotypes after a name replace the ones of the class or the package that has the name.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_LaterStereotypes_ReplaceTheOthers()
    {
        // Act
        var model = Parse("class p.A <<(X,red) old>>\npackage q {\n}\nclass \"b c\" <<old>>\nA <<new>> <<(Y,blue) two>>\nq <<tier>>\n\"b c\" <<three>>");

        // Assert
        Assert.Equal(["new", "(Y,blue) two"], model.Entities[0].Stereotypes);
        Assert.Null(model.Entities[0].SpotCharacter);
        Assert.Equal(["three"], model.Entities[1].Stereotypes);
        Assert.Equal(["tier"], model.Packages[1].Stereotypes);
        Assert.Empty(model.Links);
    }

    /// <summary>
    ///     Validates packages and namespaces: nested, with a title, stereotypes, a symbol that a stereotype alone
    ///     chooses, and a color.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Packages_ReadSymbolsStereotypesAndColors()
    {
        // Act
        var model = Parse("package \"Data Layer\" as data <<Node>> <<tier>> #EEEEEE {\n  namespace store {\n    class Row\n  }\n}\npackage empty\npackage folder <<Rectangle>> {\n}\npackage part <<Component>> {\n}");

        // Assert
        var data = model.Packages[0];
        Assert.Equal(("data", "Data Layer", (DescriptionSymbol?)null), (data.Id, data.Title, data.Symbol));
        Assert.Equal(["Node", "tier"], data.Stereotypes);
        Assert.Equal(new Rgba32(0xEE, 0xEE, 0xEE, 255), data.Colors!.Back);
        Assert.Equal(("data.store", data), (model.Packages[1].Id, model.Packages[1].Package));
        Assert.Equal("data.store.Row", model.Entities.Single().Id);
        var folder = model.Packages.Single(p => p.Id == "folder");
        Assert.Equal(DescriptionSymbol.Rectangle, folder.Symbol);
        Assert.Empty(folder.Stereotypes);
        Assert.Contains(model.Packages, p => p.Id == "empty");
        Assert.Equal(["Component"], model.Packages.Single(p => p.Id == "part").Stereotypes);
    }

    /// <summary>
    ///     Validates the forms of a frame in the shape of an element: its name, its title, and its stereotypes, with
    ///     tags and an address passed over.
    /// </summary>
    /// <param name="statement">The opening statement, without its brace.</param>
    /// <param name="id">The expected id.</param>
    /// <param name="title">The expected title.</param>
    /// <param name="stereotypes">The expected stereotypes, joined with commas.</param>
    [Theory]
    [InlineData("node N", "N", "N", "")]
    [InlineData("NODE N <<a>> <<b>> #red", "N", "N", "a,b")]
    [InlineData("node \"Long name\" as N <<a>>", "N", "Long name", "a")]
    [InlineData("node \"Long name\" <<a>> as N <<b>>", "N", "Long name", "a,b")]
    [InlineData("node Title <<a>> <<b>> as N $t <<c>> #red", "N", "Title", "a,b,c")]
    [InlineData("node N as \"Long name\"", "N", "Long name", "")]
    [InlineData("node Title as N", "N", "Title", "")]
    [InlineData("node \"Long name\"", "Long name", "Long name", "")]
    [InlineData("node [N]", "N", "N", "")]
    [InlineData("node :N:", "N", "N", "")]
    [InlineData("node as", "as", "as", "")]
    [InlineData("node N $t <<a>> $u [[http://a.b]] #red", "N", "N", "a")]
    [InlineData("node <<a>>", "<<a>>", "\u00ABa\u00BB", "")]
    [InlineData("node <<a>> <<b>>", "<<a>>", "\u00ABa\u00BB", "b")]
    [InlineData("node <<two words>>", "frame\n1", "", "two words")]
    [InlineData("node", "frame\n1", "", "")]
    [InlineData("node #red", "frame\n1", "", "")]
    public void PlantUmlClassParser_Frame_HasNameTitleAndStereotypes(string statement, string id, string title, string stereotypes)
    {
        // Act
        var model = Parse(statement + " {\nclass A\n}");

        // Assert
        var frame = model.Packages.Single();
        Assert.Equal((id, title, DescriptionSymbol.Node), (frame.Id, frame.Title, frame.Symbol));
        Assert.Equal(stereotypes, string.Join(',', frame.Stereotypes));
        Assert.Equal(statement.Contains("#red", StringComparison.Ordinal), frame.Colors is not null);
        Assert.Same(frame, model.Entities.Single().Package);
    }

    /// <summary>
    ///     Validates that a frame that is opened again takes the new symbol and the new color, also none, and keeps its
    ///     first title and, when no other are written, its stereotypes.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_FrameOpenedAgain_KeepsTitleAndStereotypes()
    {
        // Act
        var model = Parse("node \"First\" as N <<a>> #red {\nclass A\n}\ncloud \"Second\" as N {\nclass B\n}\nclass p.C\npackage \"Late\" as p {\n}\nnode q.r {\n}\npackage \"In time\" as q {\n}");

        // Assert
        var frame = model.Packages[0];
        Assert.Equal(("First", DescriptionSymbol.Cloud, (ElementColors?)null), (frame.Title, frame.Symbol, frame.Colors));
        Assert.Equal(["a"], frame.Stereotypes);
        Assert.Equal(["N.A", "N.B", "p.C"], model.Entities.Select(e => e.Id));
        Assert.Equal(["First", "p", "In time", "r"], model.Packages.Select(p => p.Title));
    }

    /// <summary>
    ///     Validates the title of a package whose name stands in marks: as in PlantUML, they are shown when the package opens
    ///     and closes in one line.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="title">The expected title.</param>
    [Theory]
    [InlineData("package \"[H]\" { }", "[H]")]
    [InlineData("package \"«c»\" {}", "«c»")]
    [InlineData("package \"(a) (b)\" #red { }", "(a) (b)")]
    [InlineData("package \"[H]\" {\n}", "H")]
    [InlineData("package \"[H]\" as Q { }", "[H]")]
    [InlineData("package H {\n}\npackage \"[H]\" { }", "H")]
    public void PlantUmlClassParser_NameOfAPackageInMarks_IsItsTitle(string statements, string title) =>
        Assert.Equal(title, Parse(statements + "\nclass A").Packages.Single().Title);

    /// <summary>
    ///     Validates the title of a package and a namespace in another one: as in PlantUML, a namespace that opens and closes
    ///     in one line shows its whole name, and such a package its name as it is written.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="titles">The expected titles, in the order of the packages.</param>
    [Theory]
    [InlineData("namespace A {\nnamespace R { }\n}", "A|A.R")]
    [InlineData("package A {\nnamespace B {\nnamespace R <<s>> #red {}\n}\n}", "A|B|A.B.R")]
    [InlineData("package A {\nnamespace R {\n}\n}", "A|R")]
    [InlineData("namespace A {\nnamespace R { }\n}\nclass A.R.K", "A|A.R")]
    [InlineData("set separator ::\npackage A {\nnamespace R { }\n}", "A|A::R")]
    [InlineData("package A {\npackage R { }\n}", "A|R")]
    [InlineData("package A {\npackage X.R { }\n}", "A|X|X.R")]
    [InlineData("package A {\npackage \"X.R\" { }\n}", "A|X|X.R")]
    [InlineData("package A {\npackage X.R {\n}\n}", "A|X|R")]
    public void PlantUmlClassParser_PackageInOneLine_ShowsMoreThanItsName(string statements, string titles) =>
        Assert.Equal(titles, string.Join('|', Parse(statements + "\nclass Z").Packages.Select(p => p.Title)));

    /// <summary>
    ///     Validates that a stereotype that names a symbol only changes the shape of a package that is there already, as in
    ///     PlantUML: the stereotypes that the package or the class had are still drawn.
    /// </summary>
    /// <param name="first">The statements that make the package.</param>
    /// <param name="again">The opener that names the symbol.</param>
    /// <param name="symbol">The name of the symbol.</param>
    [Theory]
    [InlineData("package p <<a>> {\nclass A\n}", "package p <<node>> {", nameof(DescriptionSymbol.Node))]
    [InlineData("namespace p <<a>> {\nclass A\n}", "namespace p <<database>> {", nameof(DescriptionSymbol.Database))]
    [InlineData("class p <<a>>", "package p <<Collections>> {", nameof(DescriptionSymbol.Collections))]
    public void PlantUmlClassParser_SymbolOfAPackage_KeepsTheStereotypes(string first, string again, string symbol)
    {
        // Act
        var package = Parse($"{first}\n{again}\nclass B\n}}").Packages.Single();

        // Assert
        Assert.Equal((symbol, "a"), (package.Symbol.ToString(), string.Join(',', package.Stereotypes)));
    }

    /// <summary>
    ///     Validates that a symbol is a label of a namespace that closes in its line, as in PlantUML, and the outline of any
    ///     other.
    /// </summary>
    /// <param name="statements">The statements that make the namespace.</param>
    /// <param name="symbol">The name of the symbol, or nothing.</param>
    /// <param name="labels">The labels.</param>
    [Theory]
    [InlineData("namespace p <<node>> { }", "", "node")]
    [InlineData("namespace p <<database>> #red {}", "", "database")]
    [InlineData("namespace p <<node>> {\nclass A\n}", nameof(DescriptionSymbol.Node), "")]
    [InlineData("package p <<node>> { }", nameof(DescriptionSymbol.Node), "")]
    public void PlantUmlClassParser_SymbolOfANamespaceInOneLine_IsALabel(string statements, string symbol, string labels)
    {
        // Act
        var package = Parse($"class Z\n{statements}").Packages.Single();

        // Assert
        Assert.Equal((symbol, labels), ($"{package.Symbol}", string.Join(',', package.Stereotypes)));
    }

    /// <summary>
    ///     Validates that a block with the name of a class makes this class the package, as in PlantUML: with its links,
    ///     its place, its text, and its stereotypes, and with the colors of the block, also none.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_BlockWithTheNameOfAClass_MakesItThePackage()
    {
        // Act
        var model = Parse("A --> B\nB --> C\npackage B {\nclass X\n}\nclass \"Shown\" as N <<s>> #red\nnode \"Other\" as N {\nclass Y\n}\nCar --> shop\nnamespace shop {\nclass Z\n}\npackage p {\ntogether {\nclass Q\nclass R\n}\n}\npackage p {\ncloud Q {\n}\n}");

        // Assert
        Assert.Equal(["A", "C", "B.X", "N.Y", "Car", "shop.Z", "p.R"], model.Entities.Select(e => e.Id));
        Assert.Equal(
            [("B", "B", null), ("N", "Shown", DescriptionSymbol.Node), ("shop", "shop", null), ("p", "p", null), ("p.Q", "Q", DescriptionSymbol.Cloud)],
            model.Packages.Select(p => (p.Id, p.Title, p.Symbol)));
        Assert.Equal(["s"], model.Packages[1].Stereotypes);
        Assert.Null(model.Packages[1].Colors);
        Assert.Equal([model.Packages[0], model.Packages[0], model.Packages[2]], new[] { model.Links[0].To, model.Links[1].From, model.Links[2].To });
        Assert.Same(model.Packages[3], model.Packages[4].Package);
        Assert.NotNull(model.Packages[4].Together);
        Assert.Same(model.Entities[^1].Together, model.Packages[4].Together);
    }

    /// <summary>
    ///     Validates where a name leads in a frame, as in PlantUML: a name of one part is an element of the frame, also
    ///     the name of the frame, unless exactly one other place has it.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="ids">The expected ids of the classes, joined with commas.</param>
    /// <param name="links">The expected ends of the links, joined with commas.</param>
    [Theory]
    [InlineData("node N {\nclass A\nA --> N\n}\nN --> B", "N.A,N.N,B", "N.A N.N,N B")]
    [InlineData("package F {\nclass F\n}", "F.F", "")]
    [InlineData("node F {\nnode F {\nclass X\n}\n}", "F.F.X", "")]
    [InlineData("class A\npackage p {\nclass B extends A\n}", "A,p.B,p.A", "p.A p.B")]
    [InlineData("class A\npackage p {\nclass B\nB --> A\n}", "A,p.B", "p.B A")]
    [InlineData("node \"a.b\" {\nclass X\n}\nb --> X", "a.b.X", "a.b a.b.X")]
    [InlineData("A --> Z\nnode O.N {\nclass q.C\nq.C --> A\n}\ntogether {\nclass r.D\nD --> C\n}\nC --> r.D\nD --> N", "A,Z,O.N.q.C,r.D", "A Z,O.N.q.C A,r.D O.N.q.C,O.N.q.C r.D,r.D O.N")]
    public void PlantUmlClassParser_NameInAFrame_IsFound(string body, string ids, string links)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(ids, string.Join(',', model.Entities.Select(e => e.Id)));
        Assert.Equal(links, string.Join(',', model.Links.Select(l => $"{l.From.Id} {l.To.Id}")));
    }

    /// <summary>
    ///     Validates that a <c>together</c> block belongs to what is made directly in it: not to what was there before,
    ///     not to the members of a package in it, and not to a package that only a qualified name makes.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Together_HoldsWhatIsMadeInIt()
    {
        // Act
        var model = Parse("class Before\ntogether {\nclass Before\nclass A\nA --> B\nnote \"n\" as N\npackage P {\nclass C\n}\nclass q.D\nTogether{\nclass E\n}\n}\nclass After\nclass together\ntogether --> After");

        // Assert
        var together = model.Entities.Concat<ClassNode>(model.Packages).Concat(model.Notes).ToDictionary(n => n.Id, n => n.Together);
        var block = together["A"];
        Assert.Equal(1, block!.Depth);
        Assert.All(["B", "N", "P", "q.D"], id => Assert.Same(block, together[id]));
        Assert.All(["Before", "P.C", "q", "After", "together"], id => Assert.Null(together[id]));
        Assert.Same(block, together["E"]!.Parent);
    }

    /// <summary>
    ///     Validates that a link finds a frame in another frame by its short name when no other element has it.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Link_FindsAFrameByItsShortName()
    {
        // Act
        var model = Parse("node N {\nfolder In {\n}\nfolder Two {\n}\n}\nnode M {\nfolder Two {\n}\n}\nIn --> Two");

        // Assert
        Assert.Equal(("N.In", "Two"), (model.Links.Single().From.Id, model.Links.Single().To.Id));
        Assert.Equal(["Two"], model.Entities.Select(e => e.Id));
    }

    /// <summary>
    ///     Validates relationships: the decorations at both ends, the style, the length and the direction hint, the
    ///     end labels and the label with its direction mark, the color, and <c>extends</c> and <c>implements</c>.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Links_ReadDecorationsStylesAndLabels()
    {
        // Act
        var model = Parse("A \"1\" *-- \"many\" B : holds >\nC .up.|> D\nE -[#red,bold]-> F\nG -[hidden]- H\nI ---o J\nclass K extends L implements M, N");

        // Assert
        var links = model.Links;
        Assert.Equal((LinkDecor.Composition, LinkDecor.None, "1", "many", "holds", LinkLabelArrow.Forward), (links[0].TailDecor, links[0].HeadDecor, links[0].TailLabel, links[0].HeadLabel, links[0].Label, links[0].LabelArrow));
        Assert.Equal((LinkDecor.Extends, LinkStyle.Dashed, LinkDirection.Up), (links[1].HeadDecor, links[1].Style, links[1].Direction));
        Assert.Equal((LinkStyle.Bold, new Rgba32(0xFF, 0, 0, 255)), (links[2].Style, links[2].Color));
        Assert.Equal(LinkStyle.Hidden, links[3].Style);
        Assert.Equal((3, LinkDecor.Aggregation), (links[4].Length, links[4].HeadDecor));
        Assert.Equal([("L", "K", LinkStyle.Solid), ("M", "K", LinkStyle.Dashed), ("N", "K", LinkStyle.Dashed)], links.Skip(5).Select(l => (l.From.Id, l.To.Id, l.Style)));
        Assert.All(links.Skip(5), l => Assert.Equal(LinkDecor.Extends, l.TailDecor));
    }

    /// <summary>
    ///     Validates that the stereotypes of a later declaration replace those of an earlier one with their spot, that a
    ///     declaration without any keeps them, and that a package takes its outline from a stereotype that stands alone.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_SecondDeclaration_ReplacesTheStereotypes()
    {
        // Act
        var model = Parse(
            "class A <<(C,red) a>>\nclass A <<b>>\nclass B <<(C,red) a>>\nclass B\n"
            + "package p <<node>> {\n}\npackage p <<x>> {\n}\npackage q <<node>> <<x>> {\n}\npackage r <<x>> {\n}\npackage r {\n}");

        // Assert
        Assert.Equal(["b"], model.Entities[0].Stereotypes);
        Assert.Null(model.Entities[0].SpotCharacter);
        Assert.Equal([" a"], model.Entities[1].Stereotypes);
        Assert.Equal('C', model.Entities[1].SpotCharacter);
        Assert.Equal(
            [("p", DescriptionSymbol.Node, "x"), ("q", (DescriptionSymbol?)null, "node x"), ("r", null, "x")],
            model.Packages.Select(p => (p.Id, p.Symbol, string.Join(' ', p.Stereotypes))));
    }

    /// <summary>
    ///     Validates that a link keeps its crow's foot, its sign in the middle, and its <c>norank</c>.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Links_KeepMiddleAndNoRank()
    {
        // Act
        var model = Parse("A -0- B\nA -(0--> C\nA -[#red,norank]0)-|{ D\nA -left(0)- E");

        // Assert
        Assert.Equal([LinkMiddle.Circle, LinkMiddle.CircleLeft, LinkMiddle.CircleRight, LinkMiddle.CircleBoth], model.Links.Select(l => l.Middle));
        Assert.Equal([false, false, true, false], model.Links.Select(l => l.NoRank));
        Assert.Equal(LinkDecor.LineCrowfoot, model.Links[2].HeadDecor);
    }

    /// <summary>
    ///     Validates that a link keeps the qualifiers of its two ends, also those that are written as a pseudo-state of a
    ///     state diagram.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Links_KeepQualifiers()
    {
        // Act
        var model = Parse("A [customer id] \"1\" --> \"*\" [k] B\nA [H] -- C\nA --> [*] D");

        // Assert
        Assert.Equal([("customer id", "k"), ("H", null), (null, "*")], model.Links.Select(l => (l.TailQualifier, l.HeadQualifier)));
        Assert.Equal(("1", "*"), (model.Links[0].TailLabel, model.Links[0].HeadLabel));
        Assert.Equal(["A", "B", "C", "D"], model.Entities.Select(e => e.Id));
    }

    /// <summary>
    ///     Validates that a link with a part that is not drawn is refused at the statement: a circle at its end.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A \"1\" *-() B", 2, "the circle '() B' at the end of a link is not drawn")]
    public void PlantUmlClassParser_Links_RefuseWhatIsNotDrawn(string statement, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(statement));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates the reasons for links that PlantUML reads as something else without a word: it loses the link after a
    ///     stereotype, and the color that is none, and takes the last letter of a role for the class.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A <<s>> --> B <<t>>", "the link after the stereotype of 'A' would be lost")]
    [InlineData("A <<s>> B <<t>>", "'A <<s>> B <<t>>' is not a class diagram statement")]
    [InlineData("A --/Foo", "the role '/Foo' has no class after it")]
    [InlineData("A \"1\" --> /Foo : x", "the role '/Foo' has no class after it")]
    [InlineData("A -[#nocolor]-> B", "'#nocolor' is not a color")]
    [InlineData("A -[thickness=999]-> B", "the thickness of a link is a number from 0 to 100")]
    public void PlantUmlClassParser_Links_WrongInPlantUml_HaveAClearReason(string statement, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse($"class A\n{statement}"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3, reason), (ex.Code, ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a class whose name is a keyword of a declaration, in any case, is the first end of a link with
    ///     quoted cardinalities, and that the diagram is a class diagram without another declaration.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    [Theory]
    [InlineData("class")]
    [InlineData("abstract")]
    [InlineData("static")]
    [InlineData("interface")]
    [InlineData("enum")]
    [InlineData("annotation")]
    [InlineData("entity")]
    [InlineData("exception")]
    [InlineData("struct")]
    [InlineData("protocol")]
    [InlineData("metaclass")]
    [InlineData("stereotype")]
    [InlineData("record")]
    [InlineData("dataclass")]
    [InlineData("circle")]
    [InlineData("diamond")]
    [InlineData("object")]
    [InlineData("map")]
    [InlineData("json")]
    [InlineData("package")]
    [InlineData("namespace")]
    [InlineData("together")]
    [InlineData("note")]
    [InlineData("state")]
    [InlineData("actor")]
    [InlineData("usecase")]
    [InlineData("component")]
    [InlineData("node")]
    [InlineData("rectangle")]
    [InlineData("database")]
    [InlineData("participant")]
    public void PlantUmlClassParser_KeywordAsName_IsTheEndOfALink(string keyword)
    {
        foreach (var name in new[] { keyword, char.ToUpperInvariant(keyword[0]) + keyword[1..], keyword.ToUpperInvariant() })
        {
            // Act
            var source = Preprocessor.Run($"@startuml\n{name} \"1\" *-- \"0..*\" Point\n@enduml\n", PlantUmlLimits.Default, CancellationToken.None);
            var detected = DiagramDetector.Detect(source, CancellationToken.None);
            var model = (ClassModel)ClassParser.Parse(source, detected, PlantUmlLimits.Default, CancellationToken.None);

            // Assert
            Assert.Equal("class", detected.DiagramType);
            Assert.Equal([(name, ClassKind.Class), ("Point", ClassKind.Class)], model.Entities.Select(e => (e.Id, e.Kind)));
            var link = Assert.Single(model.Links);
            Assert.Equal((name, "1", "0..*", "Point", LinkDecor.Composition), (link.From.Id, link.TailLabel, link.HeadLabel, link.To.Id, link.TailDecor));
        }
    }

    /// <summary>
    ///     Validates that a quoted name at the end of a link is the element of that name, or a new class.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_QuotedEnds_FindOrCreateTheClass()
    {
        // Act
        var model = Parse("class \"A b\"\n\"A b\" --> \"C d\"\n\"C d\" \"1\" o-- \"2\" \"A b\" : x\nclass \"a--b\" as E");

        // Assert
        Assert.Equal(["A b", "C d", "E"], model.Entities.Select(e => e.Id));
        Assert.Equal([("A b", null, null, "C d"), ("C d", "1", "2", "A b")], model.Links.Select(l => (l.From.Id, l.TailLabel, l.HeadLabel, l.To.Id)));
        Assert.Equal("a--b", model.Entities[2].Display);
    }

    /// <summary>
    ///     Validates that a colon at the end of a label does not make an actor of it: the quoted name before the label
    ///     is the second end.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_LabelEndsWithColon_IsALabel()
    {
        // Act
        var model = Parse("class A\nA --> \"Shop b\" : Order:\nA \"1\" --> \"Shop b\" : Order:");

        // Assert
        Assert.Equal(["A", "Shop b"], model.Entities.Select(e => e.Id));
        Assert.Equal([("Shop b", null, "Order:"), ("Shop b", "1", "Order:")], model.Links.Select(l => (l.To.Id, l.TailLabel, l.Label)));
    }

    /// <summary>
    ///     Validates that the opening brace of a class or a package may stand alone on the next line, also after a
    ///     comment.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_BraceOnTheNextLine_OpensTheBody()
    {
        // Act
        var model = Parse("package P\n{\nabstract class A <<s>> #pink\n{\nx\n--\ny()\n}\n}\ninterface B extends P.A\n' a comment\n{\nz\n}\nenum C");

        // Assert
        Assert.Equal([("P.A", 3), ("B", 1), ("C", 0)], model.Entities.Select(e => (e.Id, e.Body.Count)));
        Assert.Equal("P", Assert.Single(model.Packages).Id);
        Assert.Null(model.Entities[1].Package);
    }

    /// <summary>
    ///     Validates that a declaration refuses a name that is used by what it cannot join: an object without a body and a
    ///     map refuse every name that is used anywhere, a class refuses the name of an object or a map, and an object with
    ///     a body refuses a map. Nothing is lost by drawing two declarations as one element.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("object user {\nid = 1\n}\npackage old {\nobject user\n}", 6, "'user' is already an element")]
    [InlineData("package v1 {\nmap Config {\na => 1\n}\n}\npackage v2 {\nmap Config {\nb => 2\n}\n}", 8, "'Config' is already an element")]
    [InlineData("object a\nobject a", 3, "'a' is already an element")]
    [InlineData("object a\npackage p {\nobject a {}\n}", 4, "'a' is already an element")]
    [InlineData("a --> b\nobject b", 3, "'b' is already an element")]
    [InlineData("a --> b\nmap b {\nk => v\n}", 3, "'b' is already an element")]
    [InlineData("object p\npackage q {\n}\nobject q", 5, "'q' is already a package")]
    [InlineData("object a\nclass a", 3, "'a' is already an element")]
    [InlineData("map a {\nk => v\n}\nclass a {\n+x\n}", 5, "'a' is already an element")]
    [InlineData("map a {\nk => v\n}\nobject a {\nx = 1\n}", 5, "'a' is already an element")]
    public void PlantUmlClassParser_NameOfAnotherElement_IsRefused(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that an object with a body adds its fields to the element that has its name, wherever that is, and
    ///     leaves it the kind, the shown name, and the place it has.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_ObjectWithABody_JoinsTheElementOfItsName()
    {
        // Act
        var model = Parse("class A {\n+x\n}\nobject \"Other\" as A {\n\n  y = 1\n}\npackage p {\nobject A {\nz = 2\n}\nobject o {\n}\n}\nobject o {\nk = 1\n}");

        // Assert
        Assert.Equal([("A", ClassKind.Class, "A", null), ("p.o", ClassKind.Object, "o", "p")], model.Entities.Select(e => (e.Id, e.Kind, e.Display, e.Package?.Id)));
        Assert.Equal(["+x", "y = 1", "z = 2"], model.Entities[0].Body);
        Assert.Equal(["k = 1"], model.Entities[1].Body);
    }

    /// <summary>
    ///     Validates the shown name of an element that is already there: only a class with a body gives it a new one.
    /// </summary>
    /// <param name="body">The diagram body, which declares <c>Bob</c>.</param>
    /// <param name="display">The expected shown name.</param>
    [Theory]
    [InlineData("Alice --> Bob\nclass \"Bob the builder\" as Bob", "Bob")]
    [InlineData("Alice --> Bob\nabstract class Bob as \"Bob the builder\"", "Bob")]
    [InlineData("Alice --> Bob\nclass \"Bob the builder\" as Bob {}", "Bob")]
    [InlineData("Alice --> Bob\nclass \"Bob the builder\" as Bob {\n+fix()\n}", "Bob the builder")]
    [InlineData("Alice --> Bob\nclass \"Bob the builder\" as Bob\n{\n+fix()\n}", "Bob the builder")]
    [InlineData("class \"Bob the builder\" as Bob\nclass Bob {\n+fix()\n}", "Bob the builder")]
    [InlineData("class \"Bob the builder\" as Bob\nclass Bob", "Bob the builder")]
    public void PlantUmlClassParser_ShownNameOfAKnownClass_IsPlantUmls(string body, string display)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(display, model.Entities.Single(e => e.Id == "Bob").Display);
    }

    /// <summary>
    ///     Validates that a package keeps the title of the statement that made it, also when that was only a name.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_TitleOfAKnownPackage_Stays()
    {
        // Act
        var model = Parse("Alice --> p.Bob\npackage \"Title\" as p {\nclass C\n}\npackage \"One\" as q {\n}\nnamespace \"Two\" as q {\n}");

        // Assert
        Assert.Equal([("p", "p"), ("q", "One")], model.Packages.Select(p => (p.Id, p.Title)));
    }

    /// <summary>
    ///     Validates that a package that only a dotted name made takes the first title it gets, until a class is made.
    /// </summary>
    /// <param name="before">The statements before the package.</param>
    /// <param name="title">The expected title.</param>
    [Theory]
    [InlineData("object p.Bob", "Title")]
    [InlineData("map p.Bob {\na => b\n}", "Title")]
    [InlineData("class A\nnote \"n\" as p.N", "Title")]
    [InlineData("package p.q {\n}", "Title")]
    [InlineData("object p.Bob\nclass A", "p")]
    [InlineData("class p.Bob", "p")]
    public void PlantUmlClassParser_TitleOfAPackageThatANameMade_IsTheFirst(string before, string title)
    {
        // Act
        var model = Parse($"{before}\npackage \"Title\" as p {{\nclass C\n}}\npackage \"Other\" as p {{\n}}");

        // Assert
        Assert.Equal(title, model.Packages.Single(p => p.Id == "p").Title);
    }

    /// <summary>
    ///     Validates that a reason names an element as it is written, also when its id holds more: <c>a.b</c> is a name of
    ///     one part before the separator changes, and another place after it.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the error.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("note \"x\" as a.b\nnote \"y\" as a.b", 3, "the name 'a.b' is already used")]
    [InlineData("set separator none\nclass a.b\nset separator .\npackage a {\nnote \"x\" as b\nnote \"y\" as b\n}", 7, "the name 'b' is already used")]
    [InlineData("set separator none\nclass a.b\nset separator .\npackage a {\nclass b\nclass b.c\n}", 7, "the name 'b' is already used by an element; a package cannot have it")]
    public void PlantUmlClassParser_ElementInAReason_IsNamedAsWritten(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
        Assert.DoesNotContain('\n', ex.Hint!);
    }

    /// <summary>
    ///     Validates circles and diamonds: both ways to write them, with a display, a stereotype, and colors; links find
    ///     them by their name, and a color before the name has no effect (as in PlantUML).
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_CirclesAndDiamonds_AreRead()
    {
        // Act
        var model = Parse(
            "circle A\n() \"two words\" as B <<s>> #red\n() #pink C\nCircle \"x\" as D #back:red;line:blue\ndiamond E\n<> F\n<>G\n" +
            "class H\nH --> A\nB -- E\nF .. G\nA : no member");

        // Assert
        Assert.Equal(
            [("A", ClassKind.Circle), ("B", ClassKind.Circle), ("C", ClassKind.Circle), ("D", ClassKind.Circle), ("E", ClassKind.Diamond), ("F", ClassKind.Diamond), ("G", ClassKind.Diamond), ("H", ClassKind.Class)],
            model.Entities.Select(e => (e.Id, e.Kind)));
        var red = new Rgba32(255, 0, 0, 255);
        Assert.Equal(("two words", "s", red), (model.Entities[1].Display, model.Entities[1].Stereotypes.Single(), model.Entities[1].Colors!.Back!.Value));
        Assert.Null(model.Entities[2].Colors);
        Assert.Equal(("x", red, new Rgba32(0, 0, 255, 255)), (model.Entities[3].Display, model.Entities[3].Colors!.Back!.Value, model.Entities[3].Colors!.Line!.Value));
        Assert.Equal([("H", "A"), ("B", "E"), ("F", "G")], model.Links.Select(l => (l.From.Id, l.To.Id)));
    }

    /// <summary>
    ///     Validates a note in braces, which ends at the first closing brace, and that a note without <c>of</c> goes to
    ///     the element that the statements before it made last, also when a link did.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_NoteInBraces_EndsAtTheFirstBrace()
    {
        // Act
        var model = Parse("A --> B\nnote right {\nif (x) {\ny\n}\nB --> A\nnote left of A #aqua {\nz\n}");

        // Assert
        Assert.Equal([("if (x) {\ny", "B"), ("z", "A")], model.Notes.Select(n => (n.Text, n.Target!.Id)));
        Assert.NotNull(model.Notes[1].Colors);
        Assert.Equal(2, model.Links.Count);
    }

    /// <summary>
    ///     Validates notes: on a side of a named entity, of the last declared entity, on the last link, and floating
    ///     with an alias that links connect.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Notes_AttachToEntitiesLinksOrFloat()
    {
        // Act
        var model = Parse("class A\nnote left : last\nclass B\nnote top of A : named\nA --> B\nnote on link : on it\nnote \"free\" as N\nN .. B\nnote as M #yellow\n  block\nend note");

        // Assert
        var notes = model.Notes;
        Assert.Equal(("last", "A", NotePosition.Left), (notes[0].Text, notes[0].Target!.Id, notes[0].Position));
        Assert.Equal(("named", "A", NotePosition.Top), (notes[1].Text, notes[1].Target!.Id, notes[1].Position));
        Assert.Same(model.Links[0], notes[2].OnLink);
        Assert.Equal(("N", true), (notes[3].Id, notes[3].IsFloating));
        Assert.Same(notes[3], model.Links[1].From);
        Assert.Equal(("M", "block"), (notes[4].Id, notes[4].Text));
        Assert.NotNull(notes[4].Colors);
    }

    /// <summary>
    ///     Validates that the ids the parser makes up for notes without an alias never take the id of an entity or of
    ///     a floating note, whatever names the diagram uses, so the diagram lowers and draws.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_Notes_GeneratedIdsNeverCollide()
    {
        // Arrange
        var model = Parse("class \"note#1\"\nclass B\nnote left of B : hello\nnote \"x\" as \"note#2\"\nnote right of B : again");

        // Act
        var diagram = model.Lower(Context());
        var scene = model.Layout(Context());

        // Assert
        var ids = diagram.Entities.Select(e => e.Id).Concat(diagram.Notes.Select(n => n.Id)).ToList();
        Assert.Equal(5, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(scene.Items, i => i.Id == "note#1");
    }

    /// <summary>
    ///     Validates hide and show: the rules are kept in order with their gender and the empty flag.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_HideShow_ReadsRules()
    {
        // Act
        var model = Parse("hide empty members\nshow fields\nhide interface methods\nhide <<tag>> circle\nclass Foo\nhide Foo stereotype");

        // Assert
        Assert.Equal(
            [
                new ClassHideRule(false, null, true, SvekPortion.Members), new ClassHideRule(true, null, false, SvekPortion.Fields),
                new ClassHideRule(false, "interface", false, SvekPortion.Methods), new ClassHideRule(false, "<<tag>>", false, SvekPortion.Circle),
                new ClassHideRule(false, "Foo", false, SvekPortion.Stereotype) { Element = Assert.Single(model.Entities) },
            ],
            model.Rules);
    }

    /// <summary>
    ///     Validates the common statements: the direction, the scale, the layout skin parameters, and the page
    ///     texts; an unknown skin parameter changes nothing.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_CommonStatements_AreRead()
    {
        // Act
        var model = Parse("left to right direction\nscale 2\nskinparam nodesep 50\nskinparam ranksep 70\nskinparam classBackgroundColor #FFEEDD\nskinparam wobble 4\ntitle T\nclass A");

        // Assert
        Assert.Equal((SvekRankDir.LeftToRight, 2.0, 50.0, 70.0), (model.RankDir, model.Scale!.Factor!.Value, model.NodeSep!.Value, model.RankSep!.Value));
        Assert.Equal(new Rgba32(0xFF, 0xEE, 0xDD, 255), model.Theme[SkinElement.Class].Fill);
        Assert.Equal("T", model.Title);
    }

    /// <summary>
    ///     Validates that a statement that is not drawn is refused at its line.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("skin Rose", 3, "'skin Rose' is not drawn")]
    [InlineData("A -[#red]-() B", 3, "the circle '() B' at the end of a link is not drawn")]
    [InlineData("-package V {\n}", 3, "the visibility of a package is not drawn")]
    public void PlantUmlClassParser_UnsupportedStatement_IsRefused(string statement, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("class A\n" + statement));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates the colors of notes that PlantUML draws: the background alone of a note at an entity, and also the
    ///     line of a note on a link.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_NoteColors_AreTheOnesPlantUmlDraws()
    {
        // Act
        var model = Parse("A --> B\nnote on link #red;line:blue;text:green;line.dashed : l\nnote right of A #red;line:blue;text:green : e");

        // Assert
        var (red, blue) = (new Rgba32(255, 0, 0, 255), new Rgba32(0, 0, 255, 255));
        Assert.Equal([new(red, blue, null, null, null), new(red, null, null, null, null)], model.Notes.Select(n => n.Colors));
    }

    /// <summary>
    ///     Validates that a later declaration replaces the colors of an earlier one, also with none, and that a member
    ///     line, a link, a namespace and an empty package do not.
    /// </summary>
    [Fact]
    public void PlantUmlClassParser_SecondDeclaration_ReplacesTheColors()
    {
        // Act
        var model = Parse("class A #red\nclass B #red;line:blue\nclass C #red\npackage p #red {\n}\nclass A\nclass B ##[dashed]blue\nC : x\nC --> A\npackage p {\n}"
            + "\nnamespace n #red {\n}\nnamespace n {\n}\npackage e #red {}\npackage e {}\npackage m #red;line:blue {\n}\nnamespace m #blue {\n}");

        // Assert
        var colors = model.Entities.ToDictionary(e => e.Id, e => e.Colors);
        Assert.Null(colors["A"]);
        Assert.Equal(new ElementColors(null, new Rgba32(0, 0, 255, 255), null, null, LinePattern.Dashed), colors["B"]);
        Assert.Equal(new Rgba32(255, 0, 0, 255), colors["C"]!.Back);
        var (red, blue) = (new Rgba32(255, 0, 0, 255), new Rgba32(0, 0, 255, 255));
        Assert.Equal([null, (red, null), (red, null), (blue, blue)], model.Packages.Select(p => p.Colors is { } c ? (c.Back, c.Line) : ((Rgba32?, Rgba32?)?)null));
    }

    /// <summary>
    ///     Validates that malformed statements fail with a located syntax error and a hint.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the error (1 is the first body line).</param>
    /// <param name="hint">A fragment of the hint.</param>
    [Theory]
    [InlineData("class A {\n+ x", 1, "}")]
    [InlineData("package P {\nclass A", 1, "}")]
    [InlineData("together {\nclass A", 1, "}")]
    [InlineData("together N {\nclass A\n}", 1, "class")]
    [InlineData("node N {\nclass A", 1, "}")]
    [InlineData("node \"\" {\n}", 1, "name")]
    [InlineData("node N as {\n}", 1, "name")]
    [InlineData("node \"Long name\" $t as N {\n}", 1, "{")]
    [InlineData("node N ##red {\n}", 1, "{")]
    [InlineData("node N #pink##red {\n}", 1, "{")]
    [InlineData("node N [[http://a.b]] <<s>> {\n}", 1, "{")]
    [InlineData("node N", 1, "allowmixing")]
    [InlineData("node{\n}", 1, "allowmixing")]
    [InlineData("actor N {\n}", 1, "allowmixing")]
    [InlineData("namespace N $t {\n}", 1, "{")]
    [InlineData("class A\n}", 2, "package")]
    [InlineData("class A\nactor B", 2, "allowmixing")]
    [InlineData("class A\nA --> (B)", 2, "allowmixing")]
    [InlineData("class A #pinkish", 1, "color")]
    [InlineData("class A\nwhat is this", 2, "class")]
    [InlineData("class A\nnote on link : x", 2, "link")]
    [InlineData("class A <T> extends", 1, "extends")]
    [InlineData("class A xyz", 1, "member")]
    [InlineData("map M {\nnot an entry\n}", 2, "key => value")]
    [InlineData("package A\nclass A", 2, "name")]
    [InlineData("class A\ncircle A", 2, "name")]
    [InlineData("circle A\nclass A", 2, "name")]
    [InlineData("() A\n() A", 2, "name")]
    [InlineData("A --> D\n<> D", 2, "name")]
    [InlineData("diamond D\ninterface D", 2, "name")]
    [InlineData("circle A {\nx\n}", 1, "no body")]
    [InlineData("diamond D {}", 1, "no body")]
    [InlineData("() \"x\" as A : y", 1, "no body")]
    [InlineData("<> \"x\" as D", 1, "<> D")]
    [InlineData("<> D #pink", 1, "no body")]
    [InlineData("class A\n\n{\nx\n}", 3, "class")]
    [InlineData("object A\n{\nx\n}", 2, "class")]
    [InlineData("namespace A\n{\n}", 2, "class")]
    [InlineData("class A\n{\nx", 1, "}")]
    [InlineData("package A\n{\nclass B", 1, "}")]
    [InlineData("class A\nnote right {\nx", 2, "}")]
    [InlineData("package A {\nclass B\n}\nnote \"n\" as A", 4, "give the note another name")]
    [InlineData("class p.B\nnote \"n\" as p", 2, "give the note another name")]
    [InlineData("package p {\nnote \"n\" as q\nnote \"n\" as q\n}", 3, "give the note another name")]
    [InlineData("note \"n\" as A\npackage A {\nclass B\n}", 2, "give the package another name")]
    [InlineData("note \"n\" as p.A\npackage p {\nclass A\n}", 3, "give the element or the note another name")]
    [InlineData("class a.", 1, "set separator none")]
    [InlineData("A --> \"b..c\"", 1, "set separator none")]
    [InlineData("set separator ab", 1, "set separator ::")]
    [InlineData("A <<x>>", 1, "declare the class before")]
    [InlineData("class A extends", 1, "class B extends A")]
    [InlineData("class A implements \" , \"", 1, "class B implements A")]
    [InlineData("class A\nclass A.B", 2, "give the package another name")]
    public void PlantUmlClassParser_MalformedStatements_AreLocatedErrors(string body, int line, string hint)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("class First\n" + body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(line + 2, ex.Line);
        Assert.Contains(hint, ex.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates the structural limits: elements and notes, links, label lengths, and package nesting (implicit
    ///     packages included) fail closed at the line that crosses them.
    /// </summary>
    /// <param name="limit">The limit.</param>
    /// <param name="value">Its value.</param>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line that crosses it.</param>
    [Theory]
    [InlineData("MaxNodes", 2, "class A\nclass B\nnote \"n\" as N", 3)]
    [InlineData("MaxNodes", 2, "A --> B\nB --> C", 2)]
    [InlineData("MaxNodes", 2, "circle A\n() B\n<> C", 3)]
    [InlineData("MaxEdges", 1, "A --> B\nB --> C", 2)]
    [InlineData("MaxLabelLength", 5, "class A {\nlonger member\n}", 2)]
    [InlineData("MaxLabelLength", 5, "A --> B : long label", 1)]
    [InlineData("MaxLabelLength", 5, "A [k] --> [longer] B", 1)]
    [InlineData("MaxNestingDepth", 2, "class a.b.c.D", 1)]
    [InlineData("MaxNestingDepth", 1, "package p {\npackage q {\n}\n}", 2)]
    [InlineData("MaxNestingDepth", 2, "class A\nA --> b.c.d.e.F", 2)]
    [InlineData("MaxNestingDepth", 2, "set separator none\npackage p {\npackage q {\n}\n}\npackage q {\npackage r {\n}\n}", 7)]
    [InlineData("MaxLabelLength", 5, "class A\nA --> longer", 2)]
    [InlineData("MaxLabelLength", 5, "class A\nA <<longer>>", 2)]
    [InlineData("MaxNestingDepth", 2, "together {\ntogether {\ntogether {\n}\n}\n}", 3)]
    [InlineData("MaxNestingDepth", 2, "together {\nnode N {\n}\n}\nnode N {\ntogether {\n}\n}", 6)]
    [InlineData("MaxNestingDepth", 2, "together {\nnode N {\nnode M {\n}\n}\n}", 3)]
    [InlineData("MaxNodes", 2, "package p {\n}\nnode q {\n}\npackage r {\nclass A\n}", 3)]
    [InlineData("MaxLabelLength", 5, "node \"Long name\" as N {\n}", 1)]
    [InlineData("MaxLabelLength", 5, "node N <<long name>> {\n}", 1)]
    public void PlantUmlClassParser_Limits_FailClosedAtTheLine(string limit, int value, string body, int line)
    {
        // Arrange
        var limits = limit switch
        {
            "MaxNodes" => new PlantUmlLimits { MaxNodes = value },
            "MaxEdges" => new PlantUmlLimits { MaxEdges = value },
            "MaxLabelLength" => new PlantUmlLimits { MaxLabelLength = value },
            _ => new PlantUmlLimits { MaxNestingDepth = value },
        };

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body, limits));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(line + 1, ex.Line);
        Assert.DoesNotContain("PlantUmlLimits", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates the parts of a json statement: the name, the title, the stereotype, the color, and the value in
    ///     the statement or in a block.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="display">The expected title.</param>
    /// <param name="last">The last single value.</param>
    [Theory]
    [InlineData("json J 12", "J", "12")]
    [InlineData("json J \"a {\"", "J", "a {")]
    [InlineData("JSON J [[1, 2], [3]]", "J", "3")]
    [InlineData("json \"The title\" as J <<x>> #red {\"k\": true}", "The title", "true")]
    [InlineData("json J as \"The title\" <<x>> {\n\"k\": {\n\"l\": \"}\"\n}\n}", "The title", "}")]
    [InlineData("json J {\n[\nnull\n]\n}\nA --> J", "J", "null")]
    [InlineData("json J 1\npackage p {\njson J 2\n}", "J", "1")]
    public void PlantUmlClassParser_Json_IsRead(string statement, string display, string last)
    {
        // Act
        var model = Parse(statement + "\nclass Last");

        // Assert
        var entity = model.Entities.Single(e => e.Id == "J");
        Assert.Equal((ClassKind.Json, display), (entity.Kind, entity.Display));
        Assert.Equal(statement.Contains("<<x>>", StringComparison.Ordinal) ? 1 : 0, entity.Stereotypes.Count);
        Assert.Equal(last, Last(entity.Json!));
        Assert.Contains(model.Entities, e => e.Id == "Last");

        static string Last(JsonValue value) => value switch
        {
            JsonObject o => Last(o.Members[^1].Value),
            JsonArray a => Last(a.Items[^1]),
            _ => ((JsonScalar)value).Text,
        };
    }

    /// <summary>
    ///     Validates that a json table has a name that nothing before it used, not even a link, and has no members, as in
    ///     PlantUML, and that an error in its value has its place in the text.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the error.</param>
    /// <param name="column">The column of the error.</param>
    /// <param name="message">The message.</param>
    [Theory]
    [InlineData("class J\njson J 1", 3, 1, "'J' is already an element")]
    [InlineData("json J 1\njson J 2", 3, 1, "'J' is already an element")]
    [InlineData("json J 1\nobject J", 3, 1, "'J' is already an element")]
    [InlineData("J : x\njson J 1", 3, 1, "'J' is already an element")]
    [InlineData("class A\nA --> J\njson J {\n\"a\": 1\n}", 4, 1, "'J' is already an element")]
    [InlineData("class A extends J\njson J 1", 3, 1, "'J' is already an element")]
    [InlineData("package J {\nclass A\n}\njson J 1", 5, 1, "'J' is already a package")]
    [InlineData("package p {\njson J {\n\"a\": 1\n}\n}\njson J {\n\"b\": 2\n}", 7, 1, "'J' is already an element")]
    [InlineData("json J 1\nJ : x", 3, 1, "'J' is not a class, so it has no members")]
    [InlineData("class A\njson J", 3, 7, "a value is missing at the end")]
    [InlineData("class A\njson J <<x>> [1, 2,]", 3, 20, "a value is missing before ']'")]
    [InlineData("class A\njson J {\n  \"a\": {\n    \"b\": x\n  }\n}", 5, 10, "a value is missing before 'x'")]
    [InlineData("class A\njson J {\n\"a\": 1\nclass B", 5, 1, "',' or '}' is missing before 'class B'")]
    [InlineData("class A\njson J {\n\"a\": [", 3, 1, "the json block is not closed")]
    public void PlantUmlClassParser_JsonError_IsLocated(string body, int line, int column, string message)
    {
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, column, message), (ex.Code, ex.Line, ex.Column, ex.Message));
    }
}
