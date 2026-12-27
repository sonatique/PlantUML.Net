// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The kind of a name written in a statement of a graph diagram.
/// </summary>
internal enum SvekNameKind
{
    /// <summary>An identifier (<c>Foo</c>, <c>geo.Square</c>, <c>a::b</c>).</summary>
    Plain,

    /// <summary>A quoted name (<c>"Long name"</c>).</summary>
    Quoted,

    /// <summary>A name in parentheses (<c>(Login)</c>, a use case).</summary>
    Parenthesized,

    /// <summary>A name in brackets (<c>[Web]</c>, a component).</summary>
    Bracketed,

    /// <summary>A name between colons (<c>:User:</c>, an actor).</summary>
    Colon,

    /// <summary>The start or end pseudo-state <c>[*]</c>.</summary>
    Star,

    /// <summary>The shallow history pseudo-state <c>[H]</c> or <c>X[H]</c> (the text is the owner, empty for none).</summary>
    History,

    /// <summary>The deep history pseudo-state <c>[H*]</c> or <c>X[H*]</c> (the text is the owner, empty for none).</summary>
    DeepHistory,

    /// <summary>A name after an empty pair of parentheses (<c>() HTTP</c>, <c>() "Long name"</c>), an interface.</summary>
    Interface,

    /// <summary>A name between equals signs (<c>==Sync==</c>), a bar of a state diagram; only the end of a link has it.</summary>
    Bar,
}

/// <summary>
///     A name written in a statement: its text without the quotes or brackets, and how it was written.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Kind">How it was written.</param>
internal readonly record struct SvekName(string Text, SvekNameKind Kind)
{
    /// <summary>
    ///     Gets a value indicating whether a name in parentheses or colons is followed by a slash (<c>(Pay)/</c>,
    ///     <c>:Clerk:/</c>), PlantUML's business use case and business actor.
    /// </summary>
    public bool Business { get; init; }
}

/// <summary>
///     A candidate name at an index of a statement: where its text lies, how it is written, and the index after it.
///     The name is only cut from the statement when <see cref="Name"/> is read.
/// </summary>
/// <param name="Source">The statement text.</param>
/// <param name="TextStart">The index of the name's text (without quotes or brackets).</param>
/// <param name="TextEnd">The exclusive end of the name's text.</param>
/// <param name="Kind">How the name is written.</param>
/// <param name="Business">Whether it is the business form (<c>(Pay)/</c>, <c>:Clerk:/</c>).</param>
/// <param name="End">The index after the name as written.</param>
internal readonly record struct SvekNameCandidate(string Source, int TextStart, int TextEnd, SvekNameKind Kind, bool Business, int End)
{
    /// <summary>
    ///     Gets the name.
    /// </summary>
    public SvekName Name => new(Source[TextStart..TextEnd], Kind) { Business = Business };
}

/// <summary>
///     A <c>hide</c> or <c>show</c> statement: whether it shows, and what it names, in lower case with single spaces.
/// </summary>
/// <param name="Show">True for <c>show</c>, false for <c>hide</c>.</param>
/// <param name="What">What the statement names (for example <c>empty members</c> or <c>circle</c>).</param>
/// <param name="Location">The location of the statement.</param>
internal sealed record SvekHideShow(bool Show, string What, PlantUmlLocation Location);

