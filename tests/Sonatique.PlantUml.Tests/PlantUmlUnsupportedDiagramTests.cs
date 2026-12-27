namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System tests for the diagram types that are recognized but not drawn.
/// </summary>
public class PlantUmlUnsupportedDiagramTests
{
    /// <summary>
    ///     Validates that a type that is not drawn is refused by its name at the construct it was recognized by.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the construct.</param>
    [Theory]
    [InlineData("activity diagrams of the old syntax", PlantUmlTestHelpers.UnsupportedText, 2)]
    [InlineData("'timing' diagrams", "@startuml\nrobust \"Web\" as W\n@enduml\n", 2)]
    [InlineData("'mindmap' diagrams", "@startmindmap\n* a\n@endmindmap\n", 1)]
    [InlineData("'gantt' diagrams", "@startgantt\n[T] lasts 1 day\n@endgantt\n", 1)]
    [InlineData("'json' diagrams", "@startjson\n{}\n@endjson\n", 1)]
    public void PlantUml_UnsupportedType_IsRefusedByName(string type, string text, int line)
    {
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text));

        Assert.Equal((PlantUmlDiagnosticCodes.DiagramUnsupported, line, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal($"{type} are not drawn by this version", ex.Message);
        Assert.NotNull(ex.Hint);
    }
}
