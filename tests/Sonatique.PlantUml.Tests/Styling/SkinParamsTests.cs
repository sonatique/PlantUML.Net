using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Styling;

/// <summary>
///     Unit tests for the <c>SkinParams</c> unit: PlantUML's colors, the line and block forms, the supported subset, and
///     what changes nothing.
/// </summary>
public class SkinParamsTests
{
    /// <summary>
    ///     Gets the statements of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The non-empty statements.</returns>
    private static List<SourceStatement> Statements(string text) =>
        [.. Preprocessor.Run(text, PlantUmlLimits.Default, CancellationToken.None).Block.Statements.Where(s => s.Text.Length > 0)];

    /// <summary>
    ///     Reads every skin parameter of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The entries.</returns>
    private static List<SkinParamEntry> Read(string text)
    {
        var statements = Statements(text);
        var entries = new List<SkinParamEntry>();
        for (var i = 0; i < statements.Count; i++)
        {
            Assert.True(SkinParams.TryRead(statements, ref i, entries, PlantUmlLimits.Default));
        }

        return entries;
    }

    /// <summary>
    ///     Validates PlantUML's color forms.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_TryParseColor_ReadsPlantUmlForms()
    {
        // Arrange / Act / Assert
        Assert.True(SkinParams.TryParseColor("LightBlue", out var named));
        Assert.Equal(new Rgba32(0xAD, 0xD8, 0xE6, 255), named);
        Assert.True(SkinParams.TryParseColor("#red", out var hashed));
        Assert.Equal(new Rgba32(255, 0, 0, 255), hashed);
        Assert.True(SkinParams.TryParseColor("#1A2B3C", out var six));
        Assert.Equal(new Rgba32(0x1A, 0x2B, 0x3C, 255), six);
        Assert.True(SkinParams.TryParseColor("#abc", out var three));
        Assert.Equal(new Rgba32(0xAA, 0xBB, 0xCC, 255), three);
        Assert.True(SkinParams.TryParseColor("#8", out var gray));
        Assert.Equal(new Rgba32(0x88, 0x88, 0x88, 255), gray);
        Assert.True(SkinParams.TryParseColor("transparent", out var clear));
        Assert.Equal(0, clear.A);
        Assert.True(SkinParams.TryParseColor("#background", out var background));
        Assert.Equal(0, background.A);
        Assert.True(SkinParams.TryParseColor("MediumPurple", out var purple));
        Assert.Equal(new Rgba32(0x93, 0x70, 0xD8, 255), purple);
        Assert.True(SkinParams.TryParseColor("PaleVioletRed", out var violet));
        Assert.Equal(new Rgba32(0xD8, 0x70, 0x93, 255), violet);
        Assert.True(SkinParams.TryParseColor("#red/blue", out var gradient));
        Assert.Equal(new Rgba32(255, 0, 0, 255), gradient);
        Assert.False(SkinParams.TryParseColor("not a color", out _));
        Assert.False(SkinParams.TryParseColor(" ", out _));
        Assert.False(SkinParams.TryParseColor("#automatic", out _));
    }

    /// <summary>
    ///     Validates the text color <c>automatic</c>: black on a light fill, white on a dark one, and the page counts for
    ///     an element without a fill; a fill has no such color.
    /// </summary>
    /// <param name="value">The color as written.</param>
    [Theory]
    [InlineData("automatic")]
    [InlineData("#Automatic")]
    public void PlantUmlSkinParams_Apply_AutomaticFontColor(string value)
    {
        // Arrange
        var entries = new SkinParamEntry[] { new("defaultFontColor", "red"), new("defaultFontColor", value), new("participantBackgroundColor", value), new("noteBackgroundColor", "navy") };

        // Act
        var light = SkinParams.Apply(SkinTheme.Default, entries);
        var dark = SkinParams.Apply(SkinTheme.Default, [.. entries, new("backgroundColor", "#222222")]);

        // Assert
        Assert.Equal((SkinTheme.Default[SkinElement.Participant].Fill, SkinTheme.Black), (light[SkinElement.Participant].Fill, light[SkinElement.Participant].FontColor));
        Assert.Equal(SkinTheme.White, light[SkinElement.Note].FontColor);
        Assert.Equal((SkinTheme.Black, SkinTheme.White), (light[SkinElement.Arrow].FontColor, dark[SkinElement.Arrow].FontColor));
        Assert.Equal(SkinTheme.Black, dark[SkinElement.Participant].FontColor);
    }

