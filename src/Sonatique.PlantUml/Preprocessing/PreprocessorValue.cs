// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Json;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     A value of the preprocessor: a whole number of 32 bits, a text, or a JSON value (PlantUML's <c>TValue</c>).
/// </summary>
/// <remarks>
///     A value is at most <see cref="PlantUmlLimits.MaxTextSize"/> characters long, and a JSON value at most
///     <see cref="PlantUmlLimits.MaxNestingDepth"/> deep. Both are looked at when the value is made, so no value has to
///     be written to learn that it is too large. The class is immutable and safe for concurrent use.
/// </remarks>
internal sealed class PreprocessorValue
{
    /// <summary>The text, once it is known.</summary>
    private string? _text;

    /// <summary>
    ///     Initializes a value.
    /// </summary>
    /// <param name="number">The number, or null.</param>
    /// <param name="json">The JSON value, or null.</param>
    /// <param name="text">The text, or null for a number or a JSON value.</param>
    private PreprocessorValue(int? number, JsonValue? json, string? text) => (Number, Json, _text) = (number, json, text);

    /// <summary>
    ///     Gets the number, or null for a text and for a JSON value, also for one that is a number.
    /// </summary>
    public int? Number { get; }

    /// <summary>
    ///     Gets the JSON value, or null.
    /// </summary>
    public JsonValue? Json { get; }

    /// <summary>
    ///     Gets a value indicating whether a condition with this value holds: a number that is not zero, or a text that is
    ///     not empty. So <c>"0"</c>, <c>"false"</c>, and the JSON values <c>false</c>, <c>null</c>, and <c>[]</c> are true.
    /// </summary>
    public bool IsTrue => Number is { } number ? number != 0 : Length > 0;

    /// <summary>
    ///     Gets the number of characters of <see cref="ToString"/>, without writing a JSON value.
    /// </summary>
    public int Length => Json is null or JsonScalar ? ToString().Length : (int)Json.Length;

    /// <summary>
    ///     Creates a number.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The value.</returns>
    public static PreprocessorValue Of(int value) => new(value, null, null);

    /// <summary>
    ///     Creates the number 1 for true and 0 for false.
    /// </summary>
    /// <param name="value">The condition.</param>
    /// <returns>The value.</returns>
    public static PreprocessorValue Of(bool value) => Of(value ? 1 : 0);

    /// <summary>
    ///     Creates a text.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="location">The place that a refusal gets, or none when the caller gives it one.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown when the text is too long.</exception>
    public static PreprocessorValue Of(string value, PlantUmlLocation location = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        CheckLength(value.Length, location);
        return new PreprocessorValue(null, null, value);
    }

    /// <summary>
    ///     Creates a JSON value.
    /// </summary>
    /// <param name="value">The JSON value.</param>
    /// <returns>The value.</returns>
    /// <exception cref="PlantUmlException">Thrown, without a place, when the value is too long or too deep.</exception>
    public static PreprocessorValue Of(JsonValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        CheckLength(value.Length, default);
        if (value.Depth > PlantUmlLimits.Default.MaxNestingDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the JSON values nest more than {PlantUmlLimits.Default.MaxNestingDepth} deep"),
                default,
                "nest fewer values");
        }

        return new PreprocessorValue(null, value, null);
    }

    /// <summary>
    ///     Gets the text that stands in a line for the value: a JSON text without its quotes, and any other JSON value as
    ///     <see cref="JsonText.Write"/> gives it.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => _text ??= Json switch
    {
        null => Number.GetValueOrDefault().ToString(CultureInfo.InvariantCulture),
        JsonScalar scalar => scalar.Text,
        _ => JsonText.Write(Json),
    };

    /// <summary>
    ///     Refuses a value that is too long.
    /// </summary>
    /// <param name="length">The length.</param>
    /// <param name="location">The place that the refusal gets.</param>
    /// <exception cref="PlantUmlException">Thrown when the length exceeds the limit.</exception>
    private static void CheckLength(long length, PlantUmlLocation location)
    {
        if (length > PlantUmlLimits.Default.MaxTextSize)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"a value is longer than the limit of {PlantUmlLimits.Default.MaxTextSize} characters"),
                location,
                "make the value shorter");
        }
    }
}
