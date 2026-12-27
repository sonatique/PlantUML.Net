using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System integration tests for the library: reading PlantUML text.
/// </summary>
public class PlantUmlSystemIntegrationTests
{
    /// <summary>
    ///     Validates that an invalid diagram fails with a located, coded, hinted error in the original text.
    /// </summary>
    [Fact]
    public void PlantUml_Open_InvalidText_FailsLocated()
    {
        // Arrange
        const string text = "@startuml\nAlice -> Bob\nthis is not a statement\n@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal((3, 1), (ex.Line, ex.Column));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that one unreadable message from a participant named <c>Agent</c> (a deployment keyword) fails at
    ///     the message as a sequence syntax error, not at a valid participant declaration as a deployment error.
    /// </summary>
    [Fact]
    public void PlantUml_Open_BadMessageFromKeywordNamedParticipant_FailsAtTheMessage()
    {
        // Arrange
        const string text = "@startuml\nactor User\nparticipant Agent\nUser -> Agent : request\nAgent -> (B : call tool\nAgent --> User : answer\n@enduml\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal((5, 1), (ex.Line, ex.Column));
        Assert.Contains("'Agent -> (B : call tool' is not a statement of a sequence diagram", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("deployment", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the supported preprocessor subset is applied before the diagram type is detected, offline.
    /// </summary>
    [Fact]
    public void PlantUml_Preprocessor_SubsetIsApplied()
    {
        // Arrange
        const string text = "@startuml\n' the macro decides the type\n!define DECLARE class\n!$name = \"Car\"\nDECLARE $name\n@enduml\n";

        // Act
        var document = PlantUmlDocument.Parse(text);

        // Assert
        Assert.Equal("class", document.DiagramType);
    }

    /// <summary>
    ///     Validates that a text over the size limit is refused before it is read.
    /// </summary>
    [Fact]
    public void PlantUml_Limits_OversizedText_IsRefused()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxTextSize = 100 };
        var text = "@startuml\n" + string.Concat(Enumerable.Repeat("Alice -> Bob : a message\n", 50)) + "@enduml\n";

        // Act / Assert
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, limits));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 0, 0), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a skin parameter block (<c>skinparam element { BackgroundColor ... }</c>) is read in every drawn
    ///     type: the diagram keeps its type and fills its element with the block's color.
    /// </summary>
    /// <param name="type">The expected type.</param>
    /// <param name="element">The element the block styles.</param>
    /// <param name="body">The statements after the block.</param>
    [Theory]
    [InlineData("sequence", "participant", "A -> B : x")]
    [InlineData("activity", "activity", "start\n:a;\nstop")]
    [InlineData("class", "class", "class A\nA --> B")]
    [InlineData("object", "object", "object O")]
    [InlineData("state", "state", "[*] --> S")]
    [InlineData("usecase", "usecase", "actor A\nA --> (U)")]
    [InlineData("component", "component", "[C] --> [D]")]
    [InlineData("deployment", "node", "node N")]
    public void PlantUml_SkinParamBlock_ColorsTheElementInEveryType(string type, string element, string body)
    {
        // Arrange
        var document = PlantUmlDocument.Parse($"@startuml\nskinparam {element} {{\n  BackgroundColor #DBEAFE\n}}\n{body}\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal(type, document.DiagramType);
        Assert.Contains(scene.Items.OfType<ScenePath>(), path => path.Fill == new Rgba32(0xDB, 0xEA, 0xFE, 255));
    }

    /// <summary>
    ///     Validates that the small boxes of a tree have the fill of the box around the text, as in PlantUML's pictures,
    ///     and none where the text stands in no box.
    /// </summary>
    /// <param name="body">The text of the diagram.</param>
    /// <param name="fills">The expected fills in alphabetical order.</param>
    [Theory]
    [InlineData("class A #pink {\n|_ b\n}", "FFC0CB")]
    [InlineData("class A #transparent {\n|_ b\n}", "none")]
    [InlineData("object A {\n|_ b\n}", "F1F1F1")]
    [InlineData("json A #pink {\n\"k\": \"|_ b\",\n\"|_ c\": 1\n}", "FFC0CB FFC0CB")]
    [InlineData("class A\nnote right of A #pink\na\n|_ b\nend note", "FFC0CB")]
    [InlineData("class A\nclass B\nA --> B : a\\n|_ b", "none")]
    [InlineData("package \"a\\n|_ b\" #pink {\nclass A\n}", "FFC0CB")]
    [InlineData("component \"a\\n|_ b\" as A #pink", "FFC0CB")]
    [InlineData("component \"a\\n|_ b\" as A #pink {\n[B]\n}", "FFC0CB")]
    [InlineData("action \"a\\n|_ b\" as A #pink", "FFC0CB")]
    [InlineData("process \"a\\n|_ b\" as A #pink {\n[B]\n}", "FFC0CB")]
    [InlineData("archimate #Business \"a\\n|_ b\" as A", "FFFFCC")]
    [InlineData("component B\ninterface \"a\\n|_ b\" as A #pink", "none")]
    [InlineData("state \"a\\n|_ b\" as A #pink\nA : c\\n|_ d", "FFC0CB FFC0CB")]
    [InlineData("participant \"a\\n|_ b\" as A #pink\nA -> A : x", "FFC0CB FFC0CB")]
    [InlineData("actor \"a\\n|_ b\" as A #pink\nA -> A : x", "none none")]
    [InlineData("box \"a\\n|_ b\" #pink\nparticipant A\nend box\nA -> A : x", "FFC0CB")]
    [InlineData("A -> A : x\n== a\\n|_ b ==", "EEEEEE")]
    [InlineData("start\n:a\n|_ b;\nnote right #pink\na\n|_ b\nend note\nstop", "F1F1F1 FFC0CB")]
    [InlineData("start\nif (a\\n|_ b) then (y\\n|_ z)\n:c;\nendif\nstop", "F1F1F1 F1F1F1")]
    [InlineData("partition \"a\\n|_ b\" #pink {\n:x;\n}", "FFC0CB")]
    public void PlantUml_TreeBoxes_HaveTheFillAroundThem(string body, string fills)
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\n" + body + "\n@enduml\n").LayoutScene();

        // Assert
        var boxes = scene.Items.OfType<ScenePath>().Where(p => p.Segments[^1].Kind == SceneSegmentKind.Close
            && Scene.BoundsOf([p with { Stroke = null }])!.Value is { Width: > 1.99 and < 2.01, Height: > 1.99 and < 2.01 });
        Assert.Equal(fills.Split(' '), boxes.Select(p => p.Fill is { A: > 0 } c ? $"{c.R:X2}{c.G:X2}{c.B:X2}" : "none").Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Validates that the text color <c>automatic</c> is white for the words on a dark fill of their own element, and
    ///     black for all others, as in PlantUML's pictures.
    /// </summary>
    /// <param name="body">The text of the diagram.</param>
    /// <param name="white">The words that are white.</param>
    [Theory]
    [InlineData("box \"t\" #navy\nparticipant A #black\nend box\nactor B #black\nA -> B : x\nnote over A #black : n", "A t n")]
    [InlineData("start\npartition Q #navy {\n:a;\nnote right #black : n\n}\n:b; <<#black>>\nstop", "Q n b")]
    [InlineData("state A #navy : x\nstate B\nA --> B : l\nnote right of B #black : n", "A x n")]
    [InlineData("class A\nclass B\nA --> B : l\nnote on link #black : n\nnote left of A #navy : m\nnote \"o\" as N #black", "n m o")]
    [InlineData("state A #navy : x\nstate A {\nstate b #black\n}", "b")]
    [InlineData("skinparam backgroundColor navy\nstate A #white : x\nstate A {\nstate b #white\n}", "A x")]
    public void PlantUml_AutomaticFontColor_IsSeenOnTheFill(string body, string white)
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nskinparam defaultFontColor automatic\n" + body + "\n@enduml\n").LayoutScene();

        // Assert
        var words = scene.Items.OfType<SceneText>().Where(t => t.Role != "class-spot-text").SelectMany(t => t.Runs).ToLookup(r => r.Color, r => r.Text);
        Assert.Equal(white.Split(' ').Order(StringComparer.Ordinal), words[SkinTheme.White].Distinct().Order(StringComparer.Ordinal));
        Assert.NotEmpty(words[SkinTheme.Black]);
        Assert.Empty(words[SkinTheme.Black].Intersect(words[SkinTheme.White]));
    }

    /// <summary>
    ///     Validates <c>text:automatic</c> at an element, a frame, a link, and a note: the text is white on a dark fill, as
    ///     in PlantUML's pictures.
    /// </summary>
    /// <param name="body">The text of the diagram.</param>
    /// <param name="white">The words that are white.</param>
    [Theory]
    [InlineData("state A #navy;text:Automatic\nstate B #yellow;text:automatic\nstate C", "A")]
    [InlineData("class A #navy;text:automatic;header:white {\nx\n}\nclass B #text:automatic;back:navy {\ny\n}", "x B y")]
    [InlineData("package P #navy;text:automatic {\nclass c\n}", "P")]
    [InlineData("start\n:a; <<#navy;text:automatic>>\n:b; <<#navy>> <<###automatic>>\n:c;", "a b")]
    [InlineData("skinparam backgroundColor navy\nstate A #white;text:automatic {\nstate b #navy;text:automatic\n}", "b")]
    [InlineData("component A #navy;text:automatic\nrectangle R #navy;text:automatic {\n[b]\n}", "A R")]
    [InlineData("start\n:a;\nnote right #navy;text:automatic : n", "n")]
    [InlineData("skinparam backgroundColor navy\nclass A\nclass B\nA --> B #line:red;text:automatic : t", "t")]
    public void PlantUml_AutomaticTextColorOfAnElement_IsSeenOnTheFill(string body, string white)
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\n" + body + "\n@enduml\n").LayoutScene();

        // Assert
        var words = scene.Items.OfType<SceneText>().Where(t => t.Role != "class-spot-text").SelectMany(t => t.Runs).ToLookup(r => r.Color, r => r.Text);
        Assert.Equal([SkinTheme.Black, SkinTheme.White], words.Select(w => w.Key).OrderBy(c => c.R));
        Assert.Equal(white.Split(' ').Order(StringComparer.Ordinal), words[SkinTheme.White].Order(StringComparer.Ordinal));
    }
}
