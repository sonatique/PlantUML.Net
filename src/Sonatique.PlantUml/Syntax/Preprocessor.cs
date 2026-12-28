// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     The diagram block of a text: the statements between <c>@startXXX</c> and <c>@endXXX</c> (or the whole text when
///     it has no <c>@start</c> tag), after preprocessing.
/// </summary>
/// <param name="Tag">
///     The tag of the block in lowercase (<c>uml</c> for <c>@startuml</c>, <c>mindmap</c> for <c>@startmindmap</c>,
///     ...), or null for a text without an <c>@start</c> tag, which PlantUML reads as one <c>@startuml</c> diagram.
/// </param>
/// <param name="Location">The location of the <c>@start</c> tag, or of the start of the text.</param>
/// <param name="Statements">The statements of the block in text order, empty lines included.</param>
internal sealed record DiagramBlock(string? Tag, PlantUmlLocation Location, IReadOnlyList<SourceStatement> Statements)
{
    /// <summary>
    ///     Gets the diagrams in the texts of the block, in the order of their marks (<see cref="NestedDiagrams"/>).
    /// </summary>
    public IReadOnlyList<DiagramBlock> Nested { get; init; } = [];
}

/// <summary>
///     The result of preprocessing a text: its diagram block.
/// </summary>
/// <param name="Block">The diagram block.</param>
internal sealed record PreprocessedSource(DiagramBlock Block)
{
    /// <summary>
    ///     Gets the skin parameters that the diagram has from the one around it (<see cref="SkinTheme.HandedOn"/>).
    /// </summary>
    public IReadOnlyList<SkinParamEntry> Settings { get; init; } = [];

    /// <summary>
    ///     Gets the work of the reading, which counts for the drawing too.
    /// </summary>
    public LayoutWork Work { get; init; } = new();
}

/// <summary>
///     Prepares a PlantUML text for detection and parsing: finds the diagram block, reads its lines
///     (<see cref="RawLines"/>), and expands them (<see cref="PreprocessorRun"/>), keeping the original location of every
///     character.
/// </summary>
/// <remarks>
///     <para>
///         <b>Framing.</b> The first <c>@startXXX</c> ... <c>@endXXX</c> block is the diagram; text before it is ignored. A
///         text without any <c>@start</c> tag is one diagram, as PlantUML reads a piped text. A text with a further block
///         is refused. A tag line counts only outside the
///         comments described below: an <c>@start</c> or <c>@end</c> inside a block comment, or after the apostrophe of
///         a line comment, is comment text.
///     </para>
///     <para>
///         <b>Lines.</b> A line whose first character (after white space) is <c>'</c> is a comment, <c>/'</c> ...
///         <c>'/</c> at the start or the end of a line is a comment that may span lines (in the middle of a line it is
///         text, as in PlantUML), and a line that ends with <c>\</c>, without a blank after it, continues on the next line.
///         Statements are trimmed; empty lines are kept as empty statements, because a multi-line note or legend keeps
///         them.
///     </para>
///     <para>
///         <b>Directives.</b> <c>!define NAME [value]</c>, <c>!undef NAME</c>, <c>!$name = expression</c>,
///         <c>!$name ?= expression</c>, <c>!assert</c>, <c>!log</c>, <c>!dump_memory</c> and <c>!option</c> are carried
///         out, and so are the blocks of <c>!if</c>, <c>!ifdef</c>, <c>!ifndef</c>, <c>!while</c> and <c>!foreach</c>: a
///         branch that does not run is not looked at, and all loops together may go back 999 times, as in PlantUML.
///         <c>!function</c>, <c>!procedure</c>, <c>!define NAME(a) text</c> and <c>!definelong</c> declare what can be
///         called, up to 200 calls inside each other. In every other line the names of the variables and the calls of
///         functions and macros are replaced, once: a value is not expanded again. The lines of a procedure and of a
///         <c>!definelong</c> take the place of the call. The lines between <c>!startsub</c> and <c>!endsub</c> run again
///         at each <c>!includesub</c> with their name.
///         An <c>!include</c> and an <c>!includesub</c> of a file run the lines that the caller gives for its name
///         (<see cref="IncludedFiles"/>); without a caller that gives files they are refused at their line. The other
///         directives of PlantUML (<c>!theme</c>, ...) are refused, and so are the functions whose result is not that of
///         the text alone (<c>%date()</c>, ...). A line with another word behind its <c>!</c>
///         stays a statement: <see cref="CommonStatements"/> reads <c>!pragma</c> and <c>!assume</c>, and what no diagram
///         reads is a mistake there.
///     </para>
///     <para>
///         <b>Limits.</b> The original text with all its files may be at most <see cref="SourceLengthFactor"/> times
///         <see cref="PlantUmlLimits.MaxTextSize"/> and the statements at most <see cref="PlantUmlLimits.MaxTextSize"/>;
///         so may the values of all <c>!define</c> lines together, where a name counts once. The work counts for the
///         drawing (<see cref="PreprocessedSource.Work"/>).
///         No regular expression runs on the text, and nothing here opens a file. The class is stateless and safe for concurrent
///         use.
///     </para>
/// </remarks>
internal static class Preprocessor
{
    /// <summary>How many times <see cref="PlantUmlLimits.MaxTextSize"/> the original text may be.</summary>
    public const int SourceLengthFactor = 4;

