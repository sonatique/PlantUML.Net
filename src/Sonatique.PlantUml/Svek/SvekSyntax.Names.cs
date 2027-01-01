// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <content>
///     The names of declared elements, which may hold more characters than the names at the ends of a link, and the
///     statements that start with the name of an element.
/// </content>
internal static partial class SvekSyntax
{
    /// <summary>
    ///     Gets the end of the name of a declared class or object: it may hold any character but white space, braces,
    ///     quotes, and angle brackets (<c>class Ready?</c>, <c>class a--b</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index the name starts at.</param>
    /// <returns>The index after the name; the start when there is none.</returns>
    public static int DeclaredNameEnd(string text, int start)
    {
        ArgumentNullException.ThrowIfNull(text);
        var end = start;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && !IsQuote(text[end]) && text[end] is not ('{' or '}' or '<' or '>'))
        {
            end++;
        }

        return end;
    }

    /// <summary>
    ///     Takes one pair of quotes, guillemets, parentheses, brackets, or colons away from the name of a declared
    ///     element (PlantUML's <c>cleanId</c>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The name without the pair.</returns>
    public static string CleanName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        static bool IsMark(char c) => IsQuote(c) || c is '\u00AB' or '\u00BB';
        return name.Length > 2 && ((IsMark(name[0]) && IsMark(name[^1])) || (name[0], name[^1]) is ('(', ')') or ('[', ']') or (':', ':'))
            ? name[1..^1]
            : name;
    }

    /// <summary>
    ///     Decides whether a statement that starts with a keyword and may read as a link is the declaration of an element
    ///     whose name holds an arrow (<c>class o.B</c>, <c>class a--b</c>). It is not when no name follows the keyword
    ///     (<c>Circle "1" *-- Point</c>, <c>Node --&gt; B</c>, <c>record : #red</c>), or when something follows the name
    ///     that a declaration does not have (<c>Class o-- B</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsDeclarationOfName(string text)
    {
        var start = FirstWord(text).Length;
        SkipSpaces(text, ref start);
        var end = DeclaredNameEnd(text, start);
        ReadGeneric(text, ref end);
        return end > start && text[start..end] != ":" && MayFollowName(text, end);
    }

    /// <summary>
    ///     Decides whether the text after the name of a declared element may belong to the declaration: nothing, a
    ///     stereotype, a color, an address, a tag, the parents, or a body.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index after the name.</param>
    /// <returns>True when it may.</returns>
    private static bool MayFollowName(string text, int index)
    {
        SkipSpaces(text, ref index);
        var rest = text.AsSpan(index).TrimEnd();
        return rest.Length == 0 || rest[0] is '#' or '[' or '$' || rest.StartsWith("<<")
            || (rest[0] == '{' && (rest.Length == 1 || rest[1..].Trim() is "}"))
            || TryKeyword(text, ref index, "as") || TryKeyword(text, ref index, "extends") || TryKeyword(text, ref index, "implements");
    }

    /// <summary>
    ///     Decides whether a name stands at an index, with nothing after it that a declaration does not have.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the name, or of white space before it.</param>
    /// <returns>True when it does.</returns>
    public static bool IsNameToTheEnd(string text, int index)
    {
        SkipSpaces(text, ref index);
        return TryReadName(text, ref index, out _) && MayFollowName(text, index);
    }

    /// <summary>
    ///     Reads the shown name before <c>as</c>. It may hold quotes: it ends at the first one that <c>as</c> follows
    ///     (<c>"a ""b"" c" as A</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the opening quote; advanced past the closing one.</param>
    /// <param name="shown">Receives the shown name.</param>
    /// <returns>True when there is one.</returns>
    public static bool TryReadShownNameBeforeAs(string text, ref int index, out string shown) =>
        TryReadShownName(text, ref index, out shown, static (text, at) =>
        {
            var word = at;
            SkipSpaces(text, ref word);
            return word > at && TryKeyword(text, ref word, "as") && word < text.Length && char.IsWhiteSpace(text[word]);
        });

    /// <summary>
    ///     Reads the shown name after <c>as</c>. It may hold quotes: it ends at the first one after which the rest of a
    ///     declaration may stand (<c>A as "a ""b"" c" #red</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the opening quote; advanced past the closing one.</param>
    /// <param name="shown">Receives the shown name.</param>
    /// <returns>True when there is one.</returns>
    public static bool TryReadShownNameAfterAs(string text, ref int index, out string shown) =>
        TryReadShownName(text, ref index, out shown, MayFollowName);

    /// <summary>
    ///     Creates the error of a declaration with two names in quotes. PlantUML does not draw it.
    /// </summary>
    /// <param name="keyword">The keyword of the example in the hint.</param>
    /// <param name="location">The location of the second name.</param>
    /// <returns>The exception.</returns>
    public static PlantUmlException TwoNamesInQuotes(string keyword, PlantUmlLocation location) =>
        Error("of two names in quotes the first would be lost", location, $"write the second name without quotes, for example '{keyword} \"Long name\" as L'");

    /// <summary>
    ///     Reads a quoted text that may hold quotes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the opening quote; advanced past the closing one.</param>
    /// <param name="shown">Receives the quoted text.</param>
    /// <param name="closes">Decides whether the quote before an index is the closing one.</param>
    /// <returns>True when there is a quoted text at the index, of at least one character.</returns>
    private static bool TryReadShownName(string text, ref int index, out string shown, Func<string, int, bool> closes)
    {
        ArgumentNullException.ThrowIfNull(text);
        shown = string.Empty;
        if (index >= text.Length || !IsQuote(text[index]))
        {
            return false;
        }

        var close = IndexOfQuote(text, index + 2);
        while (close >= 0 && !closes(text, close + 1))
        {
            close = IndexOfQuote(text, close + 1);
        }

        if (close < 0)
        {
            return false;
        }

        shown = text[(index + 1)..close];
        index = close + 1;
        return true;
    }

    /// <summary>
    ///     Splits the generic parameters from the end of a shown name (<c>"List&lt;T&gt;" as L</c>).
    /// </summary>
    /// <param name="shown">The shown name.</param>
    /// <returns>The name without them, and the parameters, or null when there are none.</returns>
    public static (string Shown, string? Generic) SplitGeneric(string shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (shown.EndsWith('>'))
        {
            for (var open = shown.IndexOf('<', 1); open > 0; open = shown.IndexOf('<', open + 1))
            {
                var end = open;
                if (shown[open + 1] is not ('<' or '>' or '/') && !shown.AsSpan(open).Contains('/') && ReadGeneric(shown, ref end) is { } generic && end == shown.Length)
                {
                    return (shown[..open], generic);
                }
            }
        }

        return (shown, null);
    }

    /// <summary>
    ///     Reads generic parameters (<c>&lt;T&gt;</c>, nested brackets balanced), but not a stereotype.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="i">The index; advanced past the parameters when they are read.</param>
    /// <returns>The parameters, or null.</returns>
    public static string? ReadGeneric(string text, ref int i)
    {
        ArgumentNullException.ThrowIfNull(text);
        var at = i;
        SkipSpaces(text, ref at);
        if (at >= text.Length || text[at] != '<' || (at + 1 < text.Length && text[at + 1] == '<'))
        {
            return null;
        }

        var depth = 0;
        for (var k = at; k < text.Length; k++)
        {
            depth += text[k] switch
            {
                '<' => 1,
                '>' => -1,
                _ => 0,
            };
            if (depth == 0)
            {
                var generic = text[(at + 1)..k].Trim();
                if (generic.Length == 0)
                {
                    return null;
                }

                i = k + 1;
                return generic;
            }
        }

        return null;
    }

    /// <summary>
    ///     Decides whether a statement gives a text to an element inside another one (<c>a.b : text</c>). Such a
    ///     statement also reads as a link with a dotted arrow, but PlantUML does not take it for one.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="spaces">Whether white space stands on both sides of the colon.</param>
    /// <returns>True when it does.</returns>
    public static bool IsTextOfDottedName(string text, bool spaces)
    {
        var end = DottedNameEnd(text, 0);
        var colon = end;
        SkipSpaces(text, ref colon);
        return IsDotted(text.AsSpan(0, end)) && colon < text.Length && text[colon] == ':'
            && (!spaces || (colon > end && colon + 1 < text.Length && char.IsWhiteSpace(text[colon + 1])));
    }

    /// <summary>
    ///     Decides whether a statement declares a circle inside a package (<c>() a.b</c>). It also reads as a link with a
    ///     dotted arrow, but PlantUML does not take it for one.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    public static bool IsDottedCircle(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var start = 2;
        SkipSpaces(text, ref start);
        var end = DottedNameEnd(text, start);
        return text.StartsWith("()", StringComparison.Ordinal) && start > 2 && IsDotted(text.AsSpan(start, end - start)) && MayFollowName(text, end);
    }

    /// <summary>
    ///     Decides whether dots separate the parts of a name.
    /// </summary>
    /// <param name="name">The name: letters, digits, <c>_</c>, and dots.</param>
    /// <returns>True when they do.</returns>
    private static bool IsDotted(ReadOnlySpan<char> name) =>
        name.Contains('.') && name[^1] != '.' && !name.Contains("..", StringComparison.Ordinal);

    /// <summary>
    ///     Reads the stereotypes that a statement gives to an element that is already there (<c>Name &lt;&lt;S&gt;&gt;</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="name">Receives the name.</param>
    /// <param name="stereotypes">Receives the stereotypes.</param>
    /// <returns>True when the statement does so.</returns>
    public static bool TryReadStereotypesOfName(string text, out SvekName name, out IReadOnlyList<string> stereotypes)
    {
        var i = DottedNameEnd(text, 0);
        name = new SvekName(text[..i], SvekNameKind.Plain);
        if (i == 0 && !(text.Length > 0 && IsQuote(text[0]) && TryReadName(text, ref i, out name)))
        {
            stereotypes = [];
            return false;
        }

        stereotypes = Stereotype.ReadNames(text, ref i, trim: false);
        return stereotypes.Count > 0 && i == text.Length;
    }

    /// <summary>
    ///     Gets the end of a name of letters, digits, <c>_</c>, and dots.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="start">The index the name starts at.</param>
    /// <returns>The index after the name; the start when there is none.</returns>
    private static int DottedNameEnd(string text, int start)
    {
        ArgumentNullException.ThrowIfNull(text);
        var end = start;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '_' or '.'))
        {
            end++;
        }

        return end;
    }
}
