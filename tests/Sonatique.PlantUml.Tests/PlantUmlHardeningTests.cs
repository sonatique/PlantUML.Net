using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.PlantUmlTestHelpers;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Hardening tests: every limit fails closed, located where the text crosses it, and a seeded mutation fuzzer
///     over the original fixtures only ever sees a drawing or a <see cref="PlantUmlException"/> that is no defect of
///     the library.
/// </summary>
public class PlantUmlHardeningTests
{
    /// <summary>
    ///     Gets the structural limits with a text that crosses each of them and the line it crosses at.
    /// </summary>
    /// <returns>The limit name, its value, the text, and the expected line.</returns>
    public static TheoryData<string, int, string, int> StructuralLimits() => new()
    {
        { "MaxNodes", 2, "@startuml\nparticipant A\nparticipant B\nparticipant C\n@enduml\n", 4 },
        { "MaxNodes", 2, "@startuml\nstart\n:a;\n:b;\n@enduml\n", 4 },
        { "MaxEdges", 1, "@startuml\nA -> B\nB -> A\n@enduml\n", 3 },
        { "MaxEdges", 1, "@startuml\nstart\n:a;\n:b;\n@enduml\n", 2 },
        { "MaxLabelLength", 10, "@startuml\nA -> B : " + new string('x', 40) + "\n@enduml\n", 2 },
        { "MaxLabelLength", 10, "@startuml\nstart\n:" + new string('x', 40) + ";\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\nA -> B\nmainframe " + new string('x', 40) + "\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\nstart\n:a;\nlegend top\nx\n" + new string('x', 40) + "\nend legend\n@enduml\n", 4 },
        { "MaxNestingDepth", 1, "@startuml\nalt one\nalt two\nA -> B\nend\nend\n@enduml\n", 3 },
        { "MaxNestingDepth", 1, "@startuml\nstart\nif (a) then\nif (b) then\n:x;\nendif\nendif\n@enduml\n", 4 },
        { "MaxNodes", 2, "@startuml\nclass A\nclass B\nclass C\n@enduml\n", 4 },
        { "MaxEdges", 1, "@startuml\nA <|-- B\nB *-- C\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\nclass A {\n+ " + new string('x', 40) + "\n}\n@enduml\n", 3 },
        { "MaxNestingDepth", 1, "@startuml\npackage p {\npackage q {\nclass A\n}\n}\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\njson J {\n\"a\": \"" + new string('x', 40) + "\"\n}\n@enduml\n", 3 },
        { "MaxNestingDepth", 1, "@startuml\njson J {\n\"a\": 1,\n\"b\": [2]\n}\n@enduml\n", 4 },
        { "MaxNodes", 2, "@startuml\nstate A\nstate B\nstate C\n@enduml\n", 4 },
        { "MaxEdges", 1, "@startuml\n[*] --> A\nA --> B\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\nstate A : " + new string('x', 40) + "\n@enduml\n", 2 },
        { "MaxNestingDepth", 1, "@startuml\nstate A {\nstate B {\nstate C\n}\n}\n@enduml\n", 3 },
        { "MaxNodes", 2, "@startuml\n[A]\n[B]\n[C]\n@enduml\n", 4 },
        { "MaxEdges", 1, "@startuml\n[A] --> [B]\n[B] ..> I\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\ncomponent \"" + new string('x', 40) + "\" as C\n@enduml\n", 2 },
        { "MaxNestingDepth", 1, "@startuml\nnode A {\nfolder B {\n[C]\n}\n}\n@enduml\n", 3 },
        { "MaxNodes", 2, "@startuml\nactor A\n(U)\n:B:\n@enduml\n", 4 },
        { "MaxEdges", 1, "@startuml\nA --> (U)\n(U) ..> (V) : <<include>>\n@enduml\n", 3 },
        { "MaxLabelLength", 10, "@startuml\nusecase \"" + new string('x', 40) + "\" as U\n@enduml\n", 2 },
        { "MaxNestingDepth", 1, "@startuml\nrectangle A {\npackage B {\n(U)\n}\n}\n@enduml\n", 3 },
        { "MaxNodes", 2, "@startuml\nnode A\nartifact B\nqueue C\n@enduml\n", 4 },
        { "MaxEdges", 1, "@startuml\nnode A\nA --> B\nB ..> C\n@enduml\n", 4 },
        { "MaxLabelLength", 10, "@startuml\nstorage \"" + new string('x', 40) + "\" as S\n@enduml\n", 2 },
        { "MaxNestingDepth", 1, "@startuml\nstack A {\nqueue B {\nfile C\n}\n}\n@enduml\n", 3 },
    };

