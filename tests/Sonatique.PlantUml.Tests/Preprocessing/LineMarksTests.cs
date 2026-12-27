using Sonatique.PlantUml.Preprocessing;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of the marks that functions of the preprocessor put into a text.
/// </summary>
public class LineMarksTests
{
    /// <summary>
    ///     Validates that a text for a message has readable signs in place of the marks, and is otherwise as it was.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">What a reader sees.</param>
    [Theory]
    [InlineData("a\uE100b\uE101c\uE102d\uE103e\uE110f\uE111g", @"a\nb\lc\rd\ne\f g")]
    [InlineData("a\r\uE100b\r\uE102", @"a\nb\r")]
    [InlineData(@"a\nb", @"a\nb")]
    [InlineData("", "")]
    public void LineMarks_Shown_WritesTheMarksAsSigns(string text, string expected) => Assert.Equal(expected, LineMarks.Shown(text));
}
