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
    ///     Validates that a reason in an included file has the place of the <c>!include</c>, and names the file in the
    ///     message.
    /// </summary>
    [Fact]
    public void PlantUmlException_PlaceInAFile_IsNamedInTheMessage()
    {
        var error = new PlantUmlException(PlantUmlDiagnosticCodes.SyntaxError, "expected an arrow", new PlantUmlLocation(4, 12) { InFile = new FilePlace("parts/a.puml", 3, 5) });

        Assert.Equal((4, 12, "in 'parts/a.puml', line 3, column 5: expected an arrow"), (error.Line, error.Column, error.Message));
        Assert.Equal("expected an arrow", error.Reason);
    }

    /// <summary>
    ///     Validates that a long name of a file is cut in a message, as other names are.
    /// </summary>
    [Fact]
    public void PlantUmlException_LongNameOfAFile_IsCut()
    {
        var place = new PlantUmlLocation(4, 12) { InFile = new FilePlace(new string('a', 500) + ".puml", 3, 5) };
        var cut = new string('a', 57) + "...";

        Assert.Equal($"in '{cut}', line 3, column 5: no", new PlantUmlException(PlantUmlDiagnosticCodes.SyntaxError, "no", place).Message);
        Assert.Equal($"line 3 of '{cut}'", place.NameFor(default));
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
