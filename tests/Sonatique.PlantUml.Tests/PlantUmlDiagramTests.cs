using System.Collections;
using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of the public function: the same drawing wherever and however it is called.
/// </summary>
public class PlantUmlDiagramTests
{
    // The capital I: in Turkish its small letter is not i
    private const string Source = "@startuml\ntitle Ice\nskinparam BackgroundColor IVORY\nscale 1.5\nactor Ida\nIda -> Bob : 1.5 kg\nnote over Ida\none\ntwo\nend note\n@enduml";

    [Fact]
    public void ToSvg_WindowsLineEnds_SameDrawing() =>
        Assert.Equal(PlantUmlDiagram.ToSvg(Source), PlantUmlDiagram.ToSvg(Source.Replace("\n", "\r\n")));

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    [InlineData("tr-TR")]
    public void ToSvg_OtherLanguageOfTheComputer_SameDrawing(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var expected = PlantUmlDiagram.ToSvg(Source);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try { Assert.Equal(expected, PlantUmlDiagram.ToSvg(Source)); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void ToSvg_ManyAtOnce_SameDrawingsAsOneByOne()
    {
        var sources = new[] { "Fixtures", "Gallery" }
            .SelectMany(folder => Directory.GetFiles(Path.Join(AppContext.BaseDirectory, folder), "*.puml", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal)
            .Select(File.ReadAllText)
            .ToArray();
        Assert.Equal(111, sources.Length);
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
        var svg = PlantUmlDiagram.ToSvg("@startuml\ntitle </title><script>a()</script>\nA -> B : <a href=\"http://x.test\">&#60; \"q\"\nnote over A : <![CDATA[ ]]> <image href='y'/>\n@enduml");

        var elements = XDocument.Parse(svg).Descendants().ToList();
        Assert.All(elements, e => Assert.Contains(e.Name.LocalName, new[] { "svg", "title", "rect", "g", "path", "text", "tspan" }));
        Assert.DoesNotContain(elements.Attributes(), a => a.Name.LocalName is "href" or "src" || a.Name.LocalName.StartsWith("on", StringComparison.Ordinal));
        Assert.Contains("</title><script>a()</script>", elements.Single(e => e.Name.LocalName == "title").Value);
    }

    [Fact]
    public void ToSvg_SideOverTheLimit_IsRefused()
    {
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nscale 100\nA -> B\n@enduml"));

        Assert.Equal((PlantUmlDiagnosticCodes.RenderFailed, 0, 0), (error.Code, error.Line, error.Column));
        Assert.Contains("each side must be between 1 and 8192", error.Message);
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
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\n[-> A : x\n@enduml"));
        Assert.Equal((3, 1), (error.Line, error.Column));
        Assert.StartsWith("messages from or to the diagram border", error.Message);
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
            Nested("package p{0} {{", "class A", "}"),
            Nested("state s{0} {{", "state X", "}"),
            Nested("node n{0} {{", "[A]", "}"),
            "start\n" + Repeated(499, ":a{0};"),
            "class N0\n" + Repeated(500, "N{0} --> N{1}"),
            "state N0\n" + Repeated(500, "N{0} --> N{1}"),
            Repeated(500, "[N{0}] --> [N{1}]"),
            "start\nif (a) then\n:x;\n" + Repeated(200, "elseif (c{0}) then\n:x{0};") + "endif\n",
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
    [InlineData("A -> B\nlegend this text\nx\nendlegend", 3, "'this text' is not a position of the legend")]
    [InlineData("A -> B\nlegend left: x\nx\nendlegend", 3, "'left: x' is not a position of the legend")]
    [InlineData("start\n:a;\nlegend right of it\nx\nendlegend", 4, "'right of it' is not a position of the legend")]
    [InlineData("class A\nlegend #red\nx\nendlegend", 3, "'#red' is not a position of the legend")]
    [InlineData("A -[#zz]> B : x", 2, "'#zz' is not a color")]
    [InlineData("A -> B\nalt #zz x\nA -> B\nend", 3, "'#zz' is not a color")]
    [InlineData("A -> B\nalt#Gold #zz x\nA -> B\nend", 3, "'#zz' is not a color")]
    [InlineData("A -> B\ngroup #zz x\nA -> B\nend", 3, "'#zz' is not a color")]
    [InlineData("A -> B\nalt x\nA -> B\nelse #zz y\nA -> B\nend", 5, "'#zz' is not a color")]
    [InlineData("A -> B\nreturn #zz x", 3, "'#zz' is not a color")]
    [InlineData("A -> B\nautonumber stop now", 3, "'autonumber stop now' is not drawn")]
    public void ToSvg_WhatWouldBeLost_IsRefused(string body, int line, string message)
    {
        var refused = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
        Assert.Equal((line, message), (refused.Line, refused.Message));
    }

    [Theory]
    [InlineData("A -> B\nskinparam a {\n}\nB -> C")]
    [InlineData("A -> B\nlegend\nx\nendlegend")]
    [InlineData("A -> B\nlegend Top  Left\nx\nendlegend")]
    [InlineData("start\n:a;\nlegend bottom\nx\nend legend")]
    [InlineData("class A\nlegend center\nx\nendlegend")]
    [InlineData("A -> B\nalt#Gold x\nA -> B\nelse #Red y\nA -> B\nend")]
    [InlineData("A -> B\nalt #1 x\nA -> B\nelse 5 #times\nA -> B\nend")]
    [InlineData("A -> B\nreturn #5 items")]
    [InlineData("A -[#red,dashed]> B\nautonumber stop")]
    public void ToSvg_WhatIsNearIt_IsDrawn(string body) => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml");

    [Theory]
    [InlineData("@startuml\npackage p {\nclass A\n}\n@enduml")]
    [InlineData("@startuml\nclass A\nclass B\nA --> B\n@enduml")]
    [InlineData("@startuml\nstart\n:a;\n:b;\n@enduml")]
    public void ToSvg_StackTooShort_SaysSo(string source)
    {
        PlantUmlDiagram.ToSvg(source);

        // A thread with less stack than .NET calls sufficient, once the first call has compiled the code
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() => PlantUmlDiagram.ToSvg(source)), 128 * 1024);
        thread.Start();
        thread.Join();

        var refused = Assert.IsType<PlantUmlException>(error);
        Assert.Equal(
            (2, 1, "the diagram is too large or nested too deeply for the stack of this thread"),
            (refused.Line, refused.Column, refused.Message));
        Assert.Null(refused.InnerException);
    }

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
    ];

    [Theory]
    [MemberData(nameof(LongStatements))]
    public void ToSvg_OneLongStatement_IsRefusedWithLittleWork(string body)
    {
        // The memory stands for the time, which a test cannot rely on. The limit of ten seconds only ends a test that
        // would run for minutes
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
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
}
