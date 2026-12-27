// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     Finds the diagrams inside the texts of a diagram: the lines from <c>{{</c> up to <c>}}</c>.
/// </summary>
/// <remarks>
///     As in PlantUML, a nested diagram is a part of a text (a note, a title, the body of a class, ...), and nothing in it
///     ends that text. So its lines are taken out before the diagram is read, and one line with a mark takes their place.
///     <see cref="Scenegraph.TextLayout"/> draws the diagram where it finds the mark. The class is stateless and safe for
///     concurrent use.
/// </remarks>
internal static class NestedDiagrams
{
    /// <summary>What opens a nested diagram, alone on its line or with the name of its kind.</summary>
    private const string Opener = "{{";

    /// <summary>What closes a nested diagram, alone on its line.</summary>
    private const string Closer = "}}";

    /// <summary>The character that marks the place of a nested diagram. No text that is read has it.</summary>
    private const char Mark = '\uFDEF';

    /// <summary>The kinds that PlantUML reads after the opener.</summary>
    private static readonly HashSet<string> Kinds = new(StringComparer.Ordinal)
    {
        "uml", "board", "chart", "chen", "chronology", "creole", "ditaa", "ebnf", "files", "gantt", "json", "mindmap",
        "nwdiag", "packetdiag", "regex", "salt", "wbs", "wire", "yaml",
    };

    /// <summary>
    ///     Removes the character of the marks from a text of the user.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, as long as before.</returns>
    public static string WithoutMarks(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace(Mark, '\uFFFD');
    }

    /// <summary>
    ///     Takes the nested diagrams out of the statements of a diagram.
    /// </summary>
    /// <param name="block">The diagram.</param>
    /// <returns>The diagram with a mark for each nested one, and the nested ones.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a nested diagram is not closed.</exception>
    public static DiagramBlock TakeOut(DiagramBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var source = block.Statements;
        if (block.Tag is not (null or "uml") || !source.Any(s => KindOf(s.Text, isText: false) is not null))
        {
            return block;
        }

        // (the marks that a nested diagram has already keep their numbers)
        var statements = new List<SourceStatement>();
        var nested = new List<DiagramBlock>(block.Nested);
        var open = new OpenText();
        for (var i = 0; i < source.Count; i++)
        {
            var statement = source[i];
            var kind = KindOf(statement.Text, open.IsOpen);
            open.Read(statement.Text);
            if (kind is null)
            {
                statements.Add(statement);
                continue;
            }

            var end = EndOf(source.Count, i, n => source[n].Text, open.IsAction);
            if (end < 0)
            {
                throw SvekSyntax.Error($"the diagram that starts with '{statement.Text}' has no '{Closer}'", statement.Location, $"close it with a line '{Closer}'");
            }

            // (the first line of an action has its colon, and the last one its semicolon)
            open.Read(source[end].Text);
            var text = string.Create(
                CultureInfo.InvariantCulture,
                $"{(statement.Text[0] == ':' ? ":" : string.Empty)}{Opener}{Mark}{nested.Count}{Mark}{source[end].Text[Closer.Length..]}");
            nested.Add(new DiagramBlock(kind, statement.Location, source.Skip(i + 1).Take(end - i - 1).ToList()));
            statements.Add(new SourceStatement(text, Enumerable.Repeat(statement.OriginOf(0), text.Length + 1).ToArray(), statement.Lines, statement.Indent));
            i = end;
        }

        return block with { Statements = statements, Nested = nested };
    }

