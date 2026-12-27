using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Unit tests of <see cref="SvekSyntax"/>: the names, the arrow grammar of links, the link statements, the notes,
///     the page texts, and the common statements of the graph diagrams.
/// </summary>
public class SvekSyntaxTests
{
    /// <summary>
    ///     Validates that every decoration PlantUML writes before or after an arrow body is read at its end.
    /// </summary>
    /// <param name="text">The arrow.</param>
    /// <param name="tail">The expected first decoration.</param>
    /// <param name="head">The expected second decoration.</param>
    [Theory]
    [InlineData("<|--", "Extends", "None")]
    [InlineData("^--", "Extends", "None")]
    [InlineData("--|>", "None", "Extends")]
    [InlineData("--^", "None", "Extends")]
    [InlineData("*--", "Composition", "None")]
    [InlineData("--*", "None", "Composition")]
    [InlineData("o--", "Aggregation", "None")]
    [InlineData("--o", "None", "Aggregation")]
    [InlineData("x--", "NotNavigable", "None")]
    [InlineData("--x", "None", "NotNavigable")]
    [InlineData("<--", "Arrow", "None")]
    [InlineData("<_--", "Arrow", "None")]
    [InlineData("-->", "None", "Arrow")]
    [InlineData("--_>", "None", "Arrow")]
    [InlineData("<<--", "ArrowTriangle", "None")]
    [InlineData("-->>", "None", "ArrowTriangle")]
    [InlineData("0--", "Circle", "None")]
    [InlineData("--0", "None", "Circle")]
    [InlineData("@--", "CircleFill", "None")]
    [InlineData("--@", "None", "CircleFill")]
    [InlineData("0)--", "CircleConnect", "None")]
    [InlineData("--(0", "None", "CircleConnect")]
    [InlineData(")--", "Parenthesis", "None")]
    [InlineData("--(", "None", "Parenthesis")]
    [InlineData("#--", "Square", "None")]
    [InlineData("--#", "None", "Square")]
    [InlineData("+--", "Plus", "None")]
    [InlineData("--+", "None", "Plus")]
    [InlineData("--\\\\", "None", "HalfArrowUp")]
    [InlineData("--//", "None", "HalfArrowDown")]
    [InlineData("}--", "Crowfoot", "None")]
    [InlineData("--{", "None", "Crowfoot")]
    [InlineData("}o--", "CircleCrowfoot", "None")]
    [InlineData("--o{", "None", "CircleCrowfoot")]
    [InlineData("|o--", "CircleLine", "None")]
    [InlineData("--o|", "None", "CircleLine")]
    [InlineData("||--", "DoubleLine", "None")]
    [InlineData("--||", "None", "DoubleLine")]
    [InlineData("}|--", "LineCrowfoot", "None")]
    [InlineData("--|{", "None", "LineCrowfoot")]
    [InlineData("<||--", "Redefines", "None")]
    [InlineData("--||>", "None", "Redefines")]
    [InlineData("<|:--", "DefinedBy", "None")]
    [InlineData("--:|>", "None", "DefinedBy")]
    [InlineData("*--o", "Composition", "Aggregation")]
    [InlineData("<-->", "Arrow", "Arrow")]
    public void PlantUmlSvekSyntax_TryReadArrow_EveryDecoration_IsRead(string text, string tail, string head)
    {
        // Act
        var read = SvekSyntax.TryReadArrow(text, 0, out var arrow, out var end);

        // Assert
        Assert.True(read);
        Assert.Equal((Enum.Parse<LinkDecor>(tail), Enum.Parse<LinkDecor>(head), text.Length), (arrow.TailDecor, arrow.HeadDecor, end));
    }

    /// <summary>
    ///     Validates the length and the direction hint of arrows: the body length, one for left and right hints, and the
    ///     dotted and doubled bodies.
    /// </summary>
    /// <param name="text">The arrow.</param>
    /// <param name="length">The expected length.</param>
    /// <param name="direction">The expected hint.</param>
    /// <param name="dotted">Whether the body is dotted.</param>
    /// <param name="doubled">Whether the body is doubled.</param>
    [Theory]
    [InlineData("-", 1, "None", false, false)]
    [InlineData("--", 2, "None", false, false)]
    [InlineData("--->", 3, "None", false, false)]
    [InlineData("-up->", 2, "Up", false, false)]
    [InlineData("-u->", 2, "Up", false, false)]
    [InlineData("-up>", 1, "Up", false, false)]
    [InlineData("-d>", 1, "Down", false, false)]
    [InlineData("-up-->", 3, "Up", false, false)]
    [InlineData("-down->", 2, "Down", false, false)]
    [InlineData("-do->", 2, "Down", false, false)]
    [InlineData("-d->", 2, "Down", false, false)]
    [InlineData("-left->", 1, "Left", false, false)]
    [InlineData("-le->", 1, "Left", false, false)]
    [InlineData("-l->", 1, "Left", false, false)]
    [InlineData("-right-->", 1, "Right", false, false)]
    [InlineData("-ri->", 1, "Right", false, false)]
    [InlineData("-r->", 1, "Right", false, false)]
    [InlineData("..>", 2, "None", true, false)]
    [InlineData("==>", 2, "None", false, true)]
    public void PlantUmlSvekSyntax_TryReadArrow_LengthAndHint_AreRead(string text, int length, string direction, bool dotted, bool doubled)
    {
        // Act
        var read = SvekSyntax.TryReadArrow(text, 0, out var arrow, out _);

        // Assert
        Assert.True(read);
        Assert.Equal((length, Enum.Parse<LinkDirection>(direction), dotted, doubled), (arrow.Length, arrow.Direction, arrow.Dotted, arrow.Doubled));
    }

