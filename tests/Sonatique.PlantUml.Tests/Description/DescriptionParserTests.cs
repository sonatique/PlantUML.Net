using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.Description.DescriptionTestHelpers;

namespace Sonatique.PlantUml.Tests.Description;

/// <summary>
///     Unit tests of <c>DescriptionParser</c>: the statements of description diagrams read into a model.
/// </summary>
public class DescriptionParserTests
{
    /// <summary>
    ///     Validates the declarations with a keyword: a name, a quoted display with an alias in either order, a plain
    ///     display before an alias, a bracketed display, and stereotypes before the alias.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Declarations_ReadNamesAndDisplays()
    {
        // Act
        var model = Parse("component Web\ncomponent \"Payment Service\" as PS\ncomponent API as \"Public API\"\nnode Db as Store\n[Data Access] as DA\ncomponent C1 <<s>> as \"One\"\ndatabase \"Main DB\"");

        // Assert
        Assert.Equal(["Web", "PS", "API", "Store", "DA", "C1", "Main DB"], model.Elements.Select(e => e.Id));
        Assert.Equal(["Web", "Payment Service", "Public API", "Db", "Data Access", "One", "Main DB"], model.Elements.Select(e => e.Text));
        Assert.Equal(DescriptionSymbol.Node, ElementOf(model, "Store").Symbol);
        Assert.Equal(DescriptionSymbol.Component, ElementOf(model, "DA").Symbol);
        Assert.Equal(DescriptionSymbol.Database, ElementOf(model, "Main DB").Symbol);
        Assert.Equal(["s"], ElementOf(model, "C1").Stereotypes);
    }

    /// <summary>
    ///     Validates the declarations without a keyword and the shapes that override a keyword: <c>[C]</c> is a component,
    ///     <c>() I</c> an interface, <c>(U)</c> a use case and <c>(U)/</c> a business use case, <c>:A:</c> an actor and
    ///     <c>:A:/</c> a business actor, a name with <c>as</c> alone an actor, and the business keywords.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Shorthands_GiveTheirSymbols()
    {
        // Act
        var model = Parse("[C]\n() I\n() \"Long I\" as LI\n(U)\n(V)/\n:A:\n:B:/\n\"Disp\" as X\nactor/ Biz\nusecase/ Buy\nnode [N2]");

        // Assert
        Assert.Equal(
            [
                DescriptionSymbol.Component, DescriptionSymbol.Interface, DescriptionSymbol.Interface, DescriptionSymbol.UseCase,
                DescriptionSymbol.BusinessUseCase, DescriptionSymbol.Actor, DescriptionSymbol.BusinessActor, DescriptionSymbol.Actor,
                DescriptionSymbol.BusinessActor, DescriptionSymbol.BusinessUseCase, DescriptionSymbol.Component,
            ],
            model.Elements.Select(e => e.Symbol));
        Assert.Equal(["C", "I", "LI", "U", "V", "A", "B", "X", "Biz", "Buy", "N2"], model.Elements.Select(e => e.Id));
        Assert.Equal("Long I", ElementOf(model, "LI").Text);
    }

    /// <summary>
    ///     Validates the use case forms: actors written <c>:name:</c> with an alias and as business actors, quoted
    ///     multi-line displays, use cases in parentheses with an alias and as business use cases, a display after
    ///     <c>as</c>, the <c>&lt;&lt;include&gt;&gt;</c> labels written with guillemets, and the actor and use case skin
    ///     parameters; every symbol is drawn.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_UseCaseForms_ReadNamesAndSymbols()
    {
        // Act
        var model = Parse(":Account Owner: as AO\n:Manager:/ as M\nactor \"Support\\nAgent\" as SA\nactor/ Auditor\n(Open Ticket) as OT\n(Archive)/ as AR\nusecase Escalate as \"Escalate\\nto Tier 2\"\nusecase/ Approve\nAO --> OT\nOT ..> Escalate : <<include>>\nApprove .> AR : << extend >>\nskinparam actorBackgroundColor #FFEEAA\nskinparam usecaseBorderColor #336699");

        // Assert
        Assert.Equal(["AO", "M", "SA", "Auditor", "OT", "AR", "Escalate", "Approve"], model.Elements.Select(e => e.Id));
        Assert.Equal(["Account Owner", "Manager", "Support\\nAgent", "Auditor", "Open Ticket", "Archive", "Escalate\\nto Tier 2", "Approve"], model.Elements.Select(e => e.Text));
        Assert.Equal(
            [
                DescriptionSymbol.Actor, DescriptionSymbol.BusinessActor, DescriptionSymbol.Actor, DescriptionSymbol.BusinessActor,
                DescriptionSymbol.UseCase, DescriptionSymbol.BusinessUseCase, DescriptionSymbol.UseCase, DescriptionSymbol.BusinessUseCase,
            ],
            model.Elements.Select(e => e.Symbol));
        Assert.Equal(["\u00ABinclude\u00BB", "\u00ABextend\u00BB"], model.Links.Skip(1).Select(l => l.Label));
        Assert.Equal((LinkStyle.Dashed, 1), (model.Links[2].Style, model.Links[2].Length));
        Assert.Equal(new Rgba32(0xFF, 0xEE, 0xAA, 255), model.Theme[SkinElement.Actor].Fill);
        Assert.Equal(new Rgba32(0x33, 0x66, 0x99, 255), model.Theme[SkinElement.UseCase].Line);
    }
    /// <summary>
    ///     Validates the multi-line descriptions: lines in brackets after a component, with text on the opening and the
    ///     closing lines, and a quoted display continued on the next lines; the description replaces the name. The blanks
    ///     inside the brackets stay.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_MultilineDescriptions_ReplaceTheName()
    {
        // Act
        var model = Parse("component C [\nfirst\nsecond\n]\ncomponent D [ start\nmore\nend ]\ncomponent E as \"top\nbottom\"\nusecase U as \" first\nlast \"");

        // Assert
        Assert.Equal("first\nsecond", ElementOf(model, "C").Text);
        Assert.Equal(" start\nmore\nend ", ElementOf(model, "D").Text);
        Assert.Equal("top\nbottom", ElementOf(model, "E").Text);
        Assert.Equal(" first\nlast ", ElementOf(model, "U").Text);
        Assert.Equal(4, model.NodeCount);
    }

