// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The functions that PlantUML has built in (its <c>tim.builtin</c>).
/// </summary>
/// <remarks>
///     A number that is given as a text counts as 0 where a function needs a number, as in PlantUML. The class has no
///     state and is thread-safe.
/// </remarks>
internal static partial class BuiltInFunctions
{
    /// <summary>The most arguments of a function that takes any number of them.</summary>
    private const int Any = int.MaxValue;

    /// <summary>The units of a call, on top of those for the arguments and the result.</summary>
    private const long UnitsOfCall = 20;

    /// <summary>The characters of the arguments and of the result for one unit of work.</summary>
    private const int CharactersOfUnit = 4;

    /// <summary>The units for an item of a new list.</summary>
    private const long UnitsOfItem = 20;

    /// <summary>The names with the smallest and the largest number of their arguments.</summary>
    private static readonly FrozenDictionary<string, (int Least, int Most)> Counts = new Dictionary<string, (int Least, int Most)>
    {
        ["%and"] = (2, Any),
        ["%backslash"] = (0, 0),
        ["%boolval"] = (1, 1),
        ["%breakline"] = (0, 0),
        ["%call_user_func"] = (1, Any),
        ["%chr"] = (1, 1),
        ["%darken"] = (2, 2),
        ["%date"] = (0, 3),
        ["%dec2hex"] = (1, 1),
        ["%dirpath"] = (0, 0),
        ["%dollar"] = (0, 0),
        ["%eval"] = (1, 1),
        ["%false"] = (0, 0),
        ["%feature"] = (1, 1),
        ["%file_exists"] = (1, 1),
        ["%filedate"] = (0, 0),
        ["%filename"] = (0, 0),
        ["%filename_no_extension"] = (0, 0),
        ["%function_exists"] = (1, 1),
        ["%get_all_stdlib"] = (0, 1),
        ["%get_all_theme"] = (0, 0),
        ["%get_current_theme"] = (0, 0),
        ["%get_json_keys"] = (1, 1),
        ["%get_json_type"] = (1, 1),
        ["%get_stdlib"] = (0, 2),
        ["%get_variable_value"] = (1, 1),
        ["%getenv"] = (1, 1),
        ["%hex2dec"] = (1, 1),
        ["%hsl_color"] = (3, 4),
        ["%intval"] = (1, 1),
        ["%invoke_procedure"] = (1, Any),
        ["%is_dark"] = (1, 1),
        ["%is_light"] = (1, 1),
        ["%json_add"] = (2, 3),
        ["%json_key_exists"] = (2, 2),
        ["%json_merge"] = (2, 2),
        ["%json_remove"] = (2, 2),
        ["%json_set"] = (2, 3),
        ["%left_align"] = (0, 0),
        ["%lighten"] = (2, 2),
        ["%load_json"] = (1, 3),
        ["%lower"] = (1, 1),
        ["%mod"] = (2, 2),
        ["%n"] = (0, 0),
        ["%nand"] = (2, Any),
        ["%newline"] = (0, 0),
        ["%nor"] = (2, Any),
        ["%not"] = (1, 1),
        ["%now"] = (0, 0),
        ["%nxor"] = (2, Any),
        ["%or"] = (2, Any),
        ["%ord"] = (1, 1),
        ["%percent"] = (0, 0),
        ["%random"] = (0, 2),
        ["%retrieve_procedure"] = (1, Any),
        ["%reverse_color"] = (1, 1),
        ["%reverse_hsluv_color"] = (1, 1),
        ["%right_align"] = (0, 0),
        ["%set_variable_value"] = (2, 2),
        ["%size"] = (1, 1),
        ["%splitstr"] = (2, 2),
        ["%splitstr_regex"] = (2, 2),
        ["%str2json"] = (1, 1),
        ["%string"] = (1, 1),
        ["%strlen"] = (1, 1),
        ["%strpos"] = (2, 2),
        ["%substr"] = (2, 3),
        ["%tab"] = (0, 0),
        ["%true"] = (0, 0),
        ["%upper"] = (1, 1),
        ["%variable_exists"] = (1, 1),
        ["%version"] = (0, 0),
        ["%xargs"] = (0, 1),
        ["%xor"] = (2, Any),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    ///     Checks whether PlantUML has a function of this name, also one that is refused here.
    /// </summary>
    /// <param name="name">The name with its <c>%</c>; upper and lower case count.</param>
    /// <returns>True for a name of PlantUML.</returns>
    public static bool IsKnown(string name) => Counts.ContainsKey(name);

    /// <summary>
    ///     Checks whether a function takes a number of arguments.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="count">The number.</param>
    /// <returns>True when it does; false for an unknown name too.</returns>
    public static bool Takes(string name, int count) =>
        Counts.TryGetValue(name, out var counts) && count >= counts.Least && count <= counts.Most;

    /// <summary>
    ///     Calls a function.
    /// </summary>
    /// <param name="name">The name, for which <see cref="IsKnown"/> is true.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call, which every refusal gets.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <param name="callWithText">
    ///     Answers the functions that need the variables, the functions, or the lines of the text, such as <c>%eval</c> and
    ///     <c>%variable_exists</c>, for their arguments; null when there is no text.
    /// </param>
    /// <returns>The result.</returns>
    /// <exception cref="PlantUmlException">Thrown when the arguments do not fit, or the function is not supported.</exception>
    public static PreprocessorValue Call(
        string name,
        CallArguments arguments,
        PlantUmlLocation location,
        Action<long> charge,
        Func<IReadOnlyList<PreprocessorValue>, PreprocessorValue>? callWithText = null)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(charge);
        try
        {
            CheckArguments(name, arguments, location);

            // These four look at no more than a length, so a loop over a long text stays cheap. A list has to be written first
            var isShort = name is "%size" or "%strlen" or "%get_json_type" || (name == "%substr" && arguments.Values[0].Json is null or JsonScalar);
            charge(UnitsOfCall + (isShort ? 0 : arguments.Values.Sum(value => (long)value.Length) / CharactersOfUnit));
            var needsText = name is "%call_user_func" or "%eval" or "%function_exists" or "%get_variable_value" or "%invoke_procedure" or
                "%retrieve_procedure" or "%set_variable_value" or "%variable_exists";
            var result = needsText && callWithText is not null ? callWithText(arguments.Values) : Call(name, arguments.Values, charge);

            // (a list or an object is copied item by item, which short ones take most of the time and the memory for)
            charge((result.Length / CharactersOfUnit) + (result.Json is null ? 0 : SizeOf(result)));
            return result;
        }
        catch (PlantUmlException e) when (e.Line == 0)
        {
            throw new PlantUmlException(e.Code, e.Message, location, e.Hint, e.InnerException);
        }
    }

