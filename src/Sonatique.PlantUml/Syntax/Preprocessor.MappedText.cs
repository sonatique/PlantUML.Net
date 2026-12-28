// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Text;
using Sonatique.PlantUml.Preprocessing;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     The line table of an original text or of an included file: where each line starts, so that an offset becomes a
///     one-based line and column.
/// </summary>
/// <remarks>
///     A line ends at <c>\n</c>, at <c>\r\n</c> or at a lone <c>\r</c>; a column counts UTF-16 code units and a tab
///     counts as one column. The table is immutable and safe for concurrent use.
/// </remarks>
internal sealed class SourceLines
{
    /// <summary>The offsets at which the lines start, in increasing order; the first is zero.</summary>
    private readonly int[] _starts;

    /// <summary>The name of the included file, or null for the original text.</summary>
    private readonly string? _file;

    /// <summary>The place of the <c>!include</c> of the file.</summary>
    private readonly PlantUmlLocation _includedAt;

    /// <summary>
    ///     Initializes the line table of a text.
    /// </summary>
    /// <param name="text">The original text, or that of an included file.</param>
    /// <param name="file">The name of the included file, or null for the original text.</param>
    /// <param name="includedAt">The place of the <c>!include</c> of the file, which can be in a file too.</param>
    public SourceLines(string text, string? file = null, PlantUmlLocation includedAt = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        _file = file;
        _includedAt = includedAt;
        var starts = new List<int> { 0 };
        var i = 0;
        while (i < text.Length)
        {
            // A carriage return followed by a line feed is one line ending
            var crlf = text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n';
            var length = crlf ? 2 : 1;
            if (crlf || text[i] is '\n' or '\r')
            {
                starts.Add(i + length);
            }

            i += length;
        }

        _starts = [.. starts];
    }

    /// <summary>
    ///     Gets the original text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the number of lines (an empty text has one empty line).
    /// </summary>
    public int Count => _starts.Length;

    /// <summary>
    ///     Gets the offset at which a line starts.
    /// </summary>
    /// <param name="index">The zero-based line index.</param>
    /// <returns>The offset.</returns>
    public int StartOf(int index) => _starts[index];

    /// <summary>
    ///     Gets the text of a line, without its line ending.
    /// </summary>
    /// <param name="index">The zero-based line index.</param>
    /// <returns>The line text.</returns>
    public string LineText(int index)
    {
        var start = _starts[index];
        var end = index + 1 < _starts.Length ? _starts[index + 1] : Text.Length;
        while (end > start && Text[end - 1] is '\n' or '\r')
        {
            end--;
        }

        return Text[start..end];
    }

    /// <summary>
    ///     Gets the index of the line that has an offset.
    /// </summary>
    /// <param name="offset">The offset.</param>
    /// <returns>The zero-based line index.</returns>
    public int IndexOf(int offset)
    {
        var index = Array.BinarySearch(_starts, offset);
        return index < 0 ? ~index - 1 : index;
    }

    /// <summary>
    ///     Locates an offset of the text.
    /// </summary>
    /// <param name="offset">The offset, clamped to the text.</param>
    /// <returns>
    ///     The one-based location. For a file it is that of the outermost <c>!include</c>, with the place in this file.
    /// </returns>
    public PlantUmlLocation Locate(int offset)
    {
        offset = Math.Clamp(offset, 0, Text.Length);
        var index = IndexOf(offset);
        var (line, column) = (index + 1, offset - _starts[index] + 1);
        return _file is null ? new PlantUmlLocation(line, column) : _includedAt with { InFile = new FilePlace(_file, line, column) };
    }
}

/// <summary>
///     One logical statement of a diagram after preprocessing: its text and, for every character, the offset of the
///     original character it came from, so that every position of the statement has a location in the original text.
/// </summary>
/// <remarks>
///     A statement is built from one physical line, or from several lines joined by a trailing backslash; the
///     preprocessor trims it and substitutes variables and macros, and the characters that a substitution inserts are
///     mapped to the offset of the name they replace. The record is immutable and safe for concurrent use.
/// </remarks>
internal sealed class SourceStatement
{
    /// <summary>The offset in the original text of every character, plus one for the end of the statement.</summary>
    private readonly int[] _origins;