    /// <summary>
    ///     Validates the line and block forms of the statement.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_TryRead_LineAndBlockForms()
    {
        // Arrange / Act
        var entries = Read("skinparam backgroundColor #EEE\nskinparam participant {\n  BackgroundColor red\n  FontSize 18\n}\n");

        // Assert
        Assert.Equal(["backgroundColor", "participantBackgroundColor", "participantFontSize"], entries.Select(e => e.Name));
        Assert.Equal(["#EEE", "red", "18"], entries.Select(e => e.Value));
    }

    /// <summary>
    ///     Validates that a block may hold nested blocks (<c>element {</c> lines with their own closing brace), whose
    ///     names prefix their parameters after the names of the blocks around them, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_TryRead_NestedBlocks_PrefixEachName()
    {
        // Arrange / Act
        var entries = Read("skinparam {\n  participant {\n    BackgroundColor red\n  }\n  ArrowColor blue\n}\nskinparam note {\n  FontSize 18\n}\n");

        // Assert
        Assert.Equal(["participantBackgroundColor", "ArrowColor", "noteFontSize"], entries.Select(e => e.Name));
        Assert.Equal(["red", "blue", "18"], entries.Select(e => e.Value));
    }

    /// <summary>
    ///     Validates that blocks may nest as deep as the limit, and that the first one below it is refused at its line.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_TryRead_BlocksNestedTooDeep_AreRefused()
    {
        // Arrange
        static string Nested(int depth) =>
            "skinparam a {\n" + string.Concat(Enumerable.Repeat("b {\n", depth - 1)) + string.Concat(Enumerable.Repeat("}\n", depth));

        // Act
        Assert.Empty(Read(Nested(32)));
        var ex = Assert.Throws<PlantUmlException>(() => Read(Nested(33)));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 33, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("the skinparam blocks nest more than 32 deep", ex.Message);
    }

