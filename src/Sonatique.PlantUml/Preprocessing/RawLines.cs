// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Reads the lines of a text or of a file before anything in them is expanded: without the comments, with the
///     continued lines joined, and without what <c>@pause</c>, <c>!exit</c> and the header leave out (PlantUML's
///     <c>ReadFilterMergeLines</c>, <c>BlockUmlBuilder</c>, <c>ReadLineWithYamlHeader</c>, and <c>CodeIterator*Comment</c>).
/// </summary>
/// <remarks>
///     PlantUML joins the lines first, and loses the line after a comment that ends with <c>\</c>. Here the comments go
///     first, so nothing is lost. The tags alone are looked for in the line that PlantUML joins, with its comments. The
///     class is stateless and safe for concurrent use.
/// </remarks>
internal static class RawLines
{
    /// <summary>The line before and after a header in YAML.</summary>
    private const string HeaderMark = "---";

    /// <summary>
    ///     Reads lines.
    /// </summary>
    /// <param name="lines">The line table.</param>
    /// <param name="first">The index of the first line.</param>
    /// <param name="end">The index after the last line.</param>
    /// <param name="joinsLines">Whether a line that ends with <c>\</c>, without a blank after it, goes on in the next one.</param>
    /// <param name="inComment">Whether the first line is in a comment that began before it.</param>
    /// <param name="hasTags">Whether <c>@pause</c>, <c>@append</c> and <c>!exit</c> are obeyed, and are no lines of the diagram.</param>
    /// <returns>The lines, the empty ones included, because a note keeps them.</returns>
    /// <exception cref="PlantUmlException">Thrown at a comment without an end, because the lines behind it would be lost.</exception>
    public static List<SourceStatement> Read(SourceLines lines, int first, int end, bool joinsLines, bool inComment = false, bool hasTags = true)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var result = new List<SourceStatement>();
        var (statement, written) = (new SourceStatement.Builder(), new SourceStatement.Builder());
        var (isContinued, isBroken, isPaused) = (false, false, false);
        var (signs, openedAt) = (string.Empty, first);
        for (var i = first; i < end; i++)
        {
            var (start, line) = (lines.StartOf(i), lines.LineText(i));
            openedAt = inComment ? openedAt : i;

            // As in PlantUML, the signs before the last @unpause are taken off every line behind it too
            signs = isPaused && FindUnpause(line) is >= 0 and var count ? line[..count] : signs;
            var skipped = line.StartsWith(signs, StringComparison.Ordinal) ? signs.Length : signs.StartsWith(line, StringComparison.Ordinal) ? line.Length : 0;
            (start, line) = (start + skipped, line[skipped..]);

            // No comment starts in a pause, but what continues a line there is read without comments, and /'/ is one then
            var part = new SourceStatement.Builder();
            var isComment = false;
            if (isPaused && !isContinued)
            {
                part.Append(line, start);
            }
            else
            {
                isComment = ScanComments(line, start, ref inComment, part) || ((isContinued || isBroken) && line.AsSpan().Trim().SequenceEqual("/'/"));
            }

            if (isComment && (!isContinued || (isPaused && i + 1 < end)))
            {
                isBroken |= !isPaused && line.EndsWith('\\') && !line.EndsWith(@"\\", StringComparison.Ordinal);
                continue;
            }

            if (isContinued || isBroken)
            {
                written.AppendFrom(part);
            }
            else
            {
                written.Append(line, start);
            }

            if (joinsLines && written.EndsWithContinuation() && i + 1 < end)
            {
                written.RemoveLast();
                part.RemoveLast();
                statement.AppendFrom(part);
                isContinued = true;
                continue;
            }

            var trail = part.TrimEnd();
            statement.AppendFrom(part);
            var read = statement.Build(lines, start + line.Length, trail: trail);
            var text = hasTags && !isBroken ? written.ToString() : string.Empty;
            (statement, written) = (new SourceStatement.Builder(), new SourceStatement.Builder());

            // (a comment before or behind a \ ends the line here, but not in PlantUML, where the next line cannot start with a tag)
            (isContinued, isBroken) = (false, isComment);
            isPaused |= IsPause(text) && !(isComment && IsExit(text));
            if (!isPaused)
            {
                result.Add(read);
            }
            else if (Appended(read) is { } appended)
            {
                result.Add(appended);
            }

            isPaused &= !IsTag(text, SkipBlanks(text), "unpause");
        }

