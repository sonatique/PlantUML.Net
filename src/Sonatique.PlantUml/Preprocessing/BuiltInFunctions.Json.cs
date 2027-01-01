// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Json;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The functions that read and change JSON values. A change gives a new value: the old one may be that of another
///     variable.
/// </summary>
internal static partial class BuiltInFunctions
{
    /// <summary>
    ///     Counts the members of an object, the items of a list, or the characters of a text.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The number; 0 for a number and for a single JSON value.</returns>
    private static int SizeOf(PreprocessorValue value) => value switch
    {
        { Json: JsonObject o } => o.Members.Count,
        { Json: JsonArray a } => a.Items.Count,
        { Json: null, Number: null } => value.Length,
        _ => 0,
    };

    /// <summary>
    ///     Reads a JSON value.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The value; an empty text when the text is no JSON.</returns>
    private static PreprocessorValue FromText(string text, Action<long> charge)
    {
        charge(JsonText.UnitsOf(text));
        if (JsonText.Read(text, default) is { } json)
        {
            return PreprocessorValue.Of(json);
        }

        charge(JsonText.UnitsOfNoValue(text));
        return PreprocessorValue.Of(string.Empty);
    }

    /// <summary>
    ///     Gets the name of the kind of a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The name; <c>json</c> for <c>null</c>.</returns>
    private static string KindOf(PreprocessorValue value) => value.Json switch
    {
        null => value.Number is null ? "string" : "number",
        JsonObject => "object",
        JsonArray => "array",
        JsonScalar { IsString: true } => "string",
        JsonScalar { Text: "true" or "false" } => "boolean",
        JsonScalar { Text: "null" } => "json",
        _ => "number",
    };

    /// <summary>
    ///     Gets the keys of an object, or those of all objects in a list.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="value">The value.</param>
    /// <returns>The keys, equal ones too.</returns>
    private static IEnumerable<string> KeysOf(string name, PreprocessorValue value) => JsonOf(name, value) switch
    {
        JsonObject o => o.Members.Select(m => m.Key.Text),
        JsonArray a => a.Items.OfType<JsonObject>().SelectMany(o => o.Members).Select(m => m.Key.Text),
        _ => throw Error($"'{name}' needs an object or a list", "give a value { } or [ ]"),
    };

    /// <summary>
    ///     Checks whether an object has a key. A number is no key, as in PlantUML.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <param name="key">The key.</param>
    /// <returns>True when it has.</returns>
    private static bool HasKey(PreprocessorValue value, PreprocessorValue key) =>
        value.Json is JsonObject o && KindOf(key) == "string" && JsonText.Member(o, key.ToString()) is not null;

    /// <summary>
    ///     Adds an item to a list, or a member to an object, which may have its key already. A single value stays.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="a">The arguments.</param>
    /// <returns>The new value.</returns>
    private static PreprocessorValue Add(string name, IReadOnlyList<PreprocessorValue> a) => JsonOf(name, a[0]) switch
    {
        JsonArray list => PreprocessorValue.Of(new JsonArray([.. list.Items, ToJson(a[1])])),
        JsonObject when a.Count < 3 => throw Error($"'{name}' needs a key and a value for an object", "write the key before the value"),
        JsonObject o => PreprocessorValue.Of(new JsonObject([.. o.Members, (KeyOf(a[1]), ToJson(a[2]))])),
        _ => a[0],
    };

    /// <summary>
    ///     Sets an item of a list, a member of an object, or all members that a second object has. An item that is not
    ///     there changes nothing, and neither does what fits no object.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="a">The arguments.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The new value.</returns>
    private static PreprocessorValue Set(string name, IReadOnlyList<PreprocessorValue> a, Action<long> charge)
    {
        switch (JsonOf(name, a[0]))
        {
            case JsonArray when a.Count < 3 && a[1].Number is not null:
                throw Error($"'{name}' needs the number of an item and a value for a list", "write the number, from 0, before the value");
            case JsonArray list when a[1].Number is { } index && index >= 0 && index < list.Items.Count:
                return PreprocessorValue.Of(new JsonArray([.. list.Items.Take(index), ToJson(a[2]), .. list.Items.Skip(index + 1)]));
            case JsonObject o when a.Count > 2:
                return PreprocessorValue.Of(Merge(o, [(KeyOf(a[1]), ToJson(a[2]))], false, charge));
            case JsonObject o when a[1].Json is JsonObject other:
                return PreprocessorValue.Of(Merge(o, other.Members, true, charge));
            default:
                return a[0];
        }
    }