    /// <summary>
    ///     Validates that a text crossing a structural limit fails while it is read with plantuml-limit-exceeded at the line
    ///     where it crosses it, and is read under the default limits.
    /// </summary>
    /// <param name="limit">The limit.</param>
    /// <param name="value">Its value.</param>
    /// <param name="text">The text.</param>
    /// <param name="line">The expected line.</param>
    [Theory]
    [MemberData(nameof(StructuralLimits))]
    public void PlantUml_Hardening_StructuralLimits_AreLocated(string limit, int value, string text, int line)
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
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, limits));
        PlantUmlDocument.Parse(text);

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(line, ex.Line);
        Assert.Matches($@"more than (the limit of )?{value}\b", ex.Message);
        Assert.DoesNotContain("PlantUmlLimits", ex.Message, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(ex.Hint));
    }

    /// <summary>
    ///     Validates that the length of a text block is the length as written, also with backslashes in it.
    /// </summary>
    /// <param name="before">What opens the block.</param>
    /// <param name="after">What closes the block.</param>
    /// <param name="breaks">The line breaks that belong to the text: an action starts right after its colon.</param>
    [Theory]
    [InlineData("A -> B\nnote right\n", "\nend note")]
    [InlineData("A -> B\nlegend\n", "\nendlegend")]
    [InlineData("start\n:\n", ";", 1)]
    [InlineData("start\nnote right\n", "\nend note")]
    [InlineData("start\n:x;\ntitle\n", "\nend title")]
    [InlineData("class A\nnote right of A\n", "\nend note")]
    [InlineData("class A\nheader\n", "\nendheader")]
    [InlineData("state A\nnote right of A\n", "\nend note")]
    [InlineData("component A [\n", "\n]")]
    [InlineData("component A\nnote as N\n", "\nend note")]
    public void PlantUml_Hardening_BlockLength_IsAsWritten(string before, string after, int breaks = 0)
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxLabelLength = 12 };
        string Text(int count) => "@startuml\n" + before + new string('\\', count - 1) + "x" + after + "\n@enduml\n";

        // Act
        PlantUmlDocument.Parse(Text(12 - breaks), limits);
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(Text(13 - breaks), limits));

        // Assert
        Assert.Equal("a text is 13 characters long, more than the limit of 12", ex.Message);
    }

    /// <summary>
    ///     Validates that a number too large to compute with is treated like any other number out of range: refused at its
    ///     line, or not used.
    /// </summary>
    /// <param name="text">The text, with # for the number.</param>
    /// <param name="line">The line of the error, or 0 for a drawing.</param>
    /// <param name="digits">How many digits the number has.</param>
    [Theory]
    [InlineData("class A\n@# A --> B", 3)]
    [InlineData("class A\n@# A --> B", 3, 308)]
    [InlineData("class A\n@# A --> B\n@# A -> B", 0, 100)]
    [InlineData("class A\n@# A -() C", 0)]
    [InlineData("[A]\n@# [A] --> [B]", 3)]
    [InlineData("[A]\n@# A -() C", 3)]
    [InlineData("(U)\n@# A --> (U)", 3)]
    [InlineData("state A\n@# A --> B", 3)]
    [InlineData("class A\nA -[thickness=#]-> B", 3)]
    [InlineData("[A]\n[A] -[thickness=#]-> [B]", 3)]
    [InlineData("state A\nA -[thickness=#]-> B", 3)]
    [InlineData("class A\nA -[len=#]-> B", 3)]
    [InlineData("skinparam nodesep #\nskinparam ranksep #\nclass A\nA -> B\nA --> C", 0)]
    [InlineData("skinparam arrowThickness #\nskinparam padding #\nclass A\nA --> B", 0)]
    [InlineData("scale #\nclass A", 0)]
    [InlineData("scale 1/#\nclass A", 2)]
    public void PlantUml_Hardening_HugeNumber_IsRefusedAtItsLineOrNotUsed(string text, int line, int digits = 400)
    {
        // Arrange
        text = "@startuml\n" + text.Replace("#", new string('9', digits), StringComparison.Ordinal) + "\n@enduml\n";

        // Act
        var svg = string.Empty;
        var ex = Record.Exception(() => svg = PlantUmlDiagram.ToSvg(text));

        // Assert
        Assert.Equal(line, ex is null ? 0 : Assert.IsType<PlantUmlException>(ex).Line);
        Assert.Equal(line == 0, svg.Length > 0);
        Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a text over the size limit is refused before any work, and that a macro that grows the text
    ///     past the limit is refused after preprocessing.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_TextSize_IsRefused()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxTextSize = 200 };
        var huge = "@startuml\n" + string.Concat(Enumerable.Repeat("A -> B : hello\n", 100)) + "@enduml\n";
        var growing = "@startuml\n!define X " + new string('y', 150) + "\nA -> B : X\nA -> B : X\n@enduml\n";

        // Act / Assert
        foreach (var text in new[] { huge, growing })
        {
            var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, limits));
            Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 0, 0), (ex.Code, ex.Line, ex.Column));
        }
    }

    /// <summary>
    ///     Validates that the layout work fails closed with a located plantuml-limit-exceeded error.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_LayoutWork_FailsClosed()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", "08-fork.puml"));
        var activity = PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 50 });

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => activity.LayoutScene());

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.True(ex.Line > 0);
    }

    /// <summary>
    ///     Validates that the layout work of a dense class diagram is bounded: a small budget fails closed with a located
    ///     plantuml-limit-exceeded error, and the default budget lays it out.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_DenseClassGraph_LayoutWorkIsBounded()
    {
        // Arrange
        var links = Enumerable.Range(0, 60).SelectMany(i => new[] { $"C{i} --> C{(i * 7 + 3) % 60}\n", $"C{i} ..> C{(i * 11 + 5) % 60}\n" });
        var text = "@startuml\npackage p {\nclass C0\n}\n" + string.Concat(links) + "@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 1000 }).LayoutScene());
        var size = PlantUmlDocument.Parse(text).LayoutScene().ViewBox;

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(2, ex.Line);
        Assert.True(size.Width >= 1 && size.Height >= 1);
    }

    /// <summary>
    ///     Validates that the search for the ways and labels of links without a rank is counted as what it costs, every
    ///     line that a label is compared with, so that a hostile text is refused soon: 250 of them between 150 classes
    ///     are more than 20,000,000 units of work, and the default budget lays them out.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_LinksWithoutRank_LayoutWorkCountsTheirSearch()
    {
        // Arrange
        var tree = string.Concat(Enumerable.Range(1, 149).Select(i => $"C{(i - 1) / 2} --> C{i}\n"));
        var links = string.Concat(Enumerable.Range(0, 250).Select(i => $"C{i % 150} -[norank]-> C{((i * 7) + 3) % 150} : label {i}\n"));
        var text = "@startuml\nclass C0\n" + tree + links + "@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 20_000_000 }).LayoutScene());
        var size = PlantUmlDocument.Parse(text).LayoutScene().ViewBox;

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.True(size.Width >= 1 && size.Height >= 1);
    }

    /// <summary>
    ///     Validates that a class diagram with 300 links between 60 classes, each with a label and a cardinality at both
    ///     ends, is drawn with four fifths of the default budget: a label is compared only with the lines that it can reach.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_ManyLabelledLinks_AreDrawn()
    {
        // Arrange
        var links = string.Concat(Enumerable.Range(0, 300).Select(i => $"C{i % 60} \"1\" --> \"0..*\" C{((i * 7) + 3 + (i / 60)) % 60} : label {i}\n"));

        // Act
        var size = PlantUmlDocument.Parse("@startuml\nscale 0.5\n" + links + "@enduml\n", new PlantUmlLimits { MaxLayoutWork = 40_000_000 }).LayoutScene().ViewBox;

        // Assert
        Assert.True(size.Width >= 1 && size.Height >= 1);
    }

    /// <summary>
    ///     Validates that a class with many equal links, to another class or to itself, is drawn with the default limits:
    ///     the arcs of the first are closer when there are many, and the loops cost what their search takes.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="count">How many times it is there.</param>
    [Theory]
    [InlineData("A --> B", 165)]
    [InlineData("A \"1\" --> \"2\" A : a label", 200)]
    public void PlantUml_Hardening_ManyEqualLinks_AreDrawn(string link, int count) =>
        Assert.Contains("</svg>", PlantUmlDiagram.ToSvg($"@startuml\nclass A\n{string.Concat(Enumerable.Repeat(link + "\n", count))}@enduml\n"));

    /// <summary>
    ///     Validates that the default budget stops the graphs that cost most, each in another stage of the layout, before
    ///     they take much memory. Without the factors of the charges two of them took 7 and 16 GB, and the others were not
    ///     refused at all.
    /// </summary>
    /// <param name="body">The text between the start and the end line.</param>
    /// <param name="line">The line that the error names.</param>
    [Theory]
    [MemberData(nameof(HostileGraphs))]
    public void PlantUml_Hardening_HostileGraphs_AreRefusedSoon(string body, int line)
    {
        // Act
        var (error, bytes) = OnSmallStack(token => PlantUmlDocument.Parse($"@startuml\n{body}@enduml\n", cancellationToken: token).LayoutScene(token));

        // Assert
        var ex = Assert.IsType<PlantUmlException>(error);
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, line, "the diagram needs too much work to lay out"), (ex.Code, ex.Line, ex.Message));
        Assert.InRange(bytes, 0, 1_200_000_000);
    }

    /// <summary>
    ///     Gets the texts of <see cref="PlantUml_Hardening_HostileGraphs_AreRefusedSoon"/>.
    /// </summary>
    /// <returns>The texts with the line that the error names.</returns>
    public static TheoryData<string, int> HostileGraphs()
    {
        var random = new Random(1);
        string Links(int count, Func<string> from, Func<string> to) => string.Concat(Enumerable.Range(0, count).Select(_ => $"{from()} --> {to()}\n"));
        static string Each(int count, Func<int, string> text) => string.Concat(Enumerable.Range(0, count).Select(text));
        return new TheoryData<string, int>
        {
            // One long arrow out of nested packages, and one beside many short ways
            { Each(30, i => $"package P{i} {{\nclass A{i}\n") + Each(30, _ => "}\n") + Each(30, i => $"A{i} --> z\n") + $"A0 {new string('-', 1_000)}> z\n", 2 },
            { $"class a\na {new string('-', 2_000)}> b\n" + Each(245, i => $"a --> x{i}\nx{i} --> b\n"), 2 },

            // Many containers: one box in each, 16 in each, and links from the containers to the boxes
            { Each(200, i => $"frame F{i} {{\nrectangle c{i}\n}}\n") + Links(500, () => $"c{random.Next(200)}", () => $"c{random.Next(200)}"), 2 },
            {
                Each(60, i => $"rectangle C{i} {{\n{Each(16, k => $"rectangle c{i}x{k}\n")}}}\n")
                + Links(499, () => $"c{random.Next(60)}x{random.Next(16)}", () => $"c{random.Next(60)}x{random.Next(16)}"),
                2
            },
            { Each(200, i => $"package P{i} {{\nclass c{i}\nclass d{i}\n}}\n") + Links(500, () => $"P{random.Next(200)}", () => $"{"cd"[random.Next(2)]}{random.Next(200)}"), 2 },

            // Links with corners back to a port, each round the cluster of the port
            {
                "skinparam linetype polyline\n" + Each(40, i => $"rectangle C{i} {{\nportin p{i}\nrectangle i{i}\n}}\n")
                + Links(400, () => $"i{random.Next(40)}", () => $"p{random.Next(40)}"),
                3
            },
        };
    }

    /// <summary>
    ///     Validates that the layout work of a dense state diagram with nested composite states is bounded: a small budget
    ///     fails closed with a located plantuml-limit-exceeded error, and the default budget lays it out.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_DenseStateGraph_LayoutWorkIsBounded()
    {
        // Arrange
        var inner = string.Concat(Enumerable.Range(0, 30).Select(i => $"S{i} --> S{(i * 7 + 3) % 30} : e{i}\n"));
        var text = "@startuml\nstate Outer {\nstate Inner {\n[*] --> S0\n" + inner + "}\n--\n[*] --> T\n}\n[*] --> Outer\n@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 1000 }).LayoutScene());
        var size = PlantUmlDocument.Parse(text).LayoutScene().ViewBox;

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(2, ex.Line);
        Assert.True(size.Width >= 1 && size.Height >= 1);
    }

    /// <summary>
    ///     Validates that the layout work of a dense component diagram with nested containers is bounded: a small budget
    ///     fails closed with a located plantuml-limit-exceeded error, and the default budget lays it out.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_DenseComponentGraph_LayoutWorkIsBounded()
    {
        // Arrange
        var members = string.Concat(Enumerable.Range(0, 20).Select(i => $"[C{i}]\n"));
        var links = string.Concat(Enumerable.Range(0, 40).Select(i => $"[C{i % 20}] --> I{(i * 7 + 3) % 25}\n"));
        var text = "@startuml\nnode Server {\nfolder Inner {\n" + members + "}\n}\n" + links + "@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 1000 }).LayoutScene());
        var size = PlantUmlDocument.Parse(text).LayoutScene().ViewBox;

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(2, ex.Line);
        Assert.True(size.Width >= 1 && size.Height >= 1);
    }

    /// <summary>
    ///     Validates that a use case diagram with many actors and use cases in a boundary is bounded: a small layout
    ///     budget fails closed with a located plantuml-limit-exceeded error, and the default budget lays it out,
    ///     with the ellipse of a use case of more than a thousand lines (the longest text the default limits allow)
    ///     holding every line.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_DenseUseCaseGraph_LayoutWorkIsBounded()
    {
        // Arrange
        var members = string.Concat(Enumerable.Range(0, 20).Select(i => $"usecase U{i}\n"));
        var links = string.Concat(Enumerable.Range(0, 40).Select(i => $"A{(i * 7 + 3) % 15} --> U{i % 20}\n"));
        var text = "@startuml\nrectangle Shop {\n" + members + "}\n" + links + "@enduml\n";
        var tall = PlantUmlDocument.Parse("@startuml\nusecase \"" + string.Concat(Enumerable.Repeat("a\\n", 1300)) + "\" as T\nactor A\nA --> T\n@enduml\n");

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, new PlantUmlLimits { MaxLayoutWork = 1000 }).LayoutScene());
        var size = PlantUmlDocument.Parse(text).LayoutScene().ViewBox;
        var tallSize = tall.LayoutScene().ViewBox;

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal(2, ex.Line);
        Assert.True(size.Width >= 1 && size.Height >= 1);

        // the ellipse holds all 1300 lines (14-pixel font)
        Assert.True(tallSize.Height >= 18200, $"height {tallSize.Height}");
    }

    /// <summary>
    ///     Validates that large diagrams within the limits render: a long chain of actions, blocks nested at the
    ///     nesting limit, and many participants.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_LargeDiagramsWithinTheLimits_Render()
    {
        // Arrange
        var chain = "@startuml\nstart\n" + string.Concat(Enumerable.Range(0, 400).Select(i => $":step {i};\n")) + "stop\n@enduml\n";
        var nested = "@startuml\nstart\n" + string.Concat(Enumerable.Range(0, 32).Select(i => $"if (t{i}) then (yes)\n")) + ":deep;\n" +
                     string.Concat(Enumerable.Repeat("endif\n", 32)) + "stop\n@enduml\n";
        var wide = "@startuml\n" + string.Concat(Enumerable.Range(0, 200).Select(i => $"P{i} -> P{i + 1} : m\n")) + "@enduml\n";

        // Act
        var sizes = new[] { chain, nested, wide }.Select(t => PlantUmlDocument.Parse(t).LayoutScene().ViewBox).ToList();

        // Assert
        Assert.All(sizes, s => Assert.True(s.Width >= 1 && s.Height >= 1));
        Assert.True(sizes[0].Height > sizes[0].Width);
        Assert.True(sizes[2].Width > sizes[2].Height);
    }

    /// <summary>
    ///     Validates with a seeded mutation fuzzer over the original fixtures (truncated texts, deleted ranges, inserted
    ///     tokens, duplicated and swapped lines, unbalanced blocks) that every text ends in a drawing or in a
    ///     <see cref="PlantUmlException"/> that is no defect of the library, whose reason is one line without the name
    ///     of a limit.
    /// </summary>
    [Fact]
    public void PlantUml_Hardening_MutatedFixtures_AreDrawnOrRefused()
    {
        // Arrange
        string[] tokens =
        [
            "->", "-->", "<-", "->>", "-[#red]->", "++", "--", "**", ":", ";", "|", "|Lane|", "(", ")", "{", "}", "[", "]", "#", "#red",
            "| a |", "\n|= a |<#red> b|\n<#red,blue>|c|\n", "<&star>", "<#red&heart*2>", "<:smile:>", "<r>",
            "start\n", "stop\n", "end\n", "if (x) then (yes)\n", "else (no)\n", "elseif (y) then\n", "endif\n", "while (w)\n",
            "endwhile\n", "repeat\n", "repeat while (r)\n", "backward :b;\n", "fork\n", "fork again\n", "end fork\n", "end merge\n",
            "split\n", "split again\n", "end split\n", "partition P {\n", "detach\n", "kill\n", "note left\n", "end note\n",
            "floating note right: n\n", "(A)\n", "alt x\n", "else\n", "loop\n", "group g\n", "box \"b\"\n", "end box\n",
            "activate A\n", "deactivate A\n", "return r\n", "autonumber 10 5\n", "== d ==\n", "...\n", "||45||\n", "legend\n",
            "endlegend\n", "title t\n", "skinparam activityBackgroundColor #00FF00\n", "skinparam {\n", "!define X Y\n",
            "!$v = \"w\"\n", "$v", "!if 1\n", "!endif\n", "!include x.iuml\n", "!include <C4/C4>\n", "@startuml\n", "@enduml\n",
            "\"", "'", "/'", "'/", "\\\n", "**bold**", "<color:red>", "\t", "\n\n", " ",
            "<back:red>", "<w:blue>", "<sup>", "</sup>", "<space:9999999>", "<plain>", "~~", "[[http://a b]]", "[[", "]]", "&#8734;", "<math>",
            "<|--", "*--", "o--", "..>", "--|>", "-up->", "-[hidden]-", "\"1..*\"", "class X {\n", "interface I\n", "enum E {\n",
            "object o {\n", "map m {\n", "k => v\n", "package P {\n", "namespace N {\n", "note left of A\n", "note on link\n",
            "note \"n\" as N\n", "hide empty members\n", "show circle\n", "--\n", ".. t ..\n", "==\n", "+ x : int\n", "{static}", "<<S>>",
            "<T>", "A : field\n", "left to right direction\n", "together {\n", "a.b.C", "::",
            "[*]", "[H]", "[H*]", "X[H]", "state S {\n", "state \"L\" as S\n", "||\n", "<<choice>>", "<<fork>>", "<<end>>",
            "hide empty description\n", "S : text\n", "end state\n", "-left->", "-[dashed]->",
            "[C]", "() I", "(U)", ":A:", "component C [\n", "]\n", "node N {\n", "component K {\n", "port p\n", "--(", ")--",
            "0)--", "-(0)-", "==>", "<<svc>>", "as \"x\"", "artifact X\n", "cloud C\n", "database D\n", "rectangle {\n",
            "actor/ B\n", "usecase/ W\n", "(U)/", ":A:/", ": <<include>>", ": <<extend>>", "usecase \"a\\nb\" as M\n", ":Guest:\n",
            "storage S {\n", "stack K {\n", "queue Q {\n", "hexagon H {\n", "file F {\n", "artifact A {\n", "person P\n", "boundary B\n",
            "control C\n", "entity E\n", "collections C\n", "label L\n", "agent A\n", "circle O\n", "action X\n", "process P {\n",
        ];
        var random = new Random(20261118);
        var folders = new[] { "sequence", "activity", "class", "object", "state", "usecase", "component", "deployment" };
        var fixtures = folders
            .SelectMany(f => Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", f), "*.puml"))
            .Concat(Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Gallery"), "plantuml-*.puml"))
            .Order(StringComparer.Ordinal)
            .Select(File.ReadAllText)
            .ToList();
        var unexpected = new List<string>();

        // Act
        foreach (var fixture in fixtures)
        {
            for (var round = 0; round < 24; round++)
            {
                var text = Mutate(fixture, tokens, random);
                var problem = Exercise(text);
                if (problem is not null)
                {
                    unexpected.Add($"{problem}\n--- text ---\n{text}");
                }
            }
        }

        // Assert
        Assert.True(fixtures.Count >= 60);
        Assert.True(unexpected.Count == 0, $"{unexpected.Count} defects, the first: {unexpected.FirstOrDefault()}");
    }

    /// <summary>
    ///     Draws a text and checks how it ends. An inner exception is a defect of the library; a refusal has no place
    ///     only for the size of the text or of the drawing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>A description of an outcome that is a defect, or null.</returns>
    private static string? Exercise(string text)
    {
        try
        {
            PlantUmlDiagram.ToSvg(text);
            return null;
        }
        catch (PlantUmlException ex)
        {
            var refused = ex.Code switch
            {
                PlantUmlDiagnosticCodes.RenderFailed or PlantUmlDiagnosticCodes.LimitExceeded => true,
                _ => ex.Line > 0 && ex.Column > 0 && !string.IsNullOrEmpty(ex.Hint),
            };
            var readable = !ex.Message.Contains('\n') && !ex.Message.Contains("PlantUmlLimits", StringComparison.Ordinal);
            return refused && readable && ex.InnerException is null ? null : $"defect: {ex.Code} at {ex.Line}:{ex.Column} {ex}";
        }
        catch (Exception ex)
        {
            return $"undocumented {ex.GetType().Name}: {ex}";
        }
    }

    /// <summary>
    ///     Validates that a program without an end, or one that grows, is refused on a small stack with little memory.
    /// </summary>
    /// <param name="name">The name of the program.</param>
    /// <param name="words">The reason.</param>
    /// <param name="megabytes">
    ///     The most that it allocates. It is more than 300 for the forms that use the whole budget of work with lines that
    ///     are gone at once: a lower bound would need units that refuse long programs which people write.
    /// </param>
    [Theory]
    [InlineData("endless loop", "the loops go back more than 999 times")]
    [InlineData("1,000 lines in 1,000 turns", "the diagram is longer than the limit of 50000 characters after preprocessing")]
    [InlineData("1,000 values in 1,000 turns", "the text needs too much work to expand", 550)]
    [InlineData("a procedure that calls itself twice", "more than 200 calls stand inside each other")]
    [InlineData("a procedure that calls itself twice, 190 deep", "the text needs too much work to expand", 550)]
    [InlineData("doubled text", "a value is longer than the limit of 50000 characters")]
    [InlineData("doubled JSON", "a value is longer than the limit of 50000 characters")]
    [InlineData("JSON with 46,000 blanks in a line of a loop", "the JSON value that starts here is still open, and its lines are longer than the limit of 200000 characters before preprocessing")]
    [InlineData("30 macros that use the last one twice", "a value is longer than the limit of 50000 characters")]
    [InlineData("30 macros without a text", "the text needs too much work to expand", 550)]
    [InlineData("files that include each other", "more than 32 files and parts stand inside each other")]
    [InlineData("files that include each other twice, 31 deep", "the text needs too much work to expand", 450)]
    [InlineData("1,000 files", "the diagram asks for more than 100 files")]
    [InlineData("5,000 functions of one name", "more than 200 calls stand inside each other")]
    [InlineData("5,000 functions of one name in 990 turns", "the text needs too much work to expand", 950)]
    [InlineData("50,000 signs", "the diagram is longer than the limit of 50000 characters after preprocessing")]
    public void PlantUmlHardening_EndlessOrGrowingProgram_IsRefused(string name, string words, int megabytes = 300)
    {
        // Arrange
        const string Loop = "!$i = 0\n!while $i < 990\n!$i = $i + 1\n";
        var text = name switch
        {
            "endless loop" => "!while 1\n!endwhile",
            "1,000 lines in 1,000 turns" => $"{Loop}{Repeat("A -> B : $i\n", 1_000)}!endwhile",
            "1,000 values in 1,000 turns" => $"!$x = 0\n{Loop}{Repeat("!$x = $x + $i\n", 1_000)}!endwhile",
            "a procedure that calls itself twice" => "!procedure $p()\n$p()\n$p()\n!endprocedure\n$p()",
            "a procedure that calls itself twice, 190 deep" => "!procedure $p($n)\n!if $n > 0\n$p($n - 1)\n$p($n - 1)\n!endif\n!endprocedure\n$p(190)",
            "doubled text" => "!$a = \"ab\"\n!while 1\n!$a = $a + $a\n!endwhile",
            "doubled JSON" => "!$j = {\"a\": 1}\n!while 1\n!$j = %json_add($j, \"x\", $j)\n!endwhile",
            "JSON with 46,000 blanks in a line of a loop" => $"!$j = [\n!foreach $x in [{Repeat("1,", 960)}1]\n{new string(' ', 46_000)}1,\n!endfor\n1]",
            "30 macros that use the last one twice" => $"{Macros("aa")}A -> B : M30(1)",
            "30 macros without a text" => $"{Macros("")}A -> B : M30(1)",
            "files that include each other" => "!include_many a",
            "files that include each other twice, 31 deep" => "!$n = 1\n!include_many c",
            "1,000 files" => $"{Loop}!include f$i\n!endwhile",
            "5,000 functions of one name" => $"{Repeat("!function $f() return $f()\n", 5_000)}A -> B : $f()",
            "5,000 functions of one name in 990 turns" => $"{Loop}{Repeat("!function $f() return 1\n", 5_000)}!endwhile",
            _ => $"A -> B : {new string('$', 50_000)}",
        };

        // Act
        var (error, bytes) = OnSmallStack(token => PlantUmlDiagram.ToSvg($"@startuml\n{text}\n@enduml", File, token));

        // Assert
        var ex = Assert.IsType<PlantUmlException>(error);
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Contains(words, ex.Message, StringComparison.Ordinal);
        Assert.InRange(bytes, 0, megabytes * 1_000_000L);

        static string Repeat(string part, int count) => string.Concat(Enumerable.Repeat(part, count));

        static string Macros(string first) => $"!define M0(a) {first}\n{string.Concat(Enumerable.Range(1, 30).Select(n => $"!define M{n}(a) M{n - 1}(a)M{n - 1}(a)\n"))}";

        static string File(string name) => name switch
        {
            "a" => "!include_many b",
            "b" => "!include_many a",
            "c" => "!$n = $n + 1\n!if $n < 32\n!include_many d\n!include_many d\n!endif\n!$n = $n - 1",
            "d" => "!$n = $n + 1\n!if $n < 32\n!include_many c\n!include_many c\n!endif\n!$n = $n - 1",
            _ => string.Empty,
        };
    }

    /// <summary>
    ///     Validates that the forms which take the most time or memory for their length are charged for it, so that the
    ///     budget of work ends them in time: with fewer units, or more bytes for each, a short text could run for a minute
    ///     or fill the memory.
    /// </summary>
    /// <param name="name">The name of the program.</param>
    /// <param name="units">The least units, each of which stands for at most 40 ns. They are the same on every computer.</param>
    /// <param name="bytes">The most bytes that it allocates for a unit.</param>
    [Theory]
    [InlineData("place of a text that nearly fits everywhere", 650_000)]
    [InlineData("function whose parameter has a long name", 520_000)]
    [InlineData("line of many words behind a '!'", 2_000_000)]
    [InlineData("sign in a line", 800_000)]
    [InlineData("object put into an object again and again", 2_390_000)]
    [InlineData("object with a long key put into again and again", 2_190_000)]
    [InlineData("member that is not there, in a line", 570_000)]
    [InlineData("member that is not there, in an expression", 588_000)]
    [InlineData("long path of names", 400_000, 20)]
    [InlineData("long path of brackets", 2_540_000)]
    [InlineData("many signs to split at", 270_000)]
    [InlineData("long regular expression", 141_000)]
    [InlineData("long set of a regular expression", 456_000)]
    [InlineData("large count of a regular expression", 298_000)]
    [InlineData("many groups of a regular expression", 840_000)]
    [InlineData("lines of a procedure as a text", 291_000)]
    [InlineData("small letters at the end of a word", 115_000)]
    [InlineData("number of many zeros", 230_000)]
    [InlineData("steps of an expression", 220_000)]
    [InlineData("expression in a text", 484_000)]
    [InlineData("names with an empty value", 600_000)]
    [InlineData("JSON with a mistake deep in it", 154_000)]
    [InlineData("list that is written for each use", 1_780_000)]
    [InlineData("list as the name of a variable", 6_290_000)]
    public void PlantUmlHardening_DearForm_PaysForItsWork(string name, long units, int bytes = 50)
    {
        // Arrange
        const string Members = "\"\":1,";
        var text = name switch
        {
            "place of a text that nearly fits everywhere" => $"{Doubled("$a", "a", 14)}{Doubled("$b", "b", 14)}!$p = %substr($a, 0, 16000) + \"cb\"\n!$t = $a + $b\n!$x = %strpos($t, $p)",
            "function whose parameter has a long name" => $"!function $f(${Repeat("b", 40_000)}=1, $a=2) return 1\n{Repeat("!$x = $f($a=1)\n", 100)}",
            "line of many words behind a '!'" => Called(Repeat("!" + Repeat("FINAL ", 1_000) + "\n", 7), 50),
            "sign in a line" => $"!$a = 1\n{Called(Repeat("$", 40_000), 10)}",
            "object put into an object again and again" => $"!$a = {{\"\": {{{Repeat(Members, 5_000)}\"\":1}}}}\n!$b = {{{Repeat("\"\":{},", 100)}\"\":{{}}}}\n!$x = %json_set($a, $b)",
            "object with a long key put into again and again" => $"!$a = {{\"\": {{\"{Repeat("a", 30_000)}\":1}}}}\n!$b = {{{Repeat("\"\":{},", 1_000)}\"\":{{}}}}\n!$x = %json_set($a, $b)",
            "member that is not there, in a line" => $"!$o = {{{Repeat(Members, 8_000)}\"\":1}}\n{Repeat("$o.x ", 100)}",
            "member that is not there, in an expression" => $"!$o = {{{Repeat(Members, 8_000)}\"\":1}}\n{Repeat("!$x = $o.x\n", 100)}",
            "long path of names" => $"!$o = {Repeat("{\"a\":", 31)}1{Repeat("}", 31)}\n{Called($"!log {Repeat($"$o{Repeat(".a", 31)} ", 300)}", 10)}",
            "long path of brackets" => $"!$l = {Repeat("[", 31)}1{Repeat("]", 31)}\n{Called($"!log {Repeat($"$l{Repeat("[0]", 31)} ", 300)}", 10)}",
            "many signs to split at" => $"!$a = \"{string.Concat(Enumerable.Range(0x4E00, 20_000).Select(c => (char)c))}\"\n{Repeat("!$x = %splitstr(\"\", $a)\n", 10)}",
            "long regular expression" => $"!$x = %splitstr_regex(\"\", \"{Repeat("a", 9_900)}\")",
            "long set of a regular expression" => $"!$x = %splitstr_regex(\"\", \"[{Repeat("a", 40_000)}]\")",
            "large count of a regular expression" => Repeat("!$x = %splitstr_regex(\"\", \"a{9900}\")\n", 10),
            "many groups of a regular expression" => $"!$x = %splitstr_regex(\"{Repeat("a", 1_000)}\", \"{Repeat("(?:xy)?", 64)}z\")",
            "lines of a procedure as a text" => $"{Doubled("$n", "a\" + %chr(10) + \"b", 14)}!procedure $p()\na$n\n!endprocedure\n!$x = %retrieve_procedure(\"$p\")",
            "small letters at the end of a word" => $"{Doubled("$a", "\u03A3", 15)}!$x = %lower($a)",
            "number of many zeros" => $"{Doubled("$a", "0", 15)}{Repeat("!$x = %intval($a)\n", 20)}",
            "steps of an expression" => $"!$x = 1{Repeat("<1", 10_000)}",
            "names with an empty value" => $"!$a = \"\"\n{Called(Repeat("$a", 20_000), 5)}",
            "expression in a text" => $"{Doubled("$a", "(", 14)}{Doubled("$b", ")", 14)}!$c = $a + \"1\" + $b\n{Repeat("!$x = %eval($c)\n", 5)}",
            "JSON with a mistake deep in it" => Repeat($"!$x = %str2json(\"{Repeat("[", 31)}x\")\n", 100),
            "list that is written for each use" => $"!$o = {{\"j\": [{Repeat("[],", 15_000)}[]]}}\n{Repeat("!$x = %strpos($o.j, \"\")\n", 100)}",
            "list as the name of a variable" => $"!$o = {{\"j\": [{Repeat("[],", 15_000)}[]]}}\n{Called(Repeat("!$x = %variable_exists($o.j)\n", 100), 1)}",
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
        var used = 0L;

        // Act
        var (error, allocated) = OnSmallStack(token => used = Preprocessor.Run(text, PlantUmlLimits.Default, token).Work.Used);

        // Assert
        Assert.Null(error);
        Assert.InRange(used, units, PlantUmlLimits.Default.MaxLayoutWork);
        Assert.InRange(allocated, 0, bytes * used);

        static string Repeat(string part, int count) => string.Concat(Enumerable.Repeat(part, count));

        static string Doubled(string variable, string value, int times) => $"!{variable} = \"{value}\"\n{Repeat($"!{variable} = {variable} + {variable}\n", times)}";

        static string Called(string body, int count) => $"!function $f()\n{body}\n!return 1\n!endfunction\n{Repeat("!$x = $f()\n", count)}";
    }

    /// <summary>
    ///     Validates that names and signs which are chosen to share one place in a table take no longer than others. Such a
    ///     table looks at all of them for each question, which neither the units nor the bytes show, so this test compares
    ///     the times of two programs with the same work.
    /// </summary>
    /// <remarks>
    ///     The least of several times counts, and a computer that is busy gets half a minute until both programs had a
    ///     quiet moment. With the hashes of .NET alone the first one takes 3 to 300 times as long, however often it runs.
    /// </remarks>
    /// <param name="table">What the table holds.</param>
    [Theory]
    [InlineData("signs to split at")]
    [InlineData("variables")]
    [InlineData("parameters")]
    [InlineData("keys of an object")]
    [InlineData("groups of a regular expression")]
    public void PlantUmlHardening_KeysThatShareAPlace_TakeNoLongerThanOthers(string table)
    {
        // Arrange
        var (chosen, others) = (TextWith(isChosen: true), TextWith(isChosen: false));
        var (least, leastOfOthers) = (TimeSpan.MaxValue, TimeSpan.MaxValue);
        var begin = Stopwatch.GetTimestamp();

        // Act
        for (var i = 0; i < 5 || (least > 2 * leastOfOthers && Stopwatch.GetElapsedTime(begin) < TimeSpan.FromSeconds(30)); i++)
        {
            least = Shorter(least, chosen);
            leastOfOthers = Shorter(leastOfOthers, others);
        }

        // Assert
        Assert.InRange(least / leastOfOthers, 0, 2);

        static TimeSpan Shorter(TimeSpan least, string text)
        {
            var start = Stopwatch.GetTimestamp();
            _ = Preprocessor.Run(text, PlantUmlLimits.Default, default);
            var time = Stopwatch.GetElapsedTime(start);
            return time < least ? time : least;
        }

        string TextWith(bool isChosen)
        {
            // The other names have the same letters in another order
            var names = NamesWithOneHash().Take(100).Select(n => isChosen ? n : n[2..] + n[..2]).ToArray();
            return table switch
            {
                // A set of 919 numbers has 919 places, and U+00E9 is 233
                "signs to split at" => $"!$t = \"{Repeat("\u00e9", 6_000)}\"\n!$s = \"\u00e9{string.Concat(Enumerable.Range(1, 918).Select(i => char.ConvertFromUtf32(233 + (919 * 72) + (isChosen ? 919 * i : i))))}\"\n{Repeat("!$x = %splitstr($t, $s)\n", 5)}",
                "variables" => $"{string.Concat(names.Select(n => $"!{n} = 1\n"))}!log {Repeat(names[0] + " ", 5_000)}",
                "parameters" => $"!function $f({string.Join(',', names.Select(n => n + "=1"))}) return 1\n{Repeat("!$x = $f()\n", 200)}",
                "keys of an object" => $"!$o = {{{string.Join(',', names.Select(n => $"\"{n}\":1"))}}}\n{Repeat("!$x = %json_set($o, $o)\n", 100)}",
                "groups of a regular expression" => $"!$x = %splitstr_regex(\"a\", \"{Repeat("()?", 9)}{Repeat("(){0}", isChosen ? 23 : 0)}{Repeat("()?", 9)}z\")",
                _ => throw new ArgumentOutOfRangeException(nameof(table)),
            };
        }

        static string Repeat(string part, int count) => string.Concat(Enumerable.Repeat(part, count));

        static IEnumerable<string> NamesWithOneHash()
        {
            // The hash of a table of .NET: two halves, each of two letters, of which the second is multiplied before they are
            // added. So for each first half there is one second half that gives zero, and it can be worked out backwards
            const uint Factor = 1_566_083_941;
            const uint Start = (5381 << 16) + 5381;
            var turned = unchecked(BitOperations.RotateLeft(Start, 5) + Start);
            var inverse = Factor;
            for (var i = 0; i < 5; i++)
            {
                inverse = unchecked(inverse * (2 - (Factor * inverse)));
            }

            for (var first = 0x4E00_4E00u; ; first++)
            {
                var second = turned ^ unchecked((0 - (turned ^ first)) * inverse);
                var name = $"{(char)first}{(char)(first >> 16)}{(char)second}{(char)(second >> 16)}";
                if (name.All(c => char.GetUnicodeCategory(c) == UnicodeCategory.OtherLetter))
                {
                    yield return name;
                }
            }
        }
    }

    /// <summary>
    ///     Validates that a cancel ends the reading: in a loop that would go on for days without a limit of work, and in
    ///     the function for the files, which is not called a second time.
    /// </summary>
    [Fact]
    public void PlantUmlHardening_CanceledToken_EndsTheReading()
    {
        // Arrange
        const string Loop = "!$i = 0\n!while $i < 990\n!$i = $i + 1\n";
        const string Days = $"!procedure $p($n)\n{Loop}!if $n > 0\n$p($n - 1)\n!endif\n!endwhile\n!endprocedure\n!include a\n$p(9)";
        using var later = new CancellationTokenSource();
        using var now = new CancellationTokenSource();
        var asked = 0;

        // Act
        var (inLoop, _) = OnSmallStack(_ => Preprocessor.Run(Days, new PlantUmlLimits { MaxLayoutWork = 2_000_000_000 }, later.Token, CancelLater));
        var (inFunction, _) = OnSmallStack(_ => PlantUmlDiagram.ToSvg("@startuml\n!include a\n!include b\nA -> B\n@enduml", CancelNow, now.Token));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(inLoop);
        Assert.IsAssignableFrom<OperationCanceledException>(inFunction);
        Assert.Equal(1, asked);

        string CancelLater(string name)
        {
            later.CancelAfter(20);
            return string.Empty;
        }

        string CancelNow(string name)
        {
            asked++;
            now.Cancel();
            return string.Empty;
        }
    }

    /// <summary>
    ///     Validates that the drawing has only the work that the reading left: a program that uses nine tenths, before a
    ///     diagram that needs about two tenths, is refused, and each of them alone is drawn.
    /// </summary>
    [Fact]
    public void PlantUmlHardening_WorkOfReadingAndDrawing_IsOneBudget()
    {
        // Arrange
        const string Program = "!$i = 0\n!while $i < 800\n!$i = $i + 1\n!endwhile\n";
        var graph = string.Concat(Enumerable.Range(0, 48).Select(i => $"C{i} --> C{((i * 5) + 3) % 48}\n"));
        var limit = Preprocessor.Run(Program + graph, PlantUmlLimits.Default, default).Work.Used * 10 / 9;

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Draw(Program + graph, limit));
        Draw(Program + "class A", limit);
        Draw(graph, limit / 4);

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, "the diagram needs too much work to lay out"), (ex.Code, ex.Message));
        Assert.Throws<PlantUmlException>(() => Draw(graph, limit / 6));

        static void Draw(string text, long work) => _ = PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n", new PlantUmlLimits { MaxLayoutWork = work }).LayoutScene();
    }

    /// <summary>
    ///     Mutates a text: truncates it, deletes a range, inserts a token, duplicates or swaps a line, or flips a
    ///     character, one to three times.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="tokens">The tokens to insert.</param>
    /// <param name="random">The seeded generator.</param>
    /// <returns>The mutated text.</returns>
    private static string Mutate(string text, string[] tokens, Random random)
    {
        var builder = new StringBuilder(text);
        var count = random.Next(1, 4);
        for (var i = 0; i < count; i++)
        {
            var position = random.Next(builder.Length + 1);
            switch (random.Next(6))
            {
                case 0 when builder.Length > 0:
                    builder.Length = position;
                    break;
                case 1 when builder.Length > 0:
                    var start = Math.Min(position, builder.Length - 1);
                    builder.Remove(start, Math.Min(random.Next(1, 16), builder.Length - start));
                    break;
                case 2:
                    builder.Insert(position, tokens[random.Next(tokens.Length)]);
                    break;
                case 3:
                    var lines = builder.ToString().Split('\n');
                    builder.Insert(position, "\n" + lines[random.Next(lines.Length)] + "\n");
                    break;
                case 4:
                    var all = builder.ToString().Split('\n');
                    if (all.Length > 2)
                    {
                        var a = random.Next(all.Length);
                        var b = random.Next(all.Length);
                        (all[a], all[b]) = (all[b], all[a]);
                        builder.Clear().Append(string.Join('\n', all));
                    }

                    break;
                default:
                    if (builder.Length > 0)
                    {
                        var at = Math.Min(position, builder.Length - 1);
                        const string Flips = "(){}[]:;|#!@\"'-<>/\\*x \n";
                        builder[at] = Flips[random.Next(Flips.Length)];
                    }

                    break;
            }
        }

        return builder.ToString();
    }
}
