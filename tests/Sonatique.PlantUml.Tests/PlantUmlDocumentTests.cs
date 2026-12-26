namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Unit tests for <see cref="PlantUmlDocument"/>: the refusal of includes, the size limit and the argument contract.
/// </summary>
public class PlantUmlDocumentTests
{
    /// <summary>
    ///     Validates that every form of the include directive is refused at its line.
    /// </summary>
    /// <param name="line">The include directive.</param>
    [Theory]
    [InlineData("!include x.iuml")]
    [InlineData("!include <C4/C4_Context>")]
    [InlineData("!includeurl https://example.org/x.iuml")]
    [InlineData("!include_once x.iuml")]
    [InlineData("!include_many x.iuml")]
    [InlineData("!includesub x.iuml!PART")]
    [InlineData("!includedef x.iuml")]
    [InlineData("!import x.zip")]
    [InlineData("  !INCLUDE x.iuml")]
    public void Parse_AnyInclude_IsRefusedWithoutReading(string line)
    {
        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse($"@startuml\n{line}\nA -> B\n@enduml"));
        Assert.Equal(2, error.Line);
        Assert.Contains("a diagram reads no file", error.Message);
    }

    /// <summary>
    ///     Validates that a text longer than the size limit is refused before it is parsed.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Parse_TextOverLimit_IsRefused()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxTextSize = 10 };
        var text = "@startuml\n" + new string('A', 100) + " -> B\n@enduml\n";

        // Act / Assert
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse(text, limits));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 0, 0), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a missing text is refused.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Parse_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PlantUmlDocument.Parse(null!));
    }

    /// <summary>
    ///     Validates that a canceled token stops the layout.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_LayoutScene_Canceled_Throws()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\nA -> B\n@enduml\n");
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(source.Token));
    }
}
