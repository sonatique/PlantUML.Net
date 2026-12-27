// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <content>
///     The member compartments of the boxes (PlantUML's <c>BodierLikeClassOrObject.getBody</c>,
///     <c>MethodsOrFieldsArea</c>, <c>BodyEnhanced1</c>, <c>TextBlockLineBefore</c>, <c>UHorizontalLine</c>, and
///     <c>VisibilityModifier</c>).
/// </content>
internal static partial class ClassRenderer
{
    /// <summary>
    ///     Builds the compartments of a class box: the fields and the methods, or the blocks between the separators of
    ///     a body that has separators, trees, or tables.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <returns>The compartments from the top; none when both are hidden.</returns>
    private static List<Compartment> ClassCompartments(Painter painter, ClassPortions portions)
    {
        var body = painter.Entity.Body;
        if (body.Any(ClassBody.StartsBlock))
        {
            return portions.Fields || portions.Methods ? Blocks(painter, ClassBody.Shown(body, portions.HiddenMembers), methodsByLine: true) : [];
        }

        var (fields, methods) = ClassBody.Split(body, portions.HiddenMembers);
        var result = new List<Compartment>();
        if (portions.Fields)
        {
            result.Add(MeasureCompartment(painter, '\0', null, fields.Select(f => (f, false))));
        }

        if (portions.Methods)
        {
            result.Add(MeasureCompartment(painter, '\0', null, methods.Select(m => (m, true))));
        }

        return result;
    }

    /// <summary>
    ///     Splits a body into the blocks between its separators, its trees and its tables (<c>BodyEnhanced1</c>, first
    ///     block below a plain line). Lines of trees and tables that follow each other are a block without a line, which
    ///     has margins when it starts with a table without blanks before it; the block after it has no line.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="body">The body lines.</param>
    /// <param name="methodsByLine">Whether a line with parentheses is a method (classes), or every line is a field (objects).</param>
    /// <returns>The blocks.</returns>
    private static List<Compartment> Blocks(Painter painter, IReadOnlyList<string> body, bool methodsByLine)
    {
        var result = new List<Compartment>();
        var separator = '_';
        string? title = null;
        var lines = new List<(string, bool)>();
        for (var i = 0; i < body.Count; i++)
        {
            var line = body[i];
            if (ClassBody.IsTreeOrTable(line))
            {
                result.Add(MeasureCompartment(painter, separator, title, lines));
                (separator, title, lines) = (' ', null, []);
                var tree = body.Skip(i).TakeWhile(ClassBody.IsTreeOrTable).ToList();
                var indent = line[..^line.TrimStart().Length];
                var text = tree.Select(l => l.StartsWith(indent, StringComparison.Ordinal) ? l[indent.Length..] : l);
                var block = painter.Layout(SourceStatement.JoinLines(text), painter.TreeStyle);
                var isTable = TextLayout.IsTable(line);
                result.Add(new Compartment(separator, null, [new MemberRow(null, MemberVisibility.None, false, block)], 0, 0) { MarginX = isTable ? 10 : 0, Below = isTable ? 5 : 0 });
                i += tree.Count - 1;
                continue;
            }

            if (ClassBody.IsSeparator(line))
            {
                result.Add(MeasureCompartment(painter, separator, title, lines));
                (separator, title, lines) = (line[0], ClassBody.SeparatorTitle(line), []);
                continue;
            }

            lines.Add((line, methodsByLine && ClassBody.IsMethod(line)));
        }

        result.Add(MeasureCompartment(painter, separator, title, lines));
        return result;
    }

    /// <summary>
    ///     Measures a compartment: its members (with a column for the visibility icons when one of them has a
    ///     visibility and the icons are drawn) and its optional title.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="separator">The kind of its line: <c>\0</c> as the outline, <c>_</c> plain, <c>-</c>, <c>.</c>, <c>=</c>, or a blank for no line.</param>
    /// <param name="title">The title written in the separator, or null.</param>
    /// <param name="lines">The member lines with whether each one is a method.</param>
    /// <returns>The compartment.</returns>
    private static Compartment MeasureCompartment(Painter painter, char separator, string? title, IEnumerable<(string Line, bool IsMethod)> lines)
    {
        var iconSize = painter.Theme.ClassAttributeIconSize;
        var rows = new List<MemberRow>();

        // (as in PlantUML, the diagrams between the members stand below them)
        foreach (var (line, isMethod) in lines.OrderBy(l => NestedDiagrams.IndexOf(l.Line) is not null))
        {
            if (NestedDiagrams.IndexOf(line) is not null)
            {
                rows.Add(new MemberRow(null, MemberVisibility.None, false, painter.Layout(line, painter.MemberStyle)));
                continue;
            }

            var member = ClassMember.Parse(line);
            var shown = iconSize == 0 ? ClassMember.CharacterOf(member.Visibility) + member.Text : member.Text;
            var text = painter.Layout(shown, painter.MemberStyle, member.IsAbstract, TextMode.NoUnderscores);
            rows.Add(new MemberRow(line, member.Visibility, isMethod, member.IsStatic ? Underlined(text) : text));
        }

        var icons = iconSize > 0 && rows.Any(r => r.Visibility != MemberVisibility.None);
        var titleBlock = title is null ? null : painter.Layout(title, painter.MemberStyle);
        return new Compartment(separator, titleBlock, rows, icons ? painter.Theme.CircledCharacterRadius + 3 : 0, icons ? iconSize : 0);
    }

