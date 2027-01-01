using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.PlantUmlTestHelpers;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of the public function: the same drawing wherever and however it is called.
///     <see cref="Preprocessing.PreprocessorRunTests"/> says what the marks in the comments are, such as B60.
/// </summary>
public class PlantUmlDiagramTests
{
    // The capital I: in Turkish its small letter is not i
    private const string Source = "@startuml\ntitle Ice\nskinparam BackgroundColor IVORY\nscale 1.5\nactor Ida\nIda -> Bob : 1.5 kg\nnote over Ida\none\ntwo\nend note\n@enduml";

    private const string Symbols = "@startuml\nskinparam ARCHIMATEFontColor NAVY\nACTION Ice [\none\ntwo\n]\nPROCESS I {\nARCHIMATE #PHYSICAL Ida [\none\ntwo\n]\nARCHIMATE #IMPLEMENTATION \"I\" as i\n}\n@enduml";

    private const string Frames = "@startuml\nTOGETHER {\nCLASS I\nINTERFACE i\n}\nARTIFACT Ice <<I>> {\nCLASS A\n}\npackage P <<FILE>> {\nCLASS B\n}\nFILE Empty {\n}\nI --> i\n@enduml";

    private const string StateFrames = "@startuml\n[*] --> I\nFRAME I BEGIN\nSTATE i\n}\nSTATE Ice {\n}\n@enduml";

    private const string Together = "@startuml\nACTOR Ida\nTOGETHER {\nINTERFACE I\nTOGETHER {\nFILE i\n[Ice]\n}\n}\nIda --> I\nIda --> i\n@enduml";

    [Theory]
    [InlineData(Source)]
    [InlineData(Symbols)]
    [InlineData(Frames)]
    [InlineData(StateFrames)]
    [InlineData(Together)]
    public void ToSvg_WindowsLineEnds_SameDrawing(string source) =>
        Assert.Equal(PlantUmlDiagram.ToSvg(source), PlantUmlDiagram.ToSvg(source.Replace("\n", "\r\n")));