    /// <summary>
    ///     Validates what may stand between the name and a text over several lines: stereotypes, an address and a color. A
    ///     brace at the end of the first line belongs to the text.
    /// </summary>
    /// <param name="opener">What follows the keyword.</param>
    /// <param name="end">The last line.</param>
    [Theory]
    [InlineData("N #red as \"one {", "two\"")]
    [InlineData("N <<a>> #red as \"one {", "two\"")]
    [InlineData("N [[http://a.example]] as \u201Cone {", "two\u201D")]
    [InlineData("N <<a>> [[http://a.example]] #red [one {", "two]")]
    public void PlantUmlDescriptionParser_Parse_TextOverSeveralLinesAfterAttributes_IsRead(string opener, string end)
    {
        // Act
        var model = Parse($"node {opener}\n{end}\nnode M");

        // Assert
        var element = ElementOf(model, "N");
        Assert.Equal(("one {\ntwo", false), (element.Text, element.IsContainer));
        Assert.Equal(2, model.NodeCount);
    }

    /// <summary>
    ///     Validates that the lines of a block keep the blanks at their end, as in PlantUML, which reads a bar before them as
    ///     text.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_BlanksAtTheEndOfALine_AreText()
    {
        var model = Parse("component C [\n  | a | \n  b\n    \n  c \n]");
        Assert.Equal("| a | \nb\n\nc ", ElementOf(model, "C").Text);
    }

    /// <summary>
    ///     Validates that the lines of a description lose as many blanks as its first line has, also when that line has only
    ///     blanks.
    /// </summary>
    [Theory]
    [InlineData("component C [\n    \n      two\n    three\n  four\n]", "\n  two\nthree\nfour")]
    [InlineData("component C as \"\n   \n     two\n    three\n x\"", "\n  two\n three\nx")]
    [InlineData("component C [\n\n  two\n    three\n]", "\n  two\n    three")]
    public void PlantUmlDescriptionParser_Parse_FirstLineOfBlanks_GivesTheIndent(string source, string expected) =>
        Assert.Equal(expected, ElementOf(Parse(source), "C").Text);