    /// <summary>
    ///     Draws a compartment: its line (split around its title), its title, and its members with their icons.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="compartment">The compartment.</param>
    /// <param name="x">The left of the box.</param>
    /// <param name="top">The top of the compartment.</param>
    /// <param name="width">The width of the box.</param>
    /// <returns>The items.</returns>
    private static IEnumerable<SceneItem> DrawCompartment(Painter painter, Compartment compartment, double x, double top, double width)
    {
        // The line starts and ends 1 inside the box; a title splits it in two halves around the centered title
        var titleHeight = compartment.Title?.Height ?? 0;
        var lineY = top + (titleHeight / 2);
        var (lineWidth, dash) = compartment.Separator switch
        {
            '-' or '=' => (1.0, (IReadOnlyList<double>?)null),
            '.' => (1.0, [1, 2]),
            '_' => (painter.Skin.LineWidth, null),
            _ => (painter.Style.LineWidth, painter.Style.Dash),
        };
        var (start, end) = (x + 1, x + width - 1);
        var spans = new List<(double From, double To)>();
        if (compartment.Separator == ' ')
        {
            // A tree, a table, and the members after them have no line above them
        }
        else if (compartment.Title is { } title)
        {
            var half = (end - start - title.Width) / 2;
            spans.Add((start, start + half));
            spans.Add((end - half, end));
        }
        else
        {
            spans.Add((start, end));
        }

        foreach (var offset in compartment.Separator == '=' ? new[] { 0.0, 2.0 } : [0.0])
        {
            foreach (var (from, to) in spans)
            {
                yield return painter.Path(SceneShapes.Line(from, lineY + offset, to, lineY + offset), "class-separator", null, painter.Stroke(lineWidth, dash));
            }
        }

        if (compartment.Title is { } drawnTitle)
        {
            foreach (var item in painter.DrawText(drawnTitle, start + ((end - start - drawnTitle.Width) / 2), lineY - (titleHeight / 2) - 0.5, TextAlign.Left, "class-separator-title"))
            {
                yield return item;
            }
        }

        // The members, below the line's margin (half the title below it when there is a title)
        var y = top + compartment.RowsTop;
        var areaX = x + compartment.MarginX;
        foreach (var row in compartment.Rows)
        {
            var height = compartment.RowHeight(row);
            if (compartment.IconColumn > 0 && row.Visibility != MemberVisibility.None)
            {
                yield return Icon(row.Visibility, row.IsMethod || row.Visibility == MemberVisibility.Mandatory, areaX, y + 2 + ((height - (compartment.IconSize + 1)) / 2), compartment.IconSize)
                    with { Id = painter.Id };
            }

            foreach (var item in painter.DrawText(row.Text, areaX + compartment.IconsOf(row), y + ((height - row.Text.Height) / 2), TextAlign.Left, "class-member"))
            {
                yield return item;
            }

            y += height;
        }
    }

    /// <summary>
    ///     Finds the row of the member that a text names, with its icon: the line of the body that is most like the text
    ///     (<c>BodierAbstract.getBestMatch</c>), when it is drawn.
    /// </summary>
    /// <param name="member">The text.</param>
    /// <param name="body">The lines of the body.</param>
    /// <param name="compartments">The compartments from the top.</param>
    /// <param name="top">The top of the first compartment.</param>
    /// <returns>The row, or null.</returns>
    private static SceneRect? MemberRowOf(string member, List<string> body, List<Compartment> compartments, double top)
    {
        var line = body.MinBy(l => DistanceTo(l, member));
        if (line is null || DistanceTo(line, member) == long.MaxValue)
        {
            return null;
        }

        foreach (var compartment in compartments)
        {
            var y = top + compartment.RowsTop;
            foreach (var row in compartment.Rows)
            {
                var height = compartment.RowHeight(row);
                if (row.Line == line)
                {
                    return new SceneRect(compartment.MarginX, y, compartment.IconColumn + row.Text.Width, height);
                }

                y += height;
            }

            top += compartment.Height;
        }

        return null;
    }