    /// <summary>
    ///     Preprocesses a text.
    /// </summary>
    /// <param name="text">The original text.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <param name="include">Gives the text of a file that the text includes, or null when every include is refused.</param>
    /// <returns>The preprocessed source.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the text or its statements are too long, the block has no end tag or is not the only one, or a
    ///     directive is not supported or has a mistake.
    /// </exception>
    public static PreprocessedSource Run(string text, PlantUmlLimits limits, CancellationToken cancellationToken, Func<string, string?>? include = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(limits);

        // Refuse a hostile text before any work on it
        if ((long)text.Length > (long)limits.MaxTextSize * SourceLengthFactor)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"the text is longer than {SourceLengthFactor} times the limit of {limits.MaxTextSize} characters"),
                default);
        }

        var lines = new SourceLines(text);
        var (tag, tagLocation, first, end, inComment) = Frame(lines);
        var work = new LayoutWork();
        var statements = new PreprocessorRun(limits, work, cancellationToken, new IncludedFiles(include, limits, text.Length, cancellationToken)).Run(RawLines.Read(lines, first, end, joinsLines: true, inComment));
        return new PreprocessedSource(new DiagramBlock(tag, tagLocation, statements)) { Work = work };
    }

    /// <summary>
    ///     Reads the lines of a text that was expanded before, as a part of another one. Nothing in them is expanded again,
    ///     and an <c>@pause</c> or an <c>!exit</c> leaves nothing out.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Its diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown when a comment has no end.</exception>
    public static DiagramBlock Plain(string text)
    {
        var lines = new SourceLines(text);
        return new DiagramBlock(null, lines.Locate(0), RawLines.Read(lines, 0, lines.Count, joinsLines: true, hasTags: false));
    }

    /// <summary>
    ///     Finds the diagram block of a text.
    /// </summary>
    /// <param name="lines">The line table.</param>
    /// <returns>
    ///     The tag (null without one), its location, the range of lines of the block's content, and whether that content
    ///     starts inside a block comment (opened on the <c>@start</c> line).
    /// </returns>
    /// <exception cref="PlantUmlException">Thrown when the block or a comment has no end, or the block is not the only one.</exception>
    private static (string? Tag, PlantUmlLocation Location, int First, int End, bool InComment) Frame(SourceLines lines)
    {
        // The first line that starts with @start outside a comment opens the diagram; without one, the whole text is
        // the diagram
        var inComment = false;
        var openedAt = -1;
        var start = FindTag(lines, 0, "@start", ref inComment, ref openedAt);
        if (start < 0)
        {
            ThrowIfOpen(lines, inComment, openedAt);
            return (null, lines.Locate(0), 0, lines.Count, false);
        }

        var tag = TagOf(lines.LineText(start), "@start")!;
        var tagLocation = lines.Locate(lines.StartOf(start) + Indent(lines.LineText(start)));
        var contentInComment = inComment;

        // The first @end line outside a comment closes it, whatever its tag
        var end = FindTag(lines, start + 1, "@end", ref inComment, ref openedAt);
        if (end < 0)
        {
            ThrowIfOpen(lines, inComment, openedAt);
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.SyntaxError,
                $"the diagram that starts with '@start{DiagramDetector.Shorten(tag)}' has no '@end{DiagramDetector.Shorten(tag)}'",
                tagLocation,
                $"add a line '@end{tag}' after the last statement of the diagram");
        }

        var further = FindTag(lines, end + 1, "@start", ref inComment, ref openedAt);
        if (further >= 0)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.MultipleDiagrams,
                "the text holds more than one diagram",
                lines.Locate(lines.StartOf(further) + Indent(lines.LineText(further))),
                "put each diagram in its own file or code block");
        }

        return (tag, tagLocation, start + 1, end, contentInComment);
    }

    /// <summary>
    ///     Refuses a comment that lasts to the end of the text, because everything after its start would be lost.
    /// </summary>
    /// <param name="lines">The line table.</param>
    /// <param name="inComment">Whether a block comment is open at the end of the text.</param>
    /// <param name="openedAt">The line index that opened it.</param>
    /// <exception cref="PlantUmlException">Thrown at the start of the comment when it is open.</exception>
    internal static void ThrowIfOpen(SourceLines lines, bool inComment, int openedAt)
    {
        if (inComment)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.SyntaxError,
                "the comment that starts here with /' has no end",
                lines.Locate(lines.StartOf(openedAt) + lines.LineText(openedAt).IndexOf("/'", StringComparison.Ordinal)),
                "write '/ at the end of the last line of the comment; at another place in that line it is text");
        }
    }

    /// <summary>
    ///     Finds the next line that starts with a tag prefix outside a comment, following the comments with the rules
    ///     of <see cref="RawLines.ScanComments"/>: a tag inside a block comment or after a line comment's apostrophe is text of
    ///     the comment, not a tag. No comment starts in a pause.
    /// </summary>
    /// <param name="lines">The line table.</param>
    /// <param name="from">The first line index to look at.</param>
    /// <param name="prefix">The tag prefix (<c>@start</c> or <c>@end</c>).</param>
    /// <param name="inComment">Whether a block comment is open at <paramref name="from"/>; updated past the line found (or the last line).</param>
    /// <param name="openedAt">The line index that last opened a block comment; updated as lines are scanned.</param>
    /// <returns>The index of the tag line, or -1 when there is none.</returns>
    internal static int FindTag(SourceLines lines, int from, string prefix, ref bool inComment, ref int openedAt)
    {
        var isPaused = false;
        for (var i = from; i < lines.Count; i++)
        {
            var line = lines.LineText(i);
            var isTag = !inComment && TagOf(line, prefix) is not null;
            var wasInComment = inComment;

            // (A comment may start after the tag)
            isPaused |= !inComment && RawLines.IsPause(line);
            if (!isPaused)
            {
                RawLines.ScanComments(isTag ? line.TrimStart()[(prefix.Length + TagOf(line, prefix)!.Length)..] : line, 0, ref inComment, null);
            }

            isPaused = isPaused && !RawLines.IsUnpause(line);
            if (inComment && !wasInComment)
            {
                openedAt = i;
            }

            if (isTag)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Reads the tag of a line that starts (after white space) with a prefix such as <c>@start</c>.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns>The letters after the prefix in lowercase (possibly empty), or null when the line does not start with it.</returns>
    internal static string? TagOf(string line, string prefix)
    {
        var text = line.AsSpan().TrimStart();
        if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var rest = text[prefix.Length..];
        var length = 0;
        while (length < rest.Length && char.IsAsciiLetter(rest[length]))
        {
            length++;
        }

        return rest[..length].ToString().ToLowerInvariant();
    }

    /// <summary>
    ///     Counts the white space at the start of a line.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The number of leading white-space characters.</returns>
    private static int Indent(string line)
    {
        var i = 0;
        while (i < line.Length && char.IsWhiteSpace(line[i]))
        {
            i++;
        }

        return i;
    }
}