/// <summary>
///     The statement readers that every diagram PlantUML lays out with Graphviz shares: names, aliases, stereotypes,
///     colors, the direction, <c>hide</c> and <c>show</c>, the layout skin parameters, the link arrow grammar
///     (<c>SvekSyntax.Links.cs</c>), and the notes (<c>SvekSyntax.Notes.cs</c>).
/// </summary>
/// <remarks>
///     <para>
///         The readers are hand-written scanners over the preprocessed statements (no regular expressions on the
///         input), linear in the length of a statement except for the bounded backtracking of the link grammar. They
///         follow the statements of PlantUML's class and description diagrams (<c>CommandLinkClass</c>,
///         <c>CommandLinkElement</c>, <c>CommandCreateClass</c>, the note commands, and the common commands). A reader
///         that does not recognize a statement returns false and leaves the index unchanged; a statement it recognizes
///         but cannot read (a malformed color, an unclosed block) is refused with a located
///         <see cref="PlantUmlException"/> whose code is <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>.
///     </para>
///     <para>
///         The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class SvekSyntax
{
    /// <summary>The hint of a statement that is not drawn.</summary>
    public const string UnsupportedHint = "remove the statement, or render the diagram with PlantUML itself";

    /// <summary>
    ///     Decides whether a character is part of the letters of an identifier (a letter, a digit, <c>_</c>, or
    ///     <c>$</c>).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True when it is.</returns>
    public static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '$';

    /// <summary>
    ///     Decides whether a character can join two parts of a qualified identifier (PlantUML's separator: any
    ///     character that is not a letter, a digit, white space, a quote, or one of <c>_ $ # : { } &lt; &gt;</c>).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True when it is.</returns>
    public static bool IsSeparatorChar(char c) =>
        !IsIdentifierChar(c) && !char.IsWhiteSpace(c) && !IsQuote(c) && c is not ('#' or ':' or '{' or '}' or '<' or '>');

    /// <summary>
    ///     Decides whether a character is a quote (the straight double quote and the curly double quotes). A guillemet
    ///     is not one: a quoted name may hold it.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True when it is.</returns>
    public static bool IsQuote(char c) => c is '"' or '\u201C' or '\u201D';

    /// <summary>
    ///     Gets the ends of the identifiers that start at an index, longest first: the identifier grammar
    ///     <c>sep? letters (sep letters)*</c>, where the separator is one character of <see cref="IsSeparatorChar"/>
    ///     or <c>::</c>, so <c>a.b-c</c> yields the ends after <c>c</c>, <c>b</c>, and <c>a</c>.
    /// </summary>
    /// <remarks>
    ///     The link reader tries the ends in this order, as the regular expression of PlantUML backtracks from its
    ///     greedy match.
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <param name="start">The index.</param>
    /// <returns>The exclusive ends, longest first; empty when no identifier starts at the index.</returns>
    public static IReadOnlyList<int> IdentifierEnds(string text, int start)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. IdentifierEndsLongestFirst(text, start, int.MaxValue)];
    }

    /// <summary>
    ///     Enumerates the ends of <see cref="IdentifierEnds"/> without a list: one forward pass finds the longest end,
    ///     and the shorter ends are found by walking back over the runs, so a caller that stops early pays nothing more.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index.</param>
    /// <param name="maxParts">The most parts; an identifier of more parts yields no end.</param>
    /// <returns>The exclusive ends, longest first.</returns>
    private static IEnumerable<int> IdentifierEndsLongestFirst(string text, int start, int maxParts)
    {
        // An optional leading separator, then runs of letters joined by separators
        var chainStart = start + SeparatorLength(text, start);
        var i = chainStart;
        var last = -1;
        var parts = 0;
        while (true)
        {
            var runStart = i;
            while (i < text.Length && IsIdentifierChar(text[i]))
            {
                i++;
            }

            if (i == runStart)
            {
                break;
            }

            if (++parts > maxParts)
            {
                yield break;
            }

            last = i;
            var separator = SeparatorLength(text, i);
            if (separator == 0 || i + separator >= text.Length || !IsIdentifierChar(text[i + separator]))
            {
                break;
            }

            i += separator;
        }

        // Walk back: each run is preceded by a one-character separator or by "::" (a lone colon never separates)
        var end = last;
        while (end > chainStart)
        {
            yield return end;
            var runStart = end;
            while (runStart > chainStart && IsIdentifierChar(text[runStart - 1]))
            {
                runStart--;
            }

            if (runStart == chainStart)
            {
                yield break;
            }

            end = runStart - (text[runStart - 1] == ':' ? 2 : 1);
        }
    }

    /// <summary>
    ///     Reads a name at an index: a quoted name, a name in parentheses, brackets, or colons (with the slash of a
    ///     business form), an interface <c>() name</c>, a pseudo-state (<c>[*]</c>, <c>[H]</c>, <c>[H*]</c>,
    ///     <c>X[H]</c>, <c>X[H*]</c>), or the longest identifier.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the name when one is read.</param>
    /// <param name="name">Receives the name.</param>
    /// <returns>True when a name is read.</returns>
    public static bool TryReadName(string text, ref int index, out SvekName name)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var candidates = NameEnds(text, index).GetEnumerator();
        if (!candidates.MoveNext())
        {
            name = default;
            return false;
        }

        (name, index) = (candidates.Current.Name, candidates.Current.End);
        return true;
    }

    /// <summary>
    ///     Gets the names that start at an index with their ends, longest first (the candidates of a link end).
    /// </summary>
    /// <remarks>
    ///     The candidates are produced lazily and a candidate's name text is only cut from the statement when its
    ///     <see cref="SvekNameCandidate.Name"/> is read, so the link reader's backtracking over a long qualified
    ///     identifier costs no copies of it.
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <param name="start">The index.</param>
    /// <returns>The candidates; empty when no name starts at the index.</returns>
    public static IEnumerable<SvekNameCandidate> NameEnds(string text, int start)
    {
        ArgumentNullException.ThrowIfNull(text);
        return NameEndsCore(text, start, int.MaxValue, description: false);
    }

    /// <summary>
    ///     Produces the candidates of <see cref="NameEnds"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index.</param>
    /// <param name="maxParts">The most parts of an identifier; one of more parts yields no candidate.</param>
    /// <param name="description">Whether the name is an end of a link of a description diagram (<see cref="DescriptionNameEnds"/>).</param>
    /// <returns>The candidates.</returns>
    private static IEnumerable<SvekNameCandidate> NameEndsCore(string text, int start, int maxParts, bool description)
    {
        if (start >= text.Length)
        {
            yield break;
        }

        var c = text[start];
        if (IsQuote(c))
        {
            var close = IndexOfQuote(text, start + 1);
            if (close > start + 1)
            {
                yield return new SvekNameCandidate(text, start + 1, close, SvekNameKind.Quoted, false, close + 1);
            }

            yield break;
        }

        if (c == '[')
        {
            var close = text.IndexOf(']', start + 1);
            if (close < 0 || close == start + 1)
            {
                yield break;
            }

            var inner = text.AsSpan((start + 1)..close);
            var kind = inner switch
            {
                "*" => SvekNameKind.Star,
                "H" or "h" => SvekNameKind.History,
                "H*" or "h*" => SvekNameKind.DeepHistory,
                _ => SvekNameKind.Bracketed,
            };
            yield return kind == SvekNameKind.Bracketed
                ? new SvekNameCandidate(text, start + 1, close, kind, false, close + 1)
                : new SvekNameCandidate(text, start, start, kind, false, close + 1);
            yield break;
        }

        if (c == '(' && start + 1 < text.Length && text[start + 1] == ')')
        {
            foreach (var candidate in InterfaceNameEnds(text, start + 2, maxParts, description))
            {
                yield return candidate;
            }

            yield break;
        }

        if (c is '(' or ':')
        {
            var (closer, kind) = c == '(' ? (')', SvekNameKind.Parenthesized) : (':', SvekNameKind.Colon);
            var close = text.IndexOf(closer, start + 1);
            if (close <= start + 1)
            {
                yield break;
            }

            // A slash right after the closer marks the business form (PlantUML's "(x)/" and ":x:/")
            if (close + 1 < text.Length && text[close + 1] == '/' && (close + 2 >= text.Length || text[close + 2] != '/'))
            {
                yield return new SvekNameCandidate(text, start + 1, close, kind, true, close + 2);
            }

            yield return new SvekNameCandidate(text, start + 1, close, kind, false, close + 1);
            yield break;
        }

        // Identifiers, each possibly followed by a history mark
        foreach (var end in description ? DescriptionNameEnds(text, start, maxParts) : IdentifierEndsLongestFirst(text, start, maxParts))
        {
            if (string.Compare(text, end, "[H*]", 0, 4, StringComparison.OrdinalIgnoreCase) == 0)
            {
                yield return new SvekNameCandidate(text, start, end, SvekNameKind.DeepHistory, false, end + 4);
            }
            else if (string.Compare(text, end, "[H]", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
            {
                yield return new SvekNameCandidate(text, start, end, SvekNameKind.History, false, end + 3);
            }

            yield return new SvekNameCandidate(text, start, end, SvekNameKind.Plain, false, end);
        }
    }

    /// <summary>
    ///     Gets the ends of a name in a link of a description diagram (PlantUML's <c>[%pLN_.]+</c>), longest first. A dot
    ///     belongs to the name as long as the arrow keeps one (<c>A..B</c> links <c>A.</c> and <c>B</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index.</param>
    /// <param name="maxParts">The most parts between dots; a name of more parts yields no end.</param>
    /// <returns>The exclusive ends, longest first.</returns>
    private static IEnumerable<int> DescriptionNameEnds(string text, int start, int maxParts)
    {
        var last = start;
        while (last < text.Length && (char.IsLetterOrDigit(text[last]) || text[last] is '_' or '.'))
        {
            last++;
        }

        if (text.AsSpan(start..last).Count('.') >= maxParts)
        {
            yield break;
        }

        // A shorter name only ends before a dot: what follows any other letter of it is no arrow, or one that the longer
        // name has too
        for (var end = last; end > start; end--)
        {
            if (end == last || text[end] == '.')
            {
                yield return end;
            }
        }
    }

    /// <summary>
    ///     Gets the names of an interface written <c>() name</c> (or <c>() "Long name"</c>), with their ends, longest
    ///     first.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index after the parentheses.</param>
    /// <param name="maxParts">The most parts of the identifier.</param>
    /// <param name="description">Whether the name is an end of a link of a description diagram.</param>
    /// <returns>The candidates; empty when no name follows.</returns>
    private static IEnumerable<SvekNameCandidate> InterfaceNameEnds(string text, int start, int maxParts, bool description)
    {
        var i = start;
        SkipSpaces(text, ref i);
        if (i < text.Length && IsQuote(text[i]))
        {
            var close = IndexOfQuote(text, i + 1);
            if (close > i + 1)
            {
                yield return new SvekNameCandidate(text, i + 1, close, SvekNameKind.Interface, false, close + 1);
            }

            yield break;
        }

        foreach (var end in description ? DescriptionNameEnds(text, i, maxParts) : IdentifierEndsLongestFirst(text, i, maxParts))
        {
            yield return new SvekNameCandidate(text, i, end, SvekNameKind.Interface, false, end);
        }
    }

    /// <summary>
    ///     Reads an alias (<c>as Name</c>) at an index, after optional white space.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the alias and the white space after it when one is read.</param>
    /// <param name="alias">Receives the alias.</param>
    /// <param name="tagged">Whether tags may follow without a blank (<c>as N$x</c>).</param>
    /// <returns>True when an alias is read.</returns>
    public static bool TryReadAlias(string text, ref int index, out string alias, bool tagged = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var i = index;
        SkipSpaces(text, ref i);
        if (!TryKeyword(text, ref i, "as"))
        {
            alias = string.Empty;
            return false;
        }

        SkipSpaces(text, ref i);
        if (!TryReadName(text, ref i, out var name) || name.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted))
        {
            alias = string.Empty;
            return false;
        }

        if (tagged)
        {
            EndAtTag(text, ref i, ref name);
        }

        alias = name.Text;
        SkipSpaces(text, ref i);
        index = i;
        return true;
    }

    /// <summary>
    ///     Decides whether a statement opens a <c>together</c> block: the word, in any case, and the brace alone, as
    ///     PlantUML's <c>CommandTogether</c> reads it (anything else is an element of that name).
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>True when it does.</returns>
    public static bool OpensTogether(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        const string Keyword = "together";
        return text.StartsWith(Keyword, StringComparison.OrdinalIgnoreCase) && text.AsSpan(Keyword.Length).Trim().SequenceEqual("{");
    }

    /// <summary>
    ///     Passes over an address after a statement (<c>[[http://a.b{tip} label]]</c>), which changes nothing in the
    ///     drawing, with the white space around it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the address when there is one.</param>
    /// <returns>True when there is one. The form with three brackets belongs to a member of a class and is none.</returns>
    public static bool SkipAddress(string text, ref int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        var i = index;
        SkipSpaces(text, ref i);
        if (string.CompareOrdinal(text, i, "[[[", 0, 3) == 0 || !AddressReader.TryRead(text, ref i, out _, out _))
        {
            return false;
        }

        SkipSpaces(text, ref i);
        index = i;
        return true;
    }

    /// <summary>
    ///     Reads the statement that gives an element an address (<c>url of Name is [[http://a.b]]</c>), which changes
    ///     nothing in the drawing.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="exists">Decides whether an element has a name.</param>
    /// <returns>True when the statement is one.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no element of that name, as in PlantUML, or no whole address.</exception>
    public static bool TryReadUrl(SourceStatement statement, Func<SvekName, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(exists);
        if (!IsUrl(statement.Text, out var name))
        {
            // (A sequence diagram with this mistake is read as a class diagram, so the reason must hold for both)
            var i = 0;
            if (TryKeyword(statement.Text, ref i, "url"))
            {
                SkipSpaces(statement.Text, ref i);
                if (TryKeyword(statement.Text, ref i, "of") || TryKeyword(statement.Text, ref i, "for"))
                {
                    throw Error($"'{DiagramDetector.Shorten(statement.Text)}' gives no address", statement.Location, "write for example 'url of A is [[http://a.b]]'");
                }
            }

            return false;
        }

        return exists(name) ? true : throw Error($"'{DiagramDetector.Shorten(name.Text)}' does not exist", statement.Location, "declare the element before its address");
    }

    /// <summary>
    ///     Decides whether a statement gives an element an address: <c>url [of|for] Name [is] [[address]]</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="name">Receives the name.</param>
    /// <returns>True when it does.</returns>
    public static bool IsUrl(string text, out SvekName name)
    {
        ArgumentNullException.ThrowIfNull(text);
        name = default;
        var start = 0;
        if (!TryKeyword(text, ref start, "url"))
        {
            return false;
        }

        // The words "of" and "for" may be left out, and an element may have one of them as its name
        SkipSpaces(text, ref start);
        var i = start;
        return ((TryKeyword(text, ref i, "of") || TryKeyword(text, ref i, "for")) && TryReadRest(i, out name)) || TryReadRest(start, out name);

        bool TryReadRest(int at, out SvekName read)
        {
            SkipSpaces(text, ref at);
            if (!TryReadName(text, ref at, out read) || read.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted))
            {
                return false;
            }

            SkipSpaces(text, ref at);
            TryKeyword(text, ref at, "is");
            return SkipAddress(text, ref at) && at == text.Length;
        }
    }

    /// <summary>
    ///     Ends a name at its first <c>$</c>, where the tags of a note, a state, or an element of a description diagram
    ///     start (<c>state A$x</c>). In the name of a class the sign belongs to the name.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index after the name; moved back to the <c>$</c>.</param>
    /// <param name="name">The name.</param>
    public static void EndAtTag(string text, ref int index, ref SvekName name)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (name.Kind is SvekNameKind.Plain or SvekNameKind.Interface && !IsQuote(text[index - 1]) && name.Text.IndexOf('$', StringComparison.Ordinal) is > 0 and var at)
        {
            index -= name.Text.Length - at;
            name = name with { Text = name.Text[..at] };
        }
    }

    /// <summary>
    ///     Reads the tags of an element (<c>$a $b</c>), which <c>hide</c> and <c>remove</c> find it by. As in PlantUML, a
    ///     tag with another one right after it (<c>$a$b</c>) is the last.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the tags and the white space after them.</param>
    /// <param name="tags">The list that gets the tags, without their <c>$</c>.</param>
    /// <param name="needsText">
    ///     Whether a text after a colon must follow, may follow (false), or cannot follow (null). A tag may hold a colon,
    ///     and as in PlantUML the last one starts the text when nothing after the tags does (<c>$x: text</c>).
    /// </param>
    /// <returns>True when there is one.</returns>
    public static bool ReadTags(string text, ref int index, ICollection<string> tags, bool? needsText = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(tags);
        var read = TagsAt(text, ref index);
        if (needsText is { } needed && !EndsOrHasText(text, index, needed) && LastWithColon(text, read) is >= 0 and var last)
        {
            var start = read[last].Start;
            index = text.LastIndexOf(':', read[last].End - 1);
            read.RemoveRange(last, read.Count - last);
            read.Add((start, index));
        }

        foreach (var (start, end) in read)
        {
            tags.Add(text[start..end]);
        }

        return read.Count > 0;
    }

    /// <summary>
    ///     Finds the tags at an index, up to one with another right after it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the tags and the white space after them.</param>
    /// <returns>Where each tag starts, after its <c>$</c>, and ends.</returns>
    private static List<(int Start, int End)> TagsAt(string text, ref int index)
    {
        var tags = new List<(int Start, int End)>();
        while (EndOfTag(text, index) is var end && end > index)
        {
            tags.Add((index + 1, end));
            index = end;
            SkipSpaces(text, ref index);
            if (index == end)
            {
                break;
            }
        }

        return tags;
    }

    /// <summary>
    ///     Finds the last tag with a colon that a text can start with, which is not its first character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="tags">The tags.</param>
    /// <returns>Its index in the list, or -1.</returns>
    private static int LastWithColon(string text, List<(int Start, int End)> tags) =>
        tags.FindLastIndex(t => text.AsSpan(t.Start + 1, t.End - t.Start - 1).Contains(':'));

    /// <summary>
    ///     Finds the end of a tag.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index where the tag may start.</param>
    /// <returns>The index after the tag, or the given one when there is none.</returns>
    private static int EndOfTag(string text, int index)
    {
        if (index >= text.Length || text[index] != '$')
        {
            return index;
        }

        var end = index + 1;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && !IsQuote(text[end]) && text[end] is not ('{' or '}' or '<' or '>' or '$'))
        {
            end++;
        }

        return end == index + 1 ? index : end;
    }

    /// <summary>
    ///     Decides whether what follows the tags of a state or a note is complete: for a note stereotypes, then more tags
    ///     (one of them may hold the colon of the text), an address and a color, and then a colon, a brace, or, for a
    ///     state, nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index after the tags.</param>
    /// <param name="ofNote">Whether the tags are those of a note.</param>
    /// <returns>True when it is.</returns>
    private static bool EndsOrHasText(string text, int index, bool ofNote)
    {
        if (ofNote)
        {
            Stereotype.ReadNames(text, ref index);
        }

        if (LastWithColon(text, TagsAt(text, ref index)) >= 0)
        {
            return true;
        }

        SkipAddress(text, ref index);
        SkipSpaces(text, ref index);
        if (index < text.Length && text[index] == '#')
        {
            // (##[dashed]red goes up to the next white space)
            var older = text.AsSpan(index).StartsWith("##", StringComparison.Ordinal);
            index = !older ? DiagramDetector.EndOfColor(text, index) : text.IndexOfAny([' ', '\t'], index) is >= 0 and var space ? space : text.Length;
            SkipSpaces(text, ref index);
        }

        return index == text.Length ? !ofNote : text[index] is ':' or '{';
    }

    /// <summary>
    ///     Reads a color written as <c>#name</c>, <c>#RGB</c>, or <c>#RRGGBB</c> at an index (PlantUML's simple color, up
    ///     to white space, a colon, or a bracket).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the hash; advanced past the color and the white space after it.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The color, or null when there is no hash at the index.</returns>
    /// <exception cref="PlantUmlException">Thrown when the hash is not followed by a color.</exception>
    public static Rgba32? ReadColor(string text, ref int index, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (index >= text.Length || text[index] != '#')
        {
            return null;
        }

        var end = index + 1;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not (':' or '[' or ']' or '{' or '<' or ','))
        {
            end++;
        }

        var token = text[index..end];
        if (!SkinParams.TryParseColor(token, out var color))
        {
            throw Error($"'{Shorten(token)}' is not a color", location, "write a color such as #LightBlue or #AABBCC");
        }

        index = end;
        SkipSpaces(text, ref index);
        return color;
    }

    /// <summary>
    ///     Reads a direction statement (<c>left to right direction</c>, <c>top to bottom direction</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="direction">Receives the rank direction.</param>
    /// <returns>True when the statement is a direction statement.</returns>
    public static bool TryReadDirection(string text, out SvekRankDir direction)
    {
        ArgumentNullException.ThrowIfNull(text);
        var compact = Compact(text);
        (var known, direction) = compact switch
        {
            "left to right direction" => (true, SvekRankDir.LeftToRight),
            "top to bottom direction" => (true, SvekRankDir.TopToBottom),
            _ => (false, SvekRankDir.TopToBottom),
        };
        return known;
    }

    /// <summary>
    ///     Makes the error for a <c>hide</c> or <c>show</c> statement that PlantUML does not know either.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>The exception.</returns>
    public static PlantUmlException VisibilityError(SourceStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        return Error(
            $"'{DiagramDetector.Shorten(statement.Text)}' hides or shows nothing PlantUML knows",
            statement.Location,
            "write one name, one tag ($tag), a stereotype (<<name>>), '@unlinked', or a portion such as 'empty members' or 'stereotype'");
    }

    /// <summary>
    ///     Reads a <c>hide</c> or <c>show</c> statement. In <c>hide : x</c> the word is the name of an element.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="command">Receives the statement read.</param>
    /// <returns>True when a blank and something other than a colon follow the keyword.</returns>
    public static bool TryReadHideShow(SourceStatement statement, out SvekHideShow command)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var text = statement.Text;
        var i = 0;
        var show = TryKeyword(text, ref i, "show");
        if (!show && !TryKeyword(text, ref i, "hide"))
        {
            command = new SvekHideShow(false, string.Empty, statement.Location);
            return false;
        }

        var what = Compact(text[i..]);
        command = new SvekHideShow(show, what, statement.Location);
        return what.Length > 0 && what[0] != ':' && char.IsWhiteSpace(text[i]);
    }

    /// <summary>
    ///     Reads the layout skin parameters (<c>nodesep</c>, <c>ranksep</c>) of a diagram; a value that cannot be read
    ///     has no effect.
    /// </summary>
    /// <param name="entries">The skin parameters.</param>
    /// <returns>The space between neighbors and between ranks, each null when not set.</returns>
    public static (double? NodeSep, double? RankSep) ReadLayoutSettings(IEnumerable<SkinParamEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        double? nodeSep = null;
        double? rankSep = null;
        foreach (var entry in entries)
        {
            var name = entry.Name.ToLowerInvariant();
            if (name is not ("nodesep" or "ranksep") ||
                !double.TryParse(entry.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !(value >= 0) || value > 10_000)
            {
                continue;
            }

            if (name == "nodesep")
            {
                nodeSep = value;
            }
            else
            {
                rankSep = value;
            }
        }

        return (nodeSep, rankSep);
    }

    /// <summary>
    ///     Reads how the links are drawn (<c>linetype</c>); PlantUML draws curves for a value that it does not know.
    /// </summary>
    /// <param name="entries">The skin parameters; the last one wins.</param>
    /// <returns>The type of the lines.</returns>
    public static LineType ReadLineType(IEnumerable<SkinParamEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries.LastOrDefault(e => e.Name.Equals("linetype", StringComparison.OrdinalIgnoreCase))?.Value.ToLowerInvariant() switch
        {
            "ortho" => LineType.Ortho,
            "polyline" => LineType.Polyline,
            _ => LineType.Curve,
        };
    }

    /// <summary>
    ///     Refuses a text longer than the label limit.
    /// </summary>
    /// <param name="text">The text, or null.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="limits">The limits.</param>
    /// <exception cref="PlantUmlException">Thrown, with the code <see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>, when the text is too long.</exception>
    public static void CheckLabel(string? text, PlantUmlLocation location, PlantUmlLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        if (text is not null && SourceStatement.LengthOf(text) is var length && length > limits.MaxLabelLength)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"a text is {length} characters long, more than the limit of {limits.MaxLabelLength}"),
                location,
                "shorten the text, or raise PlantUmlLimits.MaxLabelLength when the source is trusted");
        }
    }

    /// <summary>
    ///     Creates a located syntax error.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="location">The location.</param>
    /// <param name="hint">The hint.</param>
    /// <param name="nextKindMayDraw">Whether the reason is a name, so that the next kind of diagram is tried (see <see cref="PlantUmlException.NextKindMayDraw"/>).</param>
    /// <returns>The exception, with the code <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>.</returns>
    public static PlantUmlException Error(string description, PlantUmlLocation location, string hint, bool nextKindMayDraw = false) =>
        new(PlantUmlDiagnosticCodes.SyntaxError, description, location, hint) { NextKindMayDraw = nextKindMayDraw };

    /// <summary>
    ///     Creates the exception of a statement that PlantUML knows and this version does not draw.
    /// </summary>
    /// <param name="reason">What is not drawn (the message).</param>
    /// <param name="location">The location.</param>
    /// <returns>The exception, with the code <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>.</returns>
    public static PlantUmlException Unsupported(string reason, PlantUmlLocation location) =>
        new(PlantUmlDiagnosticCodes.StatementUnsupported, reason, location, UnsupportedHint);

    /// <summary>
    ///     Gets the first word of a statement in lower case (up to white space, a colon, a brace, a quote, or a hash).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The word, possibly empty.</returns>
    public static string FirstWord(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not (':' or '{' or '#') && !IsQuote(text[end]))
        {
            end++;
        }

        return text[..end].ToLowerInvariant();
    }

    /// <summary>
    ///     Skips white space.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the white space.</param>
    public static void SkipSpaces(string text, ref int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }

    /// <summary>
    ///     Reads a keyword at an index, without regard to case.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the keyword when it matches.</param>
    /// <param name="keyword">The keyword.</param>
    /// <returns>True when the keyword is at the index and is not followed by a letter, a digit, or <c>_</c>.</returns>
    public static bool TryKeyword(string text, ref int index, string keyword)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(keyword);
        if (index + keyword.Length > text.Length || string.Compare(text, index, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) != 0)
        {
            return false;
        }

        var end = index + keyword.Length;
        if (end < text.Length && IsIdentifierChar(text[end]))
        {
            return false;
        }

        index = end;
        return true;
    }

    /// <summary>
    ///     Reads the lines of a text block up to its closing keyword.
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the opening statement.</param>
    /// <param name="closer">The closing keyword (for example <c>end note</c>).</param>
    /// <param name="what">What the block is, for the error.</param>
    /// <returns>The text (lines joined with line feeds) and the index of the closing statement.</returns>
    /// <exception cref="PlantUmlException">Thrown when the block is not closed.</exception>
    public static (string Text, int Index) ReadBlock(IReadOnlyList<SourceStatement> statements, int index, string closer, string what)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var i = index + 1;
        while (i < statements.Count && !DiagramDetector.IsCloser(statements[i].Text, closer))
        {
            i++;
        }

        if (i >= statements.Count)
        {
            throw Error($"{what} is not closed", statements[index].Location, $"close it with '{(closer == DiagramDetector.NoteBraceCloser ? "}" : closer)}'");
        }

        return (SourceStatement.JoinLines(SourceStatement.BlockLines(statements, index + 1, i, closer)), i);
    }

    /// <summary>
    ///     Gets the length of a separator at an index (one separator character or <c>::</c>), or zero.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index.</param>
    /// <returns>The length.</returns>
    private static int SeparatorLength(string text, int index)
    {
        if (index + 1 < text.Length && text[index] == ':' && text[index + 1] == ':')
        {
            return 2;
        }

        return index < text.Length && IsSeparatorChar(text[index]) ? 1 : 0;
    }

    /// <summary>
    ///     Finds the next quote.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index to search from.</param>
    /// <returns>The index of the quote, or -1.</returns>
    private static int IndexOfQuote(string text, int start)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (IsQuote(text[i]))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Lower-cases a text and joins its words with single spaces.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The compact text.</returns>
    internal static string Compact(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}
