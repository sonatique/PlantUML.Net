namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Unit tests for <see cref="PlantUmlDocument"/>: the refusal of includes, the size limit, the reports and the argument
///     contract.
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
    public void Parse_AnyInclude_IsRefusedWithoutReading(string line)
    {
        var error = Assert.Throws<PlantUmlSyntaxException>(() => PlantUmlDocument.Parse($"@startuml\n{line}\nA -> B\n@enduml"));
        Assert.Equal(2, error.Location.Line);
        Assert.Contains("a diagram reads no file", error.Message);
    }

    /// <summary>
    ///     Validates that a text longer than the size limit is refused before it is parsed.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Parse_TextOverLimit_ThrowsInvalidData()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxTextSize = 10 };
        var text = "@startuml\n" + new string('A', 100) + " -> B\n@enduml\n";

        // Act / Assert
        Assert.Throws<InvalidDataException>(() => PlantUmlDocument.Parse(text, limits));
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
    ///     Validates that a recognized type that is not drawn opens without error and has no metadata.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Parse_UnsupportedType_OpensWithoutMetadata()
    {
        // Arrange / Act
        var document = PlantUmlDocument.Parse(PlantUmlTestHelpers.UnsupportedText);

        // Assert
        Assert.Equal("activity-legacy", document.DiagramType);
        Assert.False(document.IsSupported);
        Assert.Null(document.Title);
        Assert.Equal((0, 0, 0), (document.NodeCount, document.EdgeCount, document.SubgraphCount));
    }

    /// <summary>
    ///     Validates that the reports found while reading are delivered by every call, in text order, before the report
    ///     of the type, and that strict mode stops at the first one.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_Render_ReadingReports_DeliveredEveryCallInOrder()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\n!theme cerulean\n!pragma x\n(*) --> A\n@enduml\n");
        var order = new List<string>();
        var options = new PlantUmlRenderOptions { WarningHandler = w => order.Add(w.Code), UnsupportedFeatureHandler = u => order.Add(u.Feature) };
        var strict = new PlantUmlRenderOptions { ThrowOnUnsupportedFeature = true };

        // Act
        document.LayoutScene(options, CancellationToken.None);
        document.LayoutScene(options, CancellationToken.None);
        var ex = Assert.Throws<PlantUmlUnsupportedFeatureException>(() => document.LayoutScene(strict, CancellationToken.None));

        // Assert
        string[] once = [PlantUmlDiagnosticCodes.ThemeUnsupported, PlantUmlDiagnosticCodes.PragmaIgnored, PlantUmlDiagnosticCodes.DiagramUnsupported];
        Assert.Equal([.. once, .. once], order);
        Assert.Equal(PlantUmlDiagnosticCodes.ThemeUnsupported, ex.Feature);
    }

    /// <summary>
    ///     Validates that a canceled token stops the layout.
    /// </summary>
    [Fact]
    public void PlantUmlDocument_LayoutScene_Canceled_Throws()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(PlantUmlTestHelpers.UnsupportedText);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(null, source.Token));
    }
}
