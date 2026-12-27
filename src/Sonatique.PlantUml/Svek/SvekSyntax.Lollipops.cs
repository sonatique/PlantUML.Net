// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     A statement that puts a small circle on a short line at an element: <c>A -() foo</c>, <c>foo ()- A</c>, or with a
///     half circle <c>A -(( foo</c>, <c>foo ))- A</c>.
/// </summary>
/// <param name="Element">The name of the element, which exists already.</param>
/// <param name="Circle">The text of the circle, as written.</param>
/// <param name="CircleFirst">Whether the circle is the first end.</param>
/// <param name="IsHalf">Whether it is a half circle.</param>
/// <param name="Length">The number of characters of the line.</param>
internal sealed record SvekLollipopStatement(string Element, string Circle, bool CircleFirst, bool IsHalf, int Length)
{
    /// <summary>Gets the label at the first end, or null.</summary>
    public string? TailLabel { get; init; }

    /// <summary>Gets the label at the second end, or null.</summary>
    public string? HeadLabel { get; init; }

    /// <summary>Gets the label of the line, or null.</summary>
    public string? Label { get; init; }

    /// <summary>Gets the weight written before the first end (<c>@2</c>), or null.</summary>
    public double? Weight { get; init; }

    /// <summary>Gets the index of the first stereotype after an end, or null.</summary>
    public int? StereotypeAt { get; init; }
}

/// <content>
///     The grammar of the small circles at an element, and of the constraints between two links.
/// </content>
internal static partial class SvekSyntax
{
    /// <summary>An end: a keyword, a name (<c>CommandLinkClass.getClassIdentifier</c>), and stereotypes.</summary>
    private const string LollipopEnd =
        @"(?:(?:interface|enum|annotation|abstract\s+class|abstract|class|entity|protocol|struct|exception|metaclass|stereotype|dataclass|record)\s+)?"
        + @"(?<name#>(?:[^\p{L}\p{N}\s_$#\\:{}<>""\u201C\u201D]|\\\\|::)?[\p{L}\p{N}_$]+(?:(?:[^\p{L}\p{N}\s_$#\\:{}<>""\u201C\u201D]|\\\\|::)[\p{L}\p{N}_$]+)*|[""\u201C\u201D][^""\u201C\u201D]+[""\u201C\u201D])"
        + @"\s*(?<stereotype#><<.*>>)?";

    /// <summary>
    ///     The statement (<c>CommandLinkLollipop.getRegexConcat</c>). It is matched without backtracking, as a long line has
    ///     many ways to be split into names. It takes a tenth of a second to build, so only a circle on a line builds it.
    /// </summary>
    private static readonly Lazy<Regex> Lollipop = new(() => new Regex(
        @"\A(?:@(?<weight>[0-9.]+)\s+)?" + LollipopEnd.Replace("#>", "1>", StringComparison.Ordinal) + @"\s*(?:[""\u201C\u201D](?<label1>[^""\u201C\u201D]+)[""\u201C\u201D])?\s*"
        + @"(?:(?<before>[()]\))(?<line>[-=.]+)|(?<line>[-=.]+)(?<after>\([()]))"
        + @"\s*(?:[""\u201C\u201D](?<label2>[^""\u201C\u201D]+)[""\u201C\u201D])?\s*" + LollipopEnd.Replace("#>", "2>", StringComparison.Ordinal) + @"\s*(?::\s*(?<label>.+))?\z",
        RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));

    /// <summary>A text between the two links before it (<c>CommandConstraintOnLinks</c>).</summary>
    [GeneratedRegex(@"\Aconstraint\s*on\s+links\s*(?:(?<color>#[^\s:]+)\s*)?:(?<text>.*)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Constraint();

    /// <summary>
    ///     Reads a statement that puts a text between the two links before it: <c>constraint on links : xor</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="constraint">Receives the text.</param>
    /// <param name="colorAt">Receives the index of the color, or null.</param>
    /// <returns>True when it is one.</returns>
    public static bool TryReadConstraint(string text, out string constraint, out int? colorAt)
    {
        var match = Constraint().Match(text);
        constraint = match.Groups["text"].Value.Trim();
        colorAt = match.Groups["color"] is { Success: true } color ? color.Index : null;
        return match.Success;
    }

    /// <summary>
    ///     Reads a statement that puts a small circle at an element. A link between two elements is none, also when the name
    ///     of the second starts with a parenthesis (<c>A -()foo</c>).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="lollipop">Receives the statement.</param>
    /// <returns>True when it is one.</returns>
    public static bool TryReadLollipop(SourceStatement statement, out SvekLollipopStatement lollipop)
    {
        ArgumentNullException.ThrowIfNull(statement);
        lollipop = null!;
        var text = statement.Text;
        if (!HasCircleOnLine(text))
        {
            return false;
        }

        // PlantUML reads 'A -()foo' as a link to the class ')foo'
        var match = Lollipop.Value.Match(text);
        if (!match.Success || (match.Groups["after"] is { Success: true } after && match.Groups["name2"] is var name && name.Index == after.Index + 2 && !IsQuote(name.Value[0])))
        {
            return false;
        }

        string? Part(string name) => match.Groups[name] is { Success: true } group ? group.Value : null;
        var circleFirst = match.Groups["before"].Success;
        var sign = circleFirst ? match.Groups["before"].ValueSpan : match.Groups["after"].ValueSpan;
        var (first, second) = (match.Groups["name1"].Value, match.Groups["name2"].Value);
        var (label1, label2) = (Part("label1"), Part("label2"));
        var (label, _, tail, head) = SplitLabel(Part("label") ?? string.Empty, label1 is null && label2 is null, hasMark: false);

        var stereotype = match.Groups["stereotype1"].Success ? match.Groups["stereotype1"] : match.Groups["stereotype2"];
        lollipop = new SvekLollipopStatement(Unquote(circleFirst ? second : first), circleFirst ? first : second, circleFirst, sign[0] == sign[1], match.Groups["line"].Length)
        {
            TailLabel = label1 ?? tail,
            HeadLabel = label2 ?? head,
            Label = label,
            Weight = double.TryParse(Part("weight"), NumberStyles.Float, CultureInfo.InvariantCulture, out var weight) && weight > 0 ? weight : null,
            StereotypeAt = stereotype.Success ? stereotype.Index : null,
        };
        return true;
    }

    /// <summary>
    ///     Decides whether a text has a circle or a half circle next to a line: <c>()</c> or <c>))</c> before it, <c>()</c>
    ///     or <c>((</c> after it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when it has one.</returns>
    private static bool HasCircleOnLine(ReadOnlySpan<char> text)
    {
        for (var i = 0; i + 2 < text.Length; i++)
        {
            if ((text[i] is '(' or ')' && text[i + 1] == ')' && IsBodyChar(text[i + 2], description: false))
                || (IsBodyChar(text[i], description: false) && text[i + 1] == '(' && text[i + 2] is '(' or ')'))
            {
                return true;
            }
        }

        return false;
    }
}