    /// <summary>
    ///     Validates the longest name of a parameter, the names of its blocks included: one longer name for each line
    ///     of a long block would fill the memory.
    /// </summary>
    /// <param name="text">The text; <c>{0}</c> stands for a part of the name.</param>
    /// <param name="line">The line of the refusal.</param>
    [Theory]
    [InlineData("skinparam {0}bcde red", 1)]
    [InlineData("skinparam {0}bcde {\n}", 1)]
    [InlineData("skinparam {0} {\n  bcde red\n}", 2)]
    [InlineData("skinparam {0} {\n  bcde {\n  }\n}", 2)]
    public void PlantUmlSkinParams_TryRead_NameTooLong_IsRefused(string text, int line)
    {
        // Act
        Read(text.Replace("{0}", new string('a', 196)));
        var ex = Assert.Throws<PlantUmlException>(() => Read(text.Replace("{0}", new string('a', 197))));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, line), (ex.Code, ex.Line));
        Assert.Equal("the name of a skinparam parameter is longer than the limit of 200 characters", ex.Message);
    }

    /// <summary>
    ///     Validates that the background of the page is also the one of the legend, and that the later of the two settings
    ///     wins, as in PlantUML.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="green">The green part of the legend's fill, or null when it has none.</param>
    [Theory]
    [InlineData("skinparam backgroundColor #FF1100", 0x11)]
    [InlineData("skinparam backgroundColor transparent", null)]
    [InlineData("skinparam backgroundColor #FF1100\nskinparam legendBackgroundColor #FF2200", 0x22)]
    [InlineData("skinparam legendBackgroundColor #FF2200\nskinparam backgroundColor #FF1100", 0x11)]
    public void PlantUmlSkinParams_Apply_PageBackground_IsTheOneOfTheLegend(string settings, int? green)
    {
        // Act
        var theme = SkinParams.Apply(SkinTheme.Default, Read(settings + "\n"));

        // Assert
        Assert.Equal(green, theme[SkinElement.Legend].Fill?.G);
    }

    /// <summary>
    ///     Validates the supported subset: document settings, sequence settings and element properties.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_Apply_SupportedSubset_ChangesTheme()
    {
        // Arrange
        var entries = Read(string.Join('\n',
            "skinparam backgroundColor transparent",
            "skinparam defaultFontSize 18",
            "skinparam sequenceArrowThickness 2",
            "skinparam maxMessageSize 100",
            "skinparam footbox hide",
            "skinparam responseMessageBelowArrow true",
            "skinparam sequenceMessageAlign center",
            "skinparam ParticipantBackgroundColor #ABCDEF",
            "skinparam sequenceGroupBackgroundColor yellow",
            "skinparam sequenceGroupBodyBackgroundColor blue",
            "skinparam noteBorderThickness 2",
            "skinparam arrowColor blue",
            "skinparam lifeLineBackgroundColor gold",
            "skinparam titleFontStyle italic",
            string.Empty));

        // Act
        var theme = SkinParams.Apply(SkinTheme.Default, entries);

        // Assert
        Assert.Null(theme.Background);
        Assert.Equal((18.0, 13.0), (theme[SkinElement.Participant].FontSize, theme[SkinElement.Note].FontSize));
        Assert.Equal((2.0, 100.0, false, true, "center"), (theme.ArrowThickness, theme.MaxMessageSize, theme.Footbox, theme.ResponseBelowArrow, theme.MessageAlign));
        Assert.Equal(new Rgba32(0xAB, 0xCD, 0xEF, 255), theme[SkinElement.Participant].Fill);
        Assert.Equal(new Rgba32(255, 255, 0, 255), theme[SkinElement.GroupHeader].Fill);
        Assert.Equal((null, new Rgba32(0, 0, 255, 255)), (theme[SkinElement.Group].Fill, theme[SkinElement.GroupBody].Fill));
        Assert.Equal(2, theme[SkinElement.Note].LineWidth);
        Assert.Equal(new Rgba32(0, 0, 255, 255), theme[SkinElement.Arrow].Line);
        Assert.Equal(new Rgba32(255, 215, 0, 255), theme[SkinElement.ActivationBox].Fill);
        Assert.True(theme[SkinElement.Title].Italic);
    }

    /// <summary>
    ///     Validates the <c>sequence</c> forms of the participant, actor, and arrow parameters (on one line without regard
    ///     to case, and in a <c>sequence</c> block): they set the fill and line of the participant and the actor in
    ///     sequence diagrams only, and the line of the arrows in every diagram type.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_Apply_SequenceColors_StyleParticipantsActorsAndArrows()
    {
        // Arrange
        var entries = Read(string.Join('\n',
            "skinparam sequenceParticipantBackgroundColor #111111",
            "skinparam SequenceParticipantBorderColor #222222",
            "skinparam sequenceActorBackgroundColor #333333",
            "skinparam sequence {",
            "  ActorBorderColor #444444",
            "  ArrowColor #555555",
            "}",
            string.Empty));

        // Act
        var theme = SkinParams.Apply(SkinTheme.Default, entries, sequence: true);
        var others = new[]
        {
            SkinParams.Apply(SkinTheme.Default, entries),
            SkinParams.Apply(SkinTheme.Default, entries, graph: true),
            SkinParams.Apply(SkinTheme.Description, entries, graph: true, description: true),
        };

        // Assert
        Assert.Equal((Gray(0x11), Gray(0x22)), (theme[SkinElement.Participant].Fill, theme[SkinElement.Participant].Line));
        Assert.Equal((Gray(0x33), Gray(0x44)), (theme[SkinElement.Actor].Fill, theme[SkinElement.Actor].Line));
        Assert.Equal(Gray(0x55), theme[SkinElement.Arrow].Line);
        Assert.Equal(SkinTheme.Default[SkinElement.SvekArrow], theme[SkinElement.SvekArrow]);
        Assert.Equal(SkinTheme.Default[SkinElement.Boundary], theme[SkinElement.Boundary]);
        Assert.Equal(SkinTheme.Default.ArrowThickness, theme.ArrowThickness);

        // Every other diagram type keeps its styles, except its arrows
        SkinElement[] arrows = [SkinElement.Arrow, SkinElement.ActivityArrow, SkinElement.SvekArrow];
        Assert.All(others, other => Assert.All(Enum.GetValues<SkinElement>().Except(arrows), e =>
            Assert.Equal(other == others[2] ? SkinTheme.Description[e] : SkinTheme.Default[e], other[e])));
        Assert.Equal(Gray(0x55), others[0][SkinElement.ActivityArrow].Line);
        Assert.All(others[1..], other => Assert.Equal(Gray(0x55), other[SkinElement.SvekArrow].Line));
    }

    /// <summary>
    ///     Validates the <c>sequence</c> forms of the boundary, control, entity, database, collections, and queue
    ///     parameters (on one line without regard to case, and in a <c>sequence</c> block): they set the fill, line, and
    ///     font color of that participant kind only; in every other diagram type they change no style.
    /// </summary>
    /// <param name="kind">The participant kind, which is also the name of its element.</param>
    [Theory]
    [InlineData("boundary")]
    [InlineData("control")]
    [InlineData("entity")]
    [InlineData("database")]
    [InlineData("collections")]
    [InlineData("queue")]
    public void PlantUmlSkinParams_Apply_SequenceParticipantKinds_StyleOnlyTheirKind(string kind)
    {
        // Arrange
        var name = char.ToUpperInvariant(kind[0]) + kind[1..];
        var element = Enum.Parse<SkinElement>(name);
        var entries = Read(string.Join('\n',
            $"skinparam sequence{name}BackgroundColor #111111",
            "skinparam sequence {",
            $"  {name}BorderColor #222222",
            $"  {name}FontColor #333333",
            "}",
            string.Empty));

        // Act
        var theme = SkinParams.Apply(SkinTheme.Default, entries, sequence: true);
        var others = new[]
        {
            SkinParams.Apply(SkinTheme.Default, entries),
            SkinParams.Apply(SkinTheme.Default, entries, graph: true),
            SkinParams.Apply(SkinTheme.Description, entries, graph: true, description: true),
        };

        // Assert
        Assert.Equal((Gray(0x11), Gray(0x22), Gray(0x33)), (theme[element].Fill, theme[element].Line, theme[element].FontColor));
        Assert.All(Enum.GetValues<SkinElement>().Where(e => e != element), e => Assert.Equal(SkinTheme.Default[e], theme[e]));

        // Every other diagram type keeps its styles
        Assert.All(others, other => Assert.All(Enum.GetValues<SkinElement>(), e =>
            Assert.Equal(other == others[2] ? SkinTheme.Description[e] : SkinTheme.Default[e], other[e])));
    }

    /// <summary>
    ///     Gets an opaque gray.
    /// </summary>
    /// <param name="level">The level of every channel.</param>
    /// <returns>The color.</returns>
    private static Rgba32 Gray(byte level) => new(level, level, level, 255);

    /// <summary>
    ///     Validates that an unknown parameter, a value that cannot be read, and a stereotyped parameter change
    ///     nothing.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_Apply_Ignored_ChangesNothing()
    {
        // Arrange
        var entries = Read("skinparam monochrome true\nskinparam noteFontSize big\nskinparam participant<<db>>BackgroundColor red\n");

        // Act
        var theme = SkinParams.Apply(SkinTheme.Default, entries);

        // Assert
        Assert.Empty(Changed(theme));
    }

    /// <summary>
    ///     Gets the elements whose style is not the default one.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The elements.</returns>
    private static IEnumerable<SkinElement> Changed(SkinTheme theme) =>
        Enum.GetValues<SkinElement>().Where(e => theme[e] != SkinTheme.Default[e]);

    /// <summary>
    ///     Validates that the arrow parameters of one diagram type are those of the arrows of every type, as in PlantUML.
    /// </summary>
    /// <param name="type">The diagram type in the name.</param>
    [Theory]
    [InlineData("activity")]
    [InlineData("class")]
    [InlineData("Component")]
    [InlineData("object")]
    [InlineData("sequence")]
    [InlineData("state")]
    [InlineData("useCase")]
    public void PlantUmlSkinParams_Apply_ArrowOfOneType_StylesAllArrows(string type)
    {
        // Arrange
        var entries = new List<SkinParamEntry> { new(type + "ArrowColor", "red"), new(type + "ArrowThickness", "3") };

        // Act
        var graph = SkinParams.Apply(SkinTheme.Default, entries, graph: true);
        var other = SkinParams.Apply(SkinTheme.Default, entries);

        // Assert
        Assert.Equal([SkinElement.Arrow, SkinElement.ActivityArrow, SkinElement.SvekArrow], Changed(graph));
        Assert.Equal([SkinElement.Arrow, SkinElement.ActivityArrow], Changed(other));
        Assert.Equal((new Rgba32(0xFF, 0, 0, 255), 3.0, 3.0), (graph[SkinElement.SvekArrow].Line!.Value, graph.ArrowThickness, other.ArrowThickness));
    }

    /// <summary>
    ///     Validates the graph subset: the class, object, map, package, and member prefixes and the class settings are
    ///     applied in a class diagram, <c>arrow</c> styles its links too, and the other parameters change
    ///     nothing in a sequence or activity diagram.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_Apply_GraphSubset_OnlyInGraphDiagrams()
    {
        // Arrange
        var entries = new List<SkinParamEntry>
        {
            new("classBackgroundColor", "#FFEEDD"),
            new("classStereotypeFontSize", "10"),
            new("classAttributeFontColor", "blue"),
            new("objectBorderColor", "red"),
            new("packageBorderThickness", "2"),
            new("arrowColor", "green"),
            new("classAttributeIconSize", "0"),
            new("circledCharacterRadius", "9"),
        };

        // Act
        var graph = SkinParams.Apply(SkinTheme.Default, entries, graph: true);
        var sequence = SkinParams.Apply(SkinTheme.Default, entries);

        // Assert
        Assert.Equal(new Rgba32(0xFF, 0xEE, 0xDD, 255), graph[SkinElement.Class].Fill);
        Assert.Equal(10, graph[SkinElement.ClassStereotype].FontSize);
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), graph[SkinElement.ClassAttribute].FontColor);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), graph[SkinElement.Object].Line);
        Assert.Equal(2, graph[SkinElement.Package].LineWidth);
        Assert.Equal(new Rgba32(0, 0x80, 0, 255), graph[SkinElement.SvekArrow].Line);
        Assert.Equal((0.0, 9.0), (graph.ClassAttributeIconSize, graph.CircledCharacterRadius));
        Assert.Equal([SkinElement.Arrow, SkinElement.ActivityArrow], Changed(sequence));
        Assert.Equal((SkinTheme.Default.ClassAttributeIconSize, SkinTheme.Default.CircledCharacterRadius), (sequence.ClassAttributeIconSize, sequence.CircledCharacterRadius));
        Assert.Equal(new Rgba32(0, 0x80, 0, 255), sequence[SkinElement.Arrow].Line);
    }

    /// <summary>
    ///     Validates the description subset: the prefixes of the description symbols (component, interface, node,
    ///     rectangle, folder, frame, cloud, card, artifact, storage, file, stack, agent, hexagon, person, label, usecase)
    ///     style their elements in a description diagram, the shared actor and queue prefixes style its actors and
    ///     queues, a graph prefix of the same diagram still applies, and the description prefixes change nothing in a
    ///     class diagram, except the look of an interface, which its circles have, and the colors of all its frames, which
    ///     are those of packages.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_Apply_DescriptionSubset_OnlyInDescriptionDiagrams()
    {
        // Arrange
        var entries = new List<SkinParamEntry>
        {
            new("componentBackgroundColor", "#DDEEFF"),
            new("componentBorderColor", "#336699"),
            new("interfaceBackgroundColor", "#FFFFCC"),
            new("nodeFontColor", "blue"),
            new("rectangleBorderThickness", "2"),
            new("folderBackgroundColor", "#EEEEEE"),
            new("frameFontSize", "12"),
            new("cloudBorderColor", "red"),
            new("cardBackgroundColor", "white"),
            new("databaseBackgroundColor", "#ABCDEF"),
            new("packageBorderColor", "green"),
            new("usecaseBackgroundColor", "#DDEEFF"),
            new("usecaseFontColor", "#003366"),
            new("actorBorderColor", "#885500"),
            new("artifactBackgroundColor", "#FFF0F0"),
            new("storageBorderColor", "#AA0000"),
            new("fileFontColor", "#00AA00"),
            new("stackBackgroundColor", "#F0FFF0"),
            new("agentBorderThickness", "3"),
            new("hexagonBackgroundColor", "#FFFF00"),
            new("personFontSize", "16"),
            new("labelFontColor", "#0000AA"),
            new("queueBorderColor", "#006400"),
            new("archimateFontColor", "#0000BB"),
            new("actionBackgroundColor", "#FF0000"),
            new("processBackgroundColor", "#FF0000"),
        };

        // Act
        var description = SkinParams.Apply(SkinTheme.Description, entries, graph: true, description: true);
        var classes = SkinParams.Apply(SkinTheme.Default, entries, graph: true);

        // Assert
        Assert.Equal((new Rgba32(0xDD, 0xEE, 0xFF, 255), new Rgba32(0x33, 0x66, 0x99, 255)), (description[SkinElement.Component].Fill!.Value, description[SkinElement.Component].Line!.Value));
        Assert.Equal(new Rgba32(0xFF, 0xFF, 0xCC, 255), description[SkinElement.Interface].Fill);
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), description[SkinElement.Node].FontColor);
        Assert.Equal(2, description[SkinElement.Rectangle].LineWidth);
        Assert.Equal(new Rgba32(0xEE, 0xEE, 0xEE, 255), description[SkinElement.Folder].Fill);
        Assert.Equal(12, description[SkinElement.Frame].FontSize);
        Assert.Equal(new Rgba32(0xFF, 0, 0, 255), description[SkinElement.Cloud].Line);
        Assert.Equal(SkinTheme.White, description[SkinElement.Card].Fill);
        Assert.Equal(new Rgba32(0xAB, 0xCD, 0xEF, 255), description[SkinElement.Database].Fill);
        Assert.Equal(new Rgba32(0, 0x80, 0, 255), description[SkinElement.Package].Line);
        Assert.Equal((new Rgba32(0xDD, 0xEE, 0xFF, 255), new Rgba32(0, 0x33, 0x66, 255)), (description[SkinElement.UseCase].Fill!.Value, description[SkinElement.UseCase].FontColor));
        Assert.Equal(new Rgba32(0x88, 0x55, 0x00, 255), description[SkinElement.Actor].Line);
        Assert.Equal(new Rgba32(0xFF, 0xF0, 0xF0, 255), description[SkinElement.Artifact].Fill);
        Assert.Equal(new Rgba32(0xAA, 0, 0, 255), description[SkinElement.Storage].Line);
        Assert.Equal(new Rgba32(0, 0xAA, 0, 255), description[SkinElement.File].FontColor);
        Assert.Equal(new Rgba32(0xF0, 0xFF, 0xF0, 255), description[SkinElement.Stack].Fill);
        Assert.Equal(3, description[SkinElement.Agent].LineWidth);
        Assert.Equal(new Rgba32(0xFF, 0xFF, 0, 255), description[SkinElement.Hexagon].Fill);
        Assert.Equal(16, description[SkinElement.Person].FontSize);
        Assert.Equal(new Rgba32(0, 0, 0xAA, 255), description[SkinElement.Label].FontColor);
        Assert.Equal((new Rgba32(0, 0x64, 0, 255), SkinTheme.CommonBackground), (description[SkinElement.Queue].Line!.Value, description[SkinElement.Queue].Fill!.Value));
        Assert.Equal(new Rgba32(0, 0, 0xBB, 255), description[SkinElement.Archimate].FontColor);
        Assert.Equal((SkinTheme.CommonBackground, SkinTheme.CommonBackground), (description[SkinElement.Action].Fill!.Value, description[SkinElement.Process].Fill!.Value));
        Assert.Equal([SkinElement.Actor, SkinElement.Database, SkinElement.Queue, SkinElement.Package, SkinElement.EmptyPackage, SkinElement.Container, SkinElement.Interface], Changed(classes));
    }

    /// <summary>
    ///     Validates the state subset of the graph diagrams: the state and state attribute prefixes, and the start and
    ///     end colors (one color for the fill and the line); they change nothing in a sequence diagram.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_Apply_StateSubset_OnlyInGraphDiagrams()
    {
        // Arrange
        var entries = new List<SkinParamEntry>
        {
            new("stateBackgroundColor", "#E0F0FF"),
            new("stateBorderColor", "#3060A0"),
            new("stateFontSize", "12"),
            new("stateAttributeFontColor", "blue"),
            new("stateStartColor", "green"),
            new("stateEndColor", "#FF0000"),
            new("stateEndColor", "notacolor"),
        };

        // Act
        var graph = SkinParams.Apply(SkinTheme.Default, entries, graph: true);
        var sequence = SkinParams.Apply(SkinTheme.Default, entries);

        // Assert
        Assert.Equal((new Rgba32(0xE0, 0xF0, 0xFF, 255), new Rgba32(0x30, 0x60, 0xA0, 255), 12.0), (graph[SkinElement.State].Fill!.Value, graph[SkinElement.State].Line!.Value, graph[SkinElement.State].FontSize));
        Assert.Equal(new Rgba32(0, 0, 0xFF, 255), graph[SkinElement.StateAttribute].FontColor);
        Assert.Equal((new Rgba32(0, 0x80, 0, 255), new Rgba32(0, 0x80, 0, 255)), (graph[SkinElement.StateStart].Fill!.Value, graph[SkinElement.StateStart].Line!.Value));
        Assert.Equal((new Rgba32(0xFF, 0, 0, 255), new Rgba32(0xFF, 0, 0, 255)), (graph[SkinElement.StateEnd].Fill!.Value, graph[SkinElement.StateEnd].Line!.Value));
        Assert.Empty(Changed(sequence));
    }

    /// <summary>
    ///     Validates that a style block is refused at its start.
    /// </summary>
    [Fact]
    public void PlantUmlSkinParams_TryRead_Style_IsRefused()
    {
        // Arrange
        var statements = Statements("<style>\nroot {\n  FontSize 20\n}\n</style>\nA -> B\n");
        var index = 0;

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SkinParams.TryRead(statements, ref index, [], PlantUmlLimits.Default));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StyleUnsupported, 1, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("<style> blocks are not supported", ex.Message);
    }
}
