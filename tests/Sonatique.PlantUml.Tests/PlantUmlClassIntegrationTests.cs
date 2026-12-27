using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System integration tests for class and object diagrams: from text to a scene.
/// </summary>
public class PlantUmlClassIntegrationTests
{
    /// <summary>
    ///     Gets the names of the class fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> ClassFixtures() => PlantUmlReferenceShapeTests.FixturesOf("class");

    /// <summary>
    ///     Gets the names of the object fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> ObjectFixtures() => PlantUmlReferenceShapeTests.FixturesOf("object");

    /// <summary>
    ///     Validates that a class diagram is painted with PlantUML's default colors: a white background, light grey
    ///     classes, the green spot of a class, and the purple spot of an interface.
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_Class_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nclass Car\ninterface Drivable\nDrivable <|.. Car\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "class" && p.Id == "Car").Fill);
        Assert.Equal(new Rgba32(0xAD, 0xD1, 0xB2, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "class-spot" && p.Id == "Car").Fill);
        Assert.Equal(new Rgba32(0xB4, 0xA7, 0xE5, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "class-spot" && p.Id == "Drivable").Fill);
    }

    /// <summary>
    ///     Validates that every original class fixture is drawn.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(ClassFixtures))]
    public void PlantUml_Class_Fixtures_AreDrawn(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", name + ".puml")));

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("class", document.DiagramType);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates that every original object fixture renders with the features it uses drawn, as an object diagram.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(ObjectFixtures))]
    public void PlantUml_Object_Fixtures_AreDrawn(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "object", name + ".puml")));

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("object", document.DiagramType);
        Assert.True(scene.ViewBox.Width > 20 && scene.ViewBox.Height > 20);
    }

    /// <summary>
    ///     Validates the facts of class and object diagrams: entities, links (note links not counted), packages, and the
    ///     title.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Facts_CountEntitiesLinksAndPackages()
    {
        // Act
        var packages = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "09-packages.puml")));
        var notes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "10-notes.puml")));
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "13-page.puml")));
        var objects = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "object", "02-map.puml")));

        // Assert
        Assert.Equal((6, 4, 7), (packages.NodeCount, packages.EdgeCount, packages.SubgraphCount));
        Assert.Equal((2, 1, 0), (notes.NodeCount, notes.EdgeCount, notes.SubgraphCount));
        Assert.Equal("Billing model", page.Title);
        Assert.Equal((2, 1, 0), (objects.NodeCount, objects.EdgeCount, objects.SubgraphCount));
    }

    /// <summary>
    ///     Validates that two layouts of the same document give the same scene, and that the diagram's scale
    ///     is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "06-relations.puml"));
        var document = PlantUmlDocument.Parse(text);
        var scaled = PlantUmlDocument.Parse(text.Replace("@startuml\n", "@startuml\nscale 2\n", StringComparison.Ordinal));

        // Act
        var first = document.LayoutScene();
        var second = document.LayoutScene();
        var larger = scaled.LayoutScene();

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(first), PlantUmlTestHelpers.Describe(second));
        Assert.Equal((1.0, 2.0), (first.Scale, larger.Scale));
        Assert.Equal(first.ViewBox, larger.ViewBox);
    }

    /// <summary>
    ///     Validates that a stereotype of a link changes nothing: PlantUML reads it for its styles only.
    /// </summary>
    [Fact]
    public void PlantUml_Class_StereotypeOfALink_ChangesNothing()
    {
        // Act
        var plain = PlantUmlDiagram.ToSvg("@startuml\nclass A\nA --> B : label\n@enduml\n");
        var stereotyped = PlantUmlDiagram.ToSvg("@startuml\nclass A\nA --> B <<uses>> : label\n@enduml\n");

        // Assert
        Assert.Equal(plain, stereotyped);
    }

    /// <summary>
    ///     Validates that a diagram with a statement that is not drawn is refused at that statement.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    [Theory]
    [InlineData("class A\nclass B\n-package p {\n}", 4)]
    public void PlantUml_Class_UnsupportedStatement_IsRefused(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a malformed class diagram fails with a located syntax error naming the line, the column, and a
    ///     hint, and that mixing an element of another diagram type is refused with the <c>allowmixing</c> hint.
    /// </summary>
    [Fact]
    public void PlantUml_Class_SyntaxErrors_AreLocated()
    {
        // Act
        var unclosed = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nclass A\nclass B {\n+ x : int\n@enduml\n"));
        var mixed = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nclass A\nactor B\n@enduml\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, unclosed.Code);
        Assert.Equal((3, 1), (unclosed.Line, unclosed.Column));
        Assert.Contains("}", unclosed.Hint, StringComparison.Ordinal);
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, mixed.Code);
        Assert.Equal(3, mixed.Line);
        Assert.Contains("allowmixing", mixed.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a canceled render stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Render_ObservesCancellation()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "class", "09-packages.puml")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(cancellationToken: source.Token));
    }

    /// <summary>
    ///     Validates the qualifiers of links through the whole library: they are drawn, and a class is 1.3 times as wide as
    ///     the boxes on its fuller side (<c>EntityImageClass.getKalWidth</c> in PlantUML), where those of a link of length 1
    ///     do not count.
    /// </summary>
    [Fact]
    public void PlantUml_Class_Qualifiers_AreDrawnAndWidenTheClass()
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nclass A\nA [a long key] --> [k] B\nA [another one] -- C\nD [up] -up- A\nA [far beside it] - E\n@enduml\n").LayoutScene();

        // Assert
        var boxes = scene.Items.Where(i => i.Role == "link-qualifier").Select(i => Scene.BoundsOf([((ScenePath)i) with { Stroke = null }])!.Value).ToList();
        Assert.Equal(["a long key", "k", "another one", "up", "far beside it"], scene.Items.OfType<SceneText>().Where(t => t.Role == "link-qualifier-text").Select(t => t.Text));
        double Width(string id) => Scene.BoundsOf([((ScenePath)scene.Items.First(i => i.Role == "class" && i.Id == id)) with { Stroke = null }])!.Value.Width;
        Assert.Equal(1.3 * (boxes[0].Width + boxes[2].Width), Width("A"), 6);
        Assert.Equal(Width("E"), Width("B"), 0);
    }

    /// <summary>
    ///     Validates that the qualifiers at the left or right side of an entity stand in front of it: it is as high as they
    ///     need, and no wider for them.
    /// </summary>
    /// <param name="keyword">The kind of the entity.</param>
    /// <param name="direction">The direction line, or none.</param>
    /// <param name="arrow">The arrow of the links.</param>
    [Theory]
    [InlineData("class", "", "->")]
    [InlineData("object", "", "->")]
    [InlineData("class", "left to right direction\n", "-->")]
    [InlineData("map", "left to right direction\n", "-->")]
    [InlineData("json", "left to right direction\n", "-->")]
    public void PlantUml_Class_QualifiersBeside_StandAtTheEntity(string keyword, string direction, string arrow)
    {
        // Arrange
        var declared = keyword + " A" + (keyword switch { "map" => " {\n}", "json" => " {\n\"a\": 1\n}", _ => string.Empty }) + "\n";
        var links = string.Concat(Enumerable.Range(1, 5).Select(k => $"A [key {k}] {arrow} B{k}\n"));

        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{direction}{declared}{links}@enduml\n").LayoutScene();
        var plain = PlantUmlDocument.Parse($"@startuml\n{direction}{declared}A --> B\n@enduml\n").LayoutScene();

        // Assert
        static SceneRect Box(SceneItem item) => Scene.BoundsOf([((ScenePath)item) with { Stroke = null }])!.Value;
        var entity = Box(scene.Items.First(i => i.Role == "class" && i.Id == "A"));
        var boxes = scene.Items.Where(i => i.Role == "link-qualifier").Select(Box).ToList();
        Assert.Equal(5, boxes.Count);
        Assert.All(boxes, b => Assert.True(b.X >= entity.Right - 1 && b.Y >= entity.Y - 1e-6 && b.Bottom <= entity.Bottom + 1e-6, $"{b} at {entity}"));
        Assert.Equal(Box(plain.Items.First(i => i.Role == "class" && i.Id == "A")).Width, entity.Width, 6);
    }

    /// <summary>
    ///     Validates that a line between two qualifiers stays straight when the shapes at its ends always reach into the
    ///     boxes (a square, a circle in a socket): no other way of the line would keep them out.
    /// </summary>
    /// <param name="link">The link.</param>
    [Theory]
    [InlineData("A [k] #-# [k2] B")]
    [InlineData("A [k] --# [k2] B")]
    [InlineData("A [k] 0)-(0 [k2] B")]
    public void PlantUml_Class_QualifiersAtShapesOverTheEnd_KeepTheLineStraight(string link)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\nclass A\nclass B\n{link}\n@enduml\n").LayoutScene();

        // Assert
        var line = ((ScenePath)Assert.Single(scene.Items, i => i.Role == "link")).Segments;
        Assert.True(line.Max(s => s.X) - line.Min(s => s.X) < 0.01 || line.Max(s => s.Y) - line.Min(s => s.Y) < 0.01, string.Join(' ', line.Select(s => (s.X, s.Y))));
    }

    /// <summary>
    ///     Validates that the qualifiers of a narrow object are in the order of their lines, however wide they are
    ///     (<c>LineOfSegments</c> sorts them by the points where the links meet the object).
    /// </summary>
    [Fact]
    public void PlantUml_Object_Qualifiers_KeepTheOrderOfTheirLines()
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nobject A\nA [a long key] --> B\nA [key] --> C\nA [key] --> D\n@enduml\n").LayoutScene();

        // Assert
        double Left(string role, string id) => Scene.BoundsOf(scene.Items.Where(i => i.Role == role && i.Id == id))!.Value.X;
        string[] ids = ["link#1", "link#2", "link#3"];
        Assert.Equal(ids.OrderBy(id => Left("link", id)), ids.OrderBy(id => Left("link-qualifier", id)));
    }

    /// <summary>
    ///     Validates that an object diagram takes the statements of a class diagram: a diamond, a class on a link, hidden
    ///     elements, links and notes at fields, JSON tables, and addresses, which draw nothing.
    /// </summary>
    /// <param name="body">The statements after two objects, <c>A</c> with the field <c>x</c>, and <c>B</c>.</param>
    /// <param name="role">The role of an item that is drawn.</param>
    /// <param name="count">The number of items with this role.</param>
    [Theory]
    [InlineData("diamond d\nA --> d\nd --> B", "link", 2)]
    [InlineData("<> d\nA --> d", "link-head", 1)]
    [InlineData("A -- B\n(A, B) .. C", "link-point", 1)]
    [InlineData("A -- B\n(A, B) .. C\nhide A\njson J {\n\"a\": 1\n}", "link", 2)]
    [InlineData("A::x --> B", "link", 1)]
    [InlineData("note right of A::x\non x\nend note", "note-text", 1)]
    [InlineData("json J {\n\"a\": 1\n}\nA --> J", "link", 1)]
    [InlineData("url of A is [[http://x.y]]\nA --> B", "link", 1)]
    [InlineData("A -() p", "class-lollipop", 1)]
    [InlineData("A --> B\nB --> A\nconstraint on links : xor", "link-constraint", 1)]
    [InlineData("remove B", "class", 1)]
    public void PlantUml_Object_StatementsOfClassDiagrams_AreDrawn(string body, string role, int count)
    {
        // Arrange
        var document = PlantUmlDocument.Parse($"@startuml\nobject A {{\nx = 1\n}}\nobject B\n{body}\n@enduml");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal(count, scene.Items.Count(i => i.Role == role));
    }

    /// <summary>
    ///     Validates that an object diagram draws its objects without spots and its map as a table of its entries.
    /// </summary>
    [Fact]
    public void PlantUml_Object_MapAndObject_AreDrawn()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "object", "02-map.puml")));

        // Act
        var scene = document.LayoutScene();
        var model = Assert.IsType<ClassModel>(document.Diagram);

        // Assert
        Assert.DoesNotContain(scene.Items, i => i.Role == "class-spot");
        Assert.Equal(["http", "https", "ssh"], scene.Items.OfType<SceneText>().Where(t => t.Role == "map-key").Select(t => string.Concat(t.Runs.Select(r => r.Text))));
        Assert.Equal(["80", "443", "22"], scene.Items.OfType<SceneText>().Where(t => t.Role == "map-value").Select(t => string.Concat(t.Runs.Select(r => r.Text))));
        Assert.Equal(ClassKind.Map, model.Entities.Single(e => e.Id == "Ports").Kind);
    }
}