    /// <summary>
    ///     Finds the rows that the ends of links name (<c>MethodsOrFieldsArea.getPorts</c>): each row stands for the longest
    ///     name in its text, and each name has the first row where it is a whole word, else the first one that holds it.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <param name="compartments">The compartments from the top.</param>
    /// <param name="top">The top of the first compartment.</param>
    /// <param name="width">The width of the entity.</param>
    /// <returns>The rows by name.</returns>
    private static Dictionary<string, SceneRect> RowsOfLinks(IReadOnlyCollection<string> names, List<Compartment> compartments, double top, double width)
    {
        var rows = new List<(string Text, SceneRect Box)>();
        foreach (var compartment in compartments)
        {
            var y = top + compartment.RowsTop;
            foreach (var row in compartment.Rows)
            {
                var height = compartment.RowHeight(row);
                if (row.Line is { } line)
                {
                    rows.Add((ClassMember.Parse(line).Text, new SceneRect(0, y, width, height)));
                }

                y += height;
            }

            top += compartment.Height;
        }

        var found = new Dictionary<string, (bool IsWord, SceneRect Box)>(StringComparer.Ordinal);
        var longest = names.Where(n => n.Length > 0).OrderByDescending(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).ToList();
        foreach (var (text, box) in rows)
        {
            if (longest.Find(n => text.Contains(n, StringComparison.Ordinal)) is { } name)
            {
                Keep(name, text, box);
            }
        }

        // (PlantUML has no row for a name that only stands in rows with a longer one, and links the entity)
        foreach (var name in longest.Where(n => !found.ContainsKey(n)))
        {
            foreach (var (text, box) in rows.Where(r => r.Text.Contains(name, StringComparison.Ordinal)))
            {
                Keep(name, text, box);
            }
        }

        return found.ToDictionary(f => f.Key, f => f.Value.Box, StringComparer.Ordinal);

        void Keep(string name, string text, SceneRect box)
        {
            var isWord = HoldsWord(text, name);
            if (!found.TryGetValue(name, out var known) || (isWord && !known.IsWord))
            {
                found[name] = (isWord, box);
            }
        }
    }