        Preprocessor.ThrowIfOpen(lines, inComment, openedAt);

        // A header starts on the very first line, and without an end it is none
        if (result.Count > 0 && IsHeaderMark(result[0]) && lines.IndexOf(result[0].OriginOf(0)) == first && result.FindIndex(1, IsHeaderMark) is > 0 and var close)
        {
            result.RemoveRange(0, close + 1);
        }

        return result;

        bool IsHeaderMark(SourceStatement line) => line.Text == HeaderMark && lines.LineText(lines.IndexOf(line.OriginOf(0))) == HeaderMark;
    }

    /// <summary>
    ///     Decides whether a line starts a pause, which <c>!exit</c> does too when it is alone in its line.
    /// </summary>
    /// <param name="line">The line as it is written.</param>
    /// <returns>True when it does.</returns>
    public static bool IsPause(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return IsTag(line, SkipBlanks(line), "pause") || IsExit(line);
    }

    /// <summary>
    ///     Finds an <c>@unpause</c> with nothing but signs and tags of HTML before it, as in the comments of a program.
    /// </summary>
    /// <param name="line">The line as it is written.</param>
    /// <returns>The index of the <c>@</c>, or -1 when there is none.</returns>
    public static int FindUnpause(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var inHtml = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (IsTag(line, i, "unpause"))
            {
                return i;
            }

            if (IsWordPart(line[i]))
            {
                i = inHtml ? line.IndexOfAny(['<', '>'], i) : -1;
                if (i < 0 || line[i] == '<')
                {
                    return -1;
                }
            }

            inHtml = line[i] == '<' || (inHtml && line[i] != '>');
        }

        return -1;
    }

    /// <summary>
    ///     Scans one line for comments, optionally copying the text outside them into a statement builder, by PlantUML's
    ///     rules (<c>TLineType</c>, <c>CodeIteratorLongComment</c> and <c>StringLocated.removeInnerComment</c>): a line
    ///     that starts with an apostrophe is a comment; <c>/'</c> ... <c>'/</c> is one at the start or at the end of a
    ///     line, and text in the middle of it; a line that starts with <c>/'</c> and has no <c>'/</c> opens a comment
    ///     that lasts to the first line that ends with <c>'/</c>.
    /// </summary>
    /// <param name="line">The line text.</param>
    /// <param name="start">The offset of the line in the original text.</param>
    /// <param name="inComment">Whether a block comment is open at the start of the line; updated to its end.</param>
    /// <param name="builder">The builder that receives the text outside the comments, or null to only follow them.</param>
    /// <returns>True when the line is only a comment. (<c>/'/</c> is none: PlantUML leaves an empty line of it.)</returns>
    public static bool ScanComments(string line, int start, ref bool inComment, SourceStatement.Builder? builder)
    {
        ArgumentNullException.ThrowIfNull(line);
        var text = line.AsSpan().Trim();
        if (inComment)
        {
            inComment = !text.EndsWith("'/");
            return true;
        }

        // A no-break space beside a comment makes text of it, but not when the comment is alone in its line
        var plain = line.AsSpan().Trim(" \t");
        var (from, to) = (0, line.Length);
        if (text.StartsWith("/'"))
        {
            var close = line.IndexOf("'/", StringComparison.Ordinal);
            inComment = close < 0;
            if (inComment || (text.Length > 3 && text.EndsWith("'/")))
            {
                return true;
            }

            from = plain.StartsWith("/'") ? close + 2 : 0;
        }
        else if (text.StartsWith("'"))
        {
            return true;
        }
        else if (plain.EndsWith("'/") && line.LastIndexOf("/'", StringComparison.Ordinal) is >= 0 and var open)
        {
            to = open;
        }

        for (var i = from; i < to; i++)
        {
            if (EndOfMark(line, i) is { } end && end <= to)
            {
                i = end - 1;
                continue;
            }

            builder?.Append(line[i], start + i);
        }

        return false;
    }

    /// <summary>
    ///     Finds the end of a mark <c>/'''name'''/</c>, the one comment that is removed in the middle of a line too.
    /// </summary>
    /// <param name="line">The line text.</param>
    /// <param name="index">The index where the mark would start.</param>
    /// <returns>The index after the mark, or null when none starts there.</returns>
    private static int? EndOfMark(string line, int index)
    {
        if (string.CompareOrdinal(line, index, "/'''", 0, 4) != 0)
        {
            return null;
        }

        var end = index + 4;
        while (end < line.Length && (IsWordPart(line[end]) || line[end] == '-'))
        {
            end++;
        }

        return string.CompareOrdinal(line, end, "'''/", 0, 4) == 0 ? end + 4 : null;
    }

    /// <summary>
    ///     Decides whether a tag such as <c>@pause</c> stands at a place in a line.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="index">The place.</param>
    /// <param name="name">The name of the tag. As in PlantUML, other letters may follow it.</param>
    /// <returns>True when it does.</returns>
    private static bool IsTag(string text, int index, string name) =>
        index < text.Length && text[index] is '@' or '\\' && string.CompareOrdinal(text, index + 1, name, 0, name.Length) == 0;

    /// <summary>
    ///     Decides whether a line is <c>!exit</c>.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <returns>True when it is.</returns>
    private static bool IsExit(string text)
    {
        var start = SkipBlanks(text);
        return string.CompareOrdinal(text, start, "!exit", 0, 5) == 0 && SkipBlanks(text, start + 5) == text.Length;
    }

    /// <summary>
    ///     Skips blanks, but not a no-break space, which PlantUML does not take for one before a tag.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="index">The place to start at.</param>
    /// <returns>The index of the next other character, or the length of the line.</returns>
    private static int SkipBlanks(string text, int index = 0)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]) && text[index] is not ('\u00a0' or '\u2007' or '\u202f' or '\u0085'))
        {
            index++;
        }

        return index;
    }

    /// <summary>
    ///     Gets what a line in a pause adds to the text all the same: <c>@append x</c> or <c>@a x</c>, also after signs.
    /// </summary>
    /// <param name="line">The line, with its comments.</param>
    /// <returns>The rest of the line without its comments, or null when it adds nothing.</returns>
    /// <exception cref="PlantUmlException">Thrown when a comment starts in the rest and does not end there.</exception>
    private static SourceStatement? Appended(SourceStatement line)
    {
        var text = line.Text;
        var start = 0;
        while (start < text.Length && !IsWordPart(text[start]))
        {
            start++;
        }

        var end = start;
        while (end < text.Length && IsWordPart(text[end]))
        {
            end++;
        }

        if (start == 0 || text[start - 1] is not ('@' or '\\') || text[start..end].ToUpperInvariant() is not ("APPEND" or "A"))
        {
            return null;
        }

        var rest = text.Length - text.AsSpan(end).TrimStart().Length;
        var part = new SourceStatement.Builder();
        var inComment = false;
        var isComment = ScanComments(text[rest..], rest, ref inComment, part);
        Preprocessor.ThrowIfOpen(line.Lines, inComment, line.Lines.IndexOf(line.OriginOf(rest)));
        if (isComment)
        {
            return null;
        }

        // (the characters have the offsets of the line so far)
        var kept = part.Build(line.Lines, text.Length);
        var added = new SourceStatement.Builder();
        for (var i = 0; i < kept.Text.Length; i++)
        {
            added.Append(kept.Text[i], line.OriginOf(kept.OriginOf(i)));
        }

        return added.Build(line.Lines, line.OriginOf(text.Length));
    }

    /// <summary>
    ///     Checks whether a character belongs to a word (<c>\w</c>).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a letter from A to Z, a digit, or an underscore.</returns>
    private static bool IsWordPart(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';
}
