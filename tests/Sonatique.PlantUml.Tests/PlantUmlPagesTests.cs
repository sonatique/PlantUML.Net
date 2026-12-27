using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using static Sonatique.PlantUml.Tests.PlantUmlTestHelpers;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of the pages of a diagram (<c>newpage</c>): which statements begin one, what each page has, and the bounds.
/// </summary>
public class PlantUmlPagesTests
{
    /// <summary>
    ///     Validates the forms of the statement in a sequence diagram, in any case, and the title of each page.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="title">The title of the page after it, or null.</param>
    [Theory]
    [InlineData("newpage", null)]
    [InlineData("NEWPAGE  ", null)]
    [InlineData("@newpage", null)]
    [InlineData("newpage Second", "Second")]
    [InlineData("NewPage: Second page", "Second page")]
    [InlineData("newpage \t:  \"The **next**\\none\"", "\"The **next**\\none\"")]
    [InlineData("newpage > _", "> _")]
    public void PlantUmlPages_Sequence_StatementGivesTheTitle(string statement, string? title)
    {
        // Arrange
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            // Act
            var document = PlantUmlDocument.Parse($"@startuml\r\ntitle First\r\nA -> B\r\n{statement}\r\nB -> A\r\n@enduml\r\n");

            // Assert
            var page = Assert.Single(((SequenceModel)document.Diagram).Events.OfType<SequencePageBreak>());
            Assert.Equal(title, page.Title?.Text);
            Assert.Equal((2, "First"), (document.LayoutPages().Count, document.Title));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates that <c>ignore newpage</c> counts for the lines after it, and that <c>autonewpage</c> begins no page, as
    ///     in PlantUML.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="pages">The number of pages.</param>
    [Theory]
    [InlineData("A -> B\nignore newpage\nA -> B\nnewpage Two\nA -> B", 1)]
    [InlineData("A -> B\nnewpage\nIgnoreNewpage\nA -> B\nnewpage\nA -> B", 2)]
    [InlineData("autonewpage 1\nA -> B\nA -> B\nA -> B", 1)]
    [InlineData("autonewpage 0\nA -> B\nnewpage\nautonewpage 99999999999999999999\nA -> B", 2)]
    [InlineData("newpage\nA -> B\nnewpage\nnewpage\nnewpage", 5)]
    [InlineData("alt a\nA -> B\nnewpage\nelse b\nloop\nnewpage\nend\nend", 3)]
    public void PlantUmlPages_Sequence_HasThePagesAskedFor(string body, int pages) =>
        Assert.Equal(pages, PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n").LayoutPages().Count);

    /// <summary>
    ///     Validates that the word is a name, a text or a member where PlantUML reads one, and begins no page there.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="texts">The texts that are drawn.</param>
    [Theory]
    [InlineData("newpage -> A : newpage", "A A newpage newpage newpage")]
    [InlineData("participant newpage\nnote over newpage\nnewpage\nend note", "newpage newpage newpage")]
    [InlineData("newpage -> ignore : autonewpage 1", "autonewpage 1 ignore ignore newpage newpage")]
    [InlineData("class A {\nnewpage\n}\nnewpage : Two\nclass ignore", "A C C C Two ignore newpage newpage")]
    [InlineData("[newpage]\n[newpage] --> [ignore] : newpage", "ignore newpage newpage")]
    [InlineData("legend\nnewpage\nend legend\n(newpage)", "newpage newpage")]
    [InlineData("start\n:newpage;\nstop", "newpage")]
    public void PlantUmlPages_Word_IsAName(string body, string texts)
    {
        // Act
        var pages = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n").LayoutPages();

        // Assert
        Assert.Equal(texts, string.Join(' ', Assert.Single(pages).Items.OfType<SceneText>().Select(t => t.Text).Order(StringComparer.Ordinal)));
    }

    /// <summary>
    ///     Validates that every page of a graph diagram is a diagram of its own, also for what is hidden or removed, and that
    ///     the title, the numbers and the type are those of the whole text. ('hide unlinked' looks at all pages of a sequence
    ///     diagram; when it leaves nobody, the text is a graph diagram.)
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="type">The type.</param>
    /// <param name="pages">The texts of each page.</param>
    [Theory]
    [InlineData("title T\nclass A\nnewpage\nclass B", "class", "A C T|B C")]
    [InlineData("package P {\nclass A\npackage Q {\nnewpage\nclass B\n}\nnewpage\n}\nclass E", "class", "A C P Q|B C|C E")]
    [InlineData("class A\nNewPage\nNEWPAGE\nobject A", "class", "A C||A")]
    [InlineData("object O\nnewpage\nmap M {\nk => v\n}", "object", "O|M k v")]
    [InlineData("[A]\nnewpage\n[B]", "component", "A|B")]
    [InlineData("node N {\n[A]\nnewpage\n[A] --> [B]\n}", "component", "A N|A B")]
    [InlineData("(A)\nnewpage\nnode B", "usecase", "A|B")]
    [InlineData("title T\nnewpage\nheader H", "class", "T|H")]
    [InlineData("newpage\nnote \"n\" as N", "class", "|n")]
    [InlineData("class A $x\nclass B\nremove $x\nnewpage\nclass A $x\nclass B", "class", "B C|A B C C")]
    [InlineData("class A $x\nclass B\nnewpage\nremove $x\nclass A $x\nclass B", "class", "A B C C|B C")]
    [InlineData("package P {\nclass A\n}\nremove P\nnewpage\npackage P {\nclass A\n}\nclass E", "class", "|A C C E P")]
    [InlineData("package P {\nclass A\nnewpage\nclass B\n}\nremove B", "class", "A C P|")]
    [InlineData("together {\nclass A\nclass B\n}\nremove A\nnewpage\nclass A", "class", "B C|A C")]
    [InlineData("map M {\nk => v\n}\nM::k --> O\nM -() p\nnewpage\nobject M\nobject O\nM - O\n(M, O) .. Q\nremove M", "object", "C M O k p v|C O Q")]
    [InlineData("\"M::k\" --> O\nnewpage\n\"M::k\" --> O\nclass M {\nk\n}", "class", "C C M::k O|C C M O k")]
    [InlineData("[A]\n[B]\nhide A\nnewpage\n[A]\n[B]", "component", "B|A B")]
    [InlineData("node N {\n[A]\n}\nremove A\nnewpage\n[A] --> [B]\nhide B", "component", "N|A")]
    [InlineData("actor A\nhide unlinked\nnewpage\nactor B", "usecase", "A|B")]
    [InlineData("actor A\nhide unlinked\nnewpage\nparticipant B\nA -> A : m", "sequence", "A A|A A m")]
    [InlineData("box \"P\"\nactor A\nend box\nactor B\nnewpage\nhide unlinked\nB -> B : n", "sequence", "B B|B B n")]
    public void PlantUmlPages_Graph_EachPageIsADiagram(string body, string type, string pages)
    {
        // Act
        var document = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n");

        // Assert
        Assert.Equal(type, document.DiagramType);
        Assert.Equal(pages, string.Join('|', document.LayoutPages().Select(p => string.Join(' ', p.Items.OfType<SceneText>().Select(t => t.Text).Order(StringComparer.Ordinal)))));
    }

    /// <summary>
    ///     Validates that the skin parameters for the layout go on to the pages after them, as in PlantUML, and to the
    ///     diagrams in the texts there. The ones that set a style do not.
    /// </summary>
    /// <param name="body">The statements; <c>#</c> stands for two classes side by side, <c>$</c> for a class that has them in its body.</param>
    /// <param name="pages">Whether the space between the two is wide on each page.</param>
    [Theory]
    [InlineData("skinparam nodesep 100\n#\nnewpage\n#\nnewpage\n#", "wide wide wide")]
    [InlineData("#\nnewpage\nskinparam nodesep 100\n#\nnewpage\nskinparam nodesep 5\n#", "narrow wide narrow")]
    [InlineData("skinparam nodesep 100\n$\nnewpage\n$", "wide wide")]
    [InlineData("$\nnewpage\nskinparam nodesep 100\n$\nnewpage\n$", "narrow wide wide")]
    [InlineData("skinparam {\nnodesep 100\n}\n[A]\n[B]\nnewpage\n[A]\n[B]", "wide wide")]
    public void PlantUmlPages_Graph_LayoutSettingsGoOn(string body, string pages)
    {
        // Arrange
        body = body.Replace("$", "class N {\n{{\n#\n}}\n}", StringComparison.Ordinal).Replace("#", "class A\nclass B", StringComparison.Ordinal);

        // Act
        var scenes = PlantUmlDocument.Parse($"@startuml\nskinparam defaultFontSize 20\n{body}\n@enduml\n").LayoutPages();

        // Assert
        double X(Scene scene, string text) => scene.Items.OfType<SceneText>().First(t => t.Text == text).X;
        Assert.Equal(pages, string.Join(' ', scenes.Select(s => X(s, "B") - X(s, "A") > 110 ? "wide" : "narrow")));
        Assert.All(scenes.Skip(1), s => Assert.Equal(14, s.Items.OfType<SceneText>().First(t => t.Text == "A").Runs[0].Font.Size));
    }

    /// <summary>
    ///     Validates that a setting for the layout that goes on to the next page, or into a diagram in a text, counts there
    ///     as if it were written there, also beside hidden and removed elements and links with <c>norank</c> or a qualifier.
    /// </summary>
    /// <param name="setting">The setting.</param>
    /// <param name="body">The statements of the page and of the nested diagram.</param>
    [Theory]
    [InlineData("skinparam nodesep 90", "class A\nA --> B\nA --> C\nhide B")]
    [InlineData("skinparam ranksep 90", "class A\nclass B $t\nA --> B\nA --> C\nremove $t")]
    [InlineData("skinparam nodesep 90", "class A\nA --> B\nA --> C\nB -[norank]-> C")]
    [InlineData("skinparam ranksep 90", "class A\nA [key] --> B\nA --> C")]
    [InlineData("skinparam nodesep 90", "\"A::x\" --> B\nA --> C\nclass A {\nx\n}")]
    [InlineData("skinparam linetype ortho", "class A\nA --> B\nA --> C\nB --> C\n(A, B) .. D")]
    [InlineData("skinparam linetype polyline", "[A] --> [B]\n[A] --> [C]\n[B] --> [C]")]
    [InlineData("skinparam {\nnodesep 90\n}", "[A]\n[B] $t\nA --> B\nA --> C\nA --> D\nB -[norank]-> C\nhide $t\nremove D")]
    [InlineData("skinparam nodesep 90", "component C {\nportin a\nportin b\nportout c\n[x]\n}\na --> x\nb --> x\nx --> c")]
    [InlineData("skinparam ranksep 90", "component C {\nportin a\nportout c\n[x]\n}\n[y] --> a\na --> x\nx --> c")]
    public void PlantUmlPages_SettingThatGoesOn_IsAsIfWrittenThere(string setting, string body)
    {
        // Act
        var page = Pages($"{setting}\n{body}\nnewpage\n{body}")[1];
        var nested = Pages($"{setting}\nP -> Q\nnote right\n{{{{\n{body}\n}}}}\nend note")[0];

        // Assert
        Assert.Equal(Pages($"{setting}\n{body}")[0], page);
        Assert.NotEqual(Pages(body)[0], page);
        Assert.Equal(Pages($"P -> Q\nnote right\n{{{{\n{setting}\n{body}\n}}}}\nend note")[0], nested);

        static List<string> Pages(string text) =>
            [.. PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n").LayoutPages().Select(PlantUmlTestHelpers.Describe)];
    }

    /// <summary>
    ///     Validates that the numbers of a diagram with pages are those of all pages.
    /// </summary>
    [Fact]
    public void PlantUmlPages_Graph_CountsAllPages()
    {
        // Act
        var document = PlantUmlDocument.Parse("@startuml\ntitle T\nclass A\nclass B\nA --> B : x\nnewpage\ntitle U\npackage P {\nclass A\n}\n@enduml\n");

        // Assert
        Assert.Equal(("T", 3, 1, 1), (document.Title, document.NodeCount, document.EdgeCount, document.SubgraphCount));
    }

    /// <summary>
    ///     Validates that the statement is refused where PlantUML has no pages or reads something else.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A -> B\nnewpage ---", 3, "'newpage ---' is not a sequence diagram statement")]
    [InlineData("A -> B\nnewpages", 3, "'newpages' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nautonewpage", 3, "'autonewpage' is not a sequence diagram statement")]
    [InlineData("A -> B\nautonewpage x", 3, "'autonewpage x' is not a sequence diagram statement")]
    [InlineData("A -> B\nnewpage\nactor A", 4, "the participant 'A' is in use since line 2, so its kind cannot change")]
    [InlineData("A -> B\nignore newpage 2", 3, "'ignore newpage 2' is not a sequence diagram statement")]
    [InlineData("class A\nnewpage Two\nclass B", 3, "'newpage Two' is not a class diagram statement")]
    [InlineData("[A]\nignore newpage\nnewpage", 3, "'ignore newpage' is not a component diagram statement")]
    [InlineData("package P {\nclass A\nnewpage\n}\n}", 6, "'}' closes no package")]
    [InlineData("node N {\n[A]\nnewpage\nnewpage\n}\n}", 7, "'}' closes no container")]
    [InlineData("class A\nnewpage\npackage P {", 4, "the package is not closed")]
    [InlineData("[*] --> A\nnewpage\nA --> [*]", 3, "'newpage' is not drawn")]
    [InlineData("start\n:a;\nnewpage\n:b;", 4, "'newpage' is not an activity diagram statement")]
    [InlineData("newpage\nnewpage", 1, "the diagram has no statement that draws something")]
    public void PlantUmlPages_WrongStatement_IsRefused(string body, int line, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a scale counts for each page of a sequence diagram, and that each page of a graph has its own.
    /// </summary>
    [Fact]
    public void PlantUmlPages_Scale_CountsForAPage()
    {
        // Act
        var sequence = PlantUmlDocument.Parse("@startuml\nscale 100 width\nA -> B\nnewpage\nA -> B\nA -> B\n@enduml\n");
        var graph = PlantUmlDocument.Parse("@startuml\nscale 2\nclass A\nnewpage\nclass A\n@enduml\n").LayoutScene();

        // Assert
        Assert.All(sequence.LayoutPages(), page => Assert.Equal(100, ScenePages.SizeOf(page).Width));
        Assert.Equal((100, 1), (sequence.LayoutScene().ViewBox.Width, graph.Scale));
        Assert.Equal([28, 14], graph.Items.OfType<SceneText>().Where(t => t.Text == "A").Select(t => t.Runs[0].Font.Size));
    }

    /// <summary>
    ///     Validates that a very long diagram is refused at the page that is too much, with little work and on a small stack.
    /// </summary>
    /// <param name="start">The first statements.</param>
    /// <param name="page">The statements of a page.</param>
    /// <param name="count">The number of pages.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The start of the reason.</param>
    [Theory]
    [InlineData("A -> B", "newpage\n", 6_000, 61, "the pages up to this one are more than 8192 pixels high together")]
    [InlineData("class A", "newpage\n", 6_000, 408, "the pages up to this one are more than 8192 pixels high together")]
    [InlineData("class A", "newpage\nclass A\n", 2_100, 4_001, "the pages up to this one have more than 2000 elements and notes or 500 links")]
    [InlineData("[A]", "newpage\n[A] - [B]\n", 600, 1_003, "the pages up to this one have more than 2000 elements and notes or 500 links")]
    [InlineData("A -> B", "newpage\n", 10_000, 0, "the diagram is longer than the limit of 50000 characters after preprocessing")]
    [InlineData("A -> B ++", "group\nnewpage\n", 30, 2, "the layout needs more than 5000 units of work")]
    public void PlantUmlPages_TooMany_AreRefusedAtTheirLine(string start, string page, int count, int line, string reason)
    {
        // Arrange
        var text = $"@startuml\n{start}\n{string.Concat(Enumerable.Repeat(page, count))}{(page.StartsWith("group", StringComparison.Ordinal) ? string.Concat(Enumerable.Repeat("end\n", count)) : string.Empty)}@enduml\n";
        var limits = new PlantUmlLimits { MaxLayoutWork = count == 30 ? 5_000 : PlantUmlLimits.Default.MaxLayoutWork };

        // Act
        var (error, bytes) = OnSmallStack(token => PlantUmlDocument.Parse(text, limits, token).LayoutScene(token));

        // Assert
        var ex = Assert.IsType<PlantUmlException>(error);
        Assert.Equal((line, reason), (ex.Line, ex.Message));
        Assert.InRange(bytes, 0, 100_000_000);
    }

    /// <summary>
    ///     Validates that what every page repeats, the heads and the page texts, is not drawn for pages that have no room, and
    ///     counts as work.
    /// </summary>
    /// <param name="start">The first statements.</param>
    /// <param name="pages">The number of pages.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [MemberData(nameof(LargeHeads))]
    public void PlantUmlPages_LargeHeads_AreRefusedSoon(string start, int pages, int line, string reason)
    {
        // Arrange
        var text = $"@startuml\n{start}{string.Concat(Enumerable.Repeat("newpage\n", pages))}{(start.Contains("{{\nscale", StringComparison.Ordinal) ? "}}\nend note\n" : string.Empty)}@enduml\n";
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var before = GC.GetAllocatedBytesForCurrentThread();

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, cancellationToken: limit.Token).LayoutScene(limit.Token));

        // Assert
        Assert.Equal((line, reason), (ex.Line, ex.Message));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 500_000_000);
    }

    /// <summary>
    ///     Gets the texts of <see cref="PlantUmlPages_LargeHeads_AreRefusedSoon"/>.
    /// </summary>
    public static TheoryData<string, int, int, string> LargeHeads => new()
    {
        { TableHeads(rows: 180, columns: 1), 2_800, 8, TooHigh },
        { $"participant P [\n{string.Concat(Enumerable.Repeat("{{\nclass A\n}}\n", 300))}]\n", 5_000, 904, TooHigh },
        { "scale 0.02\n" + TableHeads(rows: 1, columns: 700), 2_800, 11, TooMuch },
        { $"scale 0.02\nA -> B\nheader {string.Concat(Enumerable.Repeat("|a", 2_000))}|\n", 2_800, 25, TooMuch },
        { $"A -> B\nnote right\n{{{{\nscale 0.02\n{TableHeads(rows: 1, columns: 700)}", 2_800, 14, TooMuch },
    };

    /// <summary>
    ///     Validates that the token stops the drawing between two pages.
    /// </summary>
    [Fact]
    public void PlantUmlPages_Token_StopsThePages()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nheader {{\\nclass A\\n}}\nA -> B\nnewpage\nA -> B\nnewpage\nA -> B\n@enduml\n");
        var header = PlantUmlDocument.Parse("@startuml\nclass A\n@enduml\n").LayoutScene();
        using var time = new CancellationTokenSource();
        var drawn = 0;
        var text = new TextLayout
        {
            DrawNested = (_, _) =>
            {
                // The time is up while the second page is drawn
                if (++drawn == 2)
                {
                    time.Cancel();
                }

                return header;
            },
        };

        // Act
        Assert.Throws<OperationCanceledException>(() => document.Diagram.LayoutPages(new DiagramRenderContext(PlantUmlLimits.Default, text, time.Token)));

        // Assert
        Assert.Equal(2, drawn);
    }

    /// <summary>The reason for pages that have no room.</summary>
    private const string TooHigh = "the pages up to this one are more than 8192 pixels high together";

    /// <summary>The reason for pages that draw too much.</summary>
    private const string TooMuch = "the layout needs more than 50000000 units of work";

    /// <summary>
    ///     Gets six participants whose heads are tables.
    /// </summary>
    private static string TableHeads(int rows, int columns) => string.Concat(Enumerable.Range(0, 6).Select(i =>
        $"participant \"{string.Join("\\n", Enumerable.Repeat(string.Concat(Enumerable.Repeat("|a", columns)) + "|", rows))}\" as P{i}\n"));
}