    /// <summary>The kind of the line, or -1 before somebody asks. (One number, so two threads that ask get the same.)</summary>
    private LineKind _kind = (LineKind)(-1);

    /// <summary>
    ///     Initializes a statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="origins">The original offsets: one per character plus one for the end.</param>
    /// <param name="lines">The line table of the original text.</param>
    /// <param name="indent">The white space before the statement.</param>
    /// <param name="trail">The white space after it.</param>
    /// <exception cref="ArgumentException">Thrown when the offsets do not match the text.</exception>
    public SourceStatement(string text, int[] origins, SourceLines lines, string indent = "", string trail = "")
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(origins);
        ArgumentNullException.ThrowIfNull(lines);
        if (origins.Length != text.Length + 1)
        {
            throw new ArgumentException("There must be one offset per character plus one.", nameof(origins));
        }

        Text = text;
        _origins = origins;
        Lines = lines;
        Indent = indent;
        Trail = trail;
    }

    /// <summary>
    ///     Gets the statement text (trimmed, comments removed, variables and macros substituted).
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets what the preprocessor does with the line. It is kept, since each of its readers asks for it in each turn.
    /// </summary>
    public LineKind Kind => _kind < 0 ? _kind = PreprocessorRun.KindOf(Text) : _kind;

    /// <summary>
    ///     Gets the white space that was before the statement, which counts in the lines of a text block.
    /// </summary>
    public string Indent { get; }

    /// <summary>
    ///     Gets the white space that was after the statement (before a comment too), which counts in the lines of a text
    ///     block. An empty statement has some only when a no-break space or the like is in its line.
    /// </summary>
    public string Trail { get; }

    /// <summary>
    ///     Gets the number of blanks at the start of the line.
    /// </summary>
    public int Blanks => Text.Length > 0 ? Indent.Length : LineBlanks?.Length ?? Lines.LineText(Lines.IndexOf(OriginOf(0))).Length;

    /// <summary>
    ///     Gets the line with the white space at its ends, also when it has nothing else.
    /// </summary>
    public string WholeLine => Text.Length > 0 ? Indent + Text + Trail : LineBlanks ?? string.Empty;

    /// <summary>
    ///     Gets the length of <see cref="WholeLine"/>, without making it.
    /// </summary>
    public int WholeLength => Text.Length > 0 ? Indent.Length + Text.Length + Trail.Length : LineBlanks?.Length ?? 0;

    /// <summary>
    ///     Gets the blanks of a line of blanks alone, or null when they are those of the source.
    /// </summary>
    private string? LineBlanks { get; init; }

    /// <summary>
    ///     Gets the line table of the text that has the statement: the original text or an included file.
    /// </summary>
    public SourceLines Lines { get; }

    /// <summary>
    ///     Gets the index that <see cref="WithIndex"/> gave the statement, for what needs an order: the places have none. Only
    ///     the statements that <see cref="DiagramDetector.Detect"/> made for itself have one; in the parsers and in
    ///     <see cref="DiagramDetector.DetectNext"/> it is 0, and the index in their list stands for it.
    /// </summary>
    public int Index { get; private init; }

    /// <summary>
    ///     Gets the location of the first character of the statement.
    /// </summary>
    public PlantUmlLocation Location => Locate(0);

    /// <summary>
    ///     Locates a character of the statement in the original text.
    /// </summary>
    /// <param name="index">The index in <see cref="Text"/>, clamped to the statement.</param>
    /// <returns>The one-based location.</returns>
    public PlantUmlLocation Locate(int index) => Lines.Locate(OriginOf(index));

    /// <summary>
    ///     Gets the offset in the original text of a character of the statement.
    /// </summary>
    /// <param name="index">The index in <see cref="Text"/>, clamped to the statement.</param>
    /// <returns>The offset.</returns>
    public int OriginOf(int index) => _origins[Math.Clamp(index, 0, Text.Length)];

    /// <summary>
    ///     Gives the statement an index, which its parts and the statements joined to it have too.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns>The same statement with the index.</returns>
    public SourceStatement WithIndex(int index) => new(Text, _origins, Lines, Indent, Trail) { Index = index, LineBlanks = LineBlanks };

    /// <summary>
    ///     Creates the statement of a substring, keeping the original offsets.
    /// </summary>
    /// <param name="start">The start index.</param>
    /// <param name="length">The length.</param>
    /// <returns>The statement of the substring.</returns>
    public SourceStatement Slice(int start, int length)
    {
        var origins = new int[length + 1];
        Array.Copy(_origins, start, origins, 0, length + 1);
        return new SourceStatement(Text.Substring(start, length), origins, Lines) { Index = Index };
    }

    /// <summary>
    ///     Creates the statement of a part that is a line: the white space at its ends becomes its indent and its trail.
    /// </summary>
    /// <param name="start">The start index.</param>
    /// <param name="end">The index after the part.</param>
    /// <param name="indent">White space that stands before the part.</param>
    /// <param name="trail">White space that stands after it.</param>
    /// <returns>The statement of the line.</returns>
    public SourceStatement Line(int start, int end, string indent = "", string trail = "")
    {
        var part = Text.AsSpan(start, end - start);
        var first = end - part.TrimStart().Length;
        var last = first + part.Trim().Length;
        indent += Text[start..first];
        trail = Text[last..end] + trail;
        if (first < last)
        {
            return new SourceStatement(Text[first..last], _origins[first..(last + 1)], Lines, indent, trail) { Index = Index };
        }

        // Plain blanks alone are an empty line; one that is not removed at the start of a line is drawn
        var blanks = indent + trail;
        return new SourceStatement(string.Empty, [_origins[end]], Lines, trail: blanks.AsSpan().ContainsAnyExcept(" \t") ? blanks : string.Empty)
        {
            Index = Index,
            LineBlanks = blanks,
        };
    }

    /// <summary>
    ///     Joins the lines of a statement that has several, with line feeds. The later lines keep their indent. A line of
    ///     another file has the place of the end of the line before it, because a statement has one table of lines.
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="start">The index of the first line.</param>
    /// <param name="end">The index of the last line.</param>
    /// <returns>The statement.</returns>
    public static SourceStatement Join(IReadOnlyList<SourceStatement> statements, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var first = statements[start];
        var text = new StringBuilder(first.Text);
        var origins = new List<int>(first._origins);
        for (var i = start + 1; i <= end; i++)
        {
            var line = statements[i];
            text.Append('\n').Append(line.Indent).Append(line.Text);
            var from = ReferenceEquals(line.Lines, first.Lines) ? line._origins : [.. Enumerable.Repeat(origins[^1], line._origins.Length)];
            origins.AddRange(Enumerable.Repeat(from[0], line.Indent.Length));
            origins.AddRange(from);
        }

        return new SourceStatement(text.ToString(), [.. origins], first.Lines, first.Indent) { Index = first.Index };
    }

    /// <summary>
    ///     Gets the lines of a text block (a note, a legend, an action), with the blanks at their ends. As in PlantUML, the
    ///     columns that are blank in every line are left out, except in a text in brackets.
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="start">The index of the first line.</param>
    /// <param name="end">The index after the last line.</param>
    /// <param name="closer">The words that close the block: a legend and a text in brackets start where their first
    ///     line starts, and the lines of a header or a footer have no indent.</param>
    /// <returns>The lines.</returns>
    public static List<string> BlockLines(IReadOnlyList<SourceStatement> statements, int start, int end, string closer)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var isTrimmed = closer is "endheader" or "endfooter";
        var lines = new List<string>();
        for (var i = start; i < end; i++)
        {
            var statement = statements[i];
            lines.Add(isTrimmed ? statement.Text : statement.Indent + statement.Text + statement.Trail);
        }

        if (closer is "endlegend" or "]" && lines.Count > 0)
        {
            RemoveColumns(lines, statements[start].Blanks);
        }

        if (closer != "]")
        {
            RemoveColumns(lines, lines.Where(line => line.Length > 0).Select(BlanksOf).DefaultIfEmpty().Min());
        }

        return lines;

        static int BlanksOf(string line) => line.Length - line.AsSpan().TrimStart(" \t").Length;

        static void RemoveColumns(List<string> lines, int count)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                lines[i] = lines[i][Math.Min(count, BlanksOf(lines[i]))..];
            }
        }
    }

    /// <summary>
    ///     Joins the lines of a text block with line feeds, for the text layout. As in PlantUML, a backslash stands as
    ///     written: only <c>\t</c> still is a tab. A carriage return, which no line has, goes before a mark that breaks its
    ///     line, not the text.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The text.</returns>
    public static string JoinLines(IEnumerable<string> lines)
    {
        var text = string.Join('\n', lines);
        if (!text.Any(c => c == '\\' || LineMarks.IsLineEnd(c)))
        {
            return text;
        }

        var result = new StringBuilder(text.Length);
        var isRaw = false;
        for (var i = 0; i < text.Length; i++)
        {
            isRaw = text[i] != '\n' && IsRawAt(text.AsSpan(i), isRaw);
            result.Append('\r', LineMarks.IsLineEnd(text[i]) ? 1 : 0).Append(text[i]).Append('\\', text[i] == '\\' && !isRaw ? 1 : 0);
        }

        return result.ToString();
    }

    /// <summary>
    ///     Decides whether a backslash at a position is no escape, as in PlantUML: between <c>[[</c>, <c>&lt;math&gt;</c>
    ///     or <c>&lt;latex&gt;</c> and the next closing mark, or the end of the line.
    /// </summary>
    /// <param name="rest">The text from the position on.</param>
    /// <param name="wasRaw">Whether the position before is in such a part.</param>
    /// <returns>True inside such a part.</returns>
    internal static bool IsRawAt(ReadOnlySpan<char> rest, bool wasRaw) =>
        rest.StartsWith("[[") || rest.StartsWith("<math>") || rest.StartsWith("<latex>") ||
        (wasRaw && !rest.StartsWith("]]") && !rest.StartsWith("</math>") && !rest.StartsWith("</latex>"));

    /// <summary>
    ///     Gets the length of a text for the limit of a label: a doubled backslash is one character, as it is drawn, and so
    ///     is a mark with its carriage return.
    /// </summary>
    /// <param name="text">The text, for example of <see cref="JoinLines"/>.</param>
    /// <returns>The length in characters.</returns>
    public static int LengthOf(string text) => text.Length - text.AsSpan().Count("\\\\") - text.AsSpan().Count('\r');

    /// <summary>
    ///     Gets the statement text.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() => Text;

    /// <summary>
    ///     Builds a statement from pieces of the original text and inserted text.
    /// </summary>
    /// <remarks>
    ///     The builder is used by one call on one thread.
    /// </remarks>
    internal sealed class Builder
    {
        /// <summary>The text built so far.</summary>
        private readonly StringBuilder _text = new();

        /// <summary>The original offset of every character built so far.</summary>
        private readonly List<int> _origins = [];

        /// <summary>
        ///     Gets the length of the text built so far.
        /// </summary>
        public int Length => _text.Length;

        /// <summary>
        ///     Gets a value indicating whether the text built so far is empty or white space only.
        /// </summary>
        public bool IsBlank
        {
            get
            {
                for (var i = 0; i < _text.Length; i++)
                {
                    if (!char.IsWhiteSpace(_text[i]))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        ///     Removes the white space at the end of the text built so far.
        /// </summary>
        /// <returns>The white space.</returns>
        public string TrimEnd()
        {
            var end = _text.Length;
            while (end > 0 && char.IsWhiteSpace(_text[end - 1]))
            {
                end--;
            }

            var trail = _text.ToString(end, _text.Length - end);
            _text.Length = end;
            _origins.RemoveRange(end, trail.Length);
            return trail;
        }

        /// <summary>
        ///     Checks whether the text ends with a single backslash, PlantUML's line continuation (a doubled backslash
        ///     is an escaped backslash, not a continuation).
        /// </summary>
        /// <returns>True when the text ends with a continuation.</returns>
        public bool EndsWithContinuation() =>
            _text.Length > 0 && _text[^1] == '\\' && !(_text.Length > 1 && _text[^2] == '\\');

        /// <summary>
        ///     Removes the last character.
        /// </summary>
        public void RemoveLast()
        {
            _text.Length--;
            _origins.RemoveAt(_origins.Count - 1);
        }

        /// <summary>
        ///     Removes a <c>##</c> at the end.
        /// </summary>
        public void RemoveHashes()
        {
            if (_text.Length > 1 && _text[^1] == '#' && _text[^2] == '#')
            {
                RemoveLast();
                RemoveLast();
            }
        }

        /// <summary>
        ///     Appends the text of another builder with its offsets.
        /// </summary>
        /// <param name="other">The other builder.</param>
        public void AppendFrom(Builder other)
        {
            ArgumentNullException.ThrowIfNull(other);
            for (var i = 0; i < other._text.Length; i++)
            {
                Append(other._text[i], other._origins[i]);
            }
        }

        /// <summary>
        ///     Appends one character with its original offset.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <param name="origin">Its offset in the original text.</param>
        public void Append(char c, int origin)
        {
            _text.Append(c);
            _origins.Add(origin);
        }

        /// <summary>
        ///     Appends a whole line: a statement with the white space before and after it.
        /// </summary>
        /// <param name="line">The line.</param>
        public void Append(SourceStatement line)
        {
            ArgumentNullException.ThrowIfNull(line);
            var text = line.WholeLine;
            for (var i = 0; i < text.Length; i++)
            {
                Append(text[i], line.OriginOf(i - line.Indent.Length));
            }
        }

        /// <summary>
        ///     Replaces a character everywhere in the text built so far.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <param name="replacement">The character that takes its place.</param>
        public void Replace(char c, char replacement) => _text.Replace(c, replacement);

        /// <summary>
        ///     Appends inserted text, every character mapped to one original offset.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="origin">The offset of what the text replaces.</param>
        public void AppendInserted(string text, int origin)
        {
            foreach (var c in text)
            {
                Append(c, origin);
            }
        }

        /// <summary>
        ///     Builds the statement, trimmed of white space at both ends.
        /// </summary>
        /// <param name="lines">The line table.</param>
        /// <param name="endOrigin">The original offset of the end of the statement.</param>
        /// <param name="indent">White space that was already taken off its start.</param>
        /// <param name="trail">White space that was already taken off its end.</param>
        /// <returns>The statement.</returns>
        public SourceStatement Build(SourceLines lines, int endOrigin, string indent = "", string trail = "") =>
            Whole(lines, endOrigin).Line(0, _text.Length, indent, trail);

        /// <summary>
        ///     Builds the lines that the line feeds in the text divide, each as <see cref="Build"/> does. As in PlantUML, the
        ///     empty ones at the end are left out, also when all are empty.
        /// </summary>
        /// <param name="lines">The line table.</param>
        /// <param name="endOrigin">The original offset of the end of the text.</param>
        /// <returns>The statements.</returns>
        public List<SourceStatement> BuildLines(SourceLines lines, int endOrigin)
        {
            var whole = Whole(lines, endOrigin);
            var text = whole.Text.AsSpan().TrimEnd('\n');
            var result = new List<SourceStatement>();
            if (text.Length > 0 || whole.Text.Length == 0)
            {
                foreach (var range in text.Split('\n'))
                {
                    result.Add(whole.Line(range.Start.Value, range.End.Value));
                }
            }

            return result;
        }

        /// <summary>
        ///     Gets the text built so far.
        /// </summary>
        /// <returns>The text.</returns>
        public override string ToString() => _text.ToString();

        /// <summary>
        ///     Builds the statement of the whole text, not trimmed.
        /// </summary>
        /// <param name="lines">The line table.</param>
        /// <param name="endOrigin">The original offset of the end of the text.</param>
        /// <returns>The statement.</returns>
        private SourceStatement Whole(SourceLines lines, int endOrigin) => new(_text.ToString(), [.. _origins, endOrigin], lines);
    }
}