    /// <summary>
    ///     Calls a function with arguments whose number fits.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="a">The arguments.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The result.</returns>
    private static PreprocessorValue Call(string name, IReadOnlyList<PreprocessorValue> a, Action<long> charge) => name switch
    {
        "%true" => PreprocessorValue.Of(true),
        "%false" => PreprocessorValue.Of(false),
        "%not" => PreprocessorValue.Of(!a[0].IsTrue),
        "%and" => PreprocessorValue.Of(a.All(v => v.IsTrue)),
        "%nand" => PreprocessorValue.Of(!a.All(v => v.IsTrue)),
        "%or" => PreprocessorValue.Of(a.Any(v => v.IsTrue)),
        "%nor" => PreprocessorValue.Of(!a.Any(v => v.IsTrue)),
        "%xor" => PreprocessorValue.Of(a.Count(v => v.IsTrue) == 1),
        "%nxor" => PreprocessorValue.Of(a.Count(v => v.IsTrue) != 1),
        "%boolval" => PreprocessorValue.Of(ToBoolean(a[0].ToString())),
        "%intval" => PreprocessorValue.Of(ToNumber(a[0].ToString(), 10)
            ?? throw Error($"'{DiagramDetector.Shorten(a[0].ToString())}' is not a whole number", "give a text with digits only, from -2147483648 to 2147483647")),
        "%string" => PreprocessorValue.Of(a[0].ToString()),
        "%dec2hex" => PreprocessorValue.Of(NumberOf(a[0]).ToString("x", CultureInfo.InvariantCulture)),
        "%hex2dec" => PreprocessorValue.Of(ToNumber(a[0].ToString(), 16) ?? 0),
        "%mod" => PreprocessorValue.Of(NumberOf(a[1]) switch
        {
            0 => throw Error("a division by zero", "give a number that is not 0 as the second argument"),

            // The rest of the smallest number by -1 is an error in C#
            -1 => 0,
            var divisor => NumberOf(a[0]) % divisor,
        }),
        "%strlen" => PreprocessorValue.Of(a[0].Length),
        "%substr" => PreprocessorValue.Of(Part(a[0].ToString(), NumberOf(a[1]), a.Count > 2 ? NumberOf(a[2]) : int.MaxValue)),
        "%strpos" => PreprocessorValue.Of(PlaceOf(a[0].ToString(), a[1].ToString(), charge)),

        // Java knows these letters, whose other case is no single letter or that of another language; C# does not
        "%upper" => PreprocessorValue.Of(a[0].ToString().ToUpperInvariant().Replace("\u00df", "SS", StringComparison.Ordinal).Replace('\u0131', 'I')),
        "%lower" => PreprocessorValue.Of(Lower(a[0].ToString(), charge)),
        "%splitstr" => ListOf(Split(a[0].ToString(), a[1].ToString(), charge), charge),
        "%splitstr_regex" => ListOf(new SplitPattern(a[1].ToString(), charge).Split(a[0].ToString()), charge),
        "%chr" => PreprocessorValue.Of(NumberOf(a[0]) is >= 0 and <= 0x10FFFF and var code
            ? code is >= 0xD800 and <= 0xDFFF ? ((char)code).ToString() : char.ConvertFromUtf32(code)
            : throw Error($"{a[0]} is no character", "give a number from 0 to 1114111")),
        "%ord" => PreprocessorValue.Of(a[0].ToString() is not { Length: > 0 } text ? 0 : char.IsSurrogatePair(text, 0) ? char.ConvertToUtf32(text, 0) : text[0]),
        "%newline" or "%n" => PreprocessorValue.Of(LineMarks.Newline.ToString()),
        "%left_align" => PreprocessorValue.Of(LineMarks.NewlineLeft.ToString()),
        "%right_align" => PreprocessorValue.Of(LineMarks.NewlineRight.ToString()),
        "%breakline" => PreprocessorValue.Of(LineMarks.Breakline.ToString()),
        "%backslash" => PreprocessorValue.Of(LineMarks.Backslash.ToString()),
        "%tab" => PreprocessorValue.Of(LineMarks.Tab.ToString()),
        "%dollar" => PreprocessorValue.Of("$"),
        "%percent" => PreprocessorValue.Of("%"),
        "%size" => PreprocessorValue.Of(SizeOf(a[0])),
        "%str2json" => FromText(a[0].ToString(), charge),
        "%get_json_keys" => ListOf([.. KeysOf(name, a[0])], charge),
        "%get_json_type" => PreprocessorValue.Of(KindOf(a[0])),
        "%json_key_exists" => PreprocessorValue.Of(HasKey(a[0], a[1])),
        "%json_add" => Add(name, a),
        "%json_set" => Set(name, a, charge),
        "%json_remove" => Remove(name, a[0], a[1]),
        "%json_merge" => Merge(name, a[0], a[1], charge),
        "%darken" => PreprocessorValue.Of(Lighten(ColorOf(a[0]), -(double)NumberOf(a[1]))),
        "%lighten" => PreprocessorValue.Of(Lighten(ColorOf(a[0]), NumberOf(a[1]))),
        "%is_dark" => PreprocessorValue.Of(IsDark(ColorOf(a[0]))),
        "%is_light" => PreprocessorValue.Of(!IsDark(ColorOf(a[0]))),
        "%reverse_color" => PreprocessorValue.Of(Reverse(ColorOf(a[0]))),
        "%hsl_color" => PreprocessorValue.Of(FromHsl(NumberOf(a[0]), NumberOf(a[1]), NumberOf(a[2]), a.Count > 3 ? NumberOf(a[3]) : 100)),
        "%feature" => PreprocessorValue.Of(a[0].ToString().ToUpperInvariant() is "STYLE" or "THEME"),
        "%version" => PreprocessorValue.Of("1.2026.10"),
        "%getenv" => throw NotSupported(name, " (it reads the environment of the computer)"),
        "%dirpath" or "%filename" or "%filename_no_extension" or "%filedate" => throw NotSupported(name, " (the text of the diagram has no file here)"),
        "%file_exists" or "%load_json" => throw NotSupported(name, " (the library opens no file by itself)"),
        "%date" or "%now" => throw NotSupported(name, " (the drawing would change with the time)"),
        "%random" => throw NotSupported(name, " (the drawing would change by chance)"),
        "%xargs" => throw NotSupported(name, " (it reads the rest of the line of @startuml)"),
        "%reverse_hsluv_color" => throw NotSupported(name, " (it needs the colors of HSLuv; %reverse_color is supported)"),
        "%get_all_theme" or "%get_current_theme" or "%get_all_stdlib" or "%get_stdlib" => throw NotSupported(name, " yet"),
        _ => throw new UnreachableException(name),
    };