    /// <summary>
    ///     Decides whether a text holds a name that no letter, digit or underscore continues.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="name">The name; not empty.</param>
    /// <returns>True when it does.</returns>
    private static bool HoldsWord(string text, string name)
    {
        static bool Continues(char a, char b) => (char.IsLetterOrDigit(a) || a == '_') && (char.IsLetterOrDigit(b) || b == '_');
        for (var at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            var end = at + name.Length;
            if ((at == 0 || !Continues(text[at - 1], name[0])) && (end == text.Length || !Continues(name[^1], text[end])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Tells how much a line differs from a text in it, by PlantUML's weights: a letter before the text counts most,
    ///     then a letter or digit that continues its last word, then what comes after, then any other character before it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="text">The text.</param>
    /// <returns>The sum, or <see cref="long.MaxValue"/> when the text is not in the line.</returns>
    private static long DistanceTo(string line, string text)
    {
        var at = line.IndexOf(text, StringComparison.Ordinal);
        if (at < 0)
        {
            return long.MaxValue;
        }

        var after = line.AsSpan(at + text.Length);
        var letters = 0;
        while (letters < after.Length && (char.IsLetterOrDigit(after[letters]) || after[letters] == '_'))
        {
            letters++;
        }

        return line.Take(at).Sum(c => char.IsLetter(c) ? 1_000_000_000L : 1) + (letters * 1_000_000L) + ((after.Length - letters) * 1_000L);
    }

    /// <summary>
    ///     Builds the icon of a visibility (<c>VisibilityModifier.drawInternal</c>): a square (private), a diamond
    ///     (protected), a triangle (package), or a circle (public, and black for mandatory), hollow for a field and
    ///     filled for a method or a class. The labels of links have it too.
    /// </summary>
    /// <param name="visibility">The visibility.</param>
    /// <param name="filled">Whether the icon is filled.</param>
    /// <param name="x">The left of the icon.</param>
    /// <param name="y">The top of the icon.</param>
    /// <param name="iconSize">The icon size (<c>classAttributeIconSize</c>).</param>
    /// <returns>The icon.</returns>
    internal static ScenePath Icon(MemberVisibility visibility, bool filled, double x, double y, double iconSize)
    {
        var size = (int)iconSize;
        size -= size % 2;
        var (line, back) = IconColors(visibility);
        var d = size - 2;
        IReadOnlyList<SceneSegment> shape = visibility switch
        {
            MemberVisibility.Private => SceneShapes.Rect(x + 2, y + 2, size - 4, size - 4),
            MemberVisibility.Protected => SceneShapes.Polygon((x + 1 + (d / 2.0), y), (x + 1 + d, y + (d / 2.0)), (x + 1 + (d / 2.0), y + d), (x + 1, y + (d / 2.0))),
            MemberVisibility.Package => SceneShapes.Polygon((x + 1 + (d / 2.0), y + 1), (x + 1, y + d - 1), (x + 1 + d, y + d - 1)),
            _ => SceneShapes.Ellipse(x + 2 + ((size - 4) / 2.0), y + 2 + ((size - 4) / 2.0), (size - 4) / 2.0, (size - 4) / 2.0),
        };
        return new ScenePath(shape) { Role = "class-icon", Fill = filled ? back : null, Stroke = new SceneStroke(line, 1) };
    }

    /// <summary>
    ///     Underlines every run of a block (a static member), also in a table.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>The underlined block.</returns>
    private static TextBlock Underlined(TextBlock block)
    {
        return block with { Lines = block.Lines.Select(l => l with { Runs = Lined(l.Runs), Marks = l.Marks.Select(m => m is SceneText text ? text with { Runs = Lined(text.Runs) } : m).ToList() }).ToList() };

        static List<SceneTextRun> Lined(IReadOnlyList<SceneTextRun> runs) => runs.Select(r => r with { Underline = true }).ToList();
    }

    /// <summary>
    ///     One member row of a compartment.
    /// </summary>
    /// <param name="Line">The line of the body, or null for a tree, a table, or a nested diagram.</param>
    /// <param name="Visibility">The visibility.</param>
    /// <param name="IsMethod">Whether the member is a method (its icon is filled).</param>
    /// <param name="Text">The laid-out text.</param>
    private sealed record MemberRow(string? Line, MemberVisibility Visibility, bool IsMethod, TextBlock Text);

    /// <summary>
    ///     A measured compartment: its line kind, its title, its rows, and the icon column.
    /// </summary>
    /// <param name="Separator">The kind of its line.</param>
    /// <param name="Title">The title, or null.</param>
    /// <param name="Rows">The member rows.</param>
    /// <param name="IconColumn">The width of the icon column (the circle radius plus 3), or zero without icons.</param>
    /// <param name="IconSize">The icon size, or zero without icons.</param>
    private sealed record Compartment(char Separator, TextBlock? Title, IReadOnlyList<MemberRow> Rows, double IconColumn, double IconSize)
    {
        /// <summary>Gets the space at the left and the right of the members.</summary>
        public double MarginX { get; init; } = ClassRenderer.MarginX;

        /// <summary>Gets the space above and below the members, which only a line needs.</summary>
        public double MarginY => Separator == ' ' ? 0 : ClassRenderer.MarginY;

        /// <summary>Gets the top of the first row in the compartment.</summary>
        public double RowsTop => Title?.Height ?? MarginY;

        /// <summary>Gets the space below a table.</summary>
        public double Below { get; init; }

        /// <summary>Gets the width of the members.</summary>
        public double AreaWidth => Rows.Count == 0 ? 0 : Rows.Max(r => IconsOf(r) + r.Text.Width);

        /// <summary>Gets the height of the members: as in PlantUML that of their texts, also where an icon is taller.</summary>
        public double AreaHeight => Rows.Sum(row => row.Text.Height);

        /// <summary>Gets the width of the compartment with its margins.</summary>
        public double Width => Title is null ? AreaWidth + (2 * MarginX) : Math.Max(AreaWidth + (2 * MarginX), Title.Width + 8);

        /// <summary>Gets the height of the compartment with its margins and title.</summary>
        public double Height => Title is null
            ? AreaHeight + (2 * MarginY) + Below
            : (Title.Height / 2) + Math.Max((Title.Height / 2) + AreaHeight + MarginY, Title.Height);

        /// <summary>
        ///     Gets the room for the icons before a row; a nested diagram has none.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The width.</returns>
        public double IconsOf(MemberRow row) => row.Line is null ? 0 : IconColumn;

        /// <summary>
        ///     Gets the height of a row: its text, or the icon (its size plus 1, a member without a visibility 1) when it
        ///     is taller.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The height.</returns>
        public double RowHeight(MemberRow row)
        {
            if (IconColumn <= 0)
            {
                return row.Text.Height;
            }

            var icon = row.Visibility == MemberVisibility.None ? 1 : IconSize + 1;
            return Math.Max(icon, row.Text.Height);
        }
    }
}