    /// <summary>
    ///     Validates that a text without an arrow body is not an arrow.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadArrow_NoBody_ReturnsFalse()
    {
        // Act
        var read = SvekSyntax.TryReadArrow("<|", 0, out _, out var end);

        // Assert
        Assert.False(read);
        Assert.Equal(0, end);
    }

    /// <summary>
    ///     Validates a full link statement: the ends, the decoration, a quoted end label, the color, and a label with its
    ///     direction mark.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_FullStatement_IsRead()
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement("Circle *-- \"1..*\" Color #red : uses >"), out var link);

        // Assert
        Assert.True(read);
        Assert.Equal(new SvekName("Circle", SvekNameKind.Plain), link.From);
        Assert.Equal(new SvekName("Color", SvekNameKind.Plain), link.To);
        Assert.Equal((LinkDecor.Composition, LinkDecor.None), (link.Arrow.TailDecor, link.Arrow.HeadDecor));
        Assert.Equal((null, "1..*"), (link.TailLabel, link.HeadLabel));
        Assert.Equal(("uses", LinkLabelArrow.Forward), (link.Label, link.LabelArrow));
        Assert.True(SkinParams.TryParseColor("#red", out var red));
        Assert.Equal(red, link.Color);
        Assert.Equal(2, link.Location.Line);
    }

    /// <summary>
    ///     Validates that the ends are read as PlantUML's regular expression backtracks: a dash between two names is an
    ///     arrow, qualified and quoted names are kept whole.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="from">The expected first end.</param>
    /// <param name="to">The expected second end.</param>
    /// <param name="length">The expected length.</param>
    [Theory]
    [InlineData("A-B", "A", "B", 1)]
    [InlineData("A-->B", "A", "B", 2)]
    [InlineData("geo.Square --> Row", "geo.Square", "Row", 2)]
    [InlineData("a::b ..> c.d", "a::b", "c.d", 2)]
    [InlineData("\"Long name\" --> B", "Long name", "B", 2)]
    [InlineData("A --oB", "A", "oB", 2)]
    [InlineData("A --> \"C d\"", "A", "C d", 2)]
    [InlineData("\"A b\" \"1\" --> \"2\" \"C d\"", "A b", "C d", 2)]
    [InlineData("\"a \u00ABb\u00BB\" -> \u201CC d\u201D #red : x", "a \u00ABb\u00BB", "C d", 1)]
    public void PlantUmlSvekSyntax_TryReadLink_Ends_AreReadWithBacktracking(string text, string from, string to, int length)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out var link);

        // Assert
        Assert.True(read);
        Assert.Equal((from, to, length), (link.From.Text, link.To.Text, link.Arrow.Length));
    }

    /// <summary>
    ///     Validates the shorthand ends of the description and state diagrams, also before a label (a pseudo-state in brackets is not a qualifier).
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="fromKind">The expected kind of the first end.</param>
    /// <param name="from">The expected text of the first end.</param>
    /// <param name="toKind">The expected kind of the second end.</param>
    /// <param name="to">The expected text of the second end.</param>
    [Theory]
    [InlineData("[Web] --> (Login)", "Bracketed", "Web", "Parenthesized", "Login")]
    [InlineData(":User: --> [*]", "Colon", "User", "Star", "")]
    [InlineData("[*] --> Idle", "Star", "", "Plain", "Idle")]
    [InlineData("A[H] --> [H*]", "History", "A", "DeepHistory", "")]
    [InlineData("A --> B[H*]", "Plain", "A", "DeepHistory", "B")]
    [InlineData("Online --> [*] : logout", "Plain", "Online", "Star", "")]
    [InlineData("Paused --> [H] : resume", "Plain", "Paused", "History", "")]
    [InlineData("[H*] --> Editor : back", "DeepHistory", "", "Plain", "Editor")]
    [InlineData("[Web] --> [Db] : sql", "Bracketed", "Web", "Bracketed", "Db")]
    [InlineData("() HTTP - [Web]", "Interface", "HTTP", "Bracketed", "Web")]
    [InlineData("[Web] --> () \"Message Queue\"", "Bracketed", "Web", "Interface", "Message Queue")]
    [InlineData("==b== --> ===c.d===", "Bar", "b", "Bar", "c.d")]
    [InlineData("A <-- ==b== : ==x==", "Plain", "A", "Bar", "b")]
    public void PlantUmlSvekSyntax_TryReadLink_ShorthandEnds_AreRead(string text, string fromKind, string from, string toKind, string to)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out var link);

        // Assert
        Assert.True(read);
        Assert.Equal((new SvekName(from, Enum.Parse<SvekNameKind>(fromKind)), new SvekName(to, Enum.Parse<SvekNameKind>(toKind))), (link.From, link.To));
    }

    /// <summary>
    ///     Validates that a name between colons is the second end of a link only where actors may be: elsewhere it is a
    ///     label that ends with a colon, after the quoted second end.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_NameBetweenColons_IsAnEndOnlyWithActors()
    {
        // Act
        SvekSyntax.TryReadLink(Statement("A --> \"Shop b\" : Order:"), out var label);
        SvekSyntax.TryReadLink(Statement("A --> \"Shop b\" : Order:"), out var actor, description: true);
        var read = SvekSyntax.TryReadLink(Statement("A --> :u:"), out _);

        // Assert
        Assert.Equal((new SvekName("Shop b", SvekNameKind.Quoted), null, "Order:"), (label.To, label.HeadLabel, label.Label));
        Assert.Equal((SvekNameKind.Colon, "Shop b", null), (actor.To.Kind, actor.HeadLabel, actor.Label));
        Assert.False(read);
    }

    /// <summary>
    ///     Validates the business forms of the description diagrams: a slash after a use case or an actor is part of
    ///     the name (<c>(Pay)/</c>, <c>:Clerk:/</c>), and a name in brackets after an arrow is a qualifier only when
    ///     another name follows it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadName_BusinessFormsAndQualifiers_AreRead()
    {
        // Act
        var i = 0;
        SvekSyntax.TryReadName("(Pay)/ x", ref i, out var pay);
        SvekSyntax.TryReadLink(Statement(":Clerk:/ --> (Pay)/"), out var business);
        SvekSyntax.TryReadLink(Statement("A [k] --> [q] B"), out var qualified);

        // Assert
        Assert.Equal((new SvekName("Pay", SvekNameKind.Parenthesized) { Business = true }, 6), (pay, i));
        Assert.Equal((true, true), (business.From.Business, business.To.Business));
        Assert.Equal(("k", "q", "B"), (qualified.TailQualifier, qualified.HeadQualifier, qualified.To.Text));
    }

    /// <summary>
    ///     Validates the styles written in brackets: a color, the line styles, a thickness, and <c>norank</c>.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_BracketStyles_AreApplied()
    {
        // Act
        SvekSyntax.TryReadLink(Statement("A -[#red,dashed]-> B"), out var dashed);
        SvekSyntax.TryReadLink(Statement("A -[hidden]- B"), out var hidden);
        SvekSyntax.TryReadLink(Statement("A -[thickness=3]-> B"), out var thick);
        SvekSyntax.TryReadLink(Statement("A -[bold]up-> B"), out var bold);
        SvekSyntax.TryReadLink(Statement("A -[dotted,norank]-> B"), out var dotted);
        SvekSyntax.TryReadLink(Statement("A -[#red;dashed;thickness=2]-> B"), out var several);
        SvekSyntax.TryReadLink(Statement("A -[thickness=2,dashed,plain]-> B"), out var replaced);

        // Assert
        Assert.True(SkinParams.TryParseColor("#red", out var red));
        Assert.Equal(((LinkStyle?)LinkStyle.Dashed, (Rgba32?)red), (dashed.Arrow.Style, dashed.Arrow.Color));
        Assert.Equal(LinkStyle.Hidden, hidden.Arrow.ResolveStyle(false));
        Assert.Equal(3, thick.Arrow.Thickness);
        Assert.Equal(((LinkStyle?)LinkStyle.Bold, LinkDirection.Up), (bold.Arrow.Style, bold.Arrow.Direction));
        Assert.Equal(((LinkStyle?)LinkStyle.Dotted, true), (dotted.Arrow.Style, dotted.Arrow.NoRank));
        Assert.Null(dotted.Arrow.StyleText);
        Assert.Equal((true, false), (several.Arrow.HasSeveralStyles, dashed.Arrow.HasSeveralStyles));
        Assert.Equal(((LinkStyle?)LinkStyle.Dashed, (Rgba32?)red, (double?)2), (several.Arrow.Style, several.Arrow.Color, several.Arrow.Thickness));

        // A line style takes the thickness before it away, as in PlantUML
        Assert.Equal(((LinkStyle?)LinkStyle.Dashed, (double?)null), (replaced.Arrow.Style, replaced.Arrow.Thickness));
    }

    /// <summary>
    ///     Validates the colors after a semicolon in brackets, each of one more line, and the colors after the second
    ///     end: the line, which a color without a name means and a background does not, the label, and a line style that
    ///     wins over the one in brackets, but not over a hidden link.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_SeveralColors_AreRead()
    {
        // Arrange
        Assert.True(SkinParams.TryParseColor("#red", out var red));
        Assert.True(SkinParams.TryParseColor("#green", out var green));
        Assert.True(SkinParams.TryParseColor("#blue", out var blue));

        // Act
        SvekSyntax.TryReadLink(Statement("A -[#red;#green,#blue;dashed;#blue]-> B"), out var several);
        SvekSyntax.TryReadLink(Statement("A -[bold;#red]-> B"), out var second);
        SvekSyntax.TryReadLink(Statement("A -[bold]-> B #red;line.dotted;text:blue : x"), out var after);
        SvekSyntax.TryReadLink(Statement("A -[hidden]-> B #line:green;line.bold"), out var hidden);
        SvekSyntax.TryReadLink(Statement("A --> B #line.dashed:done"), out var unknown);
        SvekSyntax.TryReadLink(Statement("A --> B #red;back:green"), out var both);
        SvekSyntax.TryReadLink(Statement("A --> B #back:green"), out var back);

        // Assert
        Assert.Equal(((LinkStyle?)LinkStyle.Dashed, (Rgba32?)red), (several.Arrow.Style, several.Arrow.Color));
        Assert.Equal([green, blue, blue], several.Arrow.Colors);
        Assert.Null(second.Arrow.Color);
        Assert.Equal([red], second.Arrow.Colors);
        Assert.Equal(((LinkStyle?)LinkStyle.Dotted, (double?)1), (after.Arrow.Style, after.Arrow.Thickness));
        Assert.Equal((red, blue, "x"), (after.Color!.Value, after.TextColor!.Value, after.Label));
        Assert.Equal(((LinkStyle?)LinkStyle.Hidden, (Rgba32?)green), (hidden.Arrow.Style, hidden.Color));
        Assert.Equal(((LinkStyle?)LinkStyle.Dashed, (string?)null), (unknown.Arrow.Style, unknown.Label));
        Assert.Equal((red, null), (both.Color, back.Color));
    }

    /// <summary>
    ///     Validates the line style of a body without brackets: dashed for a dotted body, bold for a doubled body when
    ///     the diagram draws it bold, and solid otherwise.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_ResolveStyle_Body_DecidesTheStyle()
    {
        // Arrange
        SvekSyntax.TryReadArrow("..>", 0, out var dotted, out _);
        SvekSyntax.TryReadArrow("==>", 0, out var doubled, out _);

        // Act / Assert
        Assert.Equal(LinkStyle.Dashed, dotted.ResolveStyle(false));
        Assert.Equal(LinkStyle.Bold, doubled.ResolveStyle(true));
        Assert.Equal(LinkStyle.Solid, doubled.ResolveStyle(false));
    }

    /// <summary>
    ///     Validates that an item in brackets that is not a style is a located syntax error, also the two colors of a
    ///     gradient.
    /// </summary>
    /// <param name="style">The item.</param>
    [Theory]
    [InlineData("wavy")]
    [InlineData("#red-blue")]
    [InlineData("#red/blue")]
    [InlineData("#red|blue")]
    [InlineData("#red\\blue")]
    public void PlantUmlSvekSyntax_TryReadLink_UnknownStyle_ThrowsLocated(string style)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SvekSyntax.TryReadLink(Statement($"A -[{style}]-> B"), out _));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal((2, 3), (ex.Line, ex.Column));
        Assert.Equal($"'{style}' is not a link style", ex.Message);
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that a color after a link that is not a color is a located syntax error.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_BadColor_ThrowsLocated()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SvekSyntax.TryReadLink(Statement("A --> B #nocolor"), out _));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 2, 9), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that statements that are not links are not read as links.
    /// </summary>
    /// <param name="text">The statement.</param>
    [Theory]
    [InlineData("class A")]
    [InlineData("A")]
    [InlineData("note left of A : x")]
    [InlineData("A --> ")]
    [InlineData("A -> B extra words")]
    public void PlantUmlSvekSyntax_TryReadLink_NotALink_ReturnsFalse(string text)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out _);

        // Assert
        Assert.False(read);
    }

    /// <summary>
    ///     Validates the links that only a description diagram has (PlantUML's <c>CommandLinkElement</c>): a waved body, a
    ///     sign with a large letter, and names whose dots belong to them as long as the arrow keeps one.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="expected">The first end, the first sign, the style and length, the second sign, and the second end.</param>
    [Theory]
    [InlineData("A ~> B", "A None Dotted 1 Arrow B")]
    [InlineData("A ~~ B", "A None Dotted 2 None B")]
    [InlineData("A ~.> B", "A None Dashed 2 Arrow B")]
    [InlineData("A =~> B", "A None Dotted 2 Arrow B")]
    [InlineData("A O--X B", "A Aggregation Solid 2 NotNavigable B")]
    [InlineData("A -up~> B", "A None Dotted 2 Arrow B")]
    [InlineData("A -u0 B", "A None Solid 1 Circle B")]
    [InlineData("A..B", "A. None Dashed 1 None B")]
    [InlineData("A.b.x..>B.c", "A.b.x. None Dashed 1 Arrow B.c")]
    [InlineData("A0)--B", "A0 Parenthesis Solid 2 None B")]
    [InlineData("Ax--B", "Ax None Solid 2 None B")]
    [InlineData("A|o-B", "A CircleLine Solid 1 None B")]
    [InlineData("()A.b..()C", "A.b. None Dashed 1 None C")]
    public void PlantUmlSvekSyntax_TryReadLink_OfADescription_HasItsOwnGrammar(string text, string expected)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out var link, description: true);

        // Assert
        Assert.True(read);
        var arrow = link.Arrow;
        Assert.Equal(expected, $"{link.From.Text} {arrow.TailDecor} {arrow.ResolveStyle(doubledIsBold: true)} {arrow.Length} {arrow.HeadDecor} {link.To.Text}");
    }

    /// <summary>
    ///     Validates that a large <c>X</c> at an arrow is a cross like a small one, but not when it touches the second name:
    ///     there it is its first letter, which PlantUML takes away.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="expected">The first end, both signs, and the second end.</param>
    [Theory]
    [InlineData("A X--> B", "A NotNavigable Arrow B")]
    [InlineData("A --X B", "A None NotNavigable B")]
    [InlineData("X X--X X", "X NotNavigable NotNavigable X")]
    [InlineData("AX--> B", "AX None Arrow B")]
    [InlineData("A X.left.> B", "A NotNavigable Arrow B")]
    [InlineData("A --X", "A None None X")]
    [InlineData("A --Xy", "A None None Xy")]
    [InlineData("A <--X.b", "A Arrow None X.b")]
    [InlineData("A <--X[H]", "A Arrow None X")]
    [InlineData("A --X\"B\"", "A None NotNavigable B")]
    [InlineData("A <--X\"B c\"", "A Arrow NotNavigable B c")]
    public void PlantUmlSvekSyntax_TryReadLink_LargeX_IsACrossOrPartOfAName(string text, string expected)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out var link);

        // Assert
        Assert.True(read);
        Assert.Equal(expected, $"{link.From.Text} {link.Arrow.TailDecor} {link.Arrow.HeadDecor} {link.To.Text}");
    }

    /// <summary>
    ///     Validates what is a link in one kind of diagram only: a waved body, a large letter, and a name with other
    ///     signs or a direction word right before the head.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="description">Whether it is a link of a description diagram, else of the others.</param>
    [Theory]
    [InlineData("A ~> B", true)]
    [InlineData("A --O B", true)]
    [InlineData("A -up> B", false)]
    [InlineData("A -left> B", false)]
    [InlineData("a-b --> c", false)]
    [InlineData("a::b --> c", false)]
    public void PlantUmlSvekSyntax_TryReadLink_OneKindOnly(string text, bool description)
    {
        // Act / Assert
        Assert.Equal(description, SvekSyntax.TryReadLink(Statement(text), out _, description: true));
        Assert.Equal(!description, SvekSyntax.TryReadLink(Statement(text), out _));
    }

    /// <summary>
    ///     Validates that the names of a description link are bounded too: one of <see cref="SvekSyntax.MaxLinkEndParts"/>
    ///     parts is read, one of more parts or a long run of letters that may start an arrow makes no link, at once.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_NamesOfADescription_AreBounded()
    {
        // Arrange
        static string Name(int parts) => string.Join('.', Enumerable.Repeat("a", parts));

        // Act / Assert
        Assert.True(SvekSyntax.TryReadLink(Statement(Name(SvekSyntax.MaxLinkEndParts) + " --> b"), out _, description: true));
        Assert.False(SvekSyntax.TryReadLink(Statement(Name(SvekSyntax.MaxLinkEndParts + 1) + " --> b"), out _, description: true));
        Assert.False(SvekSyntax.TryReadLink(Statement(new string('o', 20_000) + ".!"), out _, description: true));
    }

    /// <summary>
    ///     Validates that the backtracking over the ends of a link is bounded: an end of
    ///     <see cref="SvekSyntax.MaxLinkEndParts"/> parts is read, an end of more parts makes the statement no link, and
    ///     a statement of 20,000 parts is no link (an end never takes more than the bound, so the reader does not try
    ///     every split of the statement).
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_EndsOfManyParts_AreBounded()
    {
        // Arrange
        static string Name(char letter, int parts) => string.Join('-', Enumerable.Repeat(letter.ToString(), parts));
        var atBound = $"{Name('a', SvekSyntax.MaxLinkEndParts)} --> {Name('b', SvekSyntax.MaxLinkEndParts)}";
        var overBound = $"{Name('a', SvekSyntax.MaxLinkEndParts + 1)} --> B";
        var hostile = Name('a', 20_000) + " !";

        // Act
        var readAtBound = SvekSyntax.TryReadLink(Statement(atBound), out var link);
        var readOverBound = SvekSyntax.TryReadLink(Statement(overBound), out _);
        var readHostile = SvekSyntax.TryReadLink(Statement(hostile), out _);

        // Assert
        Assert.True(readAtBound);
        Assert.Equal(Name('a', SvekSyntax.MaxLinkEndParts), link.From.Text);
        Assert.Equal(Name('b', SvekSyntax.MaxLinkEndParts), link.To.Text);
        Assert.False(readOverBound);
        Assert.False(readHostile);
    }

    /// <summary>
    ///     Validates the parts of a link that are rarely used: the weight, the roles, the qualifiers, the address, the
    ///     stereotype, and the sign in the middle.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadLink_RarelyUsedParts_AreRead()
    {
        // Act
        SvekSyntax.TryReadLink(Statement("@2 A [key] /owner -0-> /item [k2] B [[http://example.com]] <<uses>> : x"), out var link);

        // Assert
        Assert.Equal(2, link.Weight);
        Assert.Equal(("owner", "item"), (link.TailRole, link.HeadRole));
        Assert.Equal(("key", "k2"), (link.TailQualifier, link.HeadQualifier));
        Assert.Equal(["uses"], link.Stereotypes);
        Assert.Equal(LinkMiddle.Circle, link.Arrow.Middle);
        Assert.Equal(("x", " x"), (link.Label, link.LabelText));
    }

    /// <summary>
    ///     Validates a role without a blank between it and its arrow or its end: as the regular expression of PlantUML
    ///     goes back from its longest match, the role before an arrow keeps all of the arrow but its last sign, and a
    ///     single letter after an arrow is the end. A role of no letters is none.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="expected">The first end, its role, the arrow, the role of the second end, and that end; or null.</param>
    [Theory]
    [InlineData("A /-- B", "A|-|-||B")]
    [InlineData("A /r-- B : go", "A|r-|-||B")]
    [InlineData("A /r--B", "A|r-|-||B")]
    [InlineData("A \"1\"/r--\"2\"/s B", "A|r-|-|s|B")]
    [InlineData("A /r1--/r2 B", "A|r1-|-|r2|B")]
    [InlineData("A /--> B", "A|-|->||B")]
    [InlineData("A /..|> B", "A|.|.|>||B")]
    [InlineData("A /-[#red]- B", "A|-[#red]|-||B")]
    [InlineData("A /r<-- B", "A|r<-|-||B")]
    [InlineData("A/r-- B", "A/r||--||B")]
    [InlineData("A //-- B", "A|/-|-||B")]
    [InlineData("A --/r B", "A||--|r|B")]
    [InlineData("A --/\"r\"B", "A||--|r|B")]
    [InlineData("A||-/B", "A||||-||/B")]
    [InlineData("A --/B : x", "A||--||/B")]
    [InlineData("A --> /B #red", "A||-->||/B")]
    [InlineData("A --// B", "A||--//||B")]
    [InlineData("A \"1\" /r -- B", "A|r|--||B")]
    [InlineData("A \"1\" /r-- B", null)]
    [InlineData("A \"1\" /-- \"2\" B", null)]
    [InlineData("A --/Foo", null)]
    [InlineData("A --/ B", null)]
    [InlineData("A / -- B", null)]
    [InlineData("A /-B", null)]
    [InlineData("A /=> B", null)]
    [InlineData("A /--", null)]
    public void PlantUmlSvekSyntax_TryReadLink_RoleAtTheArrow_IsReadAsInPlantUml(string text, string? expected)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out var link);

        // Assert
        Assert.Equal(expected, read ? $"{link.From.Text}|{link.TailRole}|{link.Arrow.Text}|{link.HeadRole}|{link.To.Text}" : null);
    }

    /// <summary>
    ///     Validates that an end of a class link may start with a bracket that closes inside the name, as in PlantUML,
    ///     where one that closes at its end is a use case or a component.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="from">The kind and the text of the first end.</param>
    /// <param name="to">The kind and the text of the second end.</param>
    [Theory]
    [InlineData("(5)B --> C", "Plain (5)B", "Plain C")]
    [InlineData("C ..> (5)B.c : x", "Plain C", "Plain (5)B.c")]
    [InlineData("[5]B -- C", "Plain [5]B", "Plain C")]
    [InlineData("(5 --> C", "Plain (5", "Plain C")]
    [InlineData("(5) --> [C]", "Parenthesized 5", "Bracketed C")]
    [InlineData("(A, B) .. C", "Parenthesized A, B", "Plain C")]
    public void PlantUmlSvekSyntax_TryReadLink_BracketInAName_IsPartOfTheClass(string text, string from, string to)
    {
        // Act
        var read = SvekSyntax.TryReadLink(Statement(text), out var link);

        // Assert
        Assert.True(read);
        Assert.Equal((from, to), ($"{link.From.Kind} {link.From.Text}", $"{link.To.Kind} {link.To.Text}"));
        Assert.Equal(link.From.Kind == SvekNameKind.Parenthesized, SvekSyntax.TryReadLink(Statement(text), out _, description: true));
    }

    /// <summary>
    ///     Validates which statements give an element an address, with every word that may be left out, and an element
    ///     that has the name of one of these words.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="name">The name of the element, or null when the statement is another one.</param>
    [Theory]
    [InlineData("url of A is [[http://a.b]]", "A")]
    [InlineData("URL FOR A IS [[http://a.b{tip} x y]]", "A")]
    [InlineData("url A [[http://a.b]]", "A")]
    [InlineData("url of \"A b\" is[[http://a.b]]", "A b")]
    [InlineData("url of p.A [[\"a b\" x]]", "p.A")]
    [InlineData("url of [[http://a.b]]", "of")]
    [InlineData("url of is [[http://a.b]]", "is")]
    [InlineData("url of A is [[http://a.b", null)]
    [InlineData("url of A is [[]]", null)]
    [InlineData("url of A is [[[http://a.b]]]", null)]
    [InlineData("url of A is [[http://a.b]] x", null)]
    [InlineData("url of A", null)]
    [InlineData("url --> A", null)]
    [InlineData("url : [[http://a.b]]", null)]
    [InlineData("curl of A is [[http://a.b]]", null)]
    [InlineData("url", null)]
    public void PlantUmlSvekSyntax_IsUrl_ReadsTheName(string text, string? name)
    {
        // Act
        var isUrl = SvekSyntax.IsUrl(text, out var read);

        // Assert
        Assert.Equal((name is not null, name), (isUrl, isUrl ? read.Text : null));
    }

    /// <summary>
    ///     Validates that the label of a link is split as PlantUML splits it: quoted end labels around the text, and the
    ///     direction marks at its start or end.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_SplitLabel_EndLabelsAndMarks_AreTakenOut()
    {
        // Act
        var both = SvekSyntax.SplitLabel("\"1\" owns \"*\"", true);
        var first = SvekSyntax.SplitLabel("\"1\" owns", true);
        var second = SvekSyntax.SplitLabel("owns \"*\"", true);
        var kept = SvekSyntax.SplitLabel("\"1\" owns \"*\"", false);
        var backward = SvekSyntax.SplitLabel("< contains", true);
        var markOnly = SvekSyntax.SplitLabel(">", true);

        // Assert
        Assert.Equal(("owns", LinkLabelArrow.None, "1", "*"), both);
        Assert.Equal(("owns", LinkLabelArrow.None, "1", (string?)null), first);
        Assert.Equal(("owns", LinkLabelArrow.None, (string?)null, "*"), second);
        Assert.Equal((string?)null, kept.TailLabel);
        Assert.Equal(("contains", LinkLabelArrow.Backward), (backward.Label, backward.Arrow));
        Assert.Equal(((string?)null, LinkLabelArrow.Forward), (markOnly.Label, markOnly.Arrow));
    }

    /// <summary>
    ///     Validates that the stereotype-like parts of a label are written with guillemets as PlantUML writes them:
    ///     <c>&lt;&lt;include&gt;&gt;</c> and <c>&lt;&lt; extend &gt;&gt;</c> (one space taken away on each side), a
    ///     part with a sprite, and not a part over two lines, an empty part, or a part with another bracket.
    /// </summary>
    /// <param name="text">The label.</param>
    /// <param name="expected">The label with guillemets.</param>
    [Theory]
    [InlineData("<<include>>", "\u00ABinclude\u00BB")]
    [InlineData("calls << extend >> later", "calls \u00ABextend\u00BB later")]
    [InlineData("<<  two>>", "\u00AB two\u00BB")]
    [InlineData("<<<a>>", "<\u00ABa\u00BB")]
    [InlineData("<<x <&key> y>>", "\u00ABx <&key> y\u00BB")]
    [InlineData("<<a\\nb>>", "<<a\\nb>>")]
    [InlineData("<<>>", "<<>>")]
    [InlineData("<<a<b>>", "<<a<b>>")]
    [InlineData("a < b >> c", "a < b >> c")]
    public void PlantUmlSvekSyntax_Guillemets_ReplaceStereotypeParts(string text, string expected)
    {
        // Act
        var result = SvekSyntax.Guillemets(text);
        var (label, _, _, _) = SvekSyntax.SplitLabel(text, true);

        // Assert
        Assert.Equal(expected, result);
        Assert.Equal(expected.Trim(), label);
    }

    /// <summary>
    ///     Validates the identifier grammar: the ends of the identifiers at an index, longest first.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_IdentifierEnds_QualifiedName_LongestFirst()
    {
        // Act
        var ends = SvekSyntax.IdentifierEnds("a.b-c d", 0);
        var none = SvekSyntax.IdentifierEnds("-->", 0);

        // Assert
        Assert.Equal([5, 3, 1], ends);
        Assert.Empty(none);
    }

    /// <summary>
    ///     Validates the readers of names, aliases, stereotypes, and colors.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_NameAliasStereotypesColor_AreRead()
    {
        // Arrange
        const string Text = "\"Long name\" as L <<entity>> <<persistent>> #LightBlue {";
        var i = 0;

        // Act
        var named = SvekSyntax.TryReadName(Text, ref i, out var name);
        var aliased = SvekSyntax.TryReadAlias(Text, ref i, out var alias);
        var stereotypes = Stereotype.ReadNames(Text, ref i);
        var color = SvekSyntax.ReadColor(Text, ref i, default);

        // Assert
        Assert.True(named && aliased);
        Assert.Equal((new SvekName("Long name", SvekNameKind.Quoted), "L"), (name, alias));
        Assert.Equal(["entity", "persistent"], stereotypes);
        Assert.True(SkinParams.TryParseColor("#LightBlue", out var lightBlue));
        Assert.Equal(lightBlue, color);
        Assert.Equal('{', Text[i]);
    }

    /// <summary>
    ///     Validates that tags and an address are read with the white space around them, and that a dollar sign
    ///     alone is no tag.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="rest">What is left.</param>
    [Theory]
    [InlineData("$a $b_c #red", "#red")]
    [InlineData("$a<<s>>", "<<s>>")]
    [InlineData("$ x", "$ x")]
    [InlineData("$$ x", "$$ x")]
    [InlineData("$a", "")]
    [InlineData("[[http://a.b{tip} label]] {", "{")]
    [InlineData("$a [[http://a.b]] {", "{")]
    [InlineData("[[[http://a.b]]] {", "[[[http://a.b]]] {")]
    [InlineData("{", "{")]
    public void PlantUmlSvekSyntax_TagsAndAddress_LeaveTheRest(string text, string rest)
    {
        // Arrange
        var i = 0;

        // Act
        SvekSyntax.ReadTags(text, ref i, []);
        SvekSyntax.SkipAddress(text, ref i);

        // Assert
        Assert.Equal(rest, text[i..]);
    }

    /// <summary>
    ///     Validates that only the word and the brace alone open a <c>together</c> block; the rest is a name.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="opens">Whether it opens a block.</param>
    [Theory]
    [InlineData("together {", true)]
    [InlineData("TOGETHER\t{", true)]
    [InlineData("Together{", true)]
    [InlineData("together", false)]
    [InlineData("together N {", false)]
    [InlineData("together \"x\" {", false)]
    [InlineData("together : x {", false)]
    [InlineData("together {}", false)]
    public void PlantUmlSvekSyntax_OpensTogether_IsTheWordAndTheBrace(string text, bool opens) =>
        Assert.Equal(opens, SvekSyntax.OpensTogether(text));

    /// <summary>
    ///     Validates that a hash that is not followed by a color is a located syntax error.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_ReadColor_NotAColor_ThrowsLocated()
    {
        // Arrange
        var i = 0;

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SvekSyntax.ReadColor("#nope", ref i, new PlantUmlLocation(4, 7)));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 4, 7), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates every form of note statement: attached on one line and as a block, attached to the last entity,
    ///     floating on one line and as a block, and on a link.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadNote_EveryForm_IsRead()
    {
        // Arrange
        var statements = Statements(string.Join('\n',
            "note left of A : a note",
            "note bottom of \"B c\" #yellow",
            "line 1",
            "line 2",
            "end note",
            "note right : last",
            "note \"floating\" as N1",
            "note as N2",
            "block",
            "endnote",
            "note top on link #red : on link",
            "note on link",
            "x",
            "end note"));
        var notes = new List<SvekNoteStatement>();

        // Act
        var i = 0;
        while (i < statements.Count)
        {
            Assert.True(SvekSyntax.TryReadNote(statements, ref i, out var note));
            notes.Add(note);
            i++;
        }

        // Assert
        Assert.Equal(7, notes.Count);
        Assert.Equal(((NotePosition?)NotePosition.Left, "A", "a note"), (notes[0].Position, notes[0].Target?.Text, notes[0].Text));
        Assert.Equal(((NotePosition?)NotePosition.Bottom, "B c", "line 1\nline 2"), (notes[1].Position, notes[1].Target?.Text, notes[1].Text));
        Assert.NotNull(notes[1].Colors);
        Assert.Equal(((NotePosition?)NotePosition.Right, "last"), (notes[2].Position, notes[2].Text));
        Assert.Null(notes[2].Target);
        Assert.Equal(("N1", "floating", true), (notes[3].Alias, notes[3].Text, notes[3].IsFloating));
        Assert.Equal(("N2", "block"), (notes[4].Alias, notes[4].Text));
        Assert.Equal((true, (NotePosition?)NotePosition.Top, "on link"), (notes[5].OnLink, notes[5].Position, notes[5].Text));
        Assert.Equal(12, notes[5].Location.Line);
        Assert.Equal((true, (NotePosition?)NotePosition.Bottom, "x"), (notes[6].OnLink, notes[6].Position, notes[6].Text));
    }

    /// <summary>
    ///     Validates that a note block without its end is a located syntax error, and that a statement that does not
    ///     start with <c>note</c> is not a note.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_TryReadNote_UnclosedOrOther_ErrorOrFalse()
    {
        // Arrange
        var unclosed = Statements("note left of A\ntext");
        var other = Statements("notes are here");
        var i = 0;
        var j = 0;

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SvekSyntax.TryReadNote(unclosed, ref i, out _));
        var read = SvekSyntax.TryReadNote(other, ref j, out _);

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 2), (ex.Code, ex.Line));
        Assert.Contains("end note", ex.Hint, StringComparison.Ordinal);
        Assert.False(read);
    }

    /// <summary>
    ///     Validates the direction, and the <c>hide</c> and <c>show</c> statements.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_DirectionHideShow_AreRead()
    {
        // Act
        var leftToRight = SvekSyntax.TryReadDirection("left  to right direction", out var lr);
        var topToBottom = SvekSyntax.TryReadDirection("top to bottom direction", out var tb);
        var other = SvekSyntax.TryReadDirection("left to right", out _);
        var hidden = SvekSyntax.TryReadHideShow(Statement("hide empty   Members"), out var hide);
        var shown = SvekSyntax.TryReadHideShow(Statement("show circle"), out var show);
        var bare = SvekSyntax.TryReadHideShow(Statement("hide"), out _);

        // Assert
        Assert.Equal((true, SvekRankDir.LeftToRight, true, SvekRankDir.TopToBottom, false), (leftToRight, lr, topToBottom, tb, other));
        Assert.Equal((true, false, "empty members"), (hidden, hide.Show, hide.What));
        Assert.Equal((true, true, "circle"), (shown, show.Show, show.What));
        Assert.False(bare);
    }

    /// <summary>
    ///     Validates that the layout skin parameters are read, and that a value that is not a number changes nothing.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSyntax_ReadLayoutSettings_NodesepAndRanksep()
    {
        // Arrange
        var entries = new List<SkinParamEntry>
        {
            new("nodesep", "20"),
            new("classBackgroundColor", "#red"),
            new("RankSep", "70"),
            new("ranksep", "abc"),
            new("linetype", "ortho"),
        };

        // Act
        var (nodeSep, rankSep) = SvekSyntax.ReadLayoutSettings(entries);

        // Assert
        Assert.Equal(((double?)20.0, (double?)70.0), (nodeSep, rankSep));
    }
}