    /// <summary>
    ///     Reads a line of a text as the mark of a nested diagram.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The index of the diagram, or null.</returns>
    public static int? IndexOf(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var text = line.AsSpan().Trim();
        return text.Length > Opener.Length + 2 && text[Opener.Length] == Mark && text[^1] == Mark
            ? int.Parse(text[(Opener.Length + 1)..^1], NumberStyles.None, CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>
    ///     Decides whether a line has the mark of a nested diagram, anywhere.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True when it has one.</returns>
    public static bool HasMark(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Contains(Mark);
    }

    /// <summary>
    ///     Finds a nested diagram in the lines of a text that is one statement, which <c>\n</c> divides.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="start">The index of the line that may open one.</param>
    /// <returns>The index of the line that closes it, or -1 when the lines are a text.</returns>
    public static int EndOf(List<string> lines, int start)
    {
        ArgumentNullException.ThrowIfNull(lines);

        // (a text of many openers and no closer is read once for each)
        return KindOf(lines[start].Trim(), isText: true) is null || lines.FindLastIndex(line => line.AsSpan().Trim().SequenceEqual(Closer)) < start ? -1
            : EndOf(lines.Count, start, n => lines[n].Trim(), inAction: false);
    }

    /// <summary>
    ///     Reads the lines that <see cref="EndOf(List{string}, int)"/> finds.
    /// </summary>
    /// <param name="block">The diagram that has the text.</param>
    /// <param name="location">The location of the text.</param>
    /// <param name="lines">The lines.</param>
    /// <param name="start">The index of the line that opens the diagram.</param>
    /// <param name="end">The index of the line that closes it.</param>
    /// <returns>The diagram, and whether its locations are those of the source, or of the lines alone.</returns>
    /// <exception cref="PlantUmlException">Thrown when the lines are no diagram.</exception>
    public static (DiagramBlock Diagram, bool IsLocated) Read(DiagramBlock block, PlantUmlLocation location, List<string> lines, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(lines);
        var opener = lines[start].Trim();
        var tag = KindOf(opener, isText: true);

        // The text can begin on the line of its statement (component C [{{), and the diagram has lines of its own then.
        // This is the statement that made the element, or a later one: only their order in the diagram tells it, because
        // the lines of a procedure or a file can go backwards
        var source = block.Statements;
        var count = end - start - 1;
        int? first = null;
        for (var i = 0; i + count + 1 < source.Count; i++)
        {
            if (source[i].Text.EndsWith(opener, StringComparison.Ordinal)
                && source[i + count + 1].Text.StartsWith(Closer, StringComparison.Ordinal)
                && Enumerable.Range(1, count).All(n => source[i + n].Text == lines[start + n].Trim())
                && i >= (first ??= source.TakeWhile(s => LineOf(s.Location) != LineOf(location)).Count()))
            {
                return (new DiagramBlock(tag, source[i].Locate(source[i].Text.Length - opener.Length), source.Skip(i + 1).Take(count).ToList()) { Nested = block.Nested }, true);
            }
        }

        var alone = Preprocessor.Run(string.Join('\n', lines[(start + 1)..end]), PlantUmlLimits.Default, default);
        return (alone.Block with { Tag = tag, Nested = block.Nested }, false);

        static (int, string?, int?) LineOf(PlantUmlLocation place) => (place.Line, place.InFile?.Name, place.InFile?.Line);
    }

    /// <summary>
    ///     Replaces the marks in a text that is shown as it is.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with <c>{{ }}</c> in place of each mark.</returns>
    public static string Shown(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!text.Contains(Mark))
        {
            return text;
        }

        var parts = text.Split(Mark);
        return string.Concat(parts.Select((part, i) => i % 2 == 0 ? part : " " + Closer));
    }

    /// <summary>
    ///     Gets the kind of the nested diagram that a line opens.
    /// </summary>
    /// <param name="line">The line, trimmed.</param>
    /// <param name="isText">Whether the line is one of a text. A statement can begin an action with the diagram (<c>:{{</c>).</param>
    /// <returns>The tag of the kind, or null when the line opens none.</returns>
    private static string? KindOf(string line, bool isText)
    {
        var text = !isText && line.StartsWith(':') ? line[1..] : line;
        return !text.StartsWith(Opener, StringComparison.Ordinal) ? null
            : text.Length == Opener.Length ? "uml"
            : Kinds.Contains(text[Opener.Length..]) ? text[Opener.Length..] : null;
    }

    /// <summary>
    ///     Finds the line that closes a nested diagram. Nested ones in it are closed before it.
    /// </summary>
    /// <param name="count">The number of lines.</param>
    /// <param name="start">The index of the line that opens it.</param>
    /// <param name="textOf">Gets a line, trimmed.</param>
    /// <param name="inAction">Whether the diagram is in the text of an action, which may end on the same line.</param>
    /// <returns>The index, or -1.</returns>
    private static int EndOf(int count, int start, Func<int, string> textOf, bool inAction)
    {
        // The open diagrams, each with whether it is in an action, and the text that is open in it
        var open = new Stack<(bool InAction, OpenText Text)>([(inAction, new OpenText())]);
        for (var i = start + 1; i < count; i++)
        {
            var text = textOf(i);

            // (in '}};b;' the text of the action goes on, so that is no end of a diagram)
            if (text == Closer || (open.Peek().InAction && text.StartsWith(Closer, StringComparison.Ordinal) && DiagramDetector.EndOfAction(text, out _) == Closer.Length))
            {
                open.Pop();
                if (open.Count == 0)
                {
                    return i;
                }
            }

            // (only a colon before the braces opens a text around the diagram)
            var around = open.Peek().Text;
            var opens = KindOf(text, around.IsOpen) is not null;
            if (!opens || text.StartsWith(':'))
            {
                around.Read(text);
            }

            if (opens)
            {
                open.Push((around.IsAction, new OpenText()));
            }
        }

        return -1;
    }

    /// <summary>
    ///     Follows the lines of a diagram, and tells the ones of a text over several lines from the statements. It is used
    ///     by one reading on one thread.
    /// </summary>
    private sealed class OpenText
    {
        /// <summary>What closes the text, or null outside one.</summary>
        private string? _closer;

        /// <summary>The number of blocks that are open in the text.</summary>
        private int _depth;

        /// <summary>The line before.</summary>
        private string _previous = string.Empty;

        /// <summary>
        ///     Gets a value indicating whether the next line is one of a text.
        /// </summary>
        public bool IsOpen => _closer is not null;

        /// <summary>
        ///     Gets a value indicating whether the text is that of an action, which can end on the line that closes a
        ///     diagram.
        /// </summary>
        public bool IsAction => _closer == DiagramDetector.ActionCloser;

        /// <summary>
        ///     Reads the next line.
        /// </summary>
        /// <param name="line">The line, trimmed.</param>
        public void Read(string line)
        {
            if (_closer is null)
            {
                (_closer, _depth) = (DiagramDetector.TextCloser(line, _previous), 0);
            }
            else if (DiagramDetector.ClosesBlock(line, _closer, ref _depth))
            {
                _closer = null;
            }

            _previous = line;
        }
    }
}
