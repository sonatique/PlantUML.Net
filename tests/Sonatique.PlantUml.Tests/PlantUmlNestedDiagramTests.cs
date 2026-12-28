using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.PlantUmlTestHelpers;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of the diagrams inside the texts of a diagram (<c>{{</c> up to <c>}}</c>): where they are drawn, that they look
///     as they do alone, what is an ordinary text, what is refused, and the bounds.
/// </summary>
public class PlantUmlNestedDiagramTests
{
    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     Compares every nested diagram of the test diagrams with PlantUML's: its size, its shapes and its texts, and its
    ///     place in the kinds whose layout is PlantUML's.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The name of the diagram.</param>
    /// <param name="count">The number of nested diagrams, with the ones in others.</param>
    [Theory]
    [InlineData("sequence", "74-diagram-in-a-note", 11)]
    [InlineData("activity", "63-diagrams-in-texts", 4)]
    [InlineData("class", "51-diagrams-in-texts", 9)]
    [InlineData("component", "41-diagrams-in-texts", 6)]
    public void PlantUmlNested_ReferenceDiagrams_MatchPlantUml(string type, string name, int count)
    {
        // Arrange
        var golden = PlantUmlReferenceMarkTests.LoadGolden(type, name);
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", type, name + ".puml"));

        // Act
        var items = PlantUmlDocument.Parse(text).LayoutScene().Items.Where(i => i.Role == "nested").ToList();

        // Assert
        var (found, ours, texts) = (0, items.OfType<ScenePath>().ToList(), PlantUmlReferenceShapeTests.Texts(items).ToList());
        Compare(golden, 0, 0, type is "sequence" or "activity");
        Assert.Equal(count, found);

        // (PlantUML draws the letter of a class as a shape)
        Assert.DoesNotContain(texts, t => t.Text != "C");

        void Compare(XDocument picture, double left, double top, bool samePlace)
        {
            foreach (var image in picture.Descendants(Svg + "image"))
            {
                var data = ((string)image.Attribute(XName.Get("href", "http://www.w3.org/1999/xlink"))!).Split("base64,")[1];
                var nested = XDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(data)));
                var (width, height) = (Number(image, "width"), Number(image, "height"));
                var words = nested.Descendants(Svg + "text").Where(t => !string.IsNullOrWhiteSpace(t.Value)).ToList();

                // (diagrams of one size are told from each other by their words)
                var background = ours.Find(i => Scene.BoundsOf([i]) is { } b && Near(b.Width, width) && Near(b.Height, height)
                    && (!samePlace || (Near(b.X, left + Number(image, "x")) && Near(b.Y, top + Number(image, "y")))) && words.All(w => TextOf(w, b) is not null));
                Assert.True(background is not null, $"no diagram of {width} x {height}: {string.Join(' ', words.Select(w => w.Value))}");
                var box = Scene.BoundsOf([background])!.Value;

                // (the white background of a graph is missing in PlantUML's SVG, and not in its bitmaps)
                var fill = nested.Descendants(Svg + "rect").FirstOrDefault(r => r.Attribute("x") is null || (string?)r.Attribute("style") == "stroke:none;")?.Attribute("fill")!.Value;
                Assert.Equal(fill ?? "#FFFFFF", Hex(background.Fill), ignoreCase: true);
                Assert.True(ours.Remove(background));
                foreach (var word in words)
                {
                    Assert.True(texts.Remove(TextOf(word, box)!), word.Value);
                }

                foreach (var shape in nested.Descendants().Where(e => e.Name.LocalName is "rect" or "line" or "polygon" or "ellipse" && e.Attribute("x") is null == (e.Name.LocalName != "rect") && (string?)e.Attribute("fill-opacity") != "0" && (string?)e.Attribute("style") != "stroke:none;"))
                {
                    var (x, y) = PlacesOf(shape);
                    Assert.True(
                        ours.Any(p => Scene.BoundsOf([p]) is { } b
                            && ((Near(b.X, box.X + x.Min()) && Near(b.Right, box.X + x.Max()) && Near(b.Y, box.Y + y.Min()) && Near(b.Bottom, box.Y + y.Max()))
                                || (shape.Name.LocalName == "line" && Holds(p, box.X + x[0], box.Y + y[0], box.X + x[1], box.Y + y[1])))),
                        $"no {shape}");
                }

                found++;
                Compare(nested, box.X, box.Y, samePlace: true);
            }
        }

        SceneText? TextOf(XElement word, SceneRect box) => texts.Find(t => t.Text == word.Value.Trim().Replace('\u00A0', ' ')
            && Near(t.X, box.X + Number(word, "x")) && Near(t.Baseline, box.Y + Number(word, "y")));

        // (a line of ours can be a part of a path: a life line, or an open arrow head)
        static bool Holds(ScenePath path, double x1, double y1, double x2, double y2) =>
            path.Segments.Any(s => Near(s.X, x1) && Near(s.Y, y1)) && path.Segments.Any(s => Near(s.X, x2) && Near(s.Y, y2));
        static bool Near(double a, double b) => Math.Abs(a - b) <= 1.5;
        static string Hex(Rgba32? color) => $"#{color!.Value.R:X2}{color.Value.G:X2}{color.Value.B:X2}";
        static double Number(XElement element, string name) => double.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
        static (double[] X, double[] Y) PlacesOf(XElement shape)
        {
            double At(string name) => Number(shape, name);
            switch (shape.Name.LocalName)
            {
                case "rect":
                    return ([At("x"), At("x") + At("width")], [At("y"), At("y") + At("height")]);
                case "ellipse":
                    return ([At("cx") - At("rx"), At("cx") + At("rx")], [At("cy") - At("ry"), At("cy") + At("ry")]);
                case "line":
                    return ([At("x1"), At("x2")], [At("y1"), At("y2")]);
                default:
                    var numbers = Regex.Matches((string)shape.Attribute("points")!, @"-?[\d.]+").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
                    return (numbers.Where((_, i) => i % 2 == 0).ToArray(), numbers.Where((_, i) => i % 2 == 1).ToArray());
            }
        }
    }

    /// <summary>
    ///     Validates every place that can hold a diagram, over several lines and on one line: the diagram and the text around
    ///     it are drawn.
    /// </summary>
    /// <param name="body">The statements; <c>@</c> stands for a diagram on its own lines, <c>$</c> for one on one line.</param>
    /// <param name="texts">The texts around the diagrams.</param>
    [Theory]
    [InlineData("A -> B : hey\\n$\\nyou", "A A B B hey you")]
    [InlineData("A -> B\nnote right\nhey\n@\nyou\nend note", "A A B B hey you")]
    [InlineData("A -> B\nnote over A : $", "A A B B")]
    [InlineData("A -> B\nhnote over A\n@\nendhnote", "A A B B")]
    [InlineData("participant \"hey\\n$\" as A\nhide footbox", "hey")]
    [InlineData("box \"hey\\n$\"\nparticipant A\nend box", "A A hey")]
    [InlineData("group hey\\n$\nA -> B\nend", "A A B B hey")]
    [InlineData("A -> B\n== hey\\n$ ==", "A A B B hey")]
    [InlineData("A -> B\n... hey\\n$ ...", "A A B B hey")]
    [InlineData("ref over A, B\nhey\n@\nend ref", "A A B B hey ref")]
    [InlineData("title\nhey\n@\nend title\nheader $\nA -> B", "A A B B hey")]
    [InlineData("legend\nhey\n@\nend legend\nfooter $\nA -> B", "A A B B hey")]
    [InlineData("class A {\nhey\n@\nyou()\n}", "A C hey you()")]
    [InlineData("class A {\nhey\n--\n@\n..you..\n@\n}", "A C hey you")]
    [InlineData("class A\nA : hey\\n$", "A C hey")]
    [InlineData("class \"hey\\n$\" as A", "C hey")]
    [InlineData("object A {\nhey\n@\n}", "A hey")]
    [InlineData("class A\nclass B\nA -> B : hey\\n$", "A B C C hey")]
    [InlineData("class A\nnote left of A\n@\nend note", "A C")]
    [InlineData("package \"hey\\n$\" {\nclass A\n}", "A C hey")]
    [InlineData("[A]\ncomponent B [\nhey\n@\n]", "A hey")]
    [InlineData("usecase A as \"hey\n@\n\"", "hey")]
    [InlineData("node \"hey\\n$\" as A", "hey")]
    [InlineData("actor \"hey\\n$\" as A\n(B)", "B hey")]
    [InlineData("state \"hey\\n$\" as A", "hey")]
    [InlineData("state A\nA : hey\\n$", "A hey")]
    [InlineData("state A\nA --> [*] : hey\\n$", "A hey")]
    [InlineData("state A\nnote right of A\n@\nend note", "A")]
    [InlineData("start\n:hey\n@\nyou;", "hey you")]
    [InlineData("start\n:hey\n@;", "hey")]
    [InlineData("start\n:hey\n@; <<save>>", "hey")]
    [InlineData("start\n:hey\\n$;", "hey")]
    [InlineData("start\n:hey;\nnote right\n@\nend note", "hey")]
    [InlineData("start\nif (hey\\n$) then (yes)\n:you;\nendif", "hey yes you")]
    [InlineData("start\n-> hey\n@\n;\n:you;", "hey you")]
    [InlineData("start\n:@;", "")]
    [InlineData("start\n: @;\n#red:@;", "")]
    [InlineData("start\n-> @;\n:you;", "you")]
    [InlineData("start\nif (@) then (yes)\n:you;\nendif", "yes you")]
    [InlineData("start\nrepeat\n:hey;\nbackward:@;\nrepeat while (you)", "hey you")]
    [InlineData("component C [@]", "")]
    [InlineData("usecase U as \"@\"", "")]
    public void PlantUmlNested_Place_IsDrawn(string body, string texts)
    {
        // Arrange
        var count = body.Count(c => c is '@' or '$');
        body = body.Replace("@", "{{\nX -> Y : in\n}}", StringComparison.Ordinal).Replace("$", "{{\\nX -> Y : in\\n}}", StringComparison.Ordinal);

        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n").LayoutScene();

        // Assert
        Assert.Equal(texts, WordsOf(scene.Items.Where(i => i.Role != "nested")));
        Assert.Equal(string.Join(' ', Enumerable.Repeat("X X Y Y in", count).SelectMany(t => t.Split(' ')).Order(StringComparer.Ordinal)), WordsOf(scene.Items.Where(i => i.Role == "nested")));
    }

    /// <summary>
    ///     Validates that a nested diagram looks as it does alone, with its own page texts, scale and background, all its
    ///     pages, and nothing of the styles of the diagram around it.
    /// </summary>
    /// <param name="nested">The nested diagram.</param>
    [Theory]
    [InlineData("A -> B : in")]
    [InlineData("title T\nfooter F\nskinparam backgroundColor #FFF8DC\nscale 2\nclass A")]
    [InlineData("mainframe M\nA -> B\nnewpage two\nA -> B")]
    [InlineData("class A\nnewpage\nclass B")]
    [InlineData("start\n:x;\nstop")]
    [InlineData("state S\nS --> [*]")]
    [InlineData("A -> B\nnote right\n{{\nclass C\n}}\nend note")]
    public void PlantUmlNested_Diagram_LooksAsAlone(string nested)
    {
        // Arrange
        var alone = PlantUmlDocument.Parse($"@startuml\n{nested}\n@enduml\n").LayoutScene();
        var (width, height) = ScenePages.SizeOf(alone);

        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\nskinparam backgroundColor pink\nskinparam defaultFontColor red\nA -> B\nnote right\n{{{{\n{nested}\n}}}}\nend note\n@enduml\n").LayoutScene();

        // Assert
        var background = scene.Items.OfType<ScenePath>().First(i => i.Role == "nested");
        var box = Scene.BoundsOf([background])!.Value;
        Assert.Equal((width, height, alone.Background), (box.Width, box.Height, background.Fill));
        Assert.Equal(Describe(ScenePages.Placed(alone, 0, 0)), DescribeNested(scene));
    }

    /// <summary>
    ///     Validates that braces in a text that begin no diagram stay as they are written.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="texts">The texts that are drawn.</param>
    [Theory]
    [InlineData("A -> B : {{", "A A B B {{")]
    [InlineData("A -> B : }}\nnote right : {{ x }}", "A A B B {{ x }} }}")]
    [InlineData("A -> B : {{\\nX -> Y", "A A B B X -> Y {{")]
    [InlineData("A -> B : a\\n{{ x\\n}}", "A A B B a {{ x }}")]
    [InlineData("A -> B : a\\n:{{\\nX -> Y\\n}}", ":{{ A A B B X -> Y a }}")]
    [InlineData("A -> B\nnote right\n{{ uml\n{{UML\n{{foo\n{{json {\n}} x\n}}\nend note", "A A B B {{ uml {{UML {{foo {{json { }} }} x")]
    [InlineData("alt {{\nA -> B\nelse }}\nend", "A A B B [{{] [}}] alt")]
    [InlineData("class A {\n{{x}}\n}}\n+ y : {{\n}", "A C y : {{ {{x}} }}")]
    [InlineData("[A] --> [B] : {{", "A B {{")]
    [InlineData("start\n:{{ x }};\n:a }}\n}};", "a }} {{ x }} }}")]
    [InlineData("state S : {{\nstate T : }}", "S T {{ }}")]
    [InlineData("A -> B\nnote right\nhey\n:{{\nX -> Y\n}}\nend note", ":{{ A A B B X -> Y hey }}")]
    [InlineData("A -> B\nnote right\n:{{\nX -> Y\nend note", ":{{ A A B B X -> Y")]
    [InlineData("A -> B\nlegend\n:{{\nX -> Y\n}}\nend legend", ":{{ A A B B X -> Y }}")]
    [InlineData("class A {\nhey\n:{{\nX -> Y\n}}\n}", ":{{ A C X -> Y hey }}")]
    [InlineData("class A\n{\n:{{\nX -> Y\n}\nclass B", ":{{ A B C C X -> Y")]
    [InlineData("object A {\n:{{\nX -> Y\n}}\n}", ":{{ A X -> Y }}")]
    [InlineData("component C [\nhey\n:{{\nX -> Y\n}}\n]", ":{{ X -> Y hey }}")]
    [InlineData("usecase U as \"hey\n:{{\nX -> Y\n}}\n\"", ":{{ X -> Y hey }}")]
    [InlineData("start\n:a\n:{{\nX -> Y\n}}\nb;", ":{{ X -> Y a b }}")]
    [InlineData("start\n:a\n:{{\nX -> Y\nb;", ":{{ X -> Y a b")]
    [InlineData("start\n:a;\n-> hey\n:{{\nX -> Y\n}}\nyou;\n:b;", ":{{ X -> Y a b hey you }}")]
    [InlineData("start\nif (hey\n:{{\nX -> Y\n}}\n) then\n:a;\nendif", " :{{ X -> Y a hey }}")]
    [InlineData("start\nrepeat\n:a;\nbackward:hey\n:{{\nX -> Y\n}}\nyou;\nrepeat while (x)", ":{{ X -> Y a hey x you }}")]
    [InlineData("A -> B\nnote right\n{{\nP -> Q\nnote right\n:{{\nend note\n}}\nend note", ":{{ A A B B P P Q Q")]
    [InlineData("A -> B : {{\uFDEF0\uFDEF", "A A B B {{\uFFFD0\uFFFD")]
    [InlineData("A -> B\nnote right\n{{\uFDEF0\uFDEF\nend note", "A A B B {{\uFFFD0\uFFFD")]
    public void PlantUmlNested_OrdinaryBraces_AreText(string body, string texts)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n").LayoutScene();

        // Assert
        Assert.Equal(texts, WordsOf(scene.Items));
    }

    /// <summary>
    ///     Validates that a diagram in one line has its own stereotypes, and that the text around it has them too.
    /// </summary>
    /// <param name="body">The statements; <c>@</c> stands for the diagram.</param>
    /// <param name="texts">The texts of the drawing, in order of their letters.</param>
    [Theory]
    [InlineData("A -> B : <<o>>\\n@\\n<<p>>", "A A A B B C «o» «p» «x»")]
    [InlineData("class P\nnote right of P : hey\\n@", "A C C P hey «x»")]
    [InlineData("start\n:hey\\n@;", "A C hey «x»")]
    [InlineData("title hey\\n@\nA -> B", "A A A B B C hey «x»")]
    public void PlantUmlNested_StereotypeInOneLine_IsRead(string body, string texts)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body.Replace("@", "{{\\nclass A <<x>>\\n}}", StringComparison.Ordinal)}\n@enduml\n").LayoutScene();

        // Assert
        Assert.Equal(texts, WordsOf(scene.Items));
    }

    /// <summary>
    ///     Validates that a diagram after the opening of a text on the same line is read as it is on lines of its own.
    /// </summary>
    [Fact]
    public void PlantUmlNested_SharedLine_IsReadAsWritten()
    {
        // Arrange
        const string Nested = "{{\nclass A <<x>> {\n+a \\n b\n{{\nP -> Q\n}}\n}\n}}";

        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\ncomponent C [{Nested}]\n@enduml\n").LayoutScene();

        // Assert
        var expected = PlantUmlDocument.Parse($"@startuml\ncomponent C [\n{Nested}\n]\n@enduml\n").LayoutScene();
        Assert.Contains(expected.Items.OfType<SceneText>(), t => t.Text == "Q");
        Assert.Equal(PlantUmlTestHelpers.Describe(expected), PlantUmlTestHelpers.Describe(scene));
    }

    /// <summary>
    ///     Validates that the braces after any line of the test diagrams are drawn or refused: a mark that stands for a
    ///     diagram is never a part of a text.
    /// </summary>
    /// <param name="lines">The lines.</param>
    [Theory]
    [InlineData(":{{\nX -> Y\n}}")]
    [InlineData(":{{")]
    [InlineData("{{\nX -> Y\n}}")]
    public void PlantUmlNested_AfterAnyLine_LeavesNoMark(string lines)
    {
        // Arrange
        var files = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures"), "*.puml", SearchOption.AllDirectories);
        var drawn = 0;

        // Act
        Parallel.ForEach(files, file =>
        {
            var source = File.ReadAllLines(file);
            for (var i = 1; i < source.Length; i++)
            {
                try
                {
                    var document = PlantUmlDocument.Parse(string.Join('\n', [.. source[..i], lines, .. source[i..]]));
                    var texts = document.LayoutScene().Items.OfType<SceneText>().Select(t => t.Text).Append(document.Title);

                    // Assert
                    Assert.DoesNotContain(texts, t => t?.Contains('\uFDEF') == true);
                    Interlocked.Increment(ref drawn);
                }
                catch (PlantUmlException)
                {
                    // Most lines of a diagram are statements, and there the braces are none
                }
            }
        });
        Assert.InRange(drawn, 200, int.MaxValue);
    }

    /// <summary>
    ///     Validates the refusals, each at its place in the whole text.
    /// </summary>
    /// <param name="body">The statements after line 1.</param>
    /// <param name="line">The line.</param>
    /// <param name="column">The column.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("A -> B\nnote right\n{{\nX -> Y\nend note", 4, 1, "the diagram that starts with '{{' has no '}}'")]
    [InlineData("A -> B\nnote right\n  {{uml\nX -> Y\n}} x\nend note", 4, 3, "the diagram that starts with '{{uml' has no '}}'")]
    [InlineData("A -> B\nnote right\n{{\nX -> Y\n  what is this\n}}\nend note", 6, 3, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nnote right\n{{\nX -> Y\nnote right\n{{\nP -> Q\n  what is this\n}}\nend note\n}}\nend note", 9, 3, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nB -> A : a\\n{{\\nX -> Y\\nwhat is this\\n}}", 3, 1, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("#red:{{\nX -> Y\n  what is this\n}};", 4, 3, "'what is this' is not a statement of a sequence diagram")]
    [InlineData(": {{\nX -> Y\n' no statement\n  what is this\n}};", 5, 3, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("component C [{{\n  X -> Y\n  what is this\n}}]", 4, 3, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("usecase U as \"{{\nX -> Y\nwhat is this\n}}\"", 4, 1, "'what is this' is not a statement of a sequence diagram")]
    [InlineData(":a;\n-> {{\nX -> Y\nwhat is this\n}};\n:b;", 5, 1, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("if ({{\nX -> Y\nwhat is this\n}}) then\n:a;\nendif", 4, 1, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("component C [{{\nclass A {\n{{\nX -> Y\nwhat is this\n}}\n}\n}}]", 6, 1, "'what is this' is not a statement of a sequence diagram")]
    [InlineData("component C [{{\n}}]", 2, 14, "the diagram has no statement that draws something")]
    [InlineData("A -> B\nnote right\n{{\nscale 0.0001\nX -> Y\n}}\nend note", 5, 1, "the diagram is 0 by 0 pixels; each side must be between 1 and 8192")]
    [InlineData("A -> B\nnote right\n{{\nclass A\nnewpage\nscale 0.0001\nclass B\n}}\nend note", 7, 1, "the diagram is 0 by 0 pixels; each side must be between 1 and 8192")]
    [InlineData("A -> B\nB -> A : {{\\nscale 0.0001\\nclass A\\n}}", 3, 1, "the diagram is 0 by 0 pixels; each side must be between 1 and 8192")]
    [InlineData("start\n:a\n{{\nX -> Y\n}};b;\nstop", 4, 1, "the diagram that starts with '{{' has no '}}'")]
    [InlineData("start\n:{{\nX -> Y\n}};b;\nstop", 3, 1, "the diagram that starts with ':{{' has no '}}'")]
    [InlineData("start\n:a\n{{\nX -> Y\n}};b\n}}\nc;\nstop", 6, 1, "'}};b' is not a statement of a sequence diagram")]
    [InlineData("skinparam class {\nBackgroundColor red\n{{\nX -> Y\n}}\n}\nclass A", 4, 1, "'{{ }}' is not a skin parameter")]
    [InlineData("skinparam {\n{{\nX -> Y\n}}\n}\nA -> B", 3, 1, "'{{ }}' is not a skin parameter")]
    [InlineData("A -> B\nnote right\n{{json\n{ \"a\": 1 }\n}}\nend note", 4, 1, "'json' diagrams are not drawn by this version")]
    [InlineData("class A {\nx\n{{mindmap\n* a\n}}\n}", 4, 1, "'mindmap' diagrams are not drawn by this version")]
    [InlineData("A -> B : {{salt\\n{ a }\\n}}", 2, 1, "'salt' diagrams are not drawn by this version")]
    [InlineData("A -> B\nnote right\n{{\n}}\nend note", 4, 1, "the diagram has no statement that draws something")]
    [InlineData("skinparam nodesep 5\nA -> B\nnote right\n{{\n}}\nend note", 5, 1, "the diagram has no statement that draws something")]
    [InlineData("A -> B\n{{\nX -> Y\n}}", 3, 1, "'{{ }}' is not a statement of a sequence diagram")]
    [InlineData("A -> B\nnote right\n{{\nA -> B\nnote right\n{{\nA -> B\nnote right\n{{\nA -> B\nnote right\n{{\nA -> B\n}}\nend note\n}}\nend note\n}}\nend note\n}}\nend note", 13, 1, "the diagram is nested more than 3 deep in the texts of others")]
    public void PlantUmlNested_WrongDiagram_IsRefused(string body, int line, int column, string reason)
    {
        // Act
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((line, column, reason), (error.Line, error.Column, error.Message));
    }

    /// <summary>
    ///     Validates that two nested diagrams from one line of a loop are two, on lines of their own and beside the opening
    ///     of a text, and that a mistake in one of them has its place.
    /// </summary>
    /// <param name="opener">The line that opens the text, or the text and the diagram.</param>
    /// <param name="closer">The line that closes the text.</param>
    /// <param name="second">The text in the second diagram, which can be the same as the first one.</param>
    [Theory]
    [InlineData("component # [\n{{", "}}\n]", "two")]
    [InlineData("component # [{{", "}}]", "two")]
    [InlineData("note as #\n{{", "}}\nend note", "two")]
    [InlineData("component # [\n{{", "}}\n]", "one")]
    [InlineData("component # [{{", "}}]", "one")]
    [InlineData("note as #\n{{", "}}\nend note", "one")]
    public void PlantUmlNestedDiagram_TwoFromOnePlace_AreBothDrawn(string opener, string closer, string second)
    {
        // Arrange
        (int, string)[] Turn(string name, string text) =>
        [
            .. opener.Replace("#", name, StringComparison.Ordinal).Split('\n').Select(line => (2, line)),
            (3, "X -> Y : " + text), (4, text == "wrong" ? "what is this" : "Y -> X"),
            .. closer.Split('\n').Select(line => (5, line)),
        ];

        // Act
        var scene = ParseStatements(null, [(1, "[C]"), .. Turn("A", "one"), .. Turn("B", second)]).LayoutScene();
        var error = Assert.Throws<PlantUmlException>(() => ParseStatements(null, [(1, "[C]"), .. Turn("A", "one"), .. Turn("B", "wrong")]).LayoutScene());

        // Assert
        Assert.Equal($"X X X X Y Y Y Y one {second}", WordsOf(scene.Items.Where(i => i.Role == "nested")));
        Assert.Equal((4, "'what is this' is not a statement of a sequence diagram"), (error.Line, error.Message));
    }

    /// <summary>
    ///     Validates that a mistake in a nested diagram has its place when the lines go backwards: the element is made at
    ///     line 9, and a procedure of the lines 2 to 5 gives it its text.
    /// </summary>
    [Fact]
    public void PlantUmlNestedDiagram_TextFromEarlierLines_KeepsItsPlaces()
    {
        var error = Assert.Throws<PlantUmlException>(() =>
            ParseStatements(null, (9, "[A] --> [B]"), (2, "component A [{{"), (3, "X -> Y"), (4, "what is this"), (5, "}}]")).LayoutScene());

        Assert.Equal((4, 1, "'what is this' is not a statement of a sequence diagram"), (error.Line, error.Column, error.Message));
    }

    /// <summary>
    ///     Validates that a mistake in a diagram on one line of a file names the file once, at the place of the text.
    /// </summary>
    /// <param name="text">The label of the message.</param>
    [Theory]
    [InlineData("{{\\nwhat is this\\n}}")]
    [InlineData("{{\\nX -> Y : {{\\\\nwhat is this\\\\n}}\\n}}")]
    public void PlantUmlNestedDiagram_InOneLineOfAFile_NamesTheFileOnce(string text)
    {
        var file = new SourceLines("\n\n\n", "a.puml", new PlantUmlLocation(7, 1));

        var error = Assert.Throws<PlantUmlException>(() => ParseStatements(file, (2, "A -> B"), (3, "B -> A : " + text)).LayoutScene());

        Assert.Equal((7, 1), (error.Line, error.Column));
        Assert.StartsWith("in 'a.puml', line 3, column 1: '", error.Message, StringComparison.Ordinal);
        Assert.Equal(error.Message.IndexOf("a.puml", StringComparison.Ordinal), error.Message.LastIndexOf("a.puml", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Validates that three levels are drawn, and that the culture and the line ends change nothing.
    /// </summary>
    [Fact]
    public void PlantUmlNested_ThreeLevels_AreDrawnInEveryCulture()
    {
        // Arrange
        const string Text = "@startuml\nskinparam classAttributeIconSize 0\nA -> B : i\nnote right\n{{\nclass I {\n{{\nactor I\nI -> I : {{\\nclass Third\\n}}\n}}\n}\n}}\n\nend note\n@enduml\n";
        var expected = PlantUmlDiagram.ToSvg(Text);
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        try
        {
            // Act
            var actual = PlantUmlDiagram.ToSvg(Text.Replace("\n", "\r\n", StringComparison.Ordinal));

            // Assert
            Assert.Contains(">Third<", expected, StringComparison.Ordinal);
            Assert.Equal(expected, actual);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>
    ///     Validates that the skin parameters for the layout count in the nested diagrams too, as in PlantUML, wherever they
    ///     stand, and that the nested diagram can set its own.
    /// </summary>
    /// <param name="before">The statements before the text.</param>
    /// <param name="inside">The statements in the nested diagram.</param>
    /// <param name="after">The statements after the text.</param>
    /// <param name="hasSign">Whether the member has its sign in place of an icon.</param>
    [Theory]
    [InlineData("", "", "", false)]
    [InlineData("skinparam ClassAttributeIconSize 0", "", "", true)]
    [InlineData("", "", "skinparam classAttributeIconSize 0", true)]
    [InlineData("skinparam classAttributeIconSize 0", "skinparam classAttributeIconSize 8", "", false)]
    public void PlantUmlNested_LayoutSettings_AreInherited(string before, string inside, string after, bool hasSign)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{before}\nA -> B\nnote right\n{{{{\n{inside}\nclass C {{\n+xy\n}}\n}}}}\nend note\n{after}\n@enduml\n").LayoutScene();

        // Assert
        Assert.Equal(hasSign, scene.Items.OfType<SceneText>().Any(t => t.Text == "+xy"));
    }

    /// <summary>
    ///     Validates which skin parameters count in the nested diagrams: they are drawn as if they had them. A line of a text
    ///     sets none.
    /// </summary>
    /// <param name="outside">The statements of the diagram around.</param>
    /// <param name="inside">What sets the same in the nested diagram.</param>
    /// <param name="nested">The nested diagram.</param>
    [Theory]
    [InlineData("skinparam responseMessageBelowArrow true", "skinparam responseMessageBelowArrow true", "A <-- B : x")]
    [InlineData("skinparam sequence {\nresponseMessageBelowArrow true\n}\nskinparam {\nmaxMessageSize 40\nfootbox hide\n}", "skinparam maxMessageSize 40\nskinparam footbox hide", "A <-- B : one two three four")]
    [InlineData("skinparam {\nnodesep 100\nranksep 90\n}", "skinparam nodesep 100\nskinparam ranksep 90", "class A\nA --> B\nA --> C")]
    [InlineData("skinparam nodesep 200\nskinparam {\nnodesep 100\n}", "skinparam nodesep 100", "class A\nA --> B\nA --> C")]
    [InlineData("skinparam {\nnodesep 100\nranksep 90\n}", "skinparam nodesep 100\nskinparam ranksep 90", "state S {\nstate a <<entryPoint>>\nstate b <<entryPoint>>\nstate x\n}\na --> x\nb --> x\n--\nstate y\ny --> z")]
    [InlineData("skinparam class {\nattributeIconSize 0\nBackgroundColor red\n}", "skinparam classAttributeIconSize 0", "class A {\n+xy\n}")]
    [InlineData("skinparam circled {\ncharacter {\nRadius 20\n}\n}", "skinparam circledCharacterRadius 20", "class A")]
    [InlineData("legend\nskinparam nodesep 100\nend legend", "", "class A\nA --> B\nA --> C")]
    [InlineData("note over P\nskinparam {\nnodesep 100\n}\nend note", "", "class A\nA --> B\nA --> C")]
    public void PlantUmlNested_Settings_AreAsIfInside(string outside, string inside, string nested)
    {
        // Act
        var scene = Draw(outside, nested);

        // Assert
        Assert.Equal(Draw(string.Empty, inside + "\n" + nested), scene);
        Assert.Equal(inside.Length == 0, scene == Draw(string.Empty, nested));

        static string Draw(string outside, string nested) =>
            DescribeNested(PlantUmlDocument.Parse($"@startuml\n{outside}\nP -> Q\nnote right\n{{{{\n{nested}\n}}}}\nend note\n@enduml\n").LayoutScene());
    }

    /// <summary>
    ///     Validates that the diagrams in a class body stand below the members of their part, one below the other, and that
    ///     hiding the members of a kind does not hide them.
    /// </summary>
    [Fact]
    public void PlantUmlNested_ClassBody_StandsBelowItsMembers()
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nhide methods\nclass A {\n+one\n{{\nX -> Y\n}}\n{{\nP -> Q\n}}\ntwo()\n--\nthree\n}\n@enduml\n").LayoutScene();

        // Assert
        var texts = scene.Items.OfType<SceneText>().Where(t => t.Text is "one" or "two()" or "X" or "P" or "three").GroupBy(t => t.Text).Select(g => g.First()).OrderBy(t => t.Baseline);
        Assert.Equal(["one", "two()", "X", "P", "three"], texts.Select(t => t.Text));
    }

    /// <summary>
    ///     Validates that what is hidden or removed in the outer diagram stays in the nested one, and the other way round.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="texts">The texts that are drawn.</param>
    [Theory]
    [InlineData("class Z {\n{{\nclass A\nclass B\n}}\n}\nclass A\nremove A", "A B C C C Z")]
    [InlineData("class Z {\n{{\nclass A\nclass Z\nremove Z\n}}\n}\nclass A", "A A C C C Z")]
    [InlineData("class Z {\n{{\nclass A\nhide *\n}}\n}\nclass A\nnewpage\nclass A", "A A C C C Z")]
    [InlineData("A -> B\nactor C\nhide unlinked\nnote over A\n{{\nactor C\nA -> A : m\n}}\nend note", "A A A A B B C C m")]
    [InlineData("A -> B\nactor C\nnote over A\n{{\nactor D\nhide unlinked\n}}\nend note", "A A B B C C D")]
    [InlineData("state A\nstate B\nremove A\nnote right of B\n{{\nstate A\nstate B\nhide B\n}}\nend note", "A B")]
    public void PlantUmlNested_Hidden_StaysInItsDiagram(string body, string texts)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml\n").LayoutScene();

        // Assert
        Assert.Equal(texts, string.Join(' ', scene.Items.OfType<SceneText>().Select(t => t.Text).Order(StringComparer.Ordinal)));
    }

    /// <summary>
    ///     Validates that the title of the drawing names no part of a nested diagram.
    /// </summary>
    [Fact]
    public void PlantUmlNested_Title_HasTheBraces() =>
        Assert.Equal("Shop\n{{ }}\nEnd", PlantUmlDocument.Parse("@startuml\ntitle\nShop\n{{\nA -> B\n}}\nEnd\nend title\nA -> B\n@enduml\n").Title);

    /// <summary>
    ///     Validates that the diagrams in the texts count against the limits of the diagram that has them, each one once.
    /// </summary>
    /// <param name="nodes">The most nodes.</param>
    /// <param name="edges">The most edges.</param>
    /// <param name="line">The line of the refusal, or 0 when all is drawn.</param>
    [Theory]
    [InlineData(6, 4, 0)]
    [InlineData(5, 4, 5)]
    [InlineData(6, 3, 5)]
    [InlineData(3, 4, 3)]
    public void PlantUmlNested_Counts_AreThoseOfThePicture(int nodes, int edges, int line)
    {
        // Arrange: 2 participants and 2 messages, and 2 classes and 1 link in each text
        const string Text = "@startuml\nA -> B\nnote right : {{\\nclass C\\nC -- D\\n}}\nB -> A\nnote right : {{\\nclass C\\nC -- D\\n}}\n@enduml\n";
        var limits = new PlantUmlLimits { MaxNodes = nodes, MaxEdges = edges };

        // Act
        var error = Record.Exception(() => PlantUmlDocument.Parse(Text, limits).LayoutScene());

        // Assert
        Assert.Equal(line, (error as PlantUmlException)?.Line ?? 0);
        Assert.Equal(line == 0, error is null);
        Assert.True(line == 0 || error is PlantUmlException { Code: PlantUmlDiagnosticCodes.LimitExceeded });
    }

    /// <summary>
    ///     Validates that the diagrams in the texts share the work of the diagram that has them.
    /// </summary>
    /// <param name="nested">The nested diagram.</param>
    [Theory]
    [InlineData("A -> B")]
    [InlineData("[A] -> [B]")]
    [InlineData("start\n:a;\n:b;\nstop")]
    public void PlantUmlNested_Work_IsShared(string nested)
    {
        // Arrange
        var alone = new PlantUmlLimits { MaxLayoutWork = 20_000 };
        var text = "class A {\n" + string.Concat(Enumerable.Repeat("{{\n" + nested + "\n}}\n", 200)) + "}";

        // Act
        PlantUmlDocument.Parse($"@startuml\n{nested}\n@enduml\n", alone).LayoutScene();
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{text}\n@enduml\n", new PlantUmlLimits { MaxLayoutWork = 2_000 }).LayoutScene());

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, error.Code);
    }

    /// <summary>
    ///     Validates that large texts with nested diagrams are drawn or refused with little work on a small stack.
    /// </summary>
    /// <param name="start">The start of the text.</param>
    /// <param name="part">The part that is repeated.</param>
    /// <param name="count">How often.</param>
    /// <param name="end">The end of the text.</param>
    /// <param name="line">The line of the refusal, or 0 when the diagram is drawn.</param>
    [Theory]
    [InlineData("scale 0.01\nclass A {\n", "{{\nclass A\n}}\n", 1_900, "}", 0)]
    [InlineData("scale 0.01\nclass A {\n", "{{\nclass A\n}}\n--\n", 1_900, "}", 0)]
    [InlineData("scale 0.01\n", "note \"{{\\nclass A\\n}}\" as N#\n", 990, "", 0)]
    [InlineData("scale 0.02\n", "A -> B : {{\\nX -> Y\\n}}\n", 249, "", 0)]
    [InlineData("", "A -> B : {{\\nX -> Y\\n}}\n", 499, "", 3)]
    [InlineData("A -> B\nnote right\n", "{{\n", 16_000, "end note", 4)]
    [InlineData("A -> B\nnote right\n{{\n", "newpage\nA -> B\n", 3_000, "}}\nend note", 1_006)]
    public void PlantUmlNested_LargeText_IsDrawnOrRefused(string start, string part, int count, string end, int line)
    {
        // Arrange
        var text = new StringBuilder("@startuml\n").Append(start);
        for (var i = 0; i < count; i++)
        {
            text.Append(part.Replace("#", i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        }

        text.Append(end).Append("\n@enduml\n");

        // Act
        var (error, bytes) = OnSmallStack(token => PlantUmlDiagram.ToSvg(text.ToString(), token));

        // Assert
        Assert.Equal(line, error switch { null => 0, PlantUmlException e => e.Line, _ => throw error });
        Assert.InRange(bytes, 0, 500_000_000);
    }

    /// <summary>
    ///     Validates that the deepest groups in the deepest nested diagrams are drawn on a small stack.
    /// </summary>
    /// <param name="open">What opens a group.</param>
    /// <param name="inside">What the text belongs to.</param>
    /// <param name="note">The start of the note.</param>
    /// <param name="close">What closes a group.</param>
    [Theory]
    [InlineData("package p# {\n", "class A\n", "note right\n", "}\n")]
    [InlineData("node p# {\n", "[A]\n", "note right of A\n", "}\n")]
    [InlineData("state p# {\n", "state A\n", "note right of A\n", "}\n")]
    [InlineData("group p#\n", "A -> B\n", "note right\n", "end\n")]
    [InlineData("partition p# {\n", ":a;\n", "note right\n", "}\n")]
    public void PlantUmlNested_DeepGroups_AreDrawn(string open, string inside, string note, string close)
    {
        // Arrange
        string Groups(string text) => string.Concat(Enumerable.Range(0, 30).Select(i => open.Replace("#", i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))) + text + string.Concat(Enumerable.Repeat(close, 30));
        var text = Groups(inside);
        for (var i = 0; i < 3; i++)
        {
            text = Groups(inside + note + "{{\n" + text + "}}\nend note\n");
        }

        // Act
        var (error, _) = OnSmallStack(token => PlantUmlDiagram.ToSvg("@startuml\nscale 0.2\n" + text + "@enduml\n", token));

        // Assert
        Assert.Null(error);
    }

    /// <summary>
    ///     Describes the only nested diagram of a drawing, without its place there.
    /// </summary>
    /// <param name="scene">The drawing.</param>
    /// <returns>The description of its items.</returns>
    private static string DescribeNested(Scene scene)
    {
        var items = scene.Items.Where(i => i.Role == "nested").ToList();
        var box = Scene.BoundsOf([items[0]])!.Value;
        return Describe(items.Skip(1).Select(i => ScenePage.Translate(i, -box.X, -box.Y)));
    }

    private static string Describe(IEnumerable<SceneItem> items) =>
        Regex.Replace(PlantUmlTestHelpers.Describe(new Scene(new SceneRect(0, 0, 1, 1), items.Select(i => i with { Role = "nested", Id = null }).ToList())), @"\d+\.\d+(E-\d+)?", m => double.Parse(m.Value, CultureInfo.InvariantCulture).ToString("0.###", CultureInfo.InvariantCulture));

    private static string WordsOf(IEnumerable<SceneItem> items) =>
        string.Join(' ', items.OfType<SceneText>().Select(t => t.Text.Trim()).Order(StringComparer.Ordinal));
}
