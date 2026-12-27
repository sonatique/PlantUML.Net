// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Styling;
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
    ///     The skin parameters that PlantUML hands on to a nested diagram. The ones that set a style, such as colors and
    ///     fonts, stay with the diagram that has them.
    /// </summary>
    private static readonly HashSet<string> Inherited = new(StringComparer.OrdinalIgnoreCase)
    {
        "circledCharacterRadius", "classAttributeIconSize", "footbox", "maxMessageSize", "nodesep", "ranksep",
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
    public static PreprocessedSource TakeOut(DiagramBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var source = block.Statements;
        if (block.Tag is not (null or "uml") || !source.Any(s => KindOf(s.Text) is not null))
        {
            return new PreprocessedSource(block);
        }

        var statements = new List<SourceStatement>();
        var nested = new List<DiagramBlock>();
        var inAction = false;
        for (var i = 0; i < source.Count; i++)
        {
            var statement = source[i];
            inAction = inAction ? !DiagramDetector.EndsAction(statement.Text) : DiagramDetector.OpensAction(statement.Text);
            if (KindOf(statement.Text) is not { } kind)
            {
                statements.Add(statement);
                continue;
            }

            var end = EndOf(source.Count, i, n => source[n].Text, inAction);
            if (end < 0)
            {
                throw SvekSyntax.Error($"the diagram that starts with '{statement.Text}' has no '{Closer}'", statement.Location, $"close it with a line '{Closer}'");
            }

            // (the first line of an action has its colon, and the last one its semicolon)
            inAction = inAction && !DiagramDetector.EndsAction(source[end].Text);
            var text = string.Create(
                CultureInfo.InvariantCulture,
                $"{(statement.Text[0] == ':' ? ":" : string.Empty)}{Opener}{Mark}{nested.Count}{Mark}{source[end].Text[Closer.Length..]}");
            nested.Add(new DiagramBlock(kind, statement.Location, source.Skip(i + 1).Take(end - i - 1).ToList()));
            statements.Add(new SourceStatement(text, Enumerable.Repeat(statement.OriginOf(0), text.Length + 1).ToArray(), statement.Lines, statement.Indent));
            i = end;
        }

        return new PreprocessedSource(block with { Statements = statements }) { Nested = nested };
    }

    /// <summary>
    ///     Finds the skin parameters of a diagram that hold in the diagrams in its texts too, wherever they stand.
    /// </summary>
    /// <param name="block">The diagram.</param>
    /// <returns>The last statement for each parameter.</returns>
    public static List<SourceStatement> SettingsOf(DiagramBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return block.Statements
            .Where(s => SkinParams.IsSkinParam(s.Text))
            .GroupBy(s => s.Text.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Where(g => Inherited.Contains(g.Key))
            .Select(g => g.Last())
            .ToList();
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
    ///     Finds a nested diagram in the lines of a text that is one statement, which <c>\n</c> divides.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="start">The index of the line that may open one.</param>
    /// <returns>The index of the line that closes it, or -1 when the lines are a text.</returns>
    public static int EndOf(List<string> lines, int start)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var line = lines[start].Trim();

        // (the colon before a whole statement is that of an action, and here it is text)
        return line.StartsWith(':') || KindOf(line) is null ? -1 : EndOf(lines.Count, start, n => lines[n].Trim(), inAction: false);
    }

    /// <summary>
    ///     Reads the lines that <see cref="EndOf(List{string}, int)"/> finds.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="start">The index of the line that opens the diagram.</param>
    /// <param name="end">The index of the line that closes it.</param>
    /// <returns>The diagram, whose locations are those of the lines alone.</returns>
    /// <exception cref="PlantUmlException">Thrown when the lines are no diagram.</exception>
    public static DiagramBlock Read(List<string> lines, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var source = Preprocessor.Run(string.Join('\n', lines[(start + 1)..end]), PlantUmlLimits.Default, default);
        return source.Block with { Tag = KindOf(lines[start].Trim()) };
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
    /// <returns>The tag of the kind, or null when the line opens none.</returns>
    private static string? KindOf(string line)
    {
        var text = line.StartsWith(':') ? line[1..] : line;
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
        var depth = 0;
        for (var i = start; i < count; i++)
        {
            var text = textOf(i);
            depth += KindOf(text) is not null ? 1
                : text == Closer || ((inAction || depth > 1) && text.StartsWith(Closer + DiagramDetector.ActionCloser, StringComparison.Ordinal)) ? -1 : 0;
            if (depth == 0)
            {
                return i;
            }
        }

        return -1;
    }
}
