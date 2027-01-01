// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     JSON values as texts of the preprocessor: how they are written, what a text holds, and what a path such as
///     <c>.name[2]</c> leads to.
/// </summary>
internal static partial class JsonText
{
    /// <summary>The units of each character of a text that is read. The value of two characters takes about 80 bytes.</summary>
    public const long UnitsOfCharacter = 8;

    /// <summary>The length of an object, as it is written, whose keys are looked at in one unit.</summary>
    public const int LengthOfSearch = 16;

    /// <summary>The units of a text that starts as JSON and has a mistake, which is an exception.</summary>
    private const long UnitsOfMistake = 1_200;

    /// <summary>
    ///     Writes a value as PlantUML does: without blanks, with every key that is there twice, and numbers as they were
    ///     written.
    /// </summary>
    /// <remarks>The recursion is as deep as the value, which <see cref="PreprocessorValue"/> bounds.</remarks>
    /// <param name="value">The value.</param>
    /// <returns>The JSON.</returns>
    public static string Write(JsonValue value)
    {
        var text = new StringBuilder();
        Append(value, text);
        return text.ToString();
    }

    /// <summary>
    ///     Gets the number of characters that <see cref="Write"/> gives, without writing.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The length.</returns>
    public static long Length(JsonValue value) => value.Length;

    /// <summary>
    ///     Gets the number of objects and arrays inside each other.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The depth; zero for a single value.</returns>
    public static int Depth(JsonValue value) => value.Depth;

    /// <summary>
    ///     Gets the length of a text with its quotes and escapes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The length.</returns>
    public static long QuotedLength(string text) => 2 + text.Sum(c => (long)(Escape(c)?.Length ?? 1));

    /// <summary>
    ///     Gets a member of an object. Of a key that is there twice it is the last one.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <param name="name">The key.</param>
    /// <returns>The member, or null when there is none or the value is no object.</returns>
    public static JsonValue? Member(JsonValue value, string name)
    {
        // (a loop and no query, which would take more memory than the rest of a long path)
        var members = (value as JsonObject)?.Members ?? [];
        for (var i = members.Count - 1; i >= 0; i--)
        {
            if (members[i].Key.Text == name)
            {
                return members[i].Value;
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets an item of an array.
    /// </summary>
    /// <param name="value">The array.</param>
    /// <param name="index">The index, from zero.</param>
    /// <returns>The item, or null when there is none or the value is no array.</returns>
    public static JsonValue? Item(JsonValue value, int index) => (value as JsonArray)?.Items.ElementAtOrDefault(index);

    /// <summary>
    ///     Reads a text that may be JSON.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="location">The place that a refusal gets.</param>
    /// <returns>The value, or null when the text is not one JSON value.</returns>
    /// <exception cref="PlantUmlException">Thrown when the values nest too deep.</exception>
    public static JsonValue? Read(string text, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Most texts are plain words, numbers, dates and the like, and an exception for each of them is slow
        var word = text.AsSpan().Trim(" \t\r\n");
        if (word is ['-' or (>= '0' and <= '9'), ..])
        {
            return NumberPattern().IsMatch(word) ? new JsonScalar(word.ToString(), false, default) : null;
        }

        if (word is not ("true" or "false" or "null") && !StartsAsJson(text))
        {
            return null;
        }

        try
        {
            var index = 0;
            return JsonReader.ReadToEnd(new SourceStatement(text, new int[text.Length + 1], new SourceLines(string.Empty)), ref index, PlantUmlLimits.Default);
        }
        catch (PlantUmlException e)
        {
            return e.Code == PlantUmlDiagnosticCodes.SyntaxError ? null : throw new PlantUmlException(e.Code, e.Message, location, e.Hint);
        }
    }

    /// <summary>
    ///     Gets the units of <see cref="Read"/>, to charge before it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The units.</returns>
    public static long UnitsOf(string text) => (StartsAsJson(text) ? UnitsOfCharacter : 1L) * text.Length;

    /// <summary>
    ///     Gets the units to charge when <see cref="Read"/> has found no value.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The units: 0 for a text that does not start as JSON, which needs no exception.</returns>
    public static long UnitsOfNoValue(string text) => StartsAsJson(text) ? UnitsOfMistake : 0;

    /// <summary>
    ///     Finds what stands in a text for a name whose value is JSON: the value, or what the path behind the name leads
    ///     to (PlantUML's <c>VariableManager.replaceJson</c>).
    /// </summary>
    /// <remarks>
    ///     A path has parts <c>.key</c> and <c>[word]</c>, where the word is a number, a key, or a text with names in it. A
    ///     full stop that no key follows ends the path in a line, where it may end a sentence; before a <c>[</c> it is
    ///     refused, because a path was meant. In an expression it always is: PlantUML fails there or takes an empty text, and
    ///     <c>!if $o.</c> would choose another branch. A text and a number have no path: what follows them is text.
    /// </remarks>
    /// <param name="value">The value of the name.</param>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of the name, which is the place of a value that cannot stand in a text.</param>
    /// <param name="index">The index behind the name; advanced behind the path.</param>
    /// <param name="replace">Replaces the names in the word between brackets.</param>
    /// <param name="isExpression">Whether the text is a word of an expression, and not a line.</param>
    /// <returns>The value, or null for a key that is not there, which stands for an empty text.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the value is <c>true</c>, <c>false</c>, or <c>null</c>, or a part of the path leads nowhere.
    /// </exception>
    public static JsonValue? Follow(JsonValue value, SourceStatement text, int start, ref int index, Func<SourceStatement, string> replace, bool isExpression = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(replace);
        if (value is JsonScalar scalar)
        {
            return scalar.IsString || scalar.Text is not ("true" or "false" or "null")
                ? value
                : throw SvekSyntax.Error(
                    $"the JSON value '{scalar.Text}' cannot stand alone in a text",
                    text.Locate(start),
                    "write %string( ) around the name, or show it as a member of an object, as in $name.key");
        }

        var line = text.Text;
        JsonValue? found = value;
        while (index < line.Length)
        {
            var part = index;
            if (line[index] == '.' && index + 1 < line.Length && IsKeyChar(line[index + 1]))
            {
                index++;
                while (index < line.Length && IsKeyChar(line[index]))
                {
                    index++;
                }

                if (found is not JsonObject)
                {
                    throw SvekSyntax.Error(
                        $"'{DiagramDetector.Shorten(line[part..index])}' leads nowhere: the value before it is no object",
                        text.Locate(part),
                        "write .key only behind an object, and [0] behind a list");
                }

                found = Member(found, line[(part + 1)..index]);
            }
            else if (line[index] == '[')
            {
                index = EndOfBrackets(text, part);
                var word = replace(text.Slice(part + 1, index - part - 2));
                found = found switch
                {
                    JsonArray when int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) => Item(found, number),
                    JsonObject => Member(found, word),
                    _ => null,
                };
                if (found is null)
                {
                    throw SvekSyntax.Error(
                        $"'[{DiagramDetector.Shorten(word)}]' leads nowhere: the value before it has no such item",
                        text.Locate(part),
                        "write the number of an item, from 0, behind a list, and a key without quotes behind an object");
                }
            }
            else
            {
                return line[index] != '.' || !(isExpression || line.AsSpan(index).StartsWith(".["))
                    ? found
                    : throw SvekSyntax.Error(
                        "the name of a member is missing behind this full stop",
                        text.Locate(index),
                        "write .key or [0] directly behind the value, or take the full stop out");
            }
        }

        return found;
    }

    /// <summary>
    ///     Checks whether a text starts as an object, a list, or a text in quotes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when it does, also when the rest is no JSON.</returns>
    private static bool StartsAsJson(string text) => text.AsSpan().TrimStart(" \t\r\n") is ['{' or '[' or '"', ..];

    /// <summary>
    ///     Finds a number of JSON.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\A-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();

    /// <summary>
    ///     Finds the bracket that closes a part of a path.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="open">The index of the opening bracket.</param>
    /// <returns>The index behind the closing bracket.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none, or brackets nest too deep.</exception>
    private static int EndOfBrackets(SourceStatement text, int open)
    {
        // The word between the brackets may have a path of its own, which is followed by recursion
        var level = 0;
        for (var i = open; i < text.Text.Length; i++)
        {
            level += text.Text[i] switch { '[' => 1, ']' => -1, _ => 0 };
            if (level == 0)
            {
                return i + 1;
            }

            if (level > PlantUmlLimits.Default.MaxNestingDepth)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(CultureInfo.InvariantCulture, $"brackets nest more than {PlantUmlLimits.Default.MaxNestingDepth} deep"),
                    text.Locate(i),
                    "keep the inner value in a variable of its own");
            }
        }

        throw SvekSyntax.Error("the '[' is not closed", text.Locate(open), "close it with ']'; a value to work out needs a variable of its own");
    }

