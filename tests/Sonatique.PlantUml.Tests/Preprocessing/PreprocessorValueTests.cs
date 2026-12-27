using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Preprocessing;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of the values of the preprocessor: what is true, the text and the length of a value, and the limits.
/// </summary>
public class PreprocessorValueTests
{
    /// <summary>
    ///     Validates what a condition takes as true: a number that is not zero, and a text that is not empty.
    /// </summary>
    [Fact]
    public void PreprocessorValue_IsTrue_IsThatOfPlantUml()
    {
        Assert.All(
            [PreprocessorValue.Of(-1), PreprocessorValue.Of(true), PreprocessorValue.Of("0"), PreprocessorValue.Of("false"), Json("[]"), Json("false"), Json("null"), Json("0")],
            value => Assert.True(value.IsTrue));
        Assert.All(
            [PreprocessorValue.Of(0), PreprocessorValue.Of(false), PreprocessorValue.Of(""), Json("\"\"")],
            value => Assert.False(value.IsTrue));
    }

    /// <summary>
    ///     Validates the text that stands in a line, and that its length is known without it.
    /// </summary>
    [Fact]
    public void PreprocessorValue_ToString_HasTheLengthOfTheValue()
    {
        foreach (var (value, text) in new[]
        {
            (PreprocessorValue.Of(int.MinValue), "-2147483648"),
            (PreprocessorValue.Of(true), "1"),
            (PreprocessorValue.Of("a\"b"), "a\"b"),
            (Json("\"a\\\"b\\n\""), "a\"b\n"),
            (Json("1.50e+3"), "1.50e+3"),
            (Json(" [ 1 , \"a\\\"b\" , { } ] "), "[1,\"a\\\"b\",{}]"),
        })
        {
            Assert.Equal((text, text.Length), (value.ToString(), value.Length));
        }
    }

    /// <summary>
    ///     Validates that a value may be as long and as deep as the limits, and not more.
    /// </summary>
    [Fact]
    public void PreprocessorValue_Of_OverALimit_IsRefused()
    {
        var limits = PlantUmlLimits.Default;
        JsonValue deep = new JsonArray([]);
        for (var i = 1; i < limits.MaxNestingDepth; i++)
        {
            deep = new JsonArray([deep]);
        }

        Assert.Equal(limits.MaxTextSize, PreprocessorValue.Of(new string('x', limits.MaxTextSize)).Length);
        Assert.Equal(2 * limits.MaxNestingDepth, PreprocessorValue.Of(deep).Length);
        foreach (var make in new Func<object>[]
        {
            () => PreprocessorValue.Of(new string('x', limits.MaxTextSize + 1)),
            () => PreprocessorValue.Of(new JsonScalar(new string('x', limits.MaxTextSize - 1), true, default)),
            () => PreprocessorValue.Of(new JsonArray([deep])),
        })
        {
            Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, Assert.Throws<PlantUmlException>(make).Code);
        }
    }

    /// <summary>
    ///     Reads a JSON value.
    /// </summary>
    /// <param name="text">The JSON.</param>
    /// <returns>The value.</returns>
    private static PreprocessorValue Json(string text) => PreprocessorValue.Of(JsonText.Read(text, default)!);
}
