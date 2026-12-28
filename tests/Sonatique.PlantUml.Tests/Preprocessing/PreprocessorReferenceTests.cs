using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Compares the expanded text of the preprocessor with what PlantUML writes for the same source
///     (<c>Fixtures/reference/preproc</c>).
/// </summary>
public class PreprocessorReferenceTests
{
    /// <summary>
    ///     Gets the names of the sources: every file of <c>Fixtures/preproc</c>, but not those in its folders, which are there
    ///     to be included.
    /// </summary>
    /// <returns>The names.</returns>
    public static TheoryData<string> Names() => PlantUmlReferenceShapeTests.FixturesOf("preproc");

    /// <summary>
    ///     Validates that a source expands to the lines of PlantUML, in their order. Blanks at line ends do not count.
    /// </summary>
    /// <param name="name">The name of the source.</param>
    [Theory]
    [MemberData(nameof(Names))]
    public void PreprocessorReference_ExpandedText_IsThatOfPlantUml(string name)
    {
        // Arrange
        var folder = Path.Join(AppContext.BaseDirectory, "Fixtures");
        var source = File.ReadAllText(Path.Join(folder, "preproc", name + ".puml"));
        var expected = File.ReadAllText(Path.Join(folder, "reference", "preproc", name + ".preproc")).ReplaceLineEndings("\n").Split('\n');

        // Act
        var statements = Preprocessor.Run(source, PlantUmlLimits.Default, CancellationToken.None, file => File.ReadAllText(Path.Join(folder, "preproc", file))).Block.Statements;

        // Assert
        // (PlantUML stops at a mistake, and then there is no end)
        Assert.Equal(["@enduml", ""], expected[^2..]);
        Assert.Equal(expected[1..^2].Select(WithoutTrail), statements.Select(s => WithoutTrail(s.Indent + s.Text + s.Trail)));

        static string WithoutTrail(string line) => line.TrimEnd(' ', '\t');
    }
}
