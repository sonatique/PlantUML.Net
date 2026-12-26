namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Unit tests for the exception of the library and its codes.
/// </summary>
public class PlantUmlRecordsAndExceptionsTests
{
    /// <summary>
    ///     Validates that the message is the reason alone, with its place, code and hint beside it.
    /// </summary>
    [Fact]
    public void PlantUmlException_Located_KeepsThePlaceOutOfTheMessage()
    {
        var inner = new InvalidOperationException();

        var located = new PlantUmlException(PlantUmlDiagnosticCodes.SyntaxError, "expected an arrow, found 'PS'", new PlantUmlLocation(4, 12), "write A -> B");
        var defect = new PlantUmlException(PlantUmlDiagnosticCodes.RenderFailed, "not drawn", default, innerException: inner);

        Assert.Equal("expected an arrow, found 'PS'", located.Message);
        Assert.Equal((4, 12, PlantUmlDiagnosticCodes.SyntaxError, "write A -> B"), (located.Line, located.Column, located.Code, located.Hint));
        Assert.Null(located.InnerException);
        Assert.Equal((0, 0, (string?)null), (defect.Line, defect.Column, defect.Hint));
        Assert.Same(inner, defect.InnerException);
    }

    /// <summary>
    ///     Validates that every code is a distinct <c>plantuml-*</c> identifier.
    /// </summary>
    [Fact]
    public void PlantUmlDiagnosticCodes_AllCodes_AreDistinctPlantUmlIdentifiers()
    {
        // Arrange
        var codes = typeof(PlantUmlDiagnosticCodes)
            .GetFields()
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        // Act / Assert
        Assert.Equal(12, codes.Count);
        Assert.All(codes, code => Assert.Matches("^plantuml-[a-z-]+$", code));
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
