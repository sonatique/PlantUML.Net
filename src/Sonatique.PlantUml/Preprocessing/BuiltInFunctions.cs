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

    /// <summary>The characters of the arguments and of the result for one unit of work.</summary>
    private const int CharactersOfUnit = 4;

    /// <summary>The units for an item of a new list.</summary>
    private const long UnitsOfItem = 6;

    /// <summary>The largest size of a regular expression: its length, times all its counts <c>{n}</c>.</summary>
    private const int LargestRegex = 1_000;

    /// <summary>
    ///     The largest size of a regular expression that keeps all its states, of which there are at most as many as sets of
    ///     its characters. A larger one can get too many, and then works each of them out again and again.
    /// </summary>
    private const int LargestQuickRegex = 13;

    /// <summary>The units for making a regular expression ready: about 200 microseconds.</summary>
    private const long UnitsOfRegex = 7_000;

    /// <summary>The units for a character that a match of a regular expression takes: about 5 microseconds.</summary>
    private const long UnitsOfMatched = 200;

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
        ["%xargs"] = (1, 1),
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
    ///     Calls a function. Those that need the variables, functions, and lines of the text, such as <c>%eval</c> and
    ///     <c>%variable_exists</c>, are not answered here.
    /// </summary>
    /// <param name="name">The name, for which <see cref="IsKnown"/> is true.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="location">The place of the call, which every refusal gets.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="PlantUmlException">Thrown when the arguments do not fit, or the function is not supported.</exception>
    public static PreprocessorValue Call(string name, CallArguments arguments, PlantUmlLocation location, Action<long> charge)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(charge);
        try
        {
            CheckArguments(name, arguments);

            // These four look at no more than a length, so a loop over a long text stays cheap
            var isShort = name is "%size" or "%strlen" or "%get_json_type" or "%substr";
            charge(1 + (isShort ? 0 : arguments.Values.Sum(value => (long)value.Length) / CharactersOfUnit));
            var result = Call(name, arguments.Values, charge);
            charge(result.Length / CharactersOfUnit);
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
        "%strpos" => PreprocessorValue.Of(a[0].ToString().IndexOf(a[1].ToString(), StringComparison.Ordinal)),

        // Java knows these letters, whose other case is no single letter or that of another language; C# does not
        "%upper" => PreprocessorValue.Of(a[0].ToString().ToUpperInvariant().Replace("\u00df", "SS", StringComparison.Ordinal).Replace('\u0131', 'I')),
        "%lower" => PreprocessorValue.Of(LastSigma().Replace(a[0].ToString(), "\u03c2").ToLowerInvariant().Replace("\u0130", "i\u0307", StringComparison.Ordinal)),
        "%splitstr" => ListOf(Split(a[0].ToString(), a[1].ToString()), charge),
        "%splitstr_regex" => ListOf(SplitByRegex(a[0].ToString(), a[1].ToString(), charge), charge),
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
        "%file_exists" or "%load_json" => throw NotSupported(name, " (the library reads no files)"),
        "%date" or "%now" => throw NotSupported(name, " (the drawing would change with the time)"),
        "%random" => throw NotSupported(name, " (the drawing would change by chance)"),
        "%xargs" or "%reverse_hsluv_color" => throw NotSupported(name, string.Empty),
        "%get_all_theme" or "%get_current_theme" or "%get_all_stdlib" or "%get_stdlib" => throw NotSupported(name, " yet"),
        _ => throw new UnreachableException(name),
    };

    /// <summary>
    ///     Refuses arguments that do not fit a function.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <exception cref="PlantUmlException">Thrown, without a place, when their number is wrong, or one has a name.</exception>
    private static void CheckArguments(string name, CallArguments arguments)
    {
        if (arguments.Named.Count > 0)
        {
            // PlantUML leaves them out in silence
            throw Error($"'{name}' takes no argument with a name", "write the values alone, in their order");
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
        throw Error($"'{name}' takes {takes}, and not {arguments.Values.Count}", "write one value for each, with commas between them");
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
            var digit = char.IsAsciiHexDigit(c) ? Convert.ToInt32(c.ToString(), 16) : CharUnicodeInfo.GetDecimalDigitValue(c);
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
    ///     Finds how often a part of a regular expression repeats at most, or at least when it has no end.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\G\{(?:(?<count>[0-9]+),?|[0-9]+,(?<count>[0-9]+))\}", RegexOptions.CultureInvariant)]
    private static partial Regex Repetition();

    /// <summary>
    ///     Cuts a text at each of some characters (Java's <c>StringTokenizer</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="separators">The characters.</param>
    /// <returns>The pieces that are not empty.</returns>
    private static List<string> Split(string text, string separators)
    {
        var cuts = separators.EnumerateRunes().ToHashSet();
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
    ///     Cuts a text at each match of a regular expression (Java's <c>String.split</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="pattern">The regular expression, in the syntax of Java.</param>
    /// <param name="charge">Charges work to the budget of the call.</param>
    /// <returns>The pieces, without the empty ones at the end.</returns>
    private static List<string> SplitByRegex(string text, string pattern, Action<long> charge)
    {
        Regex regex;
        Dictionary<Rune, Rune> standIns;
        long size;
        bool isEndless;
        try
        {
            standIns = StandIns(text, pattern);
            (var translated, size, isEndless) = ToDotNet(Swap(pattern, standIns));
            charge(UnitsOfRegex + UnitsOfSearch(text.Length, size));
            regex = new Regex(translated, RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            throw Error(
                $"the regular expression '{DiagramDetector.Shorten(pattern)}' is wrong, too large, or not supported",
                "write it with [ ], ( ), |, ., *, +, ?, { }, and \\d, \\s, \\w; look-around and back references are not supported");
        }

        text = Swap(text, standIns);
        var pieces = new List<string>();
        var start = 0;
        foreach (var match in regex.EnumerateMatches(text))
        {
            var end = match.Index + match.Length;

            // With a loop without an end, a match may need a look at the whole rest of the text, however short it is
            var rest = isEndless ? text.Length - end : 0;
            charge(size + (UnitsOfMatched * match.Length) + (size > LargestQuickRegex ? UnitsOfSearch(rest, size) : rest / CharactersOfUnit));

            // An empty match at the start cuts nothing
            if (end > 0)
            {
                pieces.Add(text[start..match.Index]);
                start = end;
            }
        }

        // The empty pieces at the end are left out, but not the only one
        pieces.Add(text[start..]);
        while (start > 0 && pieces.Count > 0 && pieces[^1].Length == 0)
        {
            pieces.RemoveAt(pieces.Count - 1);
        }

        var originals = standIns.ToDictionary(pair => pair.Value, pair => pair.Key);
        return pieces.ConvertAll(piece => Swap(piece, originals));
    }

    /// <summary>
    ///     Chooses an unused character of the private area for each character beyond U+FFFF, such as an emoji: a regular
    ///     expression of .NET takes such a character for two.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="pattern">The regular expression.</param>
    /// <returns>The characters in place of others, in the same order, so that a range keeps its meaning.</returns>
    /// <exception cref="NotSupportedException">Thrown when there are too many, or the pattern asks for their kind (<c>\p{So}</c>).</exception>
    private static Dictionary<Rune, Rune> StandIns(string text, string pattern)
    {
        var all = text + pattern;
        var pairs = all.EnumerateRunes().Where(rune => !rune.IsBmp).Distinct().Order().ToList();
        if (pairs.Count == 0)
        {
            return [];
        }

        var used = all.ToHashSet();
        var free = Enumerable.Range(0xE000, 0x1900).Where(c => !used.Contains((char)c)).Select(c => new Rune(c)).ToList();
        return pairs.Count > free.Count || pattern.Contains(@"\p", StringComparison.OrdinalIgnoreCase)
            ? throw new NotSupportedException()
            : pairs.Zip(free).ToDictionary(pair => pair.First, pair => pair.Second);
    }

    /// <summary>
    ///     Puts characters in the place of others.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="others">The characters with those that take their place.</param>
    /// <returns>The new text.</returns>
    private static string Swap(string text, Dictionary<Rune, Rune> others)
    {
        if (others.Count == 0)
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            result.Append(others.GetValueOrDefault(rune, rune).ToString());
        }

        return result.ToString();
    }

    /// <summary>
    ///     Writes a regular expression of Java as one of .NET. What .NET would read in another way is refused; what it
    ///     does not know, its own reader refuses.
    /// </summary>
    /// <param name="pattern">The regular expression.</param>
    /// <returns>The regular expression for .NET, its size, and whether it has a loop without an end.</returns>
    /// <exception cref="NotSupportedException">Thrown for a form that .NET reads in another way, and for a pattern that needs much memory.</exception>
    private static (string Pattern, long Size, bool IsEndless) ToDotNet(string pattern)
    {
        var result = new StringBuilder();
        var (inClass, isEndless) = (false, false);
        long size = pattern.Length;
        for (var i = 0; i < pattern.Length; i++)
        {
            var rest = pattern.AsSpan(i);

            // In Java the short forms know ASCII only, and '.' knows more line ends
            var ranges = rest switch
            {
                ['\\', 'd', ..] => "0-9",
                ['\\', 'D', ..] => @"\0-/:-\uffff",
                ['\\', 's', ..] => @"\t-\r ",
                ['\\', 'S', ..] => @"\0-\x08\x0e-\x1f!-\uffff",
                ['\\', 'w', ..] => "0-9A-Z_a-z",
                ['\\', 'W', ..] => @"\0-/:-@\[-^`{-\uffff",
                ['.', ..] when !inClass => @"^\n\r\u0085\u2028\u2029",
                _ => null,
            };
            if (ranges is not null)
            {
                result.Append(inClass ? ranges : $"[{ranges}]");
                i += rest[0] == '\\' ? 1 : 0;
                continue;
            }

            var isOther = rest switch
            {
                ['\\', 'v' or (>= '1' and <= '9'), ..] or ['\\', 'p' or 'P', '{', 'I', ..] => true,

                // Without the difference of upper and lower case, a kind of letters is another set here
                ['\\', 'p' or 'P', ..] => pattern.Contains("(?i", StringComparison.Ordinal),
                ['[', ..] or ['&', '&', ..] => inClass,
                ['(', '?', ':' or '<', ..] or ['(', '?', 'i', ':' or ')', ..] => false,
                ['(', '?', ..] => !inClass,
                _ => false,
            };
            isEndless |= !inClass && rest[0] is '*' or '+';
            if (!inClass && rest[0] == '{')
            {
                var count = Repetition().Match(pattern, i);
                isEndless |= count.Value.EndsWith(",}", StringComparison.Ordinal);
                isOther = !int.TryParse(count.Groups["count"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number);
                size *= Math.Max(1, number);
            }

            if (isOther || size > LargestRegex)
            {
                throw new NotSupportedException();
            }

            inClass = rest[0] == '[' || (inClass && rest[0] != ']');

            // A ']' that comes first in a class is a character of it
            var length = rest switch
            {
                ['\\', 'p' or 'P', '{', ..] => Math.Max(rest.IndexOf('}') + 1, 2),
                ['\\', _, ..] or ['[', ']', ..] => 2,
                ['[', '^', ']', ..] => 3,
                _ => 1,
            };
            result.Append(rest[..length]);
            i += length - 1;
        }

        return (result.ToString(), size, isEndless);
    }

    /// <summary>
    ///     Gets the work for looking for a regular expression in a text. The states that the text leads to are worked out on
    ///     the way, and each needs time for all its parts.
    /// </summary>
    /// <param name="length">The length of the text.</param>
    /// <param name="size">The size of the regular expression.</param>
    /// <returns>The units.</returns>
    private static long UnitsOfSearch(long length, long size) => length * size * size / 24;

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
    ///     Creates a refusal that <see cref="Call(string, CallArguments, PlantUmlLocation, Action{long})"/> gives its place.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException Error(string description, string hint) => SvekSyntax.Error(description, default, hint);
}
