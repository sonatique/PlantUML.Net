namespace Sonatique.PlantUml.Json;

/// <summary>
///     A JSON value as it is written in a diagram: an object, an array, or a single value.
/// </summary>
internal abstract record JsonValue;

/// <summary>
///     A JSON object.
/// </summary>
/// <param name="Members">The keys with their values, in the order of the text; a key that is written twice is there twice.</param>
internal sealed record JsonObject(IReadOnlyList<(JsonScalar Key, JsonValue Value)> Members) : JsonValue;

/// <summary>
///     A JSON array.
/// </summary>
/// <param name="Items">The values in order.</param>
internal sealed record JsonArray(IReadOnlyList<JsonValue> Items) : JsonValue;

/// <summary>
///     A text, a number, <c>true</c>, <c>false</c>, or <c>null</c>.
/// </summary>
/// <param name="Text">The text with its escapes undone; a number and the three words as written.</param>
/// <param name="IsString">Whether the value is a text in quotes, which tells <c>"true"</c> from <c>true</c>.</param>
/// <param name="Location">The location of its first character.</param>
internal sealed record JsonScalar(string Text, bool IsString, PlantUmlLocation Location) : JsonValue;