    /// <summary>
    ///     Validates the stereotypes and colors of declarations: several stereotypes, a fill, a fill with line and text
    ///     colors, and a line color (<c>#line:color</c>).
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_StereotypesAndColors_AreRead()
    {
        // Act
        var model = Parse("component A <<s1>> <<s2>> #pink\ncomponent B #back:white;line:blue;text:green\nnode N #line:red\n[C] #LightBlue");

        // Assert
        Assert.Equal(["s1", "s2"], ElementOf(model, "A").Stereotypes);
        Assert.Equal(new Rgba32(0xFF, 0xC0, 0xCB, 255), ElementOf(model, "A").Colors!.Back);
        Assert.Equal(
            (SkinTheme.White, new Rgba32(0, 0, 0xFF, 255), new Rgba32(0, 0x80, 0, 255)),
            (ElementOf(model, "B").Colors!.Back!.Value, ElementOf(model, "B").Colors!.Line!.Value, ElementOf(model, "B").Colors!.Text!.Value));
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), ElementOf(model, "N").Colors!.Line);
        Assert.Equal(new Rgba32(0xAD, 0xD8, 0xE6, 255), ElementOf(model, "C").Colors!.Back);
    }

    /// <summary>
    ///     Validates the archimate statement: the color of a layer before the name, the forms of a name, one stereotype,
    ///     the text over several lines (a rectangle, as in PlantUML) without the blanks around them, and the container.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Archimate_IsRead()
    {
        // Act
        var model = Parse("archimate #business Sales\nArchimate #Application;line:red;text:blue \"The shop\" as Shop <<front-office>>\narchimate  Plain <<own_1>> as \"No color\"\narchimate #Physical Van [\n  first\n\n    last [x]\n]\narchimate #Technology \"All rooms\" as Rooms <<floor>> {\narchimate #Strategy [Hall]\n}");

        // Assert
        Assert.Equal(["Sales", "Shop", "Plain", "Van", "Rooms", "Rooms.Hall"], model.Elements.Select(e => e.Id));
        Assert.Equal(["Sales", "The shop", "No color", "first\n\nlast [x]", "All rooms", "Hall"], model.Elements.Select(e => e.Text));
        Assert.Equal(["", "front-office", "own_1", "", "floor", ""], model.Elements.Select(e => string.Join(',', e.Stereotypes)));
        Assert.Equal(
            ["#ffffcc", "#c2f0ff", null, "#97ff97", "#c9ffc9", "#f8e7c0"],
            model.Elements.Select(e => e.Colors?.Back is { } fill ? CssColor.ToCss(fill) : null));
        Assert.Equal((new Rgba32(0xFF, 0, 0, 255), new Rgba32(0, 0, 0xFF, 255)), (ElementOf(model, "Shop").Colors!.Line!.Value, ElementOf(model, "Shop").Colors!.Text!.Value));
        Assert.Equal(["Van"], model.Elements.Where(e => e.Symbol == DescriptionSymbol.Rectangle).Select(e => e.Id));
        Assert.Equal(["Rooms"], model.Elements.Where(e => e.IsContainer).Select(e => e.Id));
        Assert.All(model.Elements.Where(e => e.Id != "Van"), e => Assert.Equal(DescriptionSymbol.Archimate, e.Symbol));
    }

    /// <summary>
    ///     Validates that an archimate statement with the name of the group that is open changes this group, as in
    ///     PlantUML, and puts no element of the same name into it.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_ArchimateInItsOwnGroup_ChangesTheGroup()
    {
        // Arrange / Act
        var model = Parse("node a {\narchimate #Business \"New\" as a\narchimate #Technology a {\nnode c\n}\n}");

        // Assert
        Assert.Equal(["a", "a.c"], model.Elements.Select(e => e.Id));
        Assert.Equal((DescriptionSymbol.Archimate, "a", new Rgba32(0xC9, 0xFF, 0xC9, 255)), (model.Elements[0].Symbol, model.Elements[0].Text, model.Elements[0].Colors!.Back!.Value));
    }

    /// <summary>
    ///     Validates that an archimate statement changes the element that has its name already, wherever it is, as in
    ///     PlantUML: a new text and new colors, the old symbol, and the old stereotype unless a new one is written; and
    ///     that a container is opened again.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_ArchimateAgain_ChangesTheElement()
    {
        // Act
        var model = Parse("(x) --> late\narchimate #Business \"Late\" as late\nnode N {\narchimate #Business \"One\" as one <<old>>\n}\narchimate  one\narchimate #Physical \"Group\" as g <<old>> {\n}\narchimate #Strategy g <<new>> {\nnode In\n}\narchimate #Technology N");

        // Assert
        Assert.Equal(["x", "late", "N", "N.one", "g", "g.In"], model.Elements.Select(e => e.Id));
        Assert.Equal((DescriptionSymbol.Actor, "Late"), (ElementOf(model, "late").Symbol, ElementOf(model, "late").Text));
        Assert.Equal(("one", null, "old"), (ElementOf(model, "N.one").Text, ElementOf(model, "N.one").Colors?.Back, ElementOf(model, "N.one").Stereotypes.Single()));
        Assert.Equal(("g", "new"), (ElementOf(model, "g").Text, ElementOf(model, "g").Stereotypes.Single()));
        Assert.Equal((DescriptionSymbol.Node, new Rgba32(0xC9, 0xFF, 0xC9, 255)), (ElementOf(model, "N").Symbol, ElementOf(model, "N").Colors!.Back!.Value));
    }

    /// <summary>
    ///     Validates that an archimate statement with a qualified name changes the element that the name is for, and
    ///     opens it again when it is a container.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_ArchimateWithQualifiedName_ChangesTheElement()
    {
        // Act
        var model = Parse("set separator .\nnode a {\nnode b\nnode c {\n}\n}\narchimate #Physical a.b\narchimate #Physical a.c {\nnode d\n}");

        // Assert
        Assert.Equal(["a", "a.b", "a.c", "a.c.d"], model.Elements.Select(e => e.Id));
        Assert.All(["a.b", "a.c"], id => Assert.Equal(new Rgba32(0x97, 0xFF, 0x97, 255), ElementOf(model, id).Colors!.Back!.Value));
    }

    /// <summary>
    ///     Validates that a block with the name of an element makes this element the container, as in PlantUML: one of a
    ///     link, a component with a text, an interface, a use case, and a container of another symbol, wherever it is.
    ///     It keeps its text and its place, and takes the colors of the block, also none.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_BlockWithTheNameOfAnElement_MakesItTheContainer()
    {
        // Act
        var model = Parse("[A] --> B\nnode \"Second\" as B {\n[C]\n}\ncomponent K as \"Long name\" <<s>> #red\ncloud K {\n[D]\n}\n() I\nframe I #red {\n}\npackage p {\n(U)\nnode N\n}\nstorage U {\n[E]\n}\nfolder \"New\" as N {\n[F]\n}\narchimate #Business \"Arch\" as A {\n[G]\n}");

        // Assert
        Assert.Equal(["A", "B", "B.C", "K", "K.D", "I", "p", "p.U", "p.N", "p.U.E", "p.N.F", "A.G"], model.Elements.Select(e => e.Id));
        Assert.Equal(
            [("A", "Arch", DescriptionSymbol.Archimate), ("B", "B", DescriptionSymbol.Node), ("K", "Long name", DescriptionSymbol.Cloud), ("I", "I", DescriptionSymbol.Frame),
                ("p", "p", DescriptionSymbol.Package), ("p.U", "U", DescriptionSymbol.Storage), ("p.N", "N", DescriptionSymbol.Folder)],
            model.Elements.Where(e => e.IsContainer).Select(e => (e.Id, e.Text, e.Symbol)));
        Assert.Equal(["s"], ElementOf(model, "K").Stereotypes);
        Assert.Null(ElementOf(model, "K").Colors);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), ElementOf(model, "I").Colors!.Back);
        Assert.Same(ElementOf(model, "B"), model.Links.Single().To);
    }

    /// <summary>
    ///     Validates that one container is made of an element that a statement outside a block names first, and of
    ///     containers of one name in several blocks: at the first place of the name, with the last symbol.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="ids">The expected ids, joined with commas.</param>
    /// <param name="containers">The expected containers, each with its symbol, joined with commas.</param>
    [Theory]
    [InlineData("[Client] --> Server\npackage Cloud {\nnode Server {\n[Api]\n}\n}", "Client,Server,Cloud,Server.Api", "Server Node,Cloud Package")]
    [InlineData("package Shop {\ncomponent Shop {\n[Cart]\n}\n}", "Shop,Shop.Cart", "Shop Component")]
    [InlineData("package One {\nnode Web {\n[A]\n}\n}\npackage Two {\nrectangle Web {\n[B]\n}\n}", "One,One.Web,One.Web.A,Two,One.Web.B", "One Package,One.Web Rectangle,Two Package")]
    [InlineData("node Db\npackage P {\nnode Db {\n[T]\n}\n}", "Db,P,Db.T", "Db Node,P Package")]
    [InlineData("set separator .\nnode N {\nnode A\n}\narchimate #Business N.A {\n[T]\n}", "N,N.A,N.A.T", "N Node,N.A Archimate")]
    [InlineData("set separator .\npackage Shop {\ncomponent Shop {\n[Cart]\n}\n}", "Shop,Shop.Shop,Shop.Shop.Cart", "Shop Package,Shop.Shop Component")]
    public void PlantUmlDescriptionParser_Parse_ContainersOfOneName_AreOne(string body, string ids, string containers)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(ids, string.Join(',', model.Elements.Select(e => e.Id)));
        Assert.Equal(containers, string.Join(',', model.Elements.Where(e => e.IsContainer).Select(e => $"{e.Id} {e.Symbol}")));
        Assert.All(model.Links, l => Assert.Contains(l.To, model.Elements));
    }

    /// <summary>
    ///     Validates that the first statement that names a container gives it its title, also when a dotted name made it.
    /// </summary>
    /// <param name="first">The statement.</param>
    [Theory]
    [InlineData("node \"T\" as a.b {\n}")]
    [InlineData("archimate #Business \"T\" as a.b {\n}")]
    [InlineData("archimate #Business \"T\" as a.b")]
    public void PlantUmlDescriptionParser_Parse_ContainerOfADottedName_TakesTheFirstTitle(string first) =>
        Assert.Equal("T", ElementOf(Parse($"set separator .\n[a.b.X]\n{first}\nnode \"Late\" as a.b {{\n[Y]\n}}"), "a.b").Text);

    /// <summary>
    ///     Validates that an element of a frame or of a <c>together</c> block is the same one in a link before the block,
    ///     in it, and after it, also with a dotted name.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_ElementOfABlock_IsTheSameOutside()
    {
        // Act
        var model = Parse("set separator .\n[A] --> [Z]\nnode O.N {\ncomponent q.C\n[q.C] --> [A]\n}\ntogether {\ncomponent r.D\n[r.D] --> [C]\n}\n[C] --> [r.D]\n[D] --> O.N");

        // Assert
        Assert.Equal(
            [("A", "Z"), ("O.N.q.C", "A"), ("r.D", "O.N.q.C"), ("O.N.q.C", "r.D"), ("r.D", "O.N")],
            model.Links.Select(l => (l.From.Id, l.To.Id)));
        Assert.NotNull(ElementOf(model, "r.D").Together);
        Assert.Null(ElementOf(model, "r").Together);
    }

    /// <summary>
    ///     Validates the names of a container that starts with a stereotype, as in PlantUML: the stereotype is the title
    ///     before <c>as</c> and a name, and one with a quote or a brace is no name.
    /// </summary>
    /// <param name="statement">The opening statement, without its brace.</param>
    /// <param name="id">The expected id.</param>
    /// <param name="title">The expected title.</param>
    /// <param name="stereotypes">The expected stereotypes, joined with commas.</param>
    [Theory]
    [InlineData("node <<n>> as x", "x", "\u00ABn\u00BB", "")]
    [InlineData("node <<n>> as x <<s>>", "x", "\u00ABn\u00BB", "s")]
    [InlineData("node <<n>> as \"Long\"", "<<n>>", "Long", "")]
    [InlineData("node <<n>> as as", "as", "\u00ABn\u00BB", "")]
    [InlineData("node <<\"x\">>", "group\n1", "", "\"x\"")]
    [InlineData("node <<a}b>>", "group\n1", "", "a}b")]
    public void PlantUmlDescriptionParser_Parse_StereotypeBeforeTheName_IsTheTitle(string statement, string id, string title, string stereotypes)
    {
        // Act
        var model = Parse(statement + " {\n[A]\n}");

        // Assert
        var container = model.Elements[0];
        Assert.Equal((id, title, stereotypes), (container.Id, container.Text, string.Join(',', container.Stereotypes)));
        Assert.Same(container, model.Elements[1].Container);
    }

    /// <summary>
    ///     Validates that a container named by a stereotype alone takes the symbol of the block that opens it again.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_ContainerWithStereotypeOnly_TakesTheLastSymbol()
    {
        // Act
        var model = Parse("node <<n>> {\n[A]\n}\nframe <<n>> {\n[B]\n}");

        // Assert
        Assert.Equal(["<<n>>", "<<n>>.A", "<<n>>.B"], model.Elements.Select(e => e.Id));
        Assert.Equal(DescriptionSymbol.Frame, model.Elements[0].Symbol);
    }

    /// <summary>
    ///     Validates that a <c>together</c> block belongs to what is made directly in it, not to the members of a
    ///     container in it, and that the depth counts the blocks.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Together_HoldsWhatIsMadeInIt()
    {
        // Act
        var model = Parse("[Before]\ntogether {\n[Before] --> [A]\nnote \"n\" as T\nnode N {\n[B]\n}\nTogether{\n[C]\n}\n}\nnode N {\n[D]\n}\nactor together\ntogether --> [Before]");

        // Assert
        var block = ElementOf(model, "A").Together;
        Assert.Equal(1, block!.Depth);
        Assert.Same(block, model.Notes.Single().Together);
        Assert.Same(block, ElementOf(model, "N").Together);
        Assert.Same(block, ElementOf(model, "C").Together!.Parent);
        Assert.All(["Before", "N.B", "N.D", "together"], id => Assert.Null(ElementOf(model, id).Together));
        Assert.Equal([0, 1, 1, 2, 2, 2, 0], new[] { "Before", "A", "N", "N.B", "C", "N.D", "together" }.Select(id => ElementOf(model, id).Depth));
    }

    /// <summary>
    ///     Validates that a container without a name takes a first stereotype without white space as its name, as in
    ///     PlantUML: it is the title, a second one is a stereotype, and the same one opens the container again. One with
    ///     white space stays a stereotype.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_ContainerWithStereotypeOnly_HasItAsTitle()
    {
        // Act
        var model = Parse("node <<n>> {\n[A]\n}\nnode <<n>> #red {\n[B]\n}\npackage <<p>> <<q>> {\n[C]\n}\nframe <<two words>> <<r>>{\n[D]\n}\nnode <<m>>{\n}");

        // Assert
        Assert.Equal(["<<n>>", "<<n>>.A", "<<n>>.B", "<<p>>", "<<p>>.C", "group\n1", "group\n1.D", "<<m>>"], model.Elements.Select(e => e.Id));
        Assert.Equal(["\u00ABn\u00BB", "\u00ABp\u00BB", "", "\u00ABm\u00BB"], model.Elements.Where(e => e.IsContainer).Select(e => e.Text));
        Assert.Equal([[], ["q"], ["two words", "r"], []], model.Elements.Where(e => e.IsContainer).Select(e => e.Stereotypes));
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), ElementOf(model, "<<n>>").Colors!.Back!.Value);
    }

    /// <summary>
    ///     Validates the containers: nested containers qualify the ids of their members, an anonymous container has an
    ///     empty title, a container can be opened again, and a component can be a container.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Containers_NestAndQualify()
    {
        // Act
        var model = Parse("package P {\nnode N {\n[A]\n}\n[B]\n}\nrectangle {\n[C]\n}\nnode N2 {\n[D]\n}\nnode N2 {\n[E]\n}\ncomponent K <<k>> {\n[F]\n}");

        // Assert
        Assert.Equal(["P", "P.N", "P.N.A", "P.B", "group\n1", "group\n1.C", "N2", "N2.D", "N2.E", "K", "K.F"], model.Elements.Select(e => e.Id));
        Assert.Equal(5, model.SubgraphCount);
        Assert.Equal(6, model.NodeCount);
        Assert.Same(ElementOf(model, "P.N"), ElementOf(model, "P.N.A").Container);
        Assert.Equal(2, ElementOf(model, "P.N.A").Depth);
        Assert.Equal(string.Empty, ElementOf(model, "group\n1").Text);
        Assert.Equal(DescriptionSymbol.Package, ElementOf(model, "P").Symbol);
        Assert.True(ElementOf(model, "K").IsContainer);
        Assert.Equal(["k"], ElementOf(model, "K").Stereotypes);
    }

    /// <summary>
    ///     Validates that a name is one element in the whole diagram, in links and in declarations, and that a dot is a
    ///     letter of it, as long as no statement sets a separator.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Names_ResolveInScope()
    {
        // Act
        var model = Parse("[Top]\nnode N {\ncomponent C\n[B] --> [Q]\n[B] --> [Top]\n}\n[C] --> D\n[Q] --> [R]\nn.c --> [E]");
        var again = Parse("node N {\n[B]\n}\nnode M {\n[B]\n}\n[B] --> [X]\ncomponent B");

        // Assert
        Assert.Equal(["N.B->N.Q", "N.B->Top", "N.C->D", "N.Q->R", "n.c->E"], model.Links.Select(l => l.From.Id + "->" + l.To.Id));
        Assert.Equal(DescriptionSymbol.Interface, ElementOf(model, "D").Symbol);
        Assert.Equal(["N", "N.B", "M", "X"], again.Elements.Select(e => e.Id));
    }

    /// <summary>
    ///     Validates names with a separator: the parts before the last one are packages, which a statement may declare
    ///     later as other containers, and a name in a container is one of its own.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Separator_MakesPackages()
    {
        // Act
        var model = Parse("component site.y\nset separator .\n[a.b] --> \"c.d\"\nnode a {\n[b]\n[x]\n}\nnode e {\n[b]\n}");

        // Assert
        Assert.Equal(["site.y", "a", "a.b", "c", "c.d", "a.x", "e", "e.b"], model.Elements.Select(e => e.Id));
        Assert.Equal(
            [DescriptionSymbol.Node, DescriptionSymbol.Package, DescriptionSymbol.Node],
            model.Elements.Where(e => e.IsContainer).Select(e => e.Symbol));
        Assert.Equal(("d", "a"), (ElementOf(model, "c.d").Name, ElementOf(model, "a.b").Container!.Id));
    }

    /// <summary>
    ///     Validates that a point in a name makes a package where PlantUML draws a class diagram: an element has a text
    ///     over several lines, and every other statement is one of a class diagram too.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="ids">The elements.</param>
    [Theory]
    [InlineData("component a.b [\nx\n]", "a a.b")]
    [InlineData("usecase a.b as \"\nx\n\"", "a a.b")]
    [InlineData("component a.b.c [\nx\n]\na.b --> a.b.c", "a a.b a.b.c")]
    [InlineData("package p {\nnode a.b [\nx\n]\n}", "p p.a p.a.b")]
    [InlineData("component a.b [\nx\n]\n[c]", "a.b c")]
    [InlineData("component a.b [\nx\n]\nnode c", "a.b c")]
    [InlineData("set separator none\ncomponent a.b [\nx\n]", "a.b")]
    [InlineData("component a.b", "a.b")]
    public void PlantUmlDescriptionParser_Parse_PointInANameBesideATextOverSeveralLines_MakesAPackage(string body, string ids)
    {
        // Act
        var source = Preprocessor.Run($"@startuml\n{body}\n@enduml\n", PlantUmlLimits.Default, CancellationToken.None);
        var model = (DescriptionModel)DescriptionParser.Parse(source, DiagramDetector.Detect(source, CancellationToken.None), PlantUmlLimits.Default, CancellationToken.None);

        // Assert
        Assert.Equal(ids, string.Join(' ', model.Elements.Select(e => e.Id)));
    }

    /// <summary>
    ///     Validates the shown name of an element without <c>as</c>: a pair of marks around the name is not drawn, and
    ///     quotes inside a shown name are.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="id">The expected id.</param>
    /// <param name="display">The expected shown name.</param>
    [Theory]
    [InlineData("component \"\u00ABc\u00BB\"", "\u00ABc\u00BB", "c")]
    [InlineData("component \"\u00ABc\u00BB\" as A", "A", "\u00ABc\u00BB")]
    [InlineData("component \"a \"\"b\"\" c\" as A", "A", "a \"\"b\"\" c")]
    [InlineData("component A as \"a \"\"b\"\" c\" #red", "A", "a \"\"b\"\" c")]
    [InlineData("component \"a\" as \"b\"", "a\" as \"b", "a\" as \"b")]
    [InlineData("component \"a b\" as [A]", "A", "a b")]
    public void PlantUmlDescriptionParser_Parse_ShownName_LosesOnlyItsMarks(string declaration, string id, string display)
    {
        // Act
        var element = Parse(declaration).Elements.Single();

        // Assert
        Assert.Equal((id, display), (element.Id, element.Display));
    }

    /// <summary>
    ///     Validates the names of a container: the keyword gives its symbol, whatever marks a name has, and the name comes
    ///     after <c>as</c>, unless only that one is quoted.
    /// </summary>
    /// <param name="declaration">The declaration, without its brace.</param>
    /// <param name="symbol">The expected symbol.</param>
    /// <param name="id">The expected id.</param>
    /// <param name="display">The expected shown name.</param>
    [Theory]
    [InlineData("package [H]", "Package", "H", "H")]
    [InlineData("node (H) <<s>>", "Node", "H", "H")]
    [InlineData("cloud :H:", "Cloud", "H", "H")]
    [InlineData("card :H:/", "Card", "H", "H")]
    [InlineData("package [H] as Q", "Package", "Q", "H")]
    [InlineData("node Q as [H]", "Node", "H", "Q")]
    [InlineData("card Q as (H)", "Card", "H", "Q")]
    [InlineData("package \"a\" as \"b\"", "Package", "b", "a")]
    [InlineData("package Q as \"b\"", "Package", "Q", "b")]
    [InlineData("node \"a\" as (H)/", "Node", "H", "a")]
    public void PlantUmlDescriptionParser_Parse_NamesOfContainer_LeaveItsSymbol(string declaration, string symbol, string id, string display)
    {
        // Act
        var element = Parse(declaration + " {\n}\n[A]").Elements[0];

        // Assert
        Assert.Equal((symbol, id, display), (element.Symbol.ToString(), element.Id, element.Display));
    }

    /// <summary>
    ///     Validates the names only written in links: an interface in a diagram without use cases or actors, an actor
    ///     in a diagram with one.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_BareNames_BecomeInterfacesOrActors()
    {
        // Act
        var component = Parse("[A] --> B\nB --> C");
        var actors = Parse("actor X\nX --> Y");
        var useCases = Parse("(U) --> Z");

        // Assert
        Assert.All(component.Elements.Where(e => e.Id != "A"), e => Assert.Equal(DescriptionSymbol.Interface, e.Symbol));
        Assert.Equal(DescriptionSymbol.Actor, ElementOf(actors, "Y").Symbol);
        Assert.Equal(DescriptionSymbol.Actor, ElementOf(useCases, "Z").Symbol);
    }

    /// <summary>
    ///     Validates the links: solid, dashed, and bold bodies, styles in brackets, decorations at both ends (the
    ///     sockets of required and provided interfaces included), end labels, a label with its direction mark, a
    ///     direction hint, and a hidden link.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Links_ReadTheirArrows()
    {
        // Act
        var model = Parse("[A] --> [B] : solid\n[A] ..> [C]\n[A] ==> [D]\n[A] -[#red,dashed]-> [E]\n[A] \"1\" o-- \"many\" [F] : has >\n[A] -left-> [G]\n[A] )-- [H1]\n[A] --( [I]\n[A] 0)-- [J]\n[A] -[hidden]- [K]\n[A] -> [L]");
        var links = model.Links;

        // Assert
        Assert.Equal((LinkStyle.Solid, LinkDecor.Arrow, "solid"), (links[0].Style, links[0].HeadDecor, links[0].Label));
        Assert.Equal(LinkStyle.Dashed, links[1].Style);
        Assert.Equal(LinkStyle.Bold, links[2].Style);
        Assert.Equal((LinkStyle.Dashed, new Rgba32(0xFF, 0, 0, 255)), (links[3].Style, links[3].Color!.Value));
        Assert.Equal((LinkDecor.Aggregation, "1", "many", "has", LinkLabelArrow.Forward), (links[4].TailDecor, links[4].TailLabel, links[4].HeadLabel, links[4].Label, links[4].LabelArrow));
        Assert.Equal(LinkDirection.Left, links[5].Direction);
        Assert.Equal(LinkDecor.Parenthesis, links[6].TailDecor);
        Assert.Equal(LinkDecor.Parenthesis, links[7].HeadDecor);
        Assert.Equal(LinkDecor.CircleConnect, links[8].TailDecor);
        Assert.Equal(LinkStyle.Hidden, links[9].Style);
        Assert.Equal(1, links[10].Length);
        Assert.Equal(11, model.EdgeCount);
    }

    /// <summary>
    ///     Validates the notes: attached to a side of an element (named plainly or in brackets), after a declaration,
    ///     on the last link, and floating with a link to it.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Notes_AreAttached()
    {
        // Act
        var model = Parse("[Client] --> [Server]\nnote left of Client : browser\nnote right of [Server]\nhandles\nend note\nnote on link : link\nnote \"shared\" as N\nN .. Client\n[Cache]\nnote bottom : last");

        // Assert
        var notes = model.Notes;
        Assert.Equal(["browser", "handles", "link", "shared", "last"], notes.Select(n => n.Text));
        Assert.Equal(("Client", NotePosition.Left), (notes[0].Target!.Id, notes[0].Position));
        Assert.Equal("Server", notes[1].Target!.Id);
        Assert.Same(model.Links[0], notes[2].OnLink);
        Assert.True(notes[3].IsFloating);
        Assert.Same(notes[3], model.Links[1].From);
        Assert.Equal("Cache", notes[4].Target!.Id);
        Assert.Equal(1, model.EdgeCount);
    }

    /// <summary>
    ///     Validates the common statements: the page texts, the direction, the scale, the layout skin parameters, and
    ///     the skin parameters of the description symbols.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_CommonStatements_AreRead()
    {
        // Act
        var model = Parse("title Services\nleft to right direction\nscale 2\nskinparam nodesep 40\nskinparam ranksep 50\nskinparam componentBackgroundColor #ABCDEF\nskinparam nodeBorderColor #FF0000\n[A] --> [B]");

        // Assert
        Assert.Equal("Services", model.Title);
        Assert.Equal(SvekRankDir.LeftToRight, model.RankDir);
        Assert.Equal(2, model.Scale!.Factor);
        Assert.Equal((40, 50), (model.NodeSep!.Value, model.RankSep!.Value));
        Assert.Equal(new Rgba32(0xAB, 0xCD, 0xEF, 255), model.Theme[SkinElement.Component].Fill);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), model.Theme[SkinElement.Node].Line);
    }

    /// <summary>
    ///     Validates that a statement that is not drawn is refused at its line: a stereotype of a port, a qualifier and a
    ///     role of a link, a <c>hide</c> with a regular expression, an archimate element with an icon, or with a text beside
    ///     its brackets, which PlantUML leaves out, and a json block.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("node N {\nport p1 <<fast>>\n}", 4, "the stereotype of the port 'p1' is not drawn; a port shows only its name")]
    [InlineData("node N {\nportout \"long name\" <<fast>> as p2\n}", 4, "the stereotype of the port 'p2' is not drawn; a port shows only its name")]
    [InlineData("A [q] --> [B]", 3, "qualifiers of a link ('[key]') are not drawn")]
    [InlineData("[A] --> /r B", 3, "roles of a link ('/role') are not drawn")]
    [InlineData("archimate #Business \"Biz\" as biz <<business-role>>", 3, "the icon 'business-role' of an archimate element is not drawn")]
    [InlineData("archimate #Business \"Biz\" <<activity>> as biz {\n}", 3, "the icon 'activity' of an archimate element is not drawn")]
    [InlineData("archimate #Business biz <<node>> [\ntext\n]", 3, "the icon 'node' of an archimate element is not drawn")]
    [InlineData("archimate #Business biz [first\nsecond\n]", 3, "the text beside the brackets of an archimate element is not drawn")]
    [InlineData("archimate #Business biz [\nfirst\nlast]", 5, "the text beside the brackets of an archimate element is not drawn")]
    [InlineData("json J {\n\"a\": 1\n}", 3, "'json' blocks are not drawn in a component diagram")]
    public void PlantUmlDescriptionParser_Parse_UnsupportedStatement_IsRefused(string statement, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("[A] --> [X]\n" + statement));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that an address with a mistake and a tag without a name are refused at their column.
    /// </summary>
    /// <param name="rest">What follows the element.</param>
    [Theory]
    [InlineData("[[http://x")]
    [InlineData("[[]]")]
    [InlineData("[[[http://x]]]")]
    [InlineData("$")]
    [InlineData("$x [[http://x")]
    public void PlantUmlDescriptionParser_Parse_WrongAddressOrTag_IsRefusedAtItsColumn(string rest)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse("[U] " + rest));

        // Assert
        var wrong = rest.Replace("$x ", "", StringComparison.Ordinal);
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 2, 5 + rest.Length - wrong.Length), (ex.Code, ex.Line, ex.Column));
        Assert.Equal($"'{wrong}' cannot follow the component 'U'", ex.Message);
    }

    /// <summary>
    ///     Validates that an archimate element with its text on the lines after it may have an address, which is not drawn.
    /// </summary>
    /// <param name="stereotype">The stereotype before the address.</param>
    [Theory]
    [InlineData("")]
    [InlineData("<<s>> ")]
    public void PlantUmlDescriptionParser_Parse_AddressOfArchimate_IsRead(string stereotype)
    {
        // Act
        var element = ElementOf(Parse($"archimate #Business a {stereotype}[[http://x]] [\ntext\n]"), "a");

        // Assert
        Assert.Equal(("text", stereotype.Length == 0 ? 0 : 1), (element.Text, element.Stereotypes.Count));
    }

    /// <summary>
    ///     Validates that a spot in a stereotype leaves its text alone at an element, which draws none, but not at a
    ///     container, and that the stereotypes of a later declaration replace those of an earlier one.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Stereotypes_LoseTheirSpot()
    {
        // Act
        var model = Parse("component A <<(C,red) x>>\nnode N <<(C,red) x>> {\n[B] <<a>>\n[B] <<b>> $tag\n[B]\n}\ncomponent \"D d\" <<e>> as D <<(S)>> <<f>>");

        // Assert
        Assert.Equal([" x"], ElementOf(model, "A").Stereotypes);
        Assert.Equal(["(C,red) x"], ElementOf(model, "N").Stereotypes);
        Assert.Equal(["b"], ElementOf(model, "N.B").Stereotypes);
        Assert.Equal(["e", "f"], ElementOf(model, "D").Stereotypes);
    }

    /// <summary>
    ///     Validates the declarations of ports: the keywords in any case, names in quotes, an alias before or after the
    ///     name, a color, a tag, an address, a second declaration, and a port that a link or a <c>together</c> block names.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_Ports_HaveTheirSideAndName()
    {
        // Act
        var model = Parse("component C {\nport a\nPortIn \"b b\" #red\nportout c as \"long\\nname\"\nPORT \"other\" as d $tag [[http://x]]\nport a\ntogether {\nportout e\n}\n[x]\n}\na --> x\nx --> e");

        // Assert
        Assert.Equal(
            [("C.a", "a", BorderSide.In), ("C.b b", "b b", BorderSide.In), ("C.c", "long\\nname", BorderSide.Out), ("C.d", "other", BorderSide.In), ("C.e", "e", BorderSide.Out)],
            model.Elements.Where(e => e.Border is not null).Select(e => (e.Id, e.Text, e.Border!.Value)));
        Assert.Equal(new Rgba32(255, 0, 0, 255), ElementOf(model, "C.b b").Colors!.Back);
        Assert.Equal([("C.a", "C.x"), ("C.x", "C.e")], model.Links.Select(l => (l.From.Id, l.To.Id)));
    }

    /// <summary>
    ///     Validates that the words of the port statements stay names where no port is declared.
    /// </summary>
    [Fact]
    public void PlantUmlDescriptionParser_Parse_WordsOfPortsAsNames_StayNames()
    {
        // Act
        var model = Parse("component port\n[portin]\nnode portout {\ninterface Port\nport port2\n}\nport --> portin : port\nPort -> portout");

        // Assert
        Assert.Equal(["port", "portin", "portout", "portout.Port", "portout.port2"], model.Elements.Select(e => e.Id));
        Assert.Equal("portout.port2", Assert.Single(model.Elements, e => e.Border is not null).Id);
        Assert.Equal([("port", "portin"), ("portout.Port", "portout")], model.Links.Select(l => (l.From.Id, l.To.Id)));
    }

    /// <summary>
    ///     Validates the located syntax errors: an element declared again with another symbol (also after a link named
    ///     it), an unclosed container, a closing brace without a container, a port outside a container, without a name, with
    ///     a block, with a text of several lines, or with the name of another element, statements of
    ///     class and state diagrams, a start of a state diagram, a description after a colon, a one-line description in
    ///     brackets, a bad color, a line color or style written <c>##</c> (PlantUML refuses it in a description diagram),
    ///     an interface that holds elements, an unclosed multi-line description, a note alias that names an element, a
    ///     name in an element that holds none, an empty part of a name, a statement no description diagram has, and the
    ///     forms of an archimate statement that PlantUML refuses.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the error.</param>
    [Theory]
    [InlineData("component A\nnode A", 3)]
    [InlineData("[A] --> B\ncomponent B", 3)]
    [InlineData("component A {\n[B]", 2)]
    [InlineData("[A]\n}", 3)]
    [InlineData("port P", 2)]
    [InlineData("together {\nportin P\n}", 3)]
    [InlineData("node N {\nport\n}", 3)]
    [InlineData("node N {\nport P {\n}\n}", 3)]
    [InlineData("node N {\nport P [\ntext\n]\n}", 3)]
    [InlineData("node N {\nport P as \"a\nb\"\n}", 3)]
    [InlineData("node N {\nport P : text\n}", 3)]
    [InlineData("node N {\nport P\ncomponent P\n}", 4)]
    [InlineData("node N {\ncomponent P\nportout P\n}", 4)]
    [InlineData("node N {\nport P #nocolor\n}", 3)]
    [InlineData("[A]\nclass C", 3)]
    [InlineData("[A]\nstate S", 3)]
    [InlineData("[*] --> A", 2)]
    [InlineData("component C3 : desc", 2)]
    [InlineData("component C2 [single]", 2)]
    [InlineData("component A #notacolor", 2)]
    [InlineData("[A]\nnode N ##Blue", 3)]
    [InlineData("[A]\nnode N ##[dashed]Blue {\n}", 3)]
    [InlineData("[A]\nusecase U ##Blue", 3)]
    [InlineData("interface I {\n}", 2)]
    [InlineData("actor A {\n(U)\n}", 2)]
    [InlineData("[A]\nset separator .\n[A.B]", 4)]
    [InlineData("[A]\nset separator .\n[B.]", 4)]
    [InlineData("[A]\nset separator ab", 3)]
    [InlineData("component C [\nline", 2)]
    [InlineData("component A\nnote \"x\" as A", 3)]
    [InlineData("node A {\n[B]\n}\nnote \"x\" as A", 5)]
    [InlineData("[B]\nnote \"x\" as A\nnode A {\n}", 4)]
    [InlineData("[A]\nwhat is this", 3)]
    [InlineData("[A]\ntogether N {\n[B]\n}", 3)]
    [InlineData("[A]\ntogether {\n[B]", 3)]
    [InlineData("[A]\narchimate \"One space\" as a", 3)]
    [InlineData("[A]\narchimate #Business", 3)]
    [InlineData("[A]\narchimate #Business {\n}", 3)]
    [InlineData("[A]\narchimate #NoLayer a", 3)]
    [InlineData("[A]\narchimate  a #red", 3)]
    [InlineData("[A]\narchimate #Business a <<x>> <<y>>", 3)]
    [InlineData("[A]\narchimate #Business \"a\" <<x>> as a <<y>>", 3)]
    [InlineData("[A]\narchimate #Business a <<x y>>", 3)]
    [InlineData("[A]\narchimate #Business a <<>>", 3)]
    [InlineData("[A]\narchimate #Business a as \"first\nsecond\"", 3)]
    [InlineData("[A]\narchimate #Business \"Name\" as a [\ntext\n]", 3)]
    [InlineData("[A]\narchimate #Business a [text]", 3)]
    [InlineData("[A]\narchimate #Business A [\ntext\n]", 3)]
    [InlineData("node N {\nnode A\n}\narchimate #Business A [\ntext\n]", 5)]
    [InlineData("set separator .\nnode N {\nnode A\n}\narchimate #Business N.A [\ntext\n]", 6)]
    [InlineData("archimate #Business a\nnode a", 3)]
    [InlineData("note \"x\" as N\narchimate #Business N", 3)]
    public void PlantUmlDescriptionParser_Parse_Errors_AreLocated(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.False(string.IsNullOrEmpty(ex.Hint));
    }

    /// <summary>
    ///     Validates that hiding or showing the members or the circles changes nothing: no element has them here.
    /// </summary>
    /// <param name="statement">The statement.</param>
    [Theory]
    [InlineData("hide members")]
    [InlineData("hide empty members")]
    [InlineData("Show  Methods")]
    [InlineData("hide empty fields")]
    [InlineData("hide attributes")]
    [InlineData("hide circle")]
    [InlineData("hide empty description")]
    public void PlantUmlDescriptionParser_Parse_HideOfPartsThatNoElementHas_IsRead(string statement)
    {
        // Act
        var model = Parse($"[A] <<s>>\n{statement}\n[B]");

        // Assert
        Assert.Equal(["A", "B"], model.Elements.Select(e => e.Id));
        Assert.Equal(["s"], model.Elements[0].Stereotypes);
    }

    /// <summary>
    ///     Validates the shown name of a second declaration: an element takes the one it gives, or its name; a container
    ///     keeps its first title.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="id">The id of the element.</param>
    /// <param name="display">The expected shown name.</param>
    [Theory]
    [InlineData("actor \"The user\" as U\npackage P {\nactor U\n}", "U", "U")]
    [InlineData("actor U\n(x)\nactor \"The user\" as U", "U", "The user")]
    [InlineData("component \"Long\" as [A]\n[A] --> [B]\n[A]", "A", "A")]
    [InlineData("component \"Long\" as [A]\n[A] --> [B]", "A", "Long")]
    [InlineData("package \"Title\" as p {\n[a]\n}\npackage \"Other\" as p {\n[b]\n}", "p", "Title")]
    [InlineData("set separator .\n[p.X] --> [y]\npackage \"Title\" as p {\n[b]\n}", "p", "Title")]
    public void PlantUmlDescriptionParser_Parse_SecondDeclaration_GivesTheShownName(string body, string id, string display)
    {
        // Act
        var model = Parse(body);

        // Assert
        Assert.Equal(display, model.Elements.Single(e => e.Id == id).Display);
    }

    /// <summary>
    ///     Validates that a reason names an element as it is written, also in a container without a name, and calls
    ///     such a container so. Neither the reason nor the hint holds an id with a line feed.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the error.</param>
    /// <param name="column">The column of the error.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("node <<a>> x {\n[b]\n}", 2, 12, "'x {' cannot follow the node '<<a>>'")]
    [InlineData("package () H {\n}", 2, 14, "the interface 'H' cannot hold elements")]
    [InlineData("node (H)/ as Q {\n}", 2, 16, "the usecase/ 'Q' cannot hold elements")]
    [InlineData("card :H:/ as Q {\n}", 2, 16, "the actor/ 'Q' cannot hold elements")]
    [InlineData("node #red x {\n[b]\n}", 2, 11, "'x {' cannot follow a container without a name")]
    [InlineData("node {\n[A]\nactor A\n}", 4, 1, "the element 'A' is already defined as a component")]
    [InlineData("node N {\nnode A {\n}\n[A]\n}", 5, 1, "the element 'A' is already defined as a node container")]
    [InlineData("usecase U\nactor U", 3, 1, "the element 'U' is already defined as a usecase")]
    [InlineData("actor U\nusecase U", 3, 1, "the element 'U' is already defined as an actor")]
    [InlineData("node a {\n[b]\n}\n[a.b] --> b\nnote \"n\" as a.b", 6, 1, "the name 'a.b' is already used")]
    [InlineData("node {\nset separator .\nnote \"n\" as N\n[N]\n}", 5, 1, "the name 'N' is already used by a note")]
    [InlineData("node {\nset separator .\n[a]\n[a.b]\n}", 5, 1, "the name 'a' is already used by an element; a container cannot have it")]
    public void PlantUmlDescriptionParser_Parse_ElementInAReason_IsNamedAsWritten(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
        Assert.DoesNotContain('\n', ex.Hint!);
    }

    /// <summary>
    ///     Validates that a link to a pseudo-state of a state diagram (the start or end <c>[*]</c>, a history
    ///     <c>S[H]</c>, or a deep history <c>S[H*]</c>) fails at its statement with an error that names that pseudo-state
    ///     as written.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="mark">The pseudo-state the error names.</param>
    [Theory]
    [InlineData("usecase U\nU --> [*]", "'[*]'")]
    [InlineData("usecase U\nU --> S[H]", "'S[H]'")]
    [InlineData("usecase U\nU --> S[H*]", "'S[H*]'")]
    public void PlantUmlDescriptionParser_Parse_PseudoStateEnd_NamesTheMark(string body, string mark)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(3, ex.Line);
        Assert.Contains(mark, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the limits fail closed at the statement that crosses them: the elements and notes, the links,
    ///     a text length, and the nesting of containers.
    /// </summary>
    /// <param name="limit">The limit.</param>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line that crosses the limit.</param>
    [Theory]
    [InlineData("MaxNodes", "[A]\n[B]\nnote \"n\" as N", 4)]
    [InlineData("MaxEdges", "[A] --> [B]\n[B] --> [A]\n[A] --> [A]", 4)]
    [InlineData("MaxLabelLength", "[A]\ncomponent \"a name far too long\" as L", 3)]
    [InlineData("MaxNestingDepth", "node A {\nnode B {\nnode C {\n}\n}\n}", 4)]
    [InlineData("MaxNestingDepth", "node A {\nnode B {\n}\n}\narchimate #Business B {\nnode C {\n}\n}", 7)]
    [InlineData("MaxNestingDepth", "node A {\nnode B {\n}\n}\nnode B {\nnode C {\n}\n}", 7)]
    [InlineData("MaxNestingDepth", "[X]\nset separator .\n[a.b.c.D]", 4)]
    public void PlantUmlDescriptionParser_Limits_FailClosedAtTheLine(string limit, string body, int line)
    {
        // Arrange
        var limits = limit switch
        {
            "MaxNodes" => new PlantUmlLimits { MaxNodes = 2 },
            "MaxEdges" => new PlantUmlLimits { MaxEdges = 2 },
            "MaxLabelLength" => new PlantUmlLimits { MaxLabelLength = 10 },
            _ => new PlantUmlLimits { MaxNestingDepth = 2 },
        };

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Parse(body, limits));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.DoesNotContain("PlantUmlLimits", ex.Message, StringComparison.Ordinal);
    }
}
