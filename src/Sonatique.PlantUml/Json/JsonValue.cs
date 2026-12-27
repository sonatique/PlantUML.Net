using Sonatique.PlantUml.Preprocessing;

namespace Sonatique.PlantUml.Json;

/// <summary>
///     A JSON value as it is written in a diagram: an object, an array, or a single value.
/// </summary>
/// <remarks>
///     The length and the depth are those of the parts, added when the value is made. So a value that holds another one
///     many times is known to be too large before anything writes it. For that nothing may change later: the parts have
///     no <c>init</c>, because a copy made by <c>with</c> would keep the old length, and the lists are copied, because
///     their maker could change them, or put a value into itself.
/// </remarks>
/// <param name="Length">The number of characters that <see cref="JsonText.Write"/> gives.</param>
/// <param name="Depth">The number of objects and arrays inside each other; zero for a single value.</param>
internal abstract record JsonValue(long Length, int Depth)
{
    /// <summary>Gets the number of characters of the value as JSON.</summary>
    public long Length { get; } = Length;

    /// <summary>Gets the number of objects and arrays inside each other.</summary>
    public int Depth { get; } = Depth;
}

/// <summary>
///     A JSON object.
/// </summary>
/// <param name="Members">The keys with their values, in the order of the text; a key that is written twice is there twice.</param>
internal sealed record JsonObject(IReadOnlyList<(JsonScalar Key, JsonValue Value)> Members)
    : JsonValue(
        2 + Members.Sum(m => m.Key.Length + 1 + m.Value.Length) + Math.Max(0, Members.Count - 1),
        1 + Members.Select(m => m.Value.Depth).DefaultIfEmpty().Max())
{
    /// <summary>Gets the keys with their values.</summary>
    public IReadOnlyList<(JsonScalar Key, JsonValue Value)> Members { get; } = [.. Members];
}

/// <summary>
///     A JSON array.
/// </summary>
/// <param name="Items">The values in order.</param>
internal sealed record JsonArray(IReadOnlyList<JsonValue> Items)
    : JsonValue(
        2 + Items.Sum(i => i.Length) + Math.Max(0, Items.Count - 1),
        1 + Items.Select(i => i.Depth).DefaultIfEmpty().Max())
{
    /// <summary>Gets the values.</summary>
    public IReadOnlyList<JsonValue> Items { get; } = [.. Items];
}

/// <summary>
///     A text, a number, <c>true</c>, <c>false</c>, or <c>null</c>.
/// </summary>
/// <param name="Text">The text with its escapes undone; a number and the three words as written.</param>
/// <param name="IsString">Whether the value is a text in quotes, which tells <c>"true"</c> from <c>true</c>.</param>
/// <param name="Location">The location of its first character; <c>default</c> for a value of the preprocessor.</param>
internal sealed record JsonScalar(string Text, bool IsString, PlantUmlLocation Location)
    : JsonValue(IsString ? JsonText.QuotedLength(Text) : Text.Length, 0)
{
    /// <summary>Gets the text.</summary>
    public string Text { get; } = Text;

    /// <summary>Gets a value indicating whether the value is a text in quotes.</summary>
    public bool IsString { get; } = IsString;
}
