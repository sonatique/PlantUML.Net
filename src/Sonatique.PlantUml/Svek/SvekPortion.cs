// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     What a <c>hide</c> or <c>show</c> statement hides or shows of the elements of a graph diagram.
/// </summary>
internal enum SvekPortion
{
    /// <summary>The fields and the methods (<c>members</c>).</summary>
    Members,

    /// <summary>The fields compartment (<c>fields</c>, <c>attributes</c>).</summary>
    Fields,

    /// <summary>The methods compartment (<c>methods</c>).</summary>
    Methods,

    /// <summary>The circled character of the header (<c>circle</c>).</summary>
    Circle,

    /// <summary>The stereotypes of the header (<c>stereotype</c>).</summary>
    Stereotype,
}

/// <summary>
///     A statement that hides or shows a portion of elements (PlantUML's <c>CommandHideShowByVisibility</c> and
///     <c>CommandHideShowByGender</c>).
/// </summary>
/// <param name="Show">True for <c>show</c>.</param>
/// <param name="Gender">The elements: a kind, a name (without its quotes), a stereotype with its brackets, or null for all.</param>
/// <param name="EmptyOnly">Whether only an empty portion is hidden or shown (<c>empty</c>).</param>
/// <param name="Portion">The portion.</param>
internal sealed record SvekPortionStatement(bool Show, string? Gender, bool EmptyOnly, SvekPortion Portion)
{
    /// <summary>
    ///     Gets the visibilities whose members the statement hides or shows (<c>private</c>, ..., in lower case), or null
    ///     when it is about elements.
    /// </summary>
    public IReadOnlyList<string>? Visibilities { get; init; }

    /// <summary>
    ///     Reads a statement:
    ///     <c>hide|show [private|protected|package|public, ...] members|fields|methods</c> or
    ///     <c>hide|show [kind|name|&lt;&lt;stereotype&gt;&gt;] [empty] members|fields|methods|circle|stereotype</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The statement, or null when the text is another one.</returns>
    public static SvekPortionStatement? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var last = text.Length;
        while (last > 0 && !char.IsWhiteSpace(text[last - 1]))
        {
            last--;
        }

        var i = 0;
        var show = SvekSyntax.TryKeyword(text, ref i, "show");
        if ((!show && !SvekSyntax.TryKeyword(text, ref i, "hide")) || i >= last || !char.IsWhiteSpace(text[i]) || PortionOf(text[last..]) is not { } portion)
        {
            return null;
        }

        // Two blanks before 'members' stand around no visibility at all, so PlantUML hides nothing
        var between = text[i..last];
        var words = between.Trim();
        if (portion is SvekPortion.Members or SvekPortion.Fields or SvekPortion.Methods && !(words.Length == 0 && between.Length == 1) && !words.EndsWith(','))
        {
            var visibilities = words.Split((char[])[',', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(v => v.ToLowerInvariant()).ToList();
            if (visibilities.TrueForAll(v => v is "public" or "private" or "protected" or "package"))
            {
                return new SvekPortionStatement(show, null, false, portion) { Visibilities = visibilities };
            }
        }

        // Of several kinds, names, or stereotypes, the last one counts
        string? gender = null;
        var empty = false;
        for (var at = 0; at < words.Length;)
        {
            var start = at;
            if (words[at] == '"')
            {
                at = words.IndexOf('"', at + 1) + 1;
            }
            else if (string.CompareOrdinal(words, at, "<<", 0, 2) == 0)
            {
                at = words.LastIndexOf(">>", StringComparison.Ordinal) + 2;
            }
            else
            {
                while (at < words.Length && (char.IsLetterOrDigit(words[at]) || words[at] is '_' or '.'))
                {
                    at++;
                }
            }

            if (at <= start || (at < words.Length && !char.IsWhiteSpace(words[at])))
            {
                return null;
            }

            var word = words[start..at];
            empty = at == words.Length && word.Equals("empty", StringComparison.OrdinalIgnoreCase);
            if (!empty)
            {
                gender = word.Trim('"');
            }

            SvekSyntax.SkipSpaces(words, ref at);
        }

        return new SvekPortionStatement(show, gender, empty, portion);
    }

    /// <summary>
    ///     Gets the test that says which labels of stereotypes are shown. PlantUML asks this once for all elements of the
    ///     diagram: a statement about a kind or a name changes nothing here.
    /// </summary>
    /// <param name="statements">
    ///     The statements about stereotypes, in order, each with the stereotype it names, or null for all: so also in a
    ///     group, and with <c>empty</c>.
    /// </param>
    /// <returns>
    ///     The test of a label without its brackets. As in PlantUML, the blanks inside them count: <c>&lt;&lt;s&gt;&gt;</c>
    ///     does not find <c>&lt;&lt; s &gt;&gt;</c>. It is safe for concurrent use.
    /// </returns>
    public static Func<string, bool> ShownLabels(IEnumerable<(bool Show, string? Gender)> statements)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var all = true;
        var single = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var (show, gender) in statements)
        {
            if (gender is null)
            {
                all = show;
                single.Clear();
            }
            else
            {
                single[gender] = show;
            }
        }

        return label => single.GetValueOrDefault(Bracketed(label), all);
    }

    /// <summary>
    ///     Puts a label of a stereotype in its brackets.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <returns>The stereotype.</returns>
    public static string Bracketed(string label) => "<<" + label + ">>";

    /// <summary>
    ///     Decides whether a word names a kind of element, not one element.
    /// </summary>
    /// <param name="gender">The word.</param>
    /// <returns>True when it does.</returns>
    public static bool IsKind(string gender)
    {
        ArgumentNullException.ThrowIfNull(gender);
        return gender.ToLowerInvariant() is "class" or "object" or "interface" or "enum" or "abstract" or "annotation" or "protocol"
            or "struct" or "exception" or "metaclass" or "stereotype" or "dataclass" or "record";
    }

    /// <summary>
    ///     Gets the portion that a word names.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The portion, or null.</returns>
    private static SvekPortion? PortionOf(string word) => word.ToLowerInvariant() switch
    {
        "member" or "members" => SvekPortion.Members,
        "field" or "fields" or "attribute" or "attributes" => SvekPortion.Fields,
        "method" or "methods" => SvekPortion.Methods,
        "circle" or "circles" or "circled" => SvekPortion.Circle,
        "stereotype" or "stereotypes" => SvekPortion.Stereotype,
        _ => null,
    };
}
