// Portions derived from PlantUML (MIT); see NOTICES.md
namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     Reads an address in double brackets in the forms of PlantUML's <c>UrlBuilder</c>: <c>[[a]]</c>,
///     <c>[[a label]]</c>, <c>[[a{tip} label]]</c>, <c>[["a b" label]]</c>, <c>[[{tip} label]]</c>, and <c>[[[a]]]</c>
///     after a member of a class.
/// </summary>
internal static class AddressReader
{
    /// <summary>The blanks that PlantUML's patterns read.</summary>
    private const string Blanks = " \t\n\v\f\r\u00A0";

    /// <summary>The quotes that PlantUML's patterns read.</summary>
    private const string Quotes = "\"\u201C\u201D";

    /// <summary>
    ///     Reads an address.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first bracket; advanced past the last one when an address is read.</param>
    /// <param name="address">Receives the address; empty when only a tip is written.</param>
    /// <param name="label">Receives the label as written, or null.</param>
    /// <returns>True when an address starts at the index.</returns>
    public static bool TryRead(string text, ref int index, out string address, out string? label)
    {
        ArgumentNullException.ThrowIfNull(text);
        (address, label) = (string.Empty, null);
        var isMember = string.CompareOrdinal(text, index, "[[[", 0, 3) == 0;
        var at = isMember ? index + 1 : index;
        if (string.CompareOrdinal(text, at, "[[", 0, 2) != 0)
        {
            return false;
        }

        at = SkipBlanks(text, at + 2);
        if (!TryReadInside(text, ref at, ref address, out label) || (isMember && (at == text.Length || text[at] != ']')))
        {
            return false;
        }

        index = isMember ? at + 1 : at;
        return true;
    }

    /// <summary>
    ///     Reads what follows the opening brackets, with the closing ones.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The index after the brackets and the blanks; advanced past the closing brackets.</param>
    /// <param name="address">Receives the address.</param>
    /// <param name="label">Receives the label, or null.</param>
    /// <returns>True when this is an address.</returns>
    private static bool TryReadInside(string text, ref int at, ref string address, out string? label)
    {
        label = null;
        var start = at;
        if (start < text.Length && Quotes.Contains(text[start]) && text.AsSpan(start + 1).IndexOfAny(Quotes) is var length and > 0)
        {
            address = text.Substring(start + 1, length);
            at = start + length + 2;
            var tip = SkipBlanks(text, at);
            at = TipEnd(text, tip) is var tipEnd and > 0 ? tipEnd : at;
            return TryReadEnd(text, ref at, true, out label);
        }

        for (var isFirst = true; ; isFirst = false, at++)
        {
            var run = text.AsSpan(at).IndexOfAny(Blanks + Quotes + "[]{");
            at = run < 0 ? text.Length : at + run;
            var tip = SkipBlanks(text, at);

            // A tip with braces or brackets in it ends at the first }]]. PlantUML goes on to the last one in the line,
            // and loses the text between two addresses.
            if (isFirst && tip < text.Length && text[tip] == '{' && text.IndexOf("]]", tip, StringComparison.Ordinal) is var close and > 0 &&
                text.AsSpan(0, close).TrimEnd(Blanks)[^1] == '}')
            {
                address = text[start..at];
                at = close + 2;
                return true;
            }

            if (TipEnd(text, tip) is var after and > 0 && TryReadEnd(text, ref after, at > start, out label))
            {
                address = text[start..at];
                at = after;
                return true;
            }

            // Any other brace is a part of the address
            if (at == text.Length || text[at] != '{')
            {
                address = text[start..at];
                return at > start && TryReadEnd(text, ref at, true, out label);
            }
        }
    }

    /// <summary>
    ///     Reads an optional label and the closing brackets.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The index after the address or its tip; advanced past the closing brackets.</param>
    /// <param name="needsBlank">Whether exactly one blank stands before the label; any number of them does otherwise.</param>
    /// <param name="label">Receives the label, or null.</param>
    /// <returns>True when the brackets close there.</returns>
    private static bool TryReadEnd(string text, ref int at, bool needsBlank, out string? label)
    {
        label = null;
        var start = SkipBlanks(text, at);
        if (start < text.Length && !"{}[]".Contains(text[start]) && (!needsBlank || start == at + 1))
        {
            var length = text.AsSpan(start).IndexOfAny('[', ']');
            label = length < 0 ? null : text.Substring(start, length);
            start = length < 0 ? text.Length : start + length;
        }

        if (string.CompareOrdinal(text, start, "]]", 0, 2) != 0)
        {
            return false;
        }

        at = start + 2;
        return true;
    }

    /// <summary>
    ///     Finds the end of a tip in braces without braces in it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The index of the opening brace.</param>
    /// <returns>The index after the closing brace, or -1 when no such tip starts there.</returns>
    private static int TipEnd(string text, int at)
    {
        if (at == text.Length || text[at] != '{')
        {
            return -1;
        }

        var length = text.AsSpan(at + 1).IndexOfAny('{', '}');
        return length >= 0 && text[at + 1 + length] == '}' ? at + length + 2 : -1;
    }

    private static int SkipBlanks(string text, int at)
    {
        while (at < text.Length && Blanks.Contains(text[at]))
        {
            at++;
        }

        return at;
    }
}