    [Theory]
    [InlineData("fr-FR", Source)]
    [InlineData("de-DE", Source)]
    [InlineData("tr-TR", Source)]
    [InlineData("tr-TR", Symbols)]
    [InlineData("tr-TR", Frames)]
    [InlineData("tr-TR", StateFrames)]
    [InlineData("tr-TR", Together)]
    public void ToSvg_OtherLanguageOfTheComputer_SameDrawing(string culture, string source)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var expected = PlantUmlDiagram.ToSvg(source);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try { Assert.Equal(expected, PlantUmlDiagram.ToSvg(source)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    // The letter i of 'interface', 'title' and 'set separator' has another capital in Turkish
    [Theory]
    [InlineData("class", "30-names")]
    [InlineData("class", "31-separators")]
    [InlineData("state", "30-dotted-names")]
    [InlineData("state", "35-bars-and-regions")]
    [InlineData("state", "34-entry-and-exit")]
    [InlineData("component", "30-separator")]
    [InlineData("class", "35-hide")]
    [InlineData("class", "36-remove")]
    [InlineData("component", "31-hide-and-remove")]
    [InlineData("state", "33-hide")]
    [InlineData("component", "33-ports")]
    public void ToSvg_NamesInTurkishWithWindowsLineEnds_SameDrawing(string type, string name)
    {
        var source = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", type, name + ".puml"))
            .Replace("set separator", "SET SEPARATOR", StringComparison.Ordinal)
            .Replace("interface", "INTERFACE", StringComparison.Ordinal)
            .Replace("hide", "HIDE", StringComparison.Ordinal)
            .Replace("@unlinked", "@UNLINKED", StringComparison.Ordinal);
        var before = CultureInfo.CurrentCulture;
        var expected = PlantUmlDiagram.ToSvg(source);
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try { Assert.Equal(expected, PlantUmlDiagram.ToSvg(source.ReplaceLineEndings("\r\n"))); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    // '#' is a text with every mark that a function can put into it, in each place of the kind that has a text. The mark of
    // %breakline() divides a line, but between {{ and }}
    [Theory]
    [InlineData("title #\nheader #\nfooter #\ncaption #\nlegend\n#\n|= # | # |\n|_ #\n<code>\n#\n</code>\nend legend\nmainframe #\nparticipant \"#\" as A <<#>>\nparticipant B [\n= #\n----\n#\n]\nbox \"#\"\nactor C\nend box\nautonumber \"0 #\"\nA -> B : #\nnote right : #\nnote over A\n* #\n#\n-- # --\nend note\nalt # [#]\nA -> B ++ : [[http://a.b{#} #]]\nelse #\nreturn #\nend\nref over A : #\nref over A\n#\nend ref\n== # ==\n...#...\nnewpage #\nA -> B : x")]
    [InlineData("title\n#\nend title\n|#|\nstart\n:#;\n:x\n#;\n-> #;\nif (#) then (#)\n:a;\nelseif (#) then (#)\n:b;\nelse (#)\n:c;\nendif\nwhile (#) is (#)\n:d;\nendwhile (#)\nrepeat :#;\nbackward :#;\nrepeat while (#) is (#) not (#)\nswitch (#)\ncase (#)\n:e;\ncase (#)\n:f;\nendswitch\nnote right : #\npartition \"#\" {\n:g;\n}\nnote left\n#\nend note\nstop")]
    [InlineData("class \"#\" as A <<#>> {\n+ #\n# (#) : #\n-- # --\n|_ #\n|# | #|\n}\nclass B<#> {\n* #\n}\npackage \"#\" <<#>> {\nclass C\n}\nA \"#\" --> \"#\" B : #\nnote on link : #\nnote right of A : #\nnote left of A\n#\nend note\nnote \"#\" as N\nenum E {\n#\n}\nB -() \"#\"")]
    [InlineData("object \"#\" as o {\nx = #\n}\no : y = #\nmap \"#\" as m {\n# => #\n}\njson j {\n\"#\": [\"#\", {\"b\": \"#\"}]\n}")]
    [InlineData("state \"#\" as A : #\nA : #\nstate \"#\" as B {\nstate C\n}\nB : #\nA --> B : #\nnote on link\n#\nend note\nnote right of A : #\nnote left of B\n#\nend note")]
    [InlineData("actor \"#\" as A <<#>>\nusecase (#) as U\nusecase V as \"#\n--\n#\"\nrectangle \"#\" {\n(x)\n}\nA \"#\" --> \"#\" U : #\nnote right of A : #")]
    [InlineData("[#] as X\ncomponent Y [\n#\n]\ncomponent \"#\" as Z {\nport \"#\" as p\n}\nX --> Y : #\ninterface \"#\" as I")]
    [InlineData("node \"#\" {\nartifact \"#\" as A\n}\ndatabase \"#\" as D\ncloud \"#\" as C\nqueue \"#\" as Q\nstack \"#\" as S\nfile \"#\" as F\nlabel \"#\" as L\nagent \"#\" as T\nA --> D : #")]
    public void PlantUmlDiagram_ToSvg_LineMarks_AreNeverInTheDrawing(string body)
    {
        var svg = PlantUmlDiagram.ToSvg($"@startuml\n{body.Replace("#", "a\uE100b\uE101c\uE102d{{\uE103}}e\uE110n\uE111f", StringComparison.Ordinal)}\n@enduml");
        Assert.DoesNotContain(svg, c => c is >= '\uE100' and <= '\uE111');
        Assert.Contains(@"e\n", svg, StringComparison.Ordinal);
    }

    // The text begins on the line of its element: the diagram in it is found again by its lines
    [Theory]
    [InlineData('\uE100')]
    [InlineData('\uE101')]
    [InlineData('\uE102')]
    public void PlantUmlDiagram_ToSvg_LineMarkInANestedDiagram_KeepsItsPlaces(char mark)
    {
        var source = $"@startuml\ncomponent C [{{{{\nX -> Y : a{mark}b\nX -> Y : z\n!!bad\n}}}}]\n@enduml";
        Assert.Equal(5, Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(source)).Line);
    }

    // The blanks around these lines are dropped before the lines are read
    [Fact]
    public void PlantUmlDiagram_ToSvg_LineMarkAtTheStartOfAnArchimateLine_IsOneOfABlock() =>
        Assert.Contains(">= x<", PlantUmlDiagram.ToSvg("@startuml\narchimate #APPLICATION R [\n  \uE100= x\n]\n@enduml"), StringComparison.Ordinal);

    [Theory]
    [InlineData("title a\uE100b\uE110n\uE111c")]
    [InlineData("title\na\uE100b\uE110n\uE111c\nend title")]
    public void PlantUmlDiagram_ToSvg_TitleWithLineMarks_IsWrittenWithSigns(string title) =>
        Assert.Contains(@"<title>a\nb\n c</title>", PlantUmlDiagram.ToSvg($"@startuml\n{title}\nA -> B\n@enduml"), StringComparison.Ordinal);

    [Fact]
    public void PlantUmlDiagram_ToSvg_MistakeWithLineMarks_IsQuotedWithSigns()
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\nnope a\uE100b\uE110n\uE111c\n@enduml"));
        Assert.Equal((3, 1, @"'nope a\nb\n c' is not a statement of a sequence diagram"), (ex.Line, ex.Column, ex.Message));
    }

    // Statements in capitals: in Turkish the small letter of I is not i
    [Theory]
    [InlineData("A -> B : one\nCREATE Ida\nA -> Ida : init\nREF OVER A, Ida\ninit\nEND REF")]
    [InlineData("START\nSWITCH (i?)\nCASE (1)\n:I; <<INPUT>>\nCASE (2)\n:i;\nENDSWITCH\nSTOP")]
    [InlineData("CLASS Ida {\ni : int\n}\nIda::i --> B\n(Ida, B) .. Info\nHIDE CIRCLE")]
    [InlineData("OBJECT Ida\nJSON I {\n\"i\": [1, 2]\n}\nIda --> I")]
    [InlineData("STATE I {\nSTATE in <<ENTRYPOINT>>\nSTATE i\nin --> i\n}\ni --> ==IN==")]
    [InlineData("ACTOR Ida\nRECTANGLE I {\nUSECASE (i)\n}\nIda --> (i)\n(Ice)\nREMOVE @UNLINKED")]
    [InlineData("COMPONENT I {\nPORTIN i\n[Ice]\ni --> Ice\n}\n[Ida] --> i")]
    [InlineData("NODE I\nNEWPAGE\nSTORAGE i {\nFILE Ice\n}\nNOTE BOTTOM OF i : in")]
    public void ToSvg_EachKindInTurkishWithWindowsLineEndsOnASmallStack_SameDrawing(string body)
    {
        var source = $"@startuml\n{body}\n@enduml";
        string? drawn = null;
        var (error, _) = OnSmallStack(token =>
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            drawn = PlantUmlDiagram.ToSvg(source.ReplaceLineEndings("\r\n"), token);
        });
        Assert.Null(error);
        Assert.Equal(PlantUmlDiagram.ToSvg(source), drawn);
    }

    [Fact]
    public void ToSvg_ManyAtOnce_SameDrawingsAsOneByOne()
    {
        var sources = new[] { "Fixtures", "Gallery" }
            .SelectMany(folder => Directory.GetFiles(Path.Join(AppContext.BaseDirectory, folder), "*.puml", SearchOption.AllDirectories))
            // (the texts of the preprocessor are compared as texts, and not all of them can be drawn)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}preproc{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(File.ReadAllText)
            .ToArray();
        Assert.Equal(243, sources.Length);
        var oneByOne = sources.Select(source => PlantUmlDiagram.ToSvg(source)).ToArray();

        var atOnce = new string[sources.Length];
        Parallel.For(0, sources.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => atOnce[i] = PlantUmlDiagram.ToSvg(sources[i]));

        Assert.Equal(oneByOne, atOnce);
    }

    [Fact]
    public void ToSvg_FontOutsideTheTable_IsDrawnInTheSansFont() =>
        Assert.Contains("font-family=\"'Liberation Sans', Arial", PlantUmlDiagram.ToSvg("@startuml\nskinparam defaultFontName Montserrat\nA -> B\n@enduml"));

    [Fact]
    public void ToSvg_MarkupInText_IsTextAndNotMarkup()
    {
        var svg = PlantUmlDiagram.ToSvg("@startuml\ntitle </title><script>a()</script>\nA -> B : <a href=\"http://x.test\">&#60; \"q\"\nnote over A : <![CDATA[ ]]> <image href='y'/> [[javascript:a() b]]\n@enduml");

        var elements = XDocument.Parse(svg).Descendants().ToList();
        Assert.All(elements, e => Assert.Contains(e.Name.LocalName, new[] { "svg", "title", "rect", "g", "path", "text", "tspan" }));
        Assert.DoesNotContain(elements.Attributes(), a => a.Name.LocalName is "href" or "src" || a.Name.LocalName.StartsWith("on", StringComparison.Ordinal));
        Assert.Contains("</title><script>a()</script>", elements.Single(e => e.Name.LocalName == "title").Value);
    }

    [Fact]
    public void ToSvg_SideOverTheLimit_IsRefused()
    {
        var wide = string.Concat(Enumerable.Range(0, 150).Select(i => $"participant participant{i}\n"));
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{wide}@enduml"));
        var scaled = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{wide}scale 4\n@enduml"));
        var tiny = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\n scale 0.0001\n@enduml"));

        Assert.Equal((PlantUmlDiagnosticCodes.RenderFailed, 0, 0), (error.Code, error.Line, error.Column));
        Assert.Equal((PlantUmlDiagnosticCodes.RenderFailed, 152, 1), (scaled.Code, scaled.Line, scaled.Column));
        Assert.Equal((PlantUmlDiagnosticCodes.RenderFailed, 3, 2), (tiny.Code, tiny.Line, tiny.Column));
        Assert.All([error, scaled, tiny], e => Assert.Contains("each side must be between 1 and 8192", e.Message));
        PlantUmlDiagram.ToSvg($"@startuml\n{wide}scale max 8000 width\n@enduml");
    }

    [Fact]
    public void ToSvg_TextOverTheLimit_IsRefused()
    {
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(new string('x', 200_001)));

        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 0, 0), (error.Code, error.Line, error.Column));
        Assert.Null(error.InnerException);
    }

    [Fact]
    public void ToSvg_StatementNotSupported_SaysWhereAndWhy()
    {
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\nskin debug\n@enduml"));
        Assert.Equal((3, 1), (error.Line, error.Column));
        Assert.StartsWith("'skin debug' is not drawn", error.Message);
    }

    [Theory]
    [InlineData("skinparam actorStyle awesome")]
    [InlineData("skinparam handwritten true")]
    [InlineData("!pragma layout smetana")]
    public void ToSvg_SettingThatIsNotRead_ChangesNothing(string setting) =>
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nactor A\nA --> (U)\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\n{setting}\nactor A\nA --> (U)\n@enduml"));

    /// <summary>One short diagram of each of the eight kinds.</summary>
    public static TheoryData<string> EachKind() =>
    [
        "@startuml\nA -> B\n@enduml",
        "@startuml\nstart\n:a;\n@enduml",
        "@startuml\nclass A\n@enduml",
        "@startuml\nobject A\n@enduml",
        "@startuml\n[*] --> A\n@enduml",
        "@startuml\n(U) --> (V)\n@enduml",
        "@startuml\n[A] --> [B]\n@enduml",
        "@startuml\nnode A\n@enduml",
    ];

    [Theory]
    [MemberData(nameof(EachKind))]
    public void Parse_TimeIsUp_StopsWhileReading(string source)
    {
        var read = Preprocessor.Run(source, PlantUmlLimits.Default, CancellationToken.None);
        var kind = DiagramDetector.Detect(read, CancellationToken.None);
        var timeIsUp = new CancellationToken(canceled: true);
        Assert.Throws<OperationCanceledException>(() => Preprocessor.Run(source, PlantUmlLimits.Default, timeIsUp));
        Assert.Throws<OperationCanceledException>(() => DiagramDetector.Detect(read, timeIsUp));
        Assert.Throws<OperationCanceledException>(() => DiagramRegistry.Parse(kind, read, PlantUmlLimits.Default, timeIsUp));
    }

    /// <summary>The deepest and the longest diagrams that the limits let through.</summary>
    public static TheoryData<string> LongestAndDeepest()
    {
        return new TheoryData<string>(new[]
        {
            Nested("alt c{0}", "A -> B", "end"),
            "start\n" + Nested("if (c{0}) then (yes)", ":x;", "endif"),
            "start\n" + Nested("while (c{0})", ":x;", "endwhile"),
            "start\n" + Nested("switch (c{0})\ncase (a)\ncase (b)", ":x;", "endswitch"),
            "start\n" + Nested("repeat\nif (c{0}) then", "break", "endif\nbreak\nrepeat while (c)"),
            "start\nswitch (a)\n" + Repeated(200, "case (c{0})\n:x{0};") + "endswitch\n",
            Nested("package p{0} {{", "class A", "}"),
            Nested("state s{0} {{", "state X", "}"),
            "state X\n--\n" + Nested("state s{0} {{\n--", "state X", "}"),
            Repeated(1900, "--\nstate N{0}"),
            "[*] --> ==b0==\n" + Repeated(499, "==b{0}== --> ==b{1}=="),
            Nested("node n{0} {{", "[A]", "}"),
            Nested("node n{0} {{\nport p{0}\nportout q{0}", "[A]", "}") + Repeated(31, "p{0} --> p{1}\nq{1} --> q{0}"),
            "node N {\nport p0\n" + Repeated(400, "portout p{1}\np{0} --> p{1}") + "}\n",
            Repeated(400, "node n{0} {{\nport p{0}\n}}") + Repeated(399, "p{0} --> p{1}"),
            Nested("state s{0} {{\nstate p{0} <<entryPoint>>", "state X", "}") + Repeated(31, "p{0} --> p{1}"),
            "state S {\n" + Repeated(1900, "state p{0} <<exitPoint>>") + "}\n",
            "state S {\nstate p0 <<inputPin>>\n" + Repeated(400, "p{0} --> N{0}\nstate p{1} <<outputPin>>") + "}\n",
            "json J {\n[" + new string('[', 30) + new string(']', 31) + "\n}\n",
            "json J " + new string('[', 40_000) + "\n",
            "json J {\n" + Repeated(3000, "\"{0}\": [{1}],") + "\"\": null\n}\n",
            "start\n" + Repeated(499, ":a{0};"),
            Repeated(500, "note left : a{0}") + ":a;\n",
            "class N0\n" + Repeated(500, "N{0} --> N{1}"),
            "state N0\n" + Repeated(500, "N{0} --> N{1}"),
            Repeated(500, "[N{0}] --> [N{1}]"),
            "start\nif (a) then\n:x;\n" + Repeated(200, "elseif (c{0}) then\n:x{0};") + "endif\n",
            "A -> B\nnote over A\n" + new string('*', 1000) + " a\nend note\n",
            "A -> B\nnote over A\n" + new string(' ', 2000) + "|_ a\nend note\n",
            "A -> B\nnote over A\n" + Repeated(250, "* a{0}\n--b--") + "end note\n",
            Nested("box b{0}\nparticipant P{0}", "participant A", "end box") + Repeated(31, "P{0} -> P{1}\nnote top : a\nnote left : b\nref over P{0}, P{1} : c"),
            "note over A : a\n" + Repeated(1000, "/ note over B : b{0}"),
            "A -> B\n" + Repeated(1000, "note left : a{0}"),
            Repeated(1000, "ref over P{0}, P{1} : a"),
            "class A {\n" + Repeated(400, "|_ a{0}\nb{0}") + "}\n",
            "usecase U1\nusecase U as \"" + string.Concat(Enumerable.Repeat("a\\n--b--\\n", 400)) + "\"\n",
        }.Select(body => $"@startuml\n{body}@enduml"));

        static string Nested(string open, string inner, string close) =>
            Repeated(32, open) + inner + "\n" + Repeated(32, close.Replace("}", "}}"));

        static string Repeated(int count, string line) =>
            string.Concat(Enumerable.Range(0, count).Select(i => string.Format(CultureInfo.InvariantCulture, line, i, i + 1) + "\n"));
    }

    [Theory]
    [MemberData(nameof(LongestAndDeepest))]
    public void ToSvg_LongestAndDeepest_FitsAnOrdinaryStack(string source)
    {
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() => PlantUmlDiagram.ToSvg(source)), 1024 * 1024);
        thread.Start();
        thread.Join();
        Assert.True(error is null or PlantUmlException { InnerException: null }, error?.ToString());
    }

    [Theory]
    [InlineData("A -> B\nskinparam a {\nB -> C", 3, "the skinparam block is not closed")]
    [InlineData("skinparam a {\nA -> B", 2, "the skinparam block is not closed")]
    [InlineData("skinparam a {\nb {\n}\nclass A", 2, "the skinparam block is not closed")]
    [InlineData("start\n:a;\nskinparam a {\n:b;", 4, "the skinparam block is not closed")]
    [InlineData("class A\nskinparam a {\nclass B", 3, "the skinparam block is not closed")]
    [InlineData("[A]\nskinparam a {\n[B]", 3, "the skinparam block is not closed")]
    [InlineData("state A\nskinparam a {\nstate B", 3, "the skinparam block is not closed")]
    [InlineData("A -> B\nlegend this text\nx\nendlegend", 4, "'x' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nlegend left: x\nx\nendlegend", 4, "'x' is not a statement of a sequence diagram")]
    [InlineData("start\n:a;\nlegend right of it\nx\nendlegend", 5, "'x' is not a statement of an activity diagram")]
    [InlineData("class A\nlegend #red\nx\nendlegend", 4, "'x' is not a class diagram statement")]
    [InlineData("A -> B\nlegend left", 3, "the legend is not closed")]
    [InlineData("start\n:a;\nscale 0", 4, "the scale must be above zero")]
    [InlineData("[A]\nscale 3/0", 3, "the scale must be above zero")]
    [InlineData("state A\nmainframe", 3, "the main frame has no text")]
    [InlineData("start\n:a;\nhide me", 4, "'hide me' is not drawn")]
    [InlineData("start\n:a;\nfootbox off", 4, "'footbox off' is not an activity diagram statement")]
    [InlineData("A -> B\nminwidth wide", 3, "'minwidth wide' is not a width")]
    [InlineData("class A\npage 2", 3, "'page 2' is not a number of pages")]
    [InlineData("class A\nhide\"x\"", 3, "'hide\"x\"' hides or shows nothing PlantUML knows")]
    [InlineData("A -> B\n/' block\nend '/ B -> A", 3, "the comment that starts here with /' has no end")]
    [InlineData("A -> B\nset namespaceSeparator", 3, "'set namespaceSeparator' is not a sequence diagram statement")]
    [InlineData("A -> B\n!assume transparent", 3, "'!assume transparent' is not a sequence diagram statement")]
    [InlineData("class A\n!pragma", 3, "'!pragma' is not a class diagram statement")]
    [InlineData("start\n:a;\n!pragma 1x", 4, "'!pragma 1x' is not an activity diagram statement")]
    [InlineData("map M {\na => 1\n!pragma foo bar\n}", 4, "'!pragma foo bar' is not a map entry")]
    [InlineData("class A\nskinparam class {\n!pragma foo bar\n}", 4, "'!pragma foo bar' is not a skin parameter")]
    [InlineData("A -> B\nskinparam sequence {\nArrow {\n!assume transparent dark\n}\n}", 5, "'!assume transparent dark' is not a skin parameter")]
    [InlineData("A -[#zz]> B : x", 2, "'#zz' is not a color")]
    [InlineData("A -> B\nalt #zz x\nA -> B\nend", 3, "'#zz' is not a color")]
    [InlineData("participant A #aqua;line:red", 2, "'#aqua;line:red' is not a color")]
    [InlineData("A -> B\nalt#Gold #zz x\nA -> B\nend", 3, "'#zz' is not a color")]
    [InlineData("A -> B\ngroup #zz x\nA -> B\nend", 3, "'#zz' is not a color")]
    [InlineData("A -> B\nalt x\nA -> B\nelse #zz y\nA -> B\nend", 5, "'#zz' is not a color")]
    [InlineData("A -> B\nreturn #zz x", 3, "'#zz' is not a color")]
    [InlineData("switch (a)\ncase (b)\n-> x;\n:c;\nendswitch", 4, "an arrow has room for one text: 'x' comes after 'b'")]
    [InlineData("switch (a)\ncase (b)\n:c;\nstop\n-> x;\ncase (d)\nendswitch", 6, "no arrow is drawn for the text 'x'")]
    [InlineData("start\nstop\n-> x;\n:a;", 4, "no arrow is drawn for the text 'x'")]
    [InlineData("floating note left: a\n-> x;\n:b;", 3, "no arrow is drawn for the text 'x'")]
    [InlineData(":a;\n-> x;\nlabel b", 3, "no arrow is drawn for the text 'x'")]
    [InlineData(":a;\n-> x;\ngoto b\nlabel b", 3, "no arrow is drawn for the text 'x'")]
    [InlineData(":a;\ngoto b\n-> x;\nlabel b", 4, "no arrow is drawn for the text 'x'")]
    [InlineData("while (a)\nbreak\n-> x;\nendwhile", 4, "no arrow is drawn for the text 'x'")]
    [InlineData("switch (a)\n-> x;\ncase (b)\nendswitch", 3, "no arrow is drawn for the text 'x'")]
    [InlineData(":a;\n-> x;\n-> y;\n:b;", 3, "no arrow is drawn for the text 'x'")]
    [InlineData("-> x;\n:a;", 2, "no arrow is drawn for the text 'x'")]
    [InlineData(":a;\n-> x;", 3, "no arrow is drawn for the text 'x'")]
    [InlineData("if (a) then\n:b;\nstop\n-> x;\nelse\n:c;\nendif", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("if (a) then\n:b;\ndetach\n-> x;\nendif", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("if (a) then\nstop\nelse\nstop\nendif\n-> x;\n:b;", 7, "no arrow is drawn for the text 'x'")]
    [InlineData("while (a)\n:b;\nkill\n-> x;\nendwhile", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("repeat\n:b;\ndetach\n-> x;\nrepeat while (a)", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("fork\n:b;\ndetach\n-> x;\nfork again\n:c;\nend fork", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("split\n:c;\nsplit again\n:b;\nstop\n-> x;\nend split", 7, "no arrow is drawn for the text 'x'")]
    [InlineData("while (a)\n:b;\nendwhile\n-> x;\ndetach", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("while (a)\n:b;\nendwhile (no)\n-> x;\nstop", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("while (a)\n:b;\nstop\n(x) backward :c;\nendwhile", 5, "no arrow is drawn for the text 'x'")]
    [InlineData("if (a) then (yes)\n-> x;\n:b;\nendif", 3, "an arrow has room for one text: 'x' comes after 'yes'")]
    [InlineData("if (a) then (yes)\n:b;\nelse (no)\n-> x;\n:c;\nendif", 5, "an arrow has room for one text: 'x' comes after 'no'")]
    [InlineData("while (a) is (yes)\n-> x;\n:b;\nendwhile", 3, "an arrow has room for one text: 'x' comes after 'yes'")]
    [InlineData("while (a)\n:b;\n-> x;\n(in) backward :c;\nendwhile", 5, "an arrow has room for one text: 'in' comes after 'x'")]
    [InlineData("A -> B\nautonumber stop now", 3, "'autonumber stop now' is not drawn")]
    [InlineData("actor A\nA --> (u)\nscale: y", 4, "'scale: y' is not a size")]
    [InlineData("actor A\nA --> (u)\nhide: y", 4, "'hide: y' hides or shows nothing PlantUML knows")]
    [InlineData("actor A\nA --> (u)\nshow: y", 4, "'show: y' hides or shows nothing PlantUML knows")]
    [InlineData("actor A\nA --> (u)\npage: y", 4, "'page: y' is not a number of pages")]
    [InlineData("actor A\nA --> (u)\nskin: y", 4, "'skin: y' is not drawn")]
    [InlineData("actor A\nA --> (u)\nrotate: y", 4, "'rotate' has text after it")]
    [InlineData("actor A\nA --> (u)\nminwidth: y", 4, "'minwidth: y' is not a width")]
    [InlineData("actor A\nA --> (u)\nset: y", 4, "'set: y' is not drawn")]
    [InlineData("actor A\nA --> (u)\nfootbox: y", 4, "'footbox: y' is not a usecase diagram statement")]
    [InlineData("class A\nmainframe.b;", 3, "'mainframe.b;' is not a class diagram statement")]
    [InlineData("class A\nA --> ==b==", 3, "'A --> ==b==' is not a class diagram statement")]
    [InlineData("component A\n==b== --> A", 3, "'==b== --> A' is not a component diagram statement")]
    [InlineData("class A\nrotate.b;", 3, "'rotate.b;' is not a class diagram statement")]
    [InlineData("class A\nleft.b;", 3, "'left.b;' is not a class diagram statement")]
    [InlineData("start\n:a;\nskinparam : x", 4, "'skinparam : x' is not a statement of an activity diagram")]
    [InlineData("[A]\nskinparam : x", 3, "'skinparam : x' is not a component diagram statement")]
    public void ToSvg_WhatWouldBeLost_IsRefused(string body, int line, string message)
    {
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
        Assert.Equal((line, message), (refused.Line, refused.Message));
    }

    [Theory]
    [InlineData("start\n#LONG:a;")]
    [InlineData("|#LONG|lane|\nstart\n:a;")]
    [InlineData("start\n-[#LONG]->\n:a;")]
    [InlineData("class LONG {\nx\n}\npackage LONG {\n}")]
    [InlineData("class LONG\nclass LONG.A")]
    [InlineData("package LONG {\n}\nclass LONG")]
    [InlineData("class A\nA --> LONG::m")]
    [InlineData("class A\nA --> [LONG]")]
    [InlineData("class A\nnote \"x\" as LONG\nclass LONG")]
    [InlineData("class A\nnote \"x\" as LONG\npackage p {\nclass B\n}\nnote \"y\" as LONG")]
    [InlineData("class LONG foo")]
    [InlineData("class LONG {")]
    [InlineData("class A\nnote \"n\" as LONG\nLONG : m")]
    [InlineData("class A #LONG")]
    [InlineData("class A #LONG:red")]
    [InlineData("class A <<(C,LONG) x>>")]
    [InlineData("package LONG foo")]
    [InlineData("class A\nnote right of LONG : t")]
    [InlineData("class A\nnote right of A::LONG\nt\nend note")]
    [InlineData("class LONG\nnote right of LONG::x\nt\nend note")]
    [InlineData("class A\nA -[LONG]-> B")]
    [InlineData("class A\nA -[#LONG]-> B")]
    [InlineData("class A\nA --> B #LONG")]
    [InlineData("class A\nnote right of A #LONG : t")]
    [InlineData("class LONG.")]
    [InlineData("class A\nset separator LONG")]
    [InlineData("class A\nset LONG")]
    [InlineData("class A\nLONG <<x>>")]
    [InlineData("component A\nset separator .\n[LONG.]")]
    [InlineData("state A\nLONG.B --> A")]
    [InlineData("state LONG\nstate LONG.B")]
    [InlineData("component A\nnote \"x\" as LONG\ncomponent LONG")]
    [InlineData("component LONG\nactor LONG")]
    [InlineData("component LONG foo")]
    [InlineData("component A #LONG:red")]
    [InlineData("component A #LONG")]
    [InlineData("component A #LONG;line")]
    [InlineData("component A\nLONG[H] --> A")]
    [InlineData("component A\nnote bottom of LONG : t")]
    [InlineData("component LONG\nnote \"x\" as LONG")]
    [InlineData("state LONG {")]
    [InlineData("state S {\nstate A\n--\nstate LONG\n}\nstate B\nnote right of B : t\nLONG --> B")]
    [InlineData("state c {\nstate LONG\n--\nstate B\nLONG --> B\n}")]
    [InlineData("state c {\nnote \"LONG\" as N\n--\nstate B\nN --> B\n}")]
    [InlineData("state A\nnote \"x\" as LONG\nstate LONG")]
    [InlineData("state LONG <<entryPoint>>")]
    [InlineData("state LONG <<sdlreceive>>\nLONG : text")]
    [InlineData("state LONG <<choice>>\nLONG : text")]
    [InlineData("state LONG foo")]
    [InlineData("state A #LONG")]
    [InlineData("state A #LONG:red")]
    [InlineData("state LONG\nnote \"x\" as LONG")]
    [InlineData("state A\nnote right of LONG : t")]
    [InlineData("state S {\nstate A\nnote right of LONG : t\n--\nstate LONG\n}")]
    [InlineData("participant A #LONG")]
    [InlineData("A -> B\nactivate LONG foo")]
    [InlineData("A -> B\nA -[#LONG]> B")]
    [InlineData("!LONG")]
    [InlineData("!definelong LONG(a)\nA -> B")]
    [InlineData("!define P(LONG, LONG) b\nA -> B")]
    public void ToSvg_ReasonWithALongWord_CutsIt(string body) => AssertCut($"@startuml\n{body}\n@enduml");

    [Theory]
    [InlineData("@startLONG\nA -> B")]
    [InlineData("@startLONG\nA -> B\n@endLONG")]
    public void ToSvg_ReasonWithALongTag_CutsIt(string text) => AssertCut(text);

    private static void AssertCut(string text)
    {
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(text.Replace("LONG", new string('x', 100), StringComparison.Ordinal)));
        Assert.Contains("xxx...", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('x', 60), refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("start\n-[#red,norank]->\n:a;", 3, "the arrow option 'norank' is not drawn")]
    [InlineData("start\n-[thickness=3]->\n:a;", 3, "the arrow option 'thickness=3' is not drawn")]
    [InlineData("start\n:a;\nscale max 100", 4, "'scale max 100' is not a size")]
    [InlineData("class A\nset foo bar", 3, "'set foo bar' is not drawn")]
    [InlineData("class A #foo:red", 2, "'foo:red' is not drawn")]
    [InlineData("component A\nallowmixing", 3, "'allowmixing' is not a component diagram statement")]
    [InlineData("component A\nskin debug", 3, "'skin debug' is not drawn")]
    [InlineData("component A #foo:red", 2, "'foo:red' is not drawn")]
    [InlineData("component A\ncomponent B\nA /x --> B", 4, "roles of a link ('/role') are not drawn")]
    [InlineData("node N {\nA --> B", 2, "the node is not closed")]
    [InlineData("class A\nnote \"x\" as N\npackage N {\n}", 4, "the name 'N' is already used by a note; a package cannot have it")]
    [InlineData("class N\nclass N.A", 3, "the name 'N' is already used by an element; a package cannot have it")]
    [InlineData("class N {\nx\n}\npackage N {\n}", 5, "'N' becomes a package here, and the members, type parameters, or visibility it has are not drawn")]
    [InlineData("enum N<T>\nnode N {\n}", 3, "'N' becomes a package here, and the members, type parameters, or visibility it has are not drawn")]
    [InlineData("class A\n-class N\nnamespace N {\n}", 4, "'N' becomes a package here, and the members, type parameters, or visibility it has are not drawn")]
    [InlineData("map N {\na => 1\n}\npackage N {\n}", 5, "'N' becomes a package here, and the members, type parameters, or visibility it has are not drawn")]
    [InlineData("A -> B\nA -> ] : x", 3, "'] : x' is not expected after the arrow")]
    [InlineData("A -> B\nA -> B C : x", 3, "'C : x' is not expected after the receiver")]
    [InlineData("A -> B\n[-> B <<st>> : x", 3, "'<<st>> : x' is not expected after the receiver")]
    [InlineData("A -> B ++\n[-> \"B", 3, "a message needs a receiver")]
    [InlineData("A -> B ++\nA -[wavy]>x B", 3, "'wavy' is not a color or a style of a message arrow")]
    [InlineData("A -> B\n[-> \"Long name\" as L : x", 3, "'as' is not read in a message from or to the border")]
    public void ToSvg_Reason_IsTrue(string body, int line, string message)
    {
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
        Assert.Equal((line, message), (refused.Line, refused.Message));
    }

    [Theory]
    [InlineData("A -> B\nskinparam a {\n}\nB -> C")]
    [InlineData("\"Loop\" -> Bob\n\"End\" -> \"note\" : x")]
    [InlineData("box --old-- #red\nparticipant A\nend box\nloop --old--\nA -> B\nend")]
    [InlineData("End ->")]
    [InlineData("A -> B\nalt -> B ++ #red")]
    [InlineData("A -> B\nloop -> \"the end\"")]
    [InlineData("A -> B\nbox->B")]
    [InlineData("A -> B\ntitle -> B\nloop -> the end\nA -> B : loop -> x\nend")]
    [InlineData("A -> B\nlegend\nx\nendlegend")]
    [InlineData("A -> B\nlegend Top  Left\nx\nendlegend")]
    [InlineData("start\n:a;\nlegend bottom\nx\nend legend")]
    [InlineData("class A\nlegend center\nx\nendlegend")]
    [InlineData("A -> B\nalt#Gold x\nA -> B\nelse #Red y\nA -> B\nend")]
    [InlineData("A -> B\nalt #1 x\nA -> B\nelse 5 #times\nA -> B\nend")]
    [InlineData("A -> B\nreturn #5 items")]
    [InlineData("A -[#red,dashed]> B\nautonumber stop")]
    [InlineData("start\n:a;\nnote right <<x>> : t")]
    [InlineData("state A #red;text:blue")]
    [InlineData("class A\nA -[#red;#green]-> B")]
    [InlineData("database D #red;line:blue\nD --> A")]
    [InlineData("partition p #1: x {\n:a;\n}")]
    public void ToSvg_WhatIsNearIt_IsDrawn(string body) => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml");

    [Theory]
    [InlineData("class A {\none\nLINE\ntwo\n}")]
    [InlineData("object A {\none\nLINE\ntwo\n}")]
    [InlineData("class A\nnote left of A\none\nLINE\ntwo\nend note")]
    [InlineData("class A\nnote left of A {\none\nLINE\ntwo\n}")]
    [InlineData("A -> B\nnote left\none\nLINE\ntwo\nend note")]
    [InlineData("A -> B\nref over A\none\nLINE\ntwo\nend ref")]
    [InlineData("A -> B\nlegend\none\nLINE\ntwo\nend legend")]
    [InlineData("A -> B\ntitle\none\nLINE\ntwo\nend title")]
    [InlineData("participant A [\none\nLINE\ntwo\n]\nA -> A")]
    [InlineData("component A [\none\nLINE\ntwo\n]")]
    [InlineData("usecase A as \"one\nLINE\ntwo\"")]
    [InlineData("state A\nA --> [*]\nnote left of A\none\nLINE\ntwo\nend note")]
    [InlineData("start\n:one\nLINE\ntwo;")]
    [InlineData("start\nif (one\nLINE\ntwo) then (y)\n:a;\nendif")]
    [InlineData("start\n-> one\nLINE\ntwo;\n:a;")]
    public void ToSvg_LineOfThePreprocessorInText_IsShownOnlyWhenPlantUmlShowsIt(string body)
    {
        string Draw(string line) => PlantUmlDiagram.ToSvg($"@startuml\n{body.Replace("LINE\n", line, StringComparison.Ordinal)}\n@enduml");
        var without = Draw(string.Empty);

        Assert.All(["!pragma foo bar", "!PRAGMA foo", "!pragma 1x", "!assume transparent dark", "!assume x"], line => Assert.Contains(line, Draw(line + "\n"), StringComparison.Ordinal));
        Assert.All(["' c", "/' c '/", "/' c\nd '/", "!$x = 1", "!define FOO bar", "!undef FOO", "!startsub X\n!endsub"], line => Assert.Equal(without, Draw(line + "\n")));
    }

    /// <summary>Each kind of diagram with each form of a sprite, before and after its first statements.</summary>
    public static TheoryData<string, string> EachKindWithSprite()
    {
        string[] sprites =
        [
            "sprite $foo {\n0F0F\nF0F0\n}", "sprite foo [4x2/16] {\n0F\nF0\nend sprite", "Sprite  $foo.a-b [4x4/16z] abcDEF012", "sprite foo x.png",
            "sprite foo <svg viewBox=\"0 0 8 8\"><path d=\"M0 0h8v8z\"/></svg>", "sprite $foo <svg viewBox=\"0 0 8 8\">\n<path d=\"M0 0h8v8z\"/>\n<path d=\"M0 0v8z\"/></svg>",
            "sprite o-lib-o x.png", "sprite x-dark-x x.png", "sprite o-legend x.png", "sprite o-left {\n0F\n}", "sprite x-up [2x2/16] {\n0F\nF0\n}",
            "sprite $foo #lib#one", "sprite foo :lib:one", "sprite foo data:image/png;base64,AAAA",
        ];
        var data = new TheoryData<string, string>();
        foreach (var body in new[] { "A -> B : x", "start\n:a;", "class A\nA --> B", "object A", "state A\nA --> [*]", "actor A\nA --> (B)", ":Guest: --> (Buy)", "package P {\n[A]\n}\n[A] --> [B]", "node N" })
        {
            foreach (var sprite in sprites)
            {
                data.Add(body, sprite);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EachKindWithSprite))]
    public void ToSvg_Sprite_IsRefusedAtItsLine(string body, string sprite)
    {
        var first = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{sprite}\n{body}\n@enduml"));
        var last = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n{sprite}\n@enduml"));

        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, 2, 1, "sprites are not supported"), (first.Code, first.Line, first.Column, first.Message));
        Assert.Equal((body.Split('\n').Length + 2, 1, "sprites are not supported"), (last.Line, last.Column, last.Message));
    }

    [Theory]
    [InlineData("sprite -> B : x")]
    [InlineData("class sprite\nsprite o-- A\nsprite x-- B\nsprite 0-- C\nsprite -- D\nsprite o-left- E\nsprite : text")]
    [InlineData("class sprite\nclass B\nsprite o--o B\nsprite x--x B\nsprite 0--0 B\nsprite o..o B\nsprite o-o B\nsprite o-left-o B\nsprite o--x B : t")]
    [InlineData("class sprite\nsprite o--B : t\nsprite x-ray : t\nsprite 0-down-a.png : t")]
    [InlineData("class sprite\nsprite o-left B\nsprite x-up B : t\nsprite o..right B\nsprite o-l B\nsprite o-ri B\nsprite 0-do B\nsprite o-leftx B")]
    [InlineData("class sprite\nsprite o--o B : {xor}\nsprite o-left B : {a} b {c}\nsprite x--x B : a {\nsprite o--B : {xor}")]
    [InlineData("class Game {\nSprite player\nSprite foo {\n}\nGame --> B")]
    [InlineData("class Game\nnote left of Game\nsprite foo x.png\nend note")]
    [InlineData("actor sprite\nsprite --> (B)\nsprite as \"S x\"")]
    [InlineData("component C [\nsprite foo x.png\n]\n[D] --> C")]
    [InlineData("start\n:a\nsprite foo {\nb;\n:sprite foo x;")]
    public void ToSvg_SpriteAsNameOrText_IsDrawn(string body) => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml");

    [Theory]
    [InlineData("A -> B : x", "!pragma teoz true|skin rose|minwidth 300|page 2x1|rotate|!assume transparent dark|hide empty description|show empty members|hide circle|hide A methods|set namespaceSeparator none|show footbox|footbox on|show stereotype")]
    [InlineData("start\n:a;", "!pragma useVerticalIf on|skin rose|minwidth 300|page 2x1|rotate|!assume transparent light|hide footbox|hide empty description|hide empty members|hide stereotype|hide circle|set separator ::")]
    [InlineData("class A\nA --> B", "!pragma layout smetana|!PRAGMA foo|skin rose|minwidth 300|page 2x1|rotate|!assume transparent dark|hide footbox|hide empty description")]
    [InlineData("state A\nA --> [*]", "!pragma layout smetana|skin rose|minwidth 300|page 2x1|rotate|!assume transparent dark|show footbox|hide empty members|hide stereotype|hide circle")]
    [InlineData("actor A\nA --> (B)", "skin rose|minwidth 300|page 2x1|rotate|!assume transparent dark|hide footbox|hide empty description|hide empty members|hide circle")]
    public void ToSvg_StatementWithoutEffect_ChangesNothing(string body, string statements)
    {
        var plain = PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml");

        Assert.All(statements.Split('|'), s => Assert.Equal(plain, PlantUmlDiagram.ToSvg($"@startuml\n{s}\n{body}\n{s}\n@enduml")));
    }

    [Theory]
    [InlineData("hide footbox\nA -> B : a", "footbox off\nA -> B : a")]
    [InlineData("hide footbox\nA -> B : a", "footbox on\nfootbox\nA -> B : a")]
    [InlineData("participant A #red\nA -> B", "participant A <<x>> #red\nA -> B\nhide stereotype")]
    [InlineData("participant A #red\nA -> B", "hide <<x>> stereotypes\nparticipant A <<(C,red) x>> #red\nA -> B")]
    [InlineData("participant A <<x>>\nA -> B", "hide stereotype\nshow stereotype\nparticipant A <<x>>\nA -> B")]
    [InlineData("title one\nA -> B", "title \"one\"\nA -> B")]
    [InlineData("legend\nsome text\nend legend\nclass A", "legend some text\nclass A")]
    [InlineData("scale 0.5\nstart\n:a;", "scale 1/2\nstart\n:a;")]
    [InlineData("scale 4\nstart\n:a;", "scale 100\nstart\n:a;")]
    [InlineData("class A\nclass title\ntitle : x\ntitle -- A", "class A\ntitle : x\ntitle -- A")]
    [InlineData("state A\nstate title\ntitle : x\ntitle --> A", "state A\ntitle : x\ntitle --> A")]
    [InlineData("class A\nclass legend.Foo\nlegend.Foo --> A", "class A\nlegend.Foo --> A")]
    [InlineData("participant mainframe.db\nmainframe.db -> B : x", "mainframe.db -> B : x")]
    [InlineData("participant page.x\npage.x -> B : x", "page.x -> B : x")]
    [InlineData("participant footbox.x\nfootbox.x -> B : x", "footbox.x -> B : x")]
    [InlineData("participant set.x\nset.x -> B : x", "set.x -> B : x")]
    [InlineData("participant titl\u00E9\ntitl\u00E9 -> B : x", "titl\u00E9 -> B : x")]
    [InlineData("participant title\u00E9\ntitle\u00E9 -> B : x", "title\u00E9 -> B : x")]
    [InlineData("class page\npage : x\nA --> B", "page : x\nA --> B")]
    [InlineData("A -> B : hello\nclass minwidth\nminwidth : x", "A -> B : hello\nminwidth : x")]
    [InlineData("class A\nclass rotate\nrotate : x", "class A\nrotate : x")]
    [InlineData("state A\nstate footbox\nfootbox : x", "state A\nfootbox : x")]
    [InlineData("class A\nclass hide\nhide : x", "class A\nhide : x")]
    [InlineData("class A\nclass set\nset : x", "class A\nset : x")]
    [InlineData("class A\nclass skinparam\nskinparam : x", "class A\nskinparam : x")]
    [InlineData("state A\nstate skinparam\nskinparam : x", "state A\nskinparam : x")]
    [InlineData("class A\nclass skinparam\nskinparam --> A", "class A\nskinparam --> A")]
    [InlineData("state A\nstate skinparam\nskinparam --> A", "state A\nskinparam --> A")]
    [InlineData("state A\nstate hide\nhide --> A", "state A\nhide --> A")]
    [InlineData("state A\nstate show\nshow -left-> A : x", "state A\nshow -left-> A : x")]
    [InlineData("state A\nstate set\nset --> A", "state A\nset --> A")]
    [InlineData("state A\nstate newpage\nnewpage --> A", "state A\nnewpage --> A")]
    [InlineData("state A\nstate note\nnote --> A", "state A\nnote --> A")]
    [InlineData("state A\nstate state\nstate --> A", "state A\nstate --> A")]
    [InlineData("skinparam {\nclassFontColor red\n}\nclass A", "skinparam{\nclassFontColor red\n}\nclass A")]
    [InlineData("A -> B\nskinparam {\nclass {\nFontColor red\n}\n}", "A -> B\nskinparam{\nclass{\nFontColor red\n}\n}")]
    public void ToSvg_TwoWaysToWriteIt_SameDrawing(string one, string other) =>
        Assert.Equal(PlantUmlDiagram.ToSvg($"@startuml\n{one}\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\n{other}\n@enduml"));

    /// <summary>
    ///     Validates the page texts and the scale around a diagram with frames: the main frame is around every frame, each
    ///     text is drawn once, and the scale is the one of the whole page.
    /// </summary>
    /// <param name="body">The diagram body, with the frame <c>Outer</c> around <c>Inner</c>.</param>
    [Theory]
    [InlineData("package Outer <<a>> {\nframe Inner {\nclass A\n}\n}\nclass B\nB --> A")]
    [InlineData("package Outer <<a>> {\nframe Inner {\n[A]\n}\n}\n[B] --> [A]")]
    [InlineData("frame Outer <<a>> {\nframe Inner {\nstate A\n}\n}\nstate B\nB --> A")]
    public void LayoutScene_PageAroundFrames_HoldsThemOnce(string body)
    {
        // Act
        static Scene Draw(string text) => PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml").LayoutScene();
        var scene = Draw($"mainframe Main\ntitle Top\n{body}\nlegend\nBeside\nend legend");
        var twice = Draw($"scale 2\nmainframe Main\ntitle Top\n{body}\nlegend\nBeside\nend legend");

        // Assert
        SceneRect Box(string role) => Scene.BoundsOf(scene.Items.Where(i => i.Role == role))!.Value;
        var (frame, clusters) = (Box("main-frame"), Box("cluster"));
        Assert.True(frame.X < clusters.X && frame.Y < clusters.Y);
        Assert.True(frame.X + frame.Width > clusters.X + clusters.Width && frame.Y + frame.Height > clusters.Y + clusters.Height);
        Assert.All(["Main", "Top", "Beside", "Outer", "Inner", "\u00ABa\u00BB", "A", "B"], t => Assert.Single(scene.Items.OfType<SceneText>(), i => i.Text == t));
        Assert.Equal((scene.ViewBox, 2.0), (twice.ViewBox, twice.Scale));
        Assert.Equal(scene.Items.Count, twice.Items.Count);
    }

    /// <summary>
    ///     Validates that a title that looks like a link is the title where PlantUML's pattern of a link does not fit.
    /// </summary>
    /// <param name="type">The kind of the diagram.</param>
    /// <param name="title">The title.</param>
    /// <param name="isTitle">Whether it is the title.</param>
    [Theory]
    [InlineData("class", "[x] --> (y)", true)]
    [InlineData("class", "--> (B)", true)]
    [InlineData("object", "--> [B]", true)]
    [InlineData("class", "-[x]-> b", true)]
    [InlineData("class", "-[#red;dashed]-> b", true)]
    [InlineData("class", "--> B[H]", true)]
    [InlineData("class", "--> B:", true)]
    [InlineData("class", "..> B", false)]
    [InlineData("class", "-[#red,dashed]-> \"B c\" : t", false)]
    [InlineData("state", "[x] --> (y)", true)]
    [InlineData("state", "--> (B)", true)]
    [InlineData("state", "-[x]-> b", true)]
    [InlineData("state", "..> B", true)]
    [InlineData("state", "==> B", true)]
    [InlineData("state", "--> \"B\"", true)]
    [InlineData("state", "--> B #red", true)]
    [InlineData("state", "--> B-c", true)]
    [InlineData("state", "<-[dashed]- B : t", false)]
    [InlineData("state", "-up[bold]-> B <<s>>", false)]
    [InlineData("state", "--> [*]", false)]
    public void ToSvg_TitleThatLooksLikeALink_IsTheTitle(string type, string title, bool isTitle)
    {
        var svg = XDocument.Parse(PlantUmlDiagram.ToSvg($"@startuml\n{type} A\ntitle {title}\n@enduml"));

        Assert.Equal(isTitle, svg.Descendants().Any(e => e.Attribute("class")?.Value == "plantuml-title"));
    }

    /// <summary>
    ///     Validates that a size in pixels is the size of the picture, also where the view box has parts of a pixel.
    /// </summary>
    [Fact]
    public void ToSvg_ScaleToASize_HasThatSize()
    {
        static (string Width, string Height) Size(string scale, string body)
        {
            var svg = XDocument.Parse(PlantUmlDiagram.ToSvg($"@startuml\nscale {scale}\n{body}\n@enduml")).Root!;
            return (svg.Attribute("width")!.Value, svg.Attribute("height")!.Value);
        }

        var texts = Enumerable.Range(1, 8).Select(i => "A -> B : " + new string('x', i)).ToList();
        Assert.All(texts, text => Assert.Equal("300", Size("300 width", text).Width));
        Assert.All(texts, text => Assert.Equal("400", Size("400 height", text).Height));
        var wide = string.Concat(Enumerable.Range(0, 150).Select(i => $"participant participant{i}\n"));
        Assert.All(texts, text => Assert.Equal("8192", Size("max 8192 width", wide + text).Width));
    }

    [Fact]
    public void ToSvg_CommonStatements_DoNotDependOnTheCulture()
    {
        const string Page = "MAINFRAME Main title\nTITLE \"Title\"\nRIGHT HEADER Hi\nLEGEND TOP RIGHT\nin it\nEND LEGEND\nCAPTION Caption\nSCALE MAX 50 WIDTH\nMINWIDTH 3\nHIDE EMPTY DESCRIPTION\nHIDE FOOTBOX\n";
        string[] sources = [.. new[] { "A -> B : hi", "start\n:hi;", "class A", "state A", "[A]", "" }.Select(b => $"@startuml\n{Page}{b}\n@enduml")];
        var expected = sources.Select(s => PlantUmlDiagram.ToSvg(s)).ToList();
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            Assert.Equal(expected, sources.Select(s => PlantUmlDiagram.ToSvg(s)));
            Assert.Equal(expected, sources.Select(s => PlantUmlDiagram.ToSvg(s.Replace("\n", "\r\n", StringComparison.Ordinal))));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("participant A\nnote over A #pink;shadowing:true : words")]
    [InlineData("participant A\nnote over A #pink;line:foo : words")]
    [InlineData("box \"words\" #pink;line:foo;shadowing:false\nparticipant A\nend box")]
    [InlineData("box words #pink;shadowing:false\nparticipant A\nend box")]
    [InlineData("package words #pink;shadowing:false {\nclass A\n}")]
    [InlineData("package words #pink;line:foo {\nclass A\n}")]
    [InlineData("component words #shadowing:true;back:pink")]
    [InlineData("state words #pink;shadowing:true")]
    [InlineData("start\n:words; <<#pink;shadowing:true;line:foo>>")]
    [InlineData("partition words #pink;shadowing:false {\n:a;\n}")]
    [InlineData("partition #pink;line:foo words {\n:a;\n}")]
    public void ToSvg_ShadowOrUnknownValueAfterAColor_IsPassedOver(string body)
    {
        var svg = PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml");

        Assert.Contains("#FFC0CB", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(">words", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("class A [[http://a.b]] #red\nclass B extends A", "class A #red\nclass B extends A")]
    [InlineData("class B [[http://a.b{tip} x]] extends A", "class B extends A")]
    [InlineData("class A [[http://a.b]] {\nx\n}", "class A {\nx\n}")]
    [InlineData("class A [[http://a.b]]\n{\nx\n}", "class A\n{\nx\n}")]
    [InlineData("object A <<s>> [[http://a.b]] #red\nmap M [[http://a.b]] {\na => b\n}", "object A <<s>> #red\nmap M {\na => b\n}")]
    [InlineData("class A\n() I [[http://a.b]] #red", "class A\n() I #red")]
    [InlineData("package p {\nclass A\n}\nurl of A is [[http://a.b]]\nurl p [[http://a.b]]", "package p {\nclass A\n}")]
    [InlineData("class A\nnote \"n\" as N\nurl of N is [[http://a.b]]", "class A\nnote \"n\" as N")]
    [InlineData("class A\nA --> B <<st>> : x", "class A\nA --> B : x")]
    [InlineData("class A\nA --> B #red [[http://a.b]] <<s>> <<(C,nocolor) t>> : x", "class A\nA --> B #red : x")]
    [InlineData("component A $x <<st>> $y [[http://a.b]] #red", "component A <<st>> #red")]
    [InlineData("node N $x {\n[B] $x $y\n(U) [[http://a.b]] #red\n}", "node N {\n[B]\n(U) #red\n}")]
    [InlineData("component A [[http://a.b]] [\ntext\n]", "component A [\ntext\n]")]
    [InlineData("rectangle <<s>> [[http://a.b]] #red {\n[B]\n}", "rectangle <<s>> #red {\n[B]\n}")]
    [InlineData("actor \"A b\" as A <<s>> $x #red\n[B]", "actor \"A b\" as A <<s>> #red\n[B]")]
    [InlineData("actor A $x", "actor A\nleft to right direction\ntop to bottom direction")]
    [InlineData("node N {\n[B]\n}\nurl of B is [[http://a.b]]\nurl of N is [[http://a.b]]", "node N {\n[B]\n}")]
    [InlineData("component url\nurl --> B <<st>>", "component url\nurl --> B")]
    [InlineData("state A [[http://a.b]] #red", "state A #red")]
    [InlineData("state A [[http://a.b]] : text", "state A : text")]
    [InlineData("state A [[http://a.b]] {\nstate B\n}\nurl of A is [[http://a.b]]\nurl of B is [[http://a.b]]", "state A {\nstate B\n}")]
    [InlineData("[*] --> A\nA --> B <<st>>", "[*] --> A\nA --> B")]
    [InlineData("state url\nurl --> B <<s:t>> : x : y", "state url\nurl --> B : x : y")]
    [InlineData("participant A [[http://a.b x]] #red\nurl of A is [[http://a.b]]", "participant A #red")]
    [InlineData("url of A is [[http://a.b]]\nA -> B", "A -> B")]
    [InlineData("url -> A : x\nurl of url is [[http://a.b]]", "url -> A : x")]
    [InlineData("A -> B <<st>> : x\nA -> B [[http://a.b]] : y", "A -> B : x\nA -> B : y")]
    [InlineData("A -> B ++ #red <<s:t>> <<u>> [[http://a.b{c:d} x:y]] : x\nreturn", "A -> B ++ #red : x\nreturn")]
    [InlineData("A -> A<<st>>: x", "A -> A : x")]
    [InlineData("note over A <<st>> : text\nnote over A [[http://a.b]] : text", "note over A : text\nnote over A : text")]
    [InlineData("A -> B\nnote <<s>> right <<t:u>> #red [[http://a.b x:y]] : a : b", "A -> B\nnote right #red : a : b")]
    [InlineData("A -> B\nnote left [[http://a.b x:y]]\ntext\nend note", "A -> B\nnote left\ntext\nend note")]
    [InlineData("A -> B\nhnote over A, B <<s:t>> #red\ntext\nend note\nrnote <<s>> across [[http://a.b]] : x", "A -> B\nhnote over A, B #red\ntext\nend note\nrnote across : x")]
    [InlineData(":a; [[http://a.b]]\n:b\nc; <<x:y>> [[http://a.b{c;d} e;f]]", ":a;\n:b\nc;")]
    [InlineData(":a; <<abc>>\n<<abc>> :b;\n:c\nd; <<abc>><<(C,red) $e>>", ":a;\n:b;\n:c\nd;")]
    [InlineData("#red <<abc>> <<def>>:b;\nstop", "#red:b;\nstop")]
    [InlineData("(A)\n<<abc>> :b;", "(A)\n:b;")]
    [InlineData("<<input>> :a;\n<<#red>> <<#nocolor>> :b;\n<<LineColor:red;>> :c;", ":a;\n:b;\n:c;")]
    [InlineData("<<a>> <<input>> :a; <<output>>\n<<##red>> :b; <<#yellow>>", ":a; <<output>>\n:b; <<#yellow>>")]
    [InlineData(":a; <<x:y;z>>\n:b; <<###nope>>\n:c; <<LineColor:red;FontColor:blue>>", ":a;\n:b;\n:c;")]
    [InlineData("state A <<##nope>>\nstate B <<LineColor:red;FontColor:blue>>\nstate C <<a:b;c>>", "state A\nstate B\nstate C")]
    [InlineData("participant A << (C,red) >>\nparticipant B <<(C,red), >>\nA -> B", "participant A <<(C,red)>>\nparticipant B <<(C,red)>>\nA -> B")]
    [InlineData("participant A <<O-O>>\nactor B <<o-o>>\nA -> B", "participant A\nactor B\nA -> B")]
    [InlineData("package p <<a>> [[http://x.y]] #red { /' in '/\n/' two\nlines '/\nclass A\n' one\n} /' in '/", "package p <<a>> #red {\nclass A\n}")]
    [InlineData("frame \"a (b) [c]\" as F <<a>> <<b>> [[http://x.y{tip} label]] {\n}\nclass A", "frame \"a (b) [c]\" as F <<a>> <<b>> {\n}\nclass A")]
    [InlineData("together {\nclass A <<a>> [[http://x.y]]\n/' two\nlines '/\nclass B /' in '/\n}", "together {\nclass A <<a>>\nclass B\n}")]
    [InlineData("component B <<x>>\nnode B <<y>> [[http://x.y]] { /' in '/\n[C]\n}", "node B <<y>> {\n[C]\n}")]
    [InlineData("package p <<a>> [[http://x.y]] #red {\n/' two\nlines '/\n[A]\n}\ncloud c <<b>> [[http://x.y]] {\n}", "package p <<a>> #red {\n[A]\n}\ncloud c <<b>> {\n}")]
    [InlineData("frame \"a (b) [c]\" as F <<a>> [[http://x.y]] #red { /' in '/\n/' two\nlines '/\nstate A\n' one\n}\nstate B", "frame \"a (b) [c]\" as F <<a>> #red {\nstate A\n}\nstate B")]
    [InlineData("state S <<s>> [[http://x.y]] {\nframe F <<a>> [[http://x.y]] {\n}\n}", "state S {\nframe F <<a>> {\n}\n}")]
    [InlineData("package P {\nclass A {\nm /' in '/\n}\n}\nnote right of P $x <<a>> <<b>> #pink [[http://x.y{c:d} e:f]] : t /' in '/\nnote left of A::m <<a>> $x [[http://x.y]]\n' one\n| t | u |\n/' two\nlines '/\nend note", "package P {\nclass A {\nm\n}\n}\nnote right of P #pink : t\nnote left of A::m\n| t | u |\nend note")]
    [InlineData("node N {\n[A]\n}\nnote top of N <<a>> $x #pink [[http://x.y]] { /' in '/\n<&star> t\n' one\n}\nnote left of [A] <<a>> [[http://x.y]] : t", "node N {\n[A]\n}\nnote top of N #pink {\n<&star> t\n}\nnote left of [A] : t")]
    [InlineData("state S {\nframe F {\nstate A\n}\n}\nnote right of A <<a>> [[http://x.y]] : t\n/' two\nlines '/\nnote left of F <<#red>> $x\n' one\nt\nend note\nnote bottom of S <<b>> #pink : t", "state S {\nframe F {\nstate A\n}\n}\nnote right of A : t\nnote left of F\nt\nend note\nnote bottom of S #pink : t")]
    public void ToSvg_WhatPlantUmlDoesNotShow_ChangesNothing(string body, string without) =>
        Assert.Equal(PlantUmlDiagram.ToSvg($"@startuml\n{without}\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

    [Theory]
    [InlineData("##[wat]blue", "1")]
    [InlineData("##[]blue", "1")]
    [InlineData("##[hidden]blue", "1")]
    [InlineData("##[bold]#blue", "2")]
    [InlineData("##blue", "0.5")]
    public void ToSvg_LineStyleInAStereotype_GivesTheWidthOfPlantUml(string stereotype, string ofState)
    {
        // (An action keeps its line)
        foreach (var (body, role, width) in new[] { ("state A <<{0}>>", "plantuml-state", ofState), ("start\n:a; <<{0}>>", "plantuml-activity", "0.5") })
        {
            var svg = XDocument.Parse(PlantUmlDiagram.ToSvg($"@startuml\n{body.Replace("{0}", stereotype, StringComparison.Ordinal)}\n@enduml"));
            var box = svg.Descendants().First(e => (string?)e.Attribute("class") == role);
            Assert.Equal(("#0000ff", width), (box.Attribute("stroke")!.Value, box.Attribute("stroke-width")!.Value));
        }
    }

    // The sizes are those of PlantUML's pictures
    [Theory]
    [InlineData("<<(C,red) a>>", "0 0 107 169", 5)]
    [InlineData("<<(C,red) a>>", "0 0 137 179", 20)]
    [InlineData("<<   >>", "0 0 87 169", 11)]
    [InlineData("<<  a  >>", "0 0 99 169", 11)]
    [InlineData("<< a >>", "0 0 91 169", 11)]
    [InlineData("<< O-O >>", "0 0 110 169", 11)]
    public void ToSvg_StereotypeOfAParticipant_TakesTheRoomPlantUmlGivesIt(string stereotype, string viewBox, int radius)
    {
        var svg = PlantUmlDiagram.ToSvg($"@startuml\nskinparam circledCharacterRadius {radius}\nparticipant A {stereotype}\nA -> B : x\n@enduml");

        Assert.Equal(viewBox, XDocument.Parse(svg).Root!.Attribute("viewBox")!.Value);
    }

    [Theory]
    [InlineData("participant A #red <<s>>", 2, 20, "'<<s>>' is not expected in a participant declaration")]
    [InlineData("participant A <<s", 2, 15, "'<<s' is not expected in a participant declaration")]
    [InlineData("participant A$x", 2, 14, "'$x' is not expected in a participant declaration")]
    [InlineData("A -> B\nactivate B$x", 3, 11, "'$x' is not expected after 'activate B'")]
    [InlineData("participant A [[http://a.b", 2, 15, "'[[http://a.b' is not expected in a participant declaration")]
    [InlineData("participant A <<(C,nocolor) s>>", 2, 1, "'nocolor' is not a color")]
    [InlineData("A -> B [[http://a.b]] <<s>> : x", 2, 23, "'<<s>> : x' is not expected after the receiver")]
    [InlineData("A -> B <<s : x", 2, 8, "'<<s : x' is not expected after the receiver")]
    [InlineData("note over A [[]] : x", 2, 13, "'[[]] : x' is not expected in a note")]
    [InlineData("note over A [[http://a.b]] #red : x", 2, 28, "'#red : x' is not expected in a note")]
    [InlineData("start\n:a; [[http://a.b]] <<s>>", 3, 1, "'[[http://a.b]] <<s>>' is not expected after an action")]
    [InlineData("start\n:a\nb; [[]]", 4, 1, "'[[]]' is not expected after an action")]
    [InlineData("start\n:a; <<>>", 3, 1, "'<<>>' is not expected after an action")]
    [InlineData("start\n:a\nb; <<x>> <<#nocolor>>", 4, 12, "'nocolor' is not a color")]
    [InlineData("start\n:#nope; <<#nope>>", 3, 11, "'nope' is not a color")]
    [InlineData("state A <<#pink;x>>", 2, 11, "'x' is not a color")]
    [InlineData("state A <<#pink;x:red>>", 2, 11, "'x:red' is not drawn")]
    [InlineData("start\n:a; [[http://a.b", 3, 5, "the address is not closed")]
    [InlineData("start\n:a\nb; <<x>> [[http://a.b", 4, 10, "the address is not closed")]
    [InlineData("start\n:a [[http://a.b", 3, 1, "the action is not closed")]
    [InlineData("::B --> A", 2, 1, "no class stands before '::', and an action would end with ';'")]
    [InlineData("::B --> A\nclass C", 2, 1, "no class stands before '::', and an action would end with ';'")]
    [InlineData("A <<s>> --> B <<t>>", 2, 3, "a stereotype cannot stand between a name and an arrow")]
    [InlineData("\"A\"<<s>>->B : m", 2, 4, "a stereotype cannot stand between a name and an arrow")]
    [InlineData("A <<._>> B", 2, 3, "'<<' is not a message arrow")]
    [InlineData("A x<<..> B <<st>>", 2, 4, "'<<' is not a message arrow")]
    [InlineData("A << B", 2, 1, "'A << B' is not a statement of a sequence diagram")]
    [InlineData("start\n<<s>> :a\n:b;", 3, 1, "the action is not closed")]
    [InlineData("class A [[http://a.b", 2, 9, "'[[http://a.b' cannot follow the declaration of 'A'")]
    [InlineData("class A [[http://a.b]] <<s>>", 2, 24, "'<<s>>' cannot follow the declaration of 'A'")]
    [InlineData("class A\nurl of B is [[http://a.b]]", 3, 1, "'B' does not exist")]
    [InlineData("class A\nurl of A is [[http://a.b", 3, 1, "'url of A is [[http://a.b' gives no address")]
    [InlineData("A -> B\nurl for A is http://a.b", 3, 1, "'url for A is http://a.b' gives no address")]
    [InlineData("participant A\nurl of A [[http://a.b]] x", 3, 1, "'url of A [[http://a.b]] x' is not a statement of a sequence diagram")]
    [InlineData("state A\nurl of A is", 3, 1, "'url of A is' gives no address")]
    [InlineData("component A\nurl of A is http://a.b", 3, 1, "'url of A is http://a.b' gives no address")]
    [InlineData("class A\nA --> B [[http://a.b", 3, 1, "'A --> B [[http://a.b' is not a class diagram statement")]
    [InlineData("class A\nA --> B <<st", 3, 1, "'A --> B <<st' is not a class diagram statement")]
    [InlineData("component A\nurl of B is [[http://a.b]]", 3, 1, "'B' does not exist")]
    [InlineData("state A [[http://a.b", 2, 9, "'[[http://a.b' cannot follow the state 'A'")]
    [InlineData("state A <<st", 2, 9, "'<<st' cannot follow the state 'A'")]
    [InlineData("state A\nurl of B is [[http://a.b]]", 3, 1, "'B' does not exist")]
    public void ToSvg_WrongAddressOrStereotype_IsRefused(string body, int line, int column, string message)
    {
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
        Assert.Equal((line, column, message), (refused.Line, refused.Column, refused.Message));
    }

    [Theory]
    [InlineData("class \"a <<b\" as A\nA : c [[d", "a <<b", "c [[d")]
    [InlineData("class A\nA --> B : a <<b", "a <<b", "A")]
    [InlineData("participant \"a [[b\" as A\nA -> B : a <<b", "a [[b", "a <<b")]
    [InlineData("note over A : a [[b", "a [[b", "A")]
    [InlineData(":a [[b;\n:c <<d;\n:e; <<f; <<g>>\n:h;;", "a [[b", "c <<d", "e; <<f", "h;")]
    [InlineData("component \"a [[b\" as A", "a [[b", "a [[b")]
    [InlineData("state A : a <<b\nA : c [[d", "a <<b", "c [[d")]
    [InlineData("state A\nA --> B : a <<b", "a <<b", "A")]
    public void ToSvg_BracketsWithoutAnEndInAText_AreText(string body, params string[] texts)
    {
        var svg = XDocument.Parse(PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
        Assert.All(texts, text => Assert.Contains(svg.Descendants(), e => e.Name.LocalName == "text" && e.Value == text));
    }

    [Theory]
    [InlineData("partition Bug #12;13 {\n:a;\n}", "Bug #12;13")]
    [InlineData("partition \"Bug #12;line:red\" {\n:a;\n}", "Bug #12;line:red")]
    [InlineData("partition p #red;line:red;13 {\n:a;\n}", "p #red;line:red;13")]
    [InlineData("partition p #red; {\n:a;\n}", "p #red;")]
    [InlineData("partition #red \"Bug #12;13\" {\n:a;\n}", "Bug #12;13")]
    [InlineData("partition p #red;line:blue; {\n:a;\n}", "p")]
    [InlineData("partition p #line.dashed {\n:a;\n}", "p")]
    [InlineData("box Bug #12;13\nparticipant A\nend box", "Bug #12;13")]
    [InlineData("box p #back:red\nparticipant A\nend box", "p ")]
    public void ToSvg_TitleWithAHash_LosesOnlyColors(string body, string title)
    {
        var svg = XDocument.Parse(PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

        Assert.Contains(svg.Descendants(), e => e.Name.LocalName == "text" && e.Value == title);
    }

    [Theory]
    [InlineData("class \"** Order **\" as O", "Order")]
    [InlineData("class O {\n** Fields **\n}", "Fields")]
    [InlineData("class O\nclass P\nO --> P : ** has **", "has")]
    [InlineData("start\nif (a) then (** yes **)\n:b;\nendif", "yes")]
    [InlineData("start\n:a;\n-> ** next **;\n:b;", "next")]
    public void ToSvg_StarsAroundSpacedText_AreBold(string body, string word)
    {
        var svg = XDocument.Parse(PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

        var text = Assert.Single(svg.Descendants(), e => e.Name.LocalName == "text" && e.Value.Trim() == word);
        Assert.Equal("700", text.Attribute("font-weight")?.Value);
        Assert.DoesNotContain("*", svg.Root!.Value, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("start\nif (a) then (<img:x>)\n:b;\nendif", 3)]
    [InlineData("start\nif (a) then (b)\n:b;\nelse (<img:x>)\n:c;\nendif", 5)]
    [InlineData("start\nif (a) then (b)\n:b;\nelseif (c) then (<img:x>)\n:c;\nendif", 5)]
    [InlineData("start\nif (a) then (b)\n:b;\n(<img:x>) elseif (c) then (d)\n:c;\nendif", 5)]
    [InlineData("start\nwhile (a) is (b)\n:b;\nendwhile (<img:x>)", 5)]
    [InlineData("start\nrepeat\n:b;\nbackward :c; (<img:x>)\nrepeat while (a)", 5)]
    public void ToSvg_PictureInAnArrowLabel_NamesItsLine(string body, int line)
    {
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
        Assert.Equal((line, 1, "the creole markup '<img:x>' is not supported"), (refused.Line, refused.Column, refused.Message));
    }

    [Theory]
    [InlineData("class A\nset xy")]
    [InlineData("start\nif xyz")]
    [InlineData("A -> B : <img:a")]
    public void ToSvg_ReasonCutAtAPairOfSurrogates_KeepsThePairWhole(string body)
    {
        var emoji = string.Concat(Enumerable.Repeat("\U0001F600", 40));
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}{emoji}>\n@enduml"));

        // An XML writer refuses a text with half a pair
        Assert.Contains("\U0001F600", refused.Message, StringComparison.Ordinal);
        XmlConvert.VerifyXmlChars(refused.Message);
    }

    [Theory]
    [InlineData("@startuml\npackage p {\nclass A\n}\n@enduml")]
    [InlineData("@startuml\nclass A\nclass B\nA --> B\n@enduml")]
    [InlineData("@startuml\nstart\n:a;\n:b;\n@enduml")]
    public void ToSvg_StackTooShort_SaysSo(string source)
    {
        // The first call compiles the code, which needs stack of its own
        PlantUmlDiagram.ToSvg(source);

        var refused = Assert.IsType<PlantUmlException>(WithShortStack(() => Record.Exception(() => PlantUmlDiagram.ToSvg(source))));
        Assert.Equal(
            (2, 1, "the diagram is too large, too long or nested too deeply to lay out on this thread"),
            (refused.Line, refused.Column, refused.Message));
        Assert.Null(refused.InnerException);
    }

    /// <summary>
    ///     Calls itself until .NET says that the rest of the stack is too short, and then does the work. A thread made with
    ///     a small stack does not serve: on macOS the diagrams were drawn on one of 128 KB.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private static Exception? WithShortStack(Func<Exception?> work) =>
        RuntimeHelpers.TryEnsureSufficientExecutionStack() ? WithShortStack(work) : work();

    [Fact]
    public void Parse_TimeIsUpWithinALine_StopsThere()
    {
        using var time = new CancellationTokenSource();
        var read = Preprocessor.Run("start\nwhile (a) is (b)", PlantUmlLimits.Default, CancellationToken.None);
        var kind = DiagramDetector.Detect(read, CancellationToken.None);
        var last = new PreprocessedSource(read.Block with { Statements = new TimeIsUpAtTheLast(read.Block.Statements, time) });
        Assert.Throws<OperationCanceledException>(() => DiagramRegistry.Parse(kind, last, PlantUmlLimits.Default, time.Token));
    }

    /// <summary>Statements that end the time when the last one is taken, after the look at the token between two statements.</summary>
    private sealed class TimeIsUpAtTheLast(IReadOnlyList<SourceStatement> statements, CancellationTokenSource time) : IReadOnlyList<SourceStatement>
    {
        public int Count => statements.Count;

        public SourceStatement this[int index]
        {
            get
            {
                if (index == Count - 1)
                {
                    time.Cancel();
                }

                return statements[index];
            }
        }

        public IEnumerator<SourceStatement> GetEnumerator() => statements.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>One statement as long as the limits let through, of the kinds that once took seconds or minutes to read.</summary>
    public static TheoryData<string> LongStatements() =>
    [
        "state S\nS " + new string('.', 48_000),
        "class S\nS " + string.Concat(Enumerable.Repeat("-[]", 16_000)),
        "A " + string.Concat(Enumerable.Repeat(".[.]", 12_000)),
        "!define X " + new string('y', 20_000) + "\nA -> B : " + string.Concat(Enumerable.Repeat("X ", 5_000)),
        "start\nif (" + string.Concat(Enumerable.Repeat(") is (", 8_000)),
        "start\nif (" + string.Concat(Enumerable.Repeat(")is()", 9_600)) + "x",
        "start\nif (" + string.Concat(Enumerable.Repeat(") then (", 6_000)),
        "start\nif (a) then (" + string.Concat(Enumerable.Repeat("(a) then ", 5_300)),
        "start\nif (a) then (b)\n:x;\nelseif (" + string.Concat(Enumerable.Repeat(") then (", 6_000)),
        "start\nif (a) then (b)\n:x;\nelse (" + new string(')', 48_000) + "x",
        "start\nwhile (" + string.Concat(Enumerable.Repeat(") is (", 8_000)),
        "start\nwhile (a)\n:x;\nendwhile (" + new string(')', 48_000) + "x",
        "start\nrepeat\n:x;\nrepeat while (" + string.Concat(Enumerable.Repeat(") is (a) not (", 3_400)),
        "start\nrepeat\n:x;\nrepeat while (" + string.Concat(Enumerable.Repeat(") -[", 12_000)),
        "start\n:" + string.Concat(Enumerable.Repeat(";a", 24_000)) + "\n@",
        "A -> B\nbox " + string.Concat(Enumerable.Repeat("\"\"", 24_000)),
        "autonumber \"" + new string('<', 44_000) + "\"\n" + string.Concat(Enumerable.Repeat("A->B\n", 499)),
        "class A\nnote left of A " + string.Concat(Enumerable.Repeat("[[{", 16_000)),
        "class A\nnote left of A " + string.Concat(Enumerable.Repeat("[[a ", 12_000)),
        "class A\nnote left of A [[" + string.Concat(Enumerable.Repeat("a{", 24_000)),
        "class A\nnote left of A::" + string.Concat(Enumerable.Repeat("\"[[", 16_000)),
        "class A\nnote left of A::" + new string(':', 48_000),
        "class A\nnote left of A " + string.Concat(Enumerable.Repeat("<<", 24_000)),
        "class A\nnote left of A " + string.Concat(Enumerable.Repeat("#a;", 16_000)),
        "class A\nnote left of A " + string.Concat(Enumerable.Repeat("$a ", 16_000)) + "x",
        "A --> ==b==\na" + new string('.', 48_000),
        "A --> ==b==\nnote " + string.Concat(Enumerable.Repeat("left ", 9_000)) + "of A",
        "state A\n" + new string('=', 24_000) + "b" + new string('=', 24_000) + "x --> A",
    ];

    [Theory]
    [MemberData(nameof(LongStatements))]
    public void ToSvg_OneLongStatement_IsRefusedWithLittleWork(string body)
    {
        // The memory stands for the time, which a test cannot rely on. The token only ends a test that would run
        // for very long
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml", limit.Token));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000_000);
    }

    [Fact]
    public void ToSvg_Defect_IsWrappedWithTheOriginalInside()
    {
        var defect = new InvalidOperationException("the plate is empty");

        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.WrapDefects(() => throw defect));

        Assert.Same(defect, error.InnerException);
        Assert.Equal((PlantUmlDiagnosticCodes.RenderFailed, 0, 0), (error.Code, error.Line, error.Column));
        Assert.Equal(
            "the drawing failed unexpectedly (InvalidOperationException: the plate is empty); report the diagram at https://github.com/sonatique/PlantUML.Net/issues",
            error.Message);
    }

    [Fact]
    public void ToSvg_RefusalOrCancellation_IsNotWrapped()
    {
        Exception[] errors =
        [
            new PlantUmlException(PlantUmlDiagnosticCodes.SyntaxError, "no", new PlantUmlLocation(2, 1)),
            new OperationCanceledException(),
            new TaskCanceledException(),
        ];

        Assert.All(errors, error => Assert.Same(error, Record.Exception(() => PlantUmlDiagram.WrapDefects(() => throw error))));
    }

    [Fact]
    public void ToSvg_NullSource_NamesTheParameter() =>
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(() => PlantUmlDiagram.ToSvg(null!)).ParamName);

    /// <summary>
    ///     Validates that the function gets each name once, in the order of the text, in the form that its documentation
    ///     promises, and the one that is not there too.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_Include_AsksOnceForEachName()
    {
        // Arrange
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sub/a.puml"] = "!include ../b.puml\n!include_many ../../c.puml\n",
            ["b.puml"] = "!include_many sub\\a.puml\n",
            ["../c.puml"] = "A -> B : same\n",
            ["parts.puml"] = "!startsub P\nB -> A : part\n!endsub\n",
        };
        var asked = new List<string>();
        const string Body = "@startuml\n!if 0\n!include false.puml\n!endif\n!include ./sub/a.puml\n!includesub parts.puml!P\n!includesub parts.puml!P\n!include_many ../c.puml";

        // Act
        var svg = PlantUmlDiagram.ToSvg($"{Body}\n@enduml", Ask);
        var drawn = asked.ToArray();
        asked.Clear();
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"{Body}\n!include no.puml\n!include later.puml\n@enduml", Ask));

        // Assert
        Assert.Equal(["sub/a.puml", "b.puml", "../c.puml", "parts.puml"], drawn);
        Assert.Equal([.. drawn, "no.puml"], asked);
        Assert.Equal((9, 1, "'no.puml' is not there, or may not be read"), (ex.Line, ex.Column, ex.Message));
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nA -> B : same\nA -> B : same\nB -> A : part\nB -> A : part\nA -> B : same\n@enduml"), svg);

        string? Ask(string name)
        {
            asked.Add(name);
            return files.GetValueOrDefault(name);
        }
    }

    /// <summary>
    ///     Validates that every include is refused where no function gives files, and that one in a branch that does not run
    ///     does no harm.
    /// </summary>
    /// <param name="line">The include.</param>
    [Theory]
    [InlineData("!include x.puml")]
    [InlineData("!include_once x.puml")]
    [InlineData("!include_many x.puml")]
    [InlineData("!includeurl x.puml")]
    [InlineData("!include <x>")]
    [InlineData("!include http://example.org/x")]
    [InlineData("!include")]
    [InlineData("!includesub x.puml!A")]
    [InlineData("!includedef x.puml")]
    [InlineData("!import x.zip")]
    public void PlantUmlDiagram_ToSvg_WithoutAFunction_RefusesEveryInclude(string line)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\nA -> B\n {line}\n@enduml"));
        Assert.Equal((3, 2, $"'{line.Split(' ')[0]}' is refused: a diagram reads no file"), (ex.Line, ex.Column, ex.Message));
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nA -> B\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\nA -> B\n!if 0\n{line}\n!endif\n@enduml"));
    }

    /// <summary>
    ///     Validates the argument contract of both functions.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_NullArgument_Throws()
    {
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(() => PlantUmlDiagram.ToSvg(null!, _ => null)).ParamName);
        Assert.Equal("include", Assert.Throws<ArgumentNullException>(() => PlantUmlDiagram.ToSvg("A -> B", null!)).ParamName);

        // (this call compiled before there was a second function, and means the same)
        Assert.Equal(PlantUmlDiagram.ToSvg("A -> B"), PlantUmlDiagram.ToSvg("A -> B", default));
    }

    /// <summary>
    ///     Validates that an exception of the function is the inner one of ours, at the include, that its message, which can
    ///     hold a path, is no part of ours, and that a cancel comes out as it is.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_FunctionThatThrows_IsOnePlantUmlException()
    {
        // Arrange
        const string Text = "@startuml\nA -> B\n!include a.puml\n@enduml";
        var denied = new UnauthorizedAccessException("no right to read it");
        var refusal = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nx y z\n@enduml"));

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(Text, _ => throw denied));
        var inFile = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(Text, name => name == "a.puml" ? "\n !include b.puml" : throw refusal));

        // Assert
        Assert.Equal((3, 1, "'a.puml' cannot be read"), (ex.Line, ex.Column, ex.Message));
        Assert.Same(denied, ex.InnerException);
        Assert.Equal((3, 1, "in 'a.puml', line 2, column 2: 'b.puml' cannot be read"), (inFile.Line, inFile.Column, inFile.Message));
        Assert.Same(refusal, inFile.InnerException);

        // A cancel of any kind is no refusal
        var canceled = new TaskCanceledException();
        Assert.Same(canceled, Assert.Throws<TaskCanceledException>(() => PlantUmlDiagram.ToSvg(Text, _ => throw canceled)));

        // It is one too when the function cancels, whatever it does then
        Func<string?>[] endings = [() => "A -> B", () => null, () => new string('x', 1_000_000), () => throw denied];
        Assert.All(endings, ending =>
        {
            using var source = new CancellationTokenSource();
            Assert.ThrowsAny<OperationCanceledException>(() => PlantUmlDiagram.ToSvg(Text, Cancel, source.Token));

            string? Cancel(string name)
            {
                source.Cancel();
                return ending();
            }
        });
    }

    /// <summary>
    ///     Validates that the function may draw another diagram, also with itself, and that one which never ends doing so is
    ///     refused.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_FunctionThatDraws_Works()
    {
        // Arrange
        const string Text = "@startuml\n!$x = 1\n!include {0}\nA -> B : $x\n@enduml";
        var inner = string.Empty;

        // Act
        var svg = PlantUmlDiagram.ToSvg(Text.Replace("{0}", "a", StringComparison.Ordinal), Draw);
        var (error, _) = OnSmallStack(token => PlantUmlDiagram.ToSvg(Text, Again, token));

        // Assert
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nA -> B : 2\n@enduml"), svg);
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nA -> B : 3\n@enduml"), inner);
        Assert.Equal("'{0}' cannot be read", Assert.IsType<PlantUmlException>(error).Message);

        string? Draw(string name)
        {
            inner = name == "a" ? PlantUmlDiagram.ToSvg(Text.Replace("{0}", "b", StringComparison.Ordinal), Draw) : inner;
            return name == "a" ? "!$x = 2" : "!$x = 3";
        }

        string? Again(string name) => PlantUmlDiagram.ToSvg(Text, Again);
    }

    /// <summary>
    ///     Validates a mistake that the reading of the diagram finds in a file of a file: the line of the outer include, and
    ///     the inner file with its line in the message.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_MistakeInAFileInAFile_NamesBoth()
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(
            "@startuml\nA -> B\n  !include one.puml\n@enduml",
            name => name == "one.puml" ? "B -> A\n!include sub/two.puml" : "@startuml\nA -> A\n  actor A\n@enduml"));

        Assert.Equal(
            (3, 3, "in 'sub/two.puml', line 3, column 3: the participant 'A' is in use since line 2 of the diagram, so its kind cannot change"),
            (ex.Line, ex.Column, ex.Message));
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    ///     Validates that a file of 10 MB is refused at its include before anything is made of it.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_LargeFile_IsRefusedAtTheInclude()
    {
        // The documentation promises 200,000 characters
        const string Text = "@startuml\nA -> B\n!include a.puml\n@enduml";
        var most = 200_000 - Text.Length;
        Assert.Equal(PlantUmlDiagram.ToSvg("A -> B"), PlantUmlDiagram.ToSvg(Text, _ => "'".PadRight(most)));
        Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(Text, _ => "'".PadRight(most + 1)));

        var file = string.Concat(Enumerable.Repeat("A\n", 5_000_000));
        var (error, bytes) = OnSmallStack(token => PlantUmlDiagram.ToSvg(Text, _ => file, token));

        var ex = Assert.IsType<PlantUmlException>(error);
        Assert.Equal((3, 1, "with 'a.puml' the diagram and its files are longer than 4 times the limit of 50000 characters"), (ex.Line, ex.Column, ex.Message));
        Assert.InRange(bytes, 0, 1_000_000);
    }

    /// <summary>
    ///     Validates that a Turkish computer includes the same files, and draws the same: there the small letter of I is not i.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_TurkishCulture_IncludesAndExpandsTheSame()
    {
        // Arrange
        const string Text = "@startuml\n!$I = %upper(\"i\")\n!include SIDI/I.puml!ID\n!includesub SIDI/I.puml!PI\nIda -> Bob : $I %lower(\"I\")\n@enduml";
        const string Included = "@startuml(id=ID)\nIda -> Bob : i\n@enduml\n@STARTUML\n!startsub PI\nBob -> Ida : I\n!endsub\n@ENDUML\n";
        var before = CultureInfo.CurrentCulture;
        var asked = new List<string>();
        var plain = Draw();

        // Act / Assert
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal(plain, Draw());
            foreach (var name in new[] { "FILE:x", "HTTP://I/i", "PRN.I", "conin$" })
            {
                Assert.Contains("is no name that a diagram can include", Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"!include {name}", _ => throw new InvalidOperationException())).Message);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        Assert.Equal(["SIDI/I.puml", "SIDI/I.puml"], asked);

        string Draw() => PlantUmlDiagram.ToSvg(Text, name =>
        {
            asked.Add(name);
            return Included;
        });
    }

    /// <summary>
    ///     Validates that a diagram in a text of an included file is drawn, and that a mistake in it has its place.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_NestedDiagramInAFile_IsDrawn()
    {
        const string Included = "note as N\n{{\nX -> Y : #\n}}\nend note";
        const string Text = "@startuml\ncomponent C\n!include a.puml\n@enduml";
        Assert.Equal(
            PlantUmlDiagram.ToSvg(Text.Replace("!include a.puml", Included, StringComparison.Ordinal)),
            PlantUmlDiagram.ToSvg(Text, _ => Included));

        // The character that marks a nested diagram in the library brings none from a file either
        Assert.Contains("{{\uFFFD0\uFFFD", PlantUmlDiagram.ToSvg("!include a.puml", _ => "A -> B : {{\uFDEF0\uFDEF"), StringComparison.Ordinal);

        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(Text, _ => Included.Replace("X -> Y : #", "X -> Y\nactor X", StringComparison.Ordinal)));
        Assert.StartsWith("in 'a.puml', line 4, column 1: the participant 'X' is in use since line 3 of 'a.puml'", ex.Message, StringComparison.Ordinal);
        Assert.Equal((3, 1), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates one text that uses every part of the preprocessor, on a Turkish computer, with the line ends of Windows
    ///     and a stack of 1 MB: the drawing is that of the lines that PlantUML makes of the text.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_EveryPartOfThePreprocessor_SameDrawingAsItsLines()
    {
        // Arrange
        const string Text = """
            ---
            owner: Ida
            ---
            @startuml(id=a) one two
            /' a comment
            over two lines '/
            ' and a line
            !$I = 1 + 2 * 3
            !$I ?= 9
            !$text = 'a' + \
              "b"
            !$o = {
              "list": [1, "two", {"k": "v"}],
            ' in a value
              "i": "I"
            }
            !global $g = $o.list[1]
            !define FLAG
            !define NAME Ida
            !define ARROW(a, b="Bob") a -> b
            !definelong BOTH(x)
            NAME -> x : first
            x -> NAME : second
            !enddefinelong
            !function $twice($n, $by=2) return $n * $by
            !final function $find($list, $what)
            !foreach $e in $list
            !if $e == $what
            !return "found"
            !endif
            !endfor
            !return "no"
            !END FUNCTION
            !procedure $say($from, $to, $what="hi")
            !local $said = %upper($what)
            $from -> $to : $said $g
            !endprocedure
            !unquoted procedure $plain($words)
            NAME -> Bob : $words
            !endprocedure
            title %lower("TITLE I") $I $text
            !ifdef FLAG && !OTHER
            ARROW(NAME) : one
            !endif
            !ifndef FLAG
            lost
            !else
            ARROW(NAME, Bob) : two /' c '/
            !endif
            !if $I > 7
            lost
            !elseif $I == 7 && %not(0)
            Ida -> Bob : $o.i $o.list[2].k $twice(4) $twice(4, $by=3)
            !ENDIF
            !$i = 0
            !while $i < 2
            !$i = $i + 1
            Ida -> Bob : turn $i
            !endwhile
            BOTH(Bob)
            $say("Ida", "Bob")
            $say("Ida", "Bob", $what="i")
            $plain(hello world)
            %invoke_procedure("$say", "Bob", "Ida", "called")
            Ida -> Bob : %call_user_func("$twice", 5) %eval("1 + 1") $find($o.list, "two")
            !startsub PART
            Bob -> Ida : part $i
            !endsub
            !$i = 5
            !includesub PART
            !include parts/I.puml
            !include parts/I.puml
            !include_many parts/I.puml
            !includesub parts/I.puml!SUB
            !undef NAME
            !assert $i == 5 : "no"
            !log said $i
            !dump_memory now
            !option handwritten false
            note over Ida
            %retrieve_procedure("$say", "Ida", "Bob", "in")
            {{
            class I$i
            }}
            end note
            @pause
            lost
            @append Ida -> Bob : later
            @unpause
            NAME -> Bob : last
            !exit
            lost
            @enduml
            """;
        const string Included = """
            @startuml
            Ida -> Bob : from a file $i %strlen("İI")
            !startsub SUB
            Bob --> Ida : a part of it
            !endsub
            @enduml
            """;
        const string Lines = """
            @startuml
            title title i 7 ab
            Ida -> Bob : one
            Ida -> Bob : two
            Ida -> Bob : I v 8 12
            Ida -> Bob : turn 1
            Ida -> Bob : turn 2
            Ida -> Bob : first
            Bob -> Ida : second
            Ida -> Bob : HI two
            Ida -> Bob : I two
            Ida -> Bob : hello world
            Bob -> Ida : CALLED two
            Ida -> Bob : 10 2 found
            Bob -> Ida : part 2
            Bob -> Ida : part 5
            Ida -> Bob : from a file 5 2
            Bob --> Ida : a part of it
            Ida -> Bob : from a file 5 2
            Bob --> Ida : a part of it
            Bob --> Ida : a part of it
            note over Ida
            Ida -> Bob : IN two
            {{
            class I5
            }}
            end note
            Ida -> Bob : later
            NAME -> Bob : last
            @enduml
            """;
        string? drawn = null;

        // Act
        var (error, _) = OnSmallStack(token =>
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            drawn = PlantUmlDiagram.ToSvg(Text.ReplaceLineEndings("\r\n"), name => name == "parts/I.puml" ? Included.ReplaceLineEndings("\r\n") : null, token);
        });

        // Assert
        Assert.Null(error);
        Assert.Equal(PlantUmlDiagram.ToSvg(Lines), drawn);
    }

    /// <summary>
    ///     Validates the reason for each part of the preprocessor that is refused: what would not depend on the text alone,
    ///     what would open a file or an address, and what is not there yet. The function for the files is never asked.
    /// </summary>
    /// <param name="line">The line of the text.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="message">The reason.</param>
    [Theory]
    [InlineData("A -> B : %reverse_hsluv_color(\"red\")", 10, "the built-in function '%reverse_hsluv_color()' is not supported (it needs the colors of HSLuv; %reverse_color is supported)")] // B59
    [InlineData("A -> B : %xargs()", 10, "the built-in function '%xargs()' is not supported (it reads the rest of the line of @startuml)")] // B60
    [InlineData("A -> B : %random()", 10, "the built-in function '%random()' is not supported (the drawing would change by chance)")] // B61
    [InlineData("A -> B : %now()", 10, "the built-in function '%now()' is not supported (the drawing would change with the time)")] // B62
    [InlineData("A -> B : %date(\"yyyy\", 0, \"UTC\")", 10, "the built-in function '%date()' is not supported (the drawing would change with the time)")] // B63
    [InlineData("A -> B : %getenv(\"X\")", 10, "the built-in function '%getenv()' is not supported (it reads the environment of the computer)")] // B64
    [InlineData("A -> B : %filename()", 10, "the built-in function '%filename()' is not supported (the text of the diagram has no file here)")] // B65
    [InlineData("A -> B : %filename_no_extension()", 10, "the built-in function '%filename_no_extension()' is not supported (the text of the diagram has no file here)")] // B66
    [InlineData("A -> B : %dirpath()", 10, "the built-in function '%dirpath()' is not supported (the text of the diagram has no file here)")] // B67
    [InlineData("A -> B : %filedate()", 10, "the built-in function '%filedate()' is not supported (the text of the diagram has no file here)")] // B68
    [InlineData("A -> B : %file_exists(\"x\")", 10, "the built-in function '%file_exists()' is not supported (the library opens no file by itself)")] // B69
    [InlineData("A -> B : %load_json(\"x.json\")", 10, "the built-in function '%load_json()' is not supported (the library opens no file by itself)")] // B70
    [InlineData("A -> B : %get_current_theme()", 10, "the built-in function '%get_current_theme()' is not supported yet")] // B71
    [InlineData("A -> B : %get_all_theme()", 10, "the built-in function '%get_all_theme()' is not supported yet")] // B72
    [InlineData("A -> B : %get_all_stdlib()", 10, "the built-in function '%get_all_stdlib()' is not supported yet")] // B73
    [InlineData("A -> B : %get_stdlib(\"x\")", 10, "the built-in function '%get_stdlib()' is not supported yet")] // B74
    [InlineData("!import x.zip", 1, "'!import' is not supported")] // D5
    [InlineData("!theme plain", 1, "'!theme' is not supported")] // D6
    [InlineData("!include <C4/C4>", 1, "'!include <C4/C4>' is not supported yet: the library brings no files")] // I15
    [InlineData("!include http://example.org/x.puml", 1, "'http://example.org/x.puml' is no name that a diagram can include")] // I16
    [InlineData("!includeurl https://example.org/x.puml", 1, "'https://example.org/x.puml' is no name that a diagram can include")]
    [InlineData("!include C:/x.puml", 1, "'C:/x.puml' is no name that a diagram can include")] // I17
    [InlineData("!include /x.puml", 1, "'/x.puml' is no name that a diagram can include")]
    [InlineData("!include ~/x.puml", 1, "'~/x.puml' is no name that a diagram can include")]
    [InlineData("!include ::/x.puml", 1, "'::/x.puml' is no name that a diagram can include")]
    [InlineData("!include [x]", 1, "'[x]' is no name that a diagram can include")]
    [InlineData("!includedef name", 1, "'!includedef' is not supported")] // I18
    public void PlantUmlDiagram_ToSvg_PartOfThePreprocessorThatIsRefused_SaysWhy(string line, int column, string message)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\nA -> B\n{line}\n@enduml", _ => throw new InvalidOperationException()));
        Assert.Equal((3, column, message), (ex.Line, ex.Column, ex.Message));
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    ///     Validates that what stands behind <c>@startuml</c> changes nothing (R20).
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_TextBehindTheStart_ChangesNothing() =>
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nA -> B\n@enduml"), PlantUmlDiagram.ToSvg("@startuml(id=a) one\nA -> B\n@enduml"));
}