    /// <summary>
    ///     Leaves out an item of a list, or the last member of an object with a key. What is not there changes nothing.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="value">The value.</param>
    /// <param name="key">The number of the item, or the key.</param>
    /// <returns>The new value.</returns>
    private static PreprocessorValue Remove(string name, PreprocessorValue value, PreprocessorValue key)
    {
        switch (JsonOf(name, value))
        {
            case JsonArray list when key.Number is { } index && index >= 0 && index < list.Items.Count:
                return PreprocessorValue.Of(new JsonArray([.. list.Items.Take(index), .. list.Items.Skip(index + 1)]));
            case JsonObject o when o.Members.ToList().FindLastIndex(m => m.Key.Text == key.ToString()) is >= 0 and var place:
                return PreprocessorValue.Of(new JsonObject([.. o.Members.Take(place), .. o.Members.Skip(place + 1)]));
            default:
                return value;
        }
    }

    /// <summary>
    ///     Joins two lists, or puts the members of the second object into the first. Two single values, or a list and an
    ///     object, give the first one.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="first">The first value.</param>
    /// <param name="second">The second value.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The new value.</returns>
    private static PreprocessorValue Merge(string name, PreprocessorValue first, PreprocessorValue second, Action<long> charge) =>
        (JsonOf(name, first), JsonOf(name, second)) switch
        {
            (JsonArray a, JsonArray b) => PreprocessorValue.Of(new JsonArray([.. a.Items, .. b.Items])),
            (JsonObject a, JsonObject b) => PreprocessorValue.Of(Merge(a, b.Members, false, charge)),
            (JsonScalar, JsonScalar) or (JsonArray, JsonObject) or (JsonObject, JsonArray) => first,
            _ => throw Error($"'{name}' needs two objects or two lists", "give two values { } or two values [ ]"),
        };

    /// <summary>
    ///     Sets members of an object. Of equal keys the last one is set.
    /// </summary>
    /// <param name="first">The object.</param>
    /// <param name="second">The members.</param>
    /// <param name="deep">Whether an object that is set on an object is put into it, and does not take its place.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The new object.</returns>
    private static JsonObject Merge(JsonObject first, IReadOnlyList<(JsonScalar Key, JsonValue Value)> second, bool deep, Action<long> charge)
    {
        // The members are copied, and their keys looked at, again for each member with the same key
        charge(1L + (4L * (first.Members.Count + second.Count)) + (first.Length / JsonText.LengthOfSearch));
        var members = first.Members.ToList();
        var places = new Dictionary<string, int>(RandomHash<string>.Comparer);
        foreach (var (i, (key, _)) in members.Index())
        {
            places[key.Text] = i;
        }

        foreach (var (key, value) in second)
        {
            if (places.TryAdd(key.Text, members.Count))
            {
                members.Add((key, value));
                continue;
            }

            var place = places[key.Text];
            var merged = deep && members[place].Value is JsonObject old && value is JsonObject added ? Merge(old, added.Members, true, charge) : value;
            members[place] = (members[place].Key, merged);
        }

        return new JsonObject(members);
    }

    /// <summary>
    ///     Gets the JSON value of an argument.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="value">The argument.</param>
    /// <returns>The JSON value.</returns>
    /// <exception cref="PlantUmlException">Thrown, without a place, for a number and a text.</exception>
    private static JsonValue JsonOf(string name, PreprocessorValue value) =>
        value.Json ?? throw Error($"'{name}' needs a JSON value", "give a variable with a value { } or [ ], or use %str2json( )");

    /// <summary>
    ///     Writes a value as JSON.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON value; a JSON number or a JSON text for a number and a text.</returns>
    private static JsonValue ToJson(PreprocessorValue value) => value.Json ?? new JsonScalar(value.ToString(), value.Number is null, default);

    /// <summary>
    ///     Writes a value as a key.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The key.</returns>
    private static JsonScalar KeyOf(PreprocessorValue value) => new(value.ToString(), true, default);
}