    /// <summary>
    ///     Refuses arguments that do not fit a function.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call.</param>
    /// <exception cref="PlantUmlException">Thrown when their number is wrong, or one has a name that is not for another function.</exception>
    public static void CheckArguments(string name, CallArguments arguments, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Named.Count > 0 && name is not ("%call_user_func" or "%invoke_procedure"))
        {
            // PlantUML leaves them out in silence
            throw SvekSyntax.Error($"'{name}' takes no argument with a name", location, "write the values alone, in their order");
        }

        if (Takes(name, arguments.Values.Count))
        {
            return;
        }

        var takes = Counts[name] switch
        {
            (0, 0) => "no argument",
            (1, 1) => "1 argument",
            (var least, Any) => $"at least {least} argument{(least == 1 ? "" : "s")}",
            var (least, most) => $"{least}{(least == most ? "" : $" to {most}")} arguments",
        };
        throw SvekSyntax.Error($"'{name}' takes {takes}, and not {arguments.Values.Count}", location, "write one value for each, with commas between them");
    }

    /// <summary>
    ///     Gets the number of a value, as PlantUML does where a function needs one.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The number; 0 for a text and for a JSON value.</returns>
    private static int NumberOf(PreprocessorValue value) => value.Number ?? 0;

    /// <summary>
    ///     Reads a condition.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Its value.</returns>
    private static bool ToBoolean(string text) => text.ToUpperInvariant() switch
    {
        "TRUE" or "1" => true,
        "FALSE" or "0" => false,
        _ => throw Error($"'{DiagramDetector.Shorten(text)}' is neither true nor false", "give 1, 0, \"true\", or \"false\""),
    };

    /// <summary>
    ///     Reads a whole number as Java does: also with a <c>+</c>, and with the decimal digits of every script.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="radix">10 or 16.</param>
    /// <returns>The number, or null when the text is none or the number has more than 32 bits.</returns>
    private static int? ToNumber(string text, int radix)
    {
        var digits = text.AsSpan(text is ['+' or '-', ..] ? 1 : 0);
        long number = 0;
        foreach (var c in digits)
        {
            var digit = char.IsAsciiLetter(c) ? (c | 0x20) - 'a' + 10 : CharUnicodeInfo.GetDecimalDigitValue(c);
            number = (number * radix) + digit;
            if (digit < 0 || digit >= radix || number > 1L + int.MaxValue)
            {
                return null;
            }
        }

        number = text.StartsWith('-') ? -number : number;
        return digits.Length > 0 && number <= int.MaxValue ? (int)number : null;
    }

    /// <summary>
    ///     Gets a part of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of its first character; behind the end the part is empty.</param>
    /// <param name="length">The number of characters; fewer when the text ends before.</param>
    /// <returns>The part.</returns>
    private static string Part(string text, int start, int length) =>
        start >= text.Length ? string.Empty
        : start < 0 ? throw Error(FormattableString.Invariant($"the start is {start}"), "count from 0, the first character")
        : length < 0 ? throw Error(FormattableString.Invariant($"the length is {length}"), "give 0 or more, or leave it out for the rest of the text")
        : text.Substring(start, Math.Min(length, text.Length - start));

    /// <summary>
    ///     Finds the Greek sigma that ends a word, which has a small letter of its own.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"(?<=\p{L})\u03a3(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex LastSigma();

    /// <summary>
    ///     Writes a text in small letters, as Java does.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The text in small letters.</returns>
    private static string Lower(string text, Action<long> charge)
    {
        charge(text.AsSpan().Count('\u03a3'));
        return LastSigma().Replace(text, "\u03c2").ToLowerInvariant().Replace("\u0130", "i\u0307", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Finds the first place of a text in another one.
    /// </summary>
    /// <param name="text">The text to look in.</param>
    /// <param name="part">The text to look for.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The index, or -1.</returns>
    private static int PlaceOf(string text, string part, Action<long> charge)
    {
        // At each place nearly the whole part can fit, so the work is the product of the lengths
        charge(Math.Max(0L, text.Length - part.Length) * part.Length / 512);
        return text.IndexOf(part, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Cuts a text at each of some characters (Java's <c>StringTokenizer</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="separators">The characters.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The pieces that are not empty.</returns>
    private static List<string> Split(string text, string separators, Action<long> charge)
    {
        charge(separators.Length);
        var cuts = separators.EnumerateRunes().ToHashSet(RandomHash<Rune>.Comparer);
        var pieces = new List<string>();
        var (start, index) = (0, 0);
        foreach (var rune in text.EnumerateRunes())
        {
            if (cuts.Contains(rune))
            {
                if (index > start)
                {
                    pieces.Add(text[start..index]);
                }

                start = index + rune.Utf16SequenceLength;
            }

            index += rune.Utf16SequenceLength;
        }

        if (index > start)
        {
            pieces.Add(text[start..]);
        }

        return pieces;
    }

    /// <summary>
    ///     Makes a JSON list of texts.
    /// </summary>
    /// <param name="texts">The texts.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The value.</returns>
    private static PreprocessorValue ListOf(List<string> texts, Action<long> charge)
    {
        charge(UnitsOfItem * texts.Count);
        return PreprocessorValue.Of(new JsonArray([.. texts.Select(text => new JsonScalar(text, true, default))]));
    }

    /// <summary>
    ///     Creates the refusal of a function that PlantUML answers and this library does not.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="reason">What follows "is not supported".</param>
    /// <returns>The error.</returns>
    private static PlantUmlException NotSupported(string name, string reason) => new(
        PlantUmlDiagnosticCodes.PreprocessorUnsupported,
        $"the built-in function '{name}()' is not supported{reason}",
        default,
        "write the value in the diagram instead of calling the function");

    /// <summary>
    ///     Creates a refusal without a place, which the caller gives it.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException Error(string description, string hint) => SvekSyntax.Error(description, default, hint);
}