    /// <summary>
    ///     Checks whether a character belongs to a key behind a full stop: Java's <c>Character.isJavaIdentifierPart</c>.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a letter, a digit, a currency sign, a connector such as <c>_</c>, a mark, or an invisible character.</returns>
    private static bool IsKeyChar(char c) => char.GetUnicodeCategory(c) switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or
            UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.LetterNumber or
            UnicodeCategory.DecimalDigitNumber or UnicodeCategory.CurrencySymbol or UnicodeCategory.ConnectorPunctuation or
            UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.Format => true,
        UnicodeCategory.Control => c is not ((>= '\t' and <= '\r') or (>= '\u001c' and <= '\u001f')),
        _ => false,
    };

    /// <summary>
    ///     Writes a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="text">Receives the JSON.</param>
    private static void Append(JsonValue value, StringBuilder text)
    {
        switch (value)
        {
            case JsonObject o:
                text.Append('{');
                for (var i = 0; i < o.Members.Count; i++)
                {
                    text.Append(',', i > 0 ? 1 : 0);
                    Append(o.Members[i].Key, text);
                    text.Append(':');
                    Append(o.Members[i].Value, text);
                }

                text.Append('}');
                break;
            case JsonArray a:
                text.Append('[');
                for (var i = 0; i < a.Items.Count; i++)
                {
                    text.Append(',', i > 0 ? 1 : 0);
                    Append(a.Items[i], text);
                }

                text.Append(']');
                break;
            case JsonScalar { IsString: true } s:
                text.Append('"');
                foreach (var c in s.Text)
                {
                    if (Escape(c) is { } escape)
                    {
                        text.Append(escape);
                    }
                    else
                    {
                        text.Append(c);
                    }
                }

                text.Append('"');
                break;
            default:
                text.Append(((JsonScalar)value).Text);
                break;
        }
    }

    /// <summary>
    ///     Gets the escape of a character in a JSON text. PlantUML also escapes the two line ends of JavaScript.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>The escape, or null for a character that stands for itself.</returns>
    private static string? Escape(char c) => c switch
    {
        '"' => "\\\"",
        '\\' => "\\\\",
        '\n' => "\\n",
        '\r' => "\\r",
        '\t' => "\\t",
        < ' ' or '\u2028' or '\u2029' => string.Create(CultureInfo.InvariantCulture, $"\\u{(int)c:x4}"),
        _ => null,
    };
}
