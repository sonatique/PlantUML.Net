using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Styling;

/// <summary>
///     Unit tests for <see cref="ElementColors"/>.
/// </summary>
public class ElementColorsTests
{
    /// <summary>The color red.</summary>
    private static readonly Rgba32 Red = new(255, 0, 0, 255);

    /// <summary>The color blue.</summary>
    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    /// <summary>The color green.</summary>
    private static readonly Rgba32 Green = new(0, 128, 0, 255);

    /// <summary>
    ///     Validates that every part is read, that the last one of a kind wins, and that dashes win over dots and dots
    ///     over a bold line, as in PlantUML; a shadow, and a value that is no color, are passed over.
    /// </summary>
    /// <param name="text">The colors.</param>
    /// <param name="expected">The parts as "back line text header pattern", with a dash for none.</param>
    [Theory]
    [InlineData("#red", "red - - - -")]
    [InlineData("#RED;", "red - - - -")]
    [InlineData("#F00", "red - - - -")]
    [InlineData("#red;line:blue;text:green", "red blue green - -")]
    [InlineData("#back:red;line:#0000FF;Text:green;header:red;line.dashed", "red blue green red Dashed")]
    [InlineData("#line.dotted;back:red", "red - - - Dotted")]
    [InlineData("#line.bold:blue", "- blue - - Bold")]
    [InlineData("#line.bold;line.dotted;line.dashed", "- - - - Dashed")]
    [InlineData("#line.dotted;line.bold", "- - - - Dotted")]
    [InlineData("#blue;back:red", "red - - - -")]
    [InlineData("#red;shadowing:true", "red - - - -")]
    [InlineData("#Shadowing:false;text:green", "- - green - -")]
    [InlineData("#red;line:foo", "red - - - -")]
    [InlineData("#red;back:foo", "- - - - -")]
    [InlineData("#line.dashed:foo;text:green", "- - green - Dashed")]
    [InlineData("##blue", "- blue - - -")]
    [InlineData("##[dashed]blue", "- blue - - Dashed")]
    [InlineData("##[bold]", "- - - - Bold")]
    [InlineData("#red ##[dotted]blue", "red blue - - Dotted")]
    [InlineData("#red##blue", "red blue - - -")]
    public void Read_Parts_AreRead(string text, string expected)
    {
        // Act
        var index = 2;
        var colors = ElementColors.Read("A " + text + " : x", ref index, default);

        // Assert
        Assert.NotNull(colors);
        Assert.Equal(expected, string.Join(' ', NameOf(colors.Back), NameOf(colors.Line), NameOf(colors.Text), NameOf(colors.Header), colors.Pattern?.ToString() ?? "-"));
        Assert.Equal(("A " + text + " ").Length, index);
    }

    /// <summary>
    ///     Validates that a text without a hash has no colors and that the index stays.
    /// </summary>
    [Fact]
    public void Read_NoHash_IsNull()
    {
        // Act
        var index = 2;
        var colors = ElementColors.Read("A red", ref index, default);

        // Assert
        Assert.Equal((null, 2), (colors, index));
    }

    /// <summary>
    ///     Validates that a word that is no color, no line style or no part is refused with its name.
    /// </summary>
    /// <param name="text">The colors.</param>
    /// <param name="code">The code.</param>
    /// <param name="message">The message.</param>
    [Theory]
    [InlineData("#", PlantUmlDiagnosticCodes.SyntaxError, "'#' is not a color")]
    [InlineData("#foo", PlantUmlDiagnosticCodes.SyntaxError, "'foo' is not a color")]
    [InlineData("#foo : x", PlantUmlDiagnosticCodes.SyntaxError, "'foo' is not a color")]
    [InlineData("#red;line", PlantUmlDiagnosticCodes.SyntaxError, "'line' is not a color")]
    [InlineData("#line.wavy", PlantUmlDiagnosticCodes.SyntaxError, "'wavy' is not a line style")]
    [InlineData("##foo", PlantUmlDiagnosticCodes.SyntaxError, "'foo' is not a color")]
    [InlineData("##[wavy]red", PlantUmlDiagnosticCodes.SyntaxError, "'wavy' is not a line style")]
    [InlineData("##[dashed", PlantUmlDiagnosticCodes.SyntaxError, "'[dashed' is not closed")]
    [InlineData("#red;blue", PlantUmlDiagnosticCodes.SyntaxError, "'blue' does not say what it colors")]
    [InlineData("#foo:red", PlantUmlDiagnosticCodes.StatementUnsupported, "'foo:red' is not drawn")]
    [InlineData("#red;shadowing", PlantUmlDiagnosticCodes.SyntaxError, "'shadowing' is not a color")]
    public void Read_WrongWord_IsRefused(string text, string code, string message)
    {
        // Act
        var refused = Assert.Throws<PlantUmlException>(() =>
        {
            var index = 0;
            ElementColors.Read(text, ref index, new PlantUmlLocation(3, 5));
        });

        // Assert
        Assert.Equal((code, 3, 5, message), (refused.Code, refused.Line, refused.Column, refused.Message));
    }

    /// <summary>
    ///     Validates what the colors change in a style: the parts that are written, and the width and the dashes of each
    ///     line style.
    /// </summary>
    [Fact]
    public void Over_Style_TakesTheParts()
    {
        // Arrange
        var style = SkinTheme.Default[SkinElement.Class];
        var none = new ElementColors(null, null, null, null, null);

        // Act
        var dashed = new ElementColors(Red, Blue, Green, null, LinePattern.Dashed).Over(style);

        // Assert
        Assert.Equal((Red, Blue, Green, 1.0), (dashed.Fill!.Value, dashed.Line!.Value, dashed.FontColor, dashed.LineWidth));
        Assert.Equal([7, 7], dashed.Dash!);
        Assert.Equal(style, none.Over(style));
        Assert.Equal([1, 3], (none with { Pattern = LinePattern.Dotted }).Over(style).Dash!);
        Assert.Equal(2, (none with { Pattern = LinePattern.Bold }).Over(style).LineWidth);
    }

    private static string NameOf(Rgba32? color) => color == Red ? "red" : color == Blue ? "blue" : color == Green ? "green" : color is null ? "-" : "?";
}
