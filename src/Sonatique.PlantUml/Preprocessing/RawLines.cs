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
///     first, so nothing is lost. The class is stateless and safe for concurrent use.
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
    /// <returns>The lines, the empty ones included, because a note keeps them.</returns>
    public static List<SourceStatement> Read(SourceLines lines, int first, int end, bool joinsLines, bool inComment = false)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var result = new List<SourceStatement>();
        var statement = new SourceStatement.Builder();
        var (isContinued, isPaused) = (false, false);
        for (var i = first; i < end; i++)
        {
            var (start, line) = (lines.StartOf(i), lines.LineText(i));
            var part = new SourceStatement.Builder();
            if (ScanComments(line, start, ref inComment, part) && !isContinued)
            {
                continue;
            }

            var trail = part.TrimEnd();
            if (joinsLines && trail.Length == 0 && part.EndsWithContinuation() && i + 1 < end)
            {
                part.RemoveLast();
                statement.AppendFrom(part);
                isContinued = true;
                continue;
            }

            statement.AppendFrom(part);
            var read = statement.Build(lines, start + line.Length, trail: trail);
            statement = new SourceStatement.Builder();
            isContinued = false;

            // (behind a comment '!exit' is a line of the diagram)
            isPaused |= IsTag(read.Text, "pause") || (read.Text == "!exit" && line.AsSpan().Trim().SequenceEqual(read.Text));
            if (!isPaused)
            {
                result.Add(read);
            }
            else if (Appended(read) is { } appended)
            {
                result.Add(appended);
            }

            isPaused &= !IsTag(read.Text, "unpause");
        }

        // A header starts on the very first line, and without an end it is none
        if (result.Count > 0 && IsHeaderMark(result[0]) && lines.IndexOf(result[0].OriginOf(0)) == first && result.FindIndex(1, IsHeaderMark) is > 0 and var close)
        {
            result.RemoveRange(0, close + 1);
        }

        return result;

        static bool IsHeaderMark(SourceStatement line) => line is { Text: HeaderMark, Indent: "", Trail: "" };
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
    ///     Decides whether a line starts with a tag such as <c>@pause</c>.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="name">The name of the tag. As in PlantUML, other letters may follow it.</param>
    /// <returns>True when it does.</returns>
    private static bool IsTag(string text, string name) =>
        text.Length > 0 && text[0] is '@' or '\\' && string.CompareOrdinal(text, 1, name, 0, name.Length) == 0;

    /// <summary>
    ///     Gets what a line in a pause adds to the text all the same: <c>@append x</c> or <c>@a x</c>, also after signs.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The rest of the line, or null when it adds nothing.</returns>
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

        var rest = text.AsSpan(end).TrimStart().Length;
        return line.Slice(text.Length - rest, rest);
    }

    /// <summary>
    ///     Checks whether a character belongs to a word (<c>\w</c>).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a letter from A to Z, a digit, or an underscore.</returns>
    private static bool IsWordPart(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';
}
