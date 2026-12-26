namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System-level tests of the gallery: every diagram <c>Gallery/plantuml-*.puml</c> is laid out with the
///     strict policy, so a diagram of the gallery can never use a feature that is not drawn, never raise a warning, and
///     never come out blank.
/// </summary>
public class PlantUmlGalleryTests
{
    /// <summary>The fewest diagrams the gallery must hold.</summary>
    private const int MinimumDiagrams = 18;

    /// <summary>The diagram types this version draws, which the gallery shows.</summary>
    private static readonly string[] DrawnTypes = ["sequence", "activity", "class", "object", "state", "usecase", "component", "deployment"];

    /// <summary>
    ///     Gets the folder of the gallery diagrams.
    /// </summary>
    /// <returns>The folder.</returns>
    private static string GalleryFolder() => Path.Join(AppContext.BaseDirectory, "Gallery");

    /// <summary>
    ///     Gets the names of the diagrams of the gallery, for the theory.
    /// </summary>
    /// <returns>The file names, in order.</returns>
    public static TheoryData<string> Diagrams()
    {
        var data = new TheoryData<string>();
        foreach (var path in Directory.GetFiles(GalleryFolder(), "plantuml-*.puml").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(path));
        }

        return data;
    }

    /// <summary>
    ///     Validates that the gallery holds at least 18 diagrams, every one a supported diagram of a type this version
    ///     draws, and that every drawn type is shown.
    /// </summary>
    [Fact]
    public void PlantUml_Gallery_HoldsEveryDrawnDiagramType()
    {
        // Arrange
        var files = Directory.GetFiles(GalleryFolder(), "plantuml-*.puml");

        // Act
        var documents = files.Select(path => PlantUmlDocument.Parse(File.ReadAllText(path))).ToList();

        // Assert
        Assert.True(files.Length >= MinimumDiagrams, $"the gallery holds {files.Length} diagrams");
        Assert.All(documents, d => Assert.True(d.IsSupported));
        Assert.All(documents, d => Assert.Contains(d.DiagramType, DrawnTypes));
        Assert.All(DrawnTypes, type => Assert.Contains(documents, d => d.DiagramType == type));
    }

    /// <summary>
    ///     Validates that a diagram of the gallery renders with the strict policy: no feature is reported, no warning is
    ///     raised, and the picture is not blank.
    /// </summary>
    /// <param name="name">The file name of the diagram.</param>
    [Theory]
    [MemberData(nameof(Diagrams))]
    public void PlantUml_Gallery_RendersStrictWithoutWarnings(string name)
    {
        // Arrange
        var diagram = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(GalleryFolder(), name)));
        var (options, warnings, unsupported) = PlantUmlTestHelpers.Collecting(strict: true);

        // Act
        var scene = diagram.LayoutScene(options, CancellationToken.None);

        // Assert
        Assert.Empty(warnings);
        Assert.Empty(unsupported);
        Assert.NotEmpty(scene.Items);
        Assert.True(scene.ViewBox.Width > 20 && scene.ViewBox.Height > 20);
    }
}
