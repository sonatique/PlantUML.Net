// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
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
}

/// <summary>
///     Prepares a PlantUML text for detection and parsing: finds the diagram block, removes the comments, joins
///     continued lines, and applies the supported subset of the PlantUML preprocessor, keeping the original location of
///     every character.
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
///         <b>Directives.</b> <c>!define NAME [value]</c> (no parameters), <c>!undef NAME</c>, <c>!$name = value</c> and
///         <c>!$name ?= value</c> (a quoted text, a number or another variable) are applied: every later <c>$name</c> and
///         every later <c>NAME</c> on word boundaries is replaced, once (a substituted value is not expanded again; the
///         names in the value of a <c>!define</c> are replaced when its line is read).
///         An include, in every form, is refused at its line, because a diagram reads no file. <c>!pragma</c> and
///         <c>!assume</c> stay statements (<see cref="CommonStatements"/> reads them). Every other
///         directive (<c>!theme</c>, <c>!if</c>, <c>!function</c>, ...) and a built-in function call
///         (<c>%date()</c>, ...) is refused.
///     </para>
///     <para>
///         <b>Limits.</b> The original text may be at most <see cref="SourceLengthFactor"/> times
///         <see cref="PlantUmlLimits.MaxTextSize"/> and the statements at most <see cref="PlantUmlLimits.MaxTextSize"/>;
///         so may the values of all <c>!define</c> lines together.
///         No regular expression runs on the text and no file is read. The class is stateless and safe for concurrent
///         use.
///     </para>
/// </remarks>
internal static class Preprocessor
{
    /// <summary>How many times <see cref="PlantUmlLimits.MaxTextSize"/> the original text may be.</summary>
    public const int SourceLengthFactor = 4;

    /// <summary>The directives that read a file.</summary>
    private static readonly HashSet<string> Includes = new(StringComparer.Ordinal)
    {
        "include", "include_once", "include_many", "includeurl", "includesub", "includedef", "import",
    };

    /// <summary>
    ///     Preprocesses a text.
    /// </summary>
    /// <param name="text">The original text.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The preprocessed source.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the text or its statements are too long, the block has no end tag or is not the only one, or a
    ///     directive is not supported.
    /// </exception>
    public static PreprocessedSource Run(string text, PlantUmlLimits limits, CancellationToken cancellationToken)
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
        var statements = new State(lines, limits).Read(first, end, inComment, cancellationToken);
        return new PreprocessedSource(new DiagramBlock(tag, tagLocation, statements));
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
    private static void ThrowIfOpen(SourceLines lines, bool inComment, int openedAt)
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
    ///     of <see cref="ScanComments"/>: a tag inside a block comment or after a line comment's apostrophe is text of
    ///     the comment, not a tag.
    /// </summary>
    /// <param name="lines">The line table.</param>
    /// <param name="from">The first line index to look at.</param>
    /// <param name="prefix">The tag prefix (<c>@start</c> or <c>@end</c>).</param>
    /// <param name="inComment">Whether a block comment is open at <paramref name="from"/>; updated past the line found (or the last line).</param>
    /// <param name="openedAt">The line index that last opened a block comment; updated as lines are scanned.</param>
    /// <returns>The index of the tag line, or -1 when there is none.</returns>
    private static int FindTag(SourceLines lines, int from, string prefix, ref bool inComment, ref int openedAt)
    {
        for (var i = from; i < lines.Count; i++)
        {
            var line = lines.LineText(i);
            var isTag = !inComment && TagOf(line, prefix) is not null;
            var wasInComment = inComment;

            // (A comment may start after the tag)
            ScanComments(isTag ? line.TrimStart()[(prefix.Length + TagOf(line, prefix)!.Length)..] : line, 0, ref inComment, null);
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
    /// <returns>True when the line is or holds a comment.</returns>
    private static bool ScanComments(string line, int start, ref bool inComment, SourceStatement.Builder? builder)
    {
        var text = line.AsSpan().Trim();
        if (inComment)
        {
            inComment = !text.EndsWith("'/");
            return true;
        }

        var (from, to) = (0, line.Length);
        if (text.StartsWith("/'"))
        {
            var close = line.IndexOf("'/", StringComparison.Ordinal);
            inComment = close < 0;
            if (inComment || (text.Length > 3 && text.EndsWith("'/")))
            {
                return true;
            }

            from = close + 2;
        }
        else if (text.StartsWith("'"))
        {
            return true;
        }
        else if (text.EndsWith("'/") && line.LastIndexOf("/'", StringComparison.Ordinal) is >= 0 and var open)
        {
            to = open;
        }

        var hadComment = from > 0 || to < line.Length;
        for (var i = from; i < to; i++)
        {
            if (EndOfMark(line, i) is { } end && end <= to)
            {
                hadComment = true;
                i = end - 1;
                continue;
            }

            builder?.Append(line[i], start + i);
        }

        return hadComment;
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
        while (end < line.Length && (char.IsAsciiLetterOrDigit(line[end]) || line[end] is '_' or '-'))
        {
            end++;
        }

        return string.CompareOrdinal(line, end, "'''/", 0, 4) == 0 ? end + 4 : null;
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

    /// <summary>
    ///     The state of one preprocessing run: the variables, the macros and the statements read so far.
    /// </summary>
    /// <param name="lines">The line table of the text.</param>
    /// <param name="limits">The limits.</param>
    private sealed class State(SourceLines lines, PlantUmlLimits limits)
    {
        /// <summary>The built-in functions of PlantUML, without the percent sign.</summary>
        private static readonly HashSet<string> BuiltInFunctions = new(StringComparer.Ordinal)
        {
            "and", "backslash", "boolval", "breakline", "call_user_func", "chr", "darken", "date", "dec2hex",
            "dirpath", "dollar", "eval", "false", "feature", "file_exists", "filedate", "filename",
            "filename_no_extension", "function_exists", "get_all_stdlib", "get_all_theme", "get_current_theme",
            "get_json_keys", "get_json_type", "get_stdlib", "get_variable_value", "getenv", "hex2dec", "hsl_color",
            "intval", "invoke_procedure", "is_dark", "is_light", "json_add", "json_key_exists", "json_merge",
            "json_remove", "json_set", "left_align", "lighten", "load_json", "lower", "mod", "n", "nand", "newline",
            "nor", "not", "now", "nxor", "or", "ord", "percent", "random", "retrieve_procedure", "reverse_color",
            "reverse_hsluv_color", "right_align", "set_variable_value", "size", "splitstr", "splitstr_regex",
            "str2json", "string", "strlen", "strpos", "substr", "tab", "true", "upper", "variable_exists", "version",
            "xargs", "xor",
        };

        /// <summary>
        ///     Checks whether a character can be part of a PlantUML identifier.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <returns>True for a letter of any language, a digit, an underscore or a part of an emoji.</returns>
        private static bool IsIdentifierChar(char c) => char.IsLetter(c) || char.IsAsciiDigit(c) || c == '_' || char.IsSurrogate(c);

        /// <summary>
        ///     The values of the variables (<c>!$name = value</c>, with the dollar sign) and of the macros
        ///     (<c>!define NAME value</c>) by name.
        /// </summary>
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        /// <summary>The total length of the values of the macros read so far.</summary>
        private long _defined;

        /// <summary>The statements read so far.</summary>
        private readonly List<SourceStatement> _statements = [];

        /// <summary>The total length of the statements read so far.</summary>
        private long _total;

        /// <summary>Whether a <c>/'</c> comment is open.</summary>
        private bool _inComment;

        /// <summary>
        ///     Reads the lines of a block into statements.
        /// </summary>
        /// <param name="first">The first line index of the block's content.</param>
        /// <param name="end">The index after its last line.</param>
        /// <param name="inComment">Whether the content starts inside a block comment.</param>
        /// <param name="cancellationToken">A token that stops the work.</param>
        /// <returns>The statements.</returns>
        public List<SourceStatement> Read(int first, int end, bool inComment, CancellationToken cancellationToken)
        {
            _inComment = inComment;
            var statement = new SourceStatement.Builder();
            var continued = false;
            for (var i = first; i < end; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Strip the comments of the line; a line that is only a comment adds nothing
                var start = lines.StartOf(i);
                var line = lines.LineText(i);
                var lineBuilder = new SourceStatement.Builder();
                var hadComment = ScanComments(line, start, ref _inComment, lineBuilder);
                if (hadComment && lineBuilder.IsBlank && !continued)
                {
                    continue;
                }

                // A trailing backslash continues the statement on the next line; with a blank after it, it is a text
                var trail = lineBuilder.TrimEnd();
                if (trail.Length == 0 && lineBuilder.EndsWithContinuation() && i + 1 < end)
                {
                    lineBuilder.RemoveLast();
                    statement.AppendFrom(lineBuilder);
                    continued = true;
                    continue;
                }

                statement.AppendFrom(lineBuilder);
                Handle(statement.Build(lines, start + line.Length, trail: trail));
                statement = new SourceStatement.Builder();
                continued = false;
            }

            return _statements;
        }

        /// <summary>
        ///     Handles one complete statement: a directive or a diagram statement.
        /// </summary>
        /// <param name="statement">The statement.</param>
        private void Handle(SourceStatement statement)
        {
            // (as in PlantUML, !pragma and !assume are statements, so they are text in a body or a note)
            var name = DirectiveName(statement.Text);
            if (name is not (null or "pragma" or "assume"))
            {
                Directive(statement, name);
                return;
            }

            Add(Substitute(statement));
        }

        /// <summary>
        ///     Gets the original offset of a character of a statement.
        /// </summary>
        /// <param name="statement">The statement.</param>
        /// <param name="index">The index.</param>
        /// <returns>The offset.</returns>
        private static int OffsetOf(SourceStatement statement, int index) => statement.OriginOf(index);

        /// <summary>
        ///     Reads the name of a directive statement.
        /// </summary>
        /// <param name="text">The statement text.</param>
        /// <returns>The directive name in lowercase (<c>$</c> for a variable assignment), or null when it is not one.</returns>
        private static string? DirectiveName(string text)
        {
            if (text.Length < 2 || text[0] != '!')
            {
                return null;
            }

            if (text[1] == '$')
            {
                return "$";
            }

            var length = 1;
            while (length < text.Length && IsIdentifierChar(text[length]))
            {
                length++;
            }

            return length == 1 ? null : text[1..length].ToLowerInvariant();
        }

        /// <summary>
        ///     Applies a directive.
        /// </summary>
        /// <param name="statement">The directive statement.</param>
        /// <param name="name">Its name.</param>
        /// <exception cref="PlantUmlException">Thrown for a directive that is not supported.</exception>
        private void Directive(SourceStatement statement, string name)
        {
            switch (name)
            {
                case "$":
                    Assign(statement, 1);
                    return;
                case "global" or "local" when statement.Text[(name.Length + 1)..].TrimStart().StartsWith('$'):
                    Assign(statement, statement.Text.IndexOf('$', StringComparison.Ordinal));
                    return;
                case "define":
                    Define(statement);
                    return;
                case "undef":
                    var undefined = statement.Text["!undef".Length..].TrimStart();
                    _values.Remove(KeyOf(undefined[..EndOfName(undefined, undefined.StartsWith('$') ? 1 : 0)]));
                    return;
                case "startsub" or "endsub":
                    // The markers of the parts that !includesub takes from a file draw nothing
                    return;
                case "theme":
                    throw new PlantUmlException(
                        PlantUmlDiagnosticCodes.ThemeUnsupported,
                        "'!theme' is not supported",
                        statement.Location,
                        "remove '!theme' and set the look with 'skinparam' statements");
            }

            if (Includes.Contains(name))
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.IncludeUnsupported,
                    $"'!{name}' is refused: a diagram reads no file",
                    statement.Location,
                    "copy what the file holds into the diagram");
            }

            throw Unsupported(statement, $"the preprocessor directive '!{DiagramDetector.Shorten(name)}' is not supported");
        }

        /// <summary>
        ///     Finds the end of a name.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="start">The index of its first letter (after a dollar sign).</param>
        /// <returns>The index after its last letter.</returns>
        private static int EndOfName(string text, int start)
        {
            while (start < text.Length && IsIdentifierChar(text[start]))
            {
                start++;
            }

            return start;
        }

        /// <summary>
        ///     Gets the name that a value has. As in PlantUML, <c>$x</c> and <c>x</c> are one variable, with the name that it
        ///     had first.
        /// </summary>
        /// <param name="name">The name in a directive.</param>
        /// <returns>The other one of the two when only that has a value, otherwise the name.</returns>
        private string KeyOf(string name)
        {
            var other = name.StartsWith('$') ? name[1..] : "$" + name;
            return !_values.ContainsKey(name) && _values.ContainsKey(other) ? other : name;
        }

        /// <summary>
        ///     Applies a variable assignment <c>!$name = value</c> or <c>!$name ?= value</c>.
        /// </summary>
        /// <param name="statement">The statement.</param>
        /// <param name="dollar">The index of the dollar sign.</param>
        private void Assign(SourceStatement statement, int dollar)
        {
            var text = statement.Text;
            var i = EndOfName(text, dollar + 1);
            var name = text[dollar..i];
            var rest = text[i..].TrimStart();
            var conditional = rest.StartsWith("?=", StringComparison.Ordinal);
            if (name.Length == 1 || !(conditional || rest.StartsWith('=')))
            {
                throw Unsupported(statement, "the variable statement is not an assignment of the supported form");
            }

            var value = ReadValue(rest[(conditional ? 2 : 1)..].Trim());
            if (value is null)
            {
                throw Unsupported(statement, "the value of the variable is an expression, which is not supported");
            }

            name = KeyOf(name);
            if (!conditional || !_values.ContainsKey(name))
            {
                _values[name] = value;
            }
        }

        /// <summary>
        ///     Reads the value of an assignment: a quoted text, a number or another variable.
        /// </summary>
        /// <param name="text">The value text.</param>
        /// <returns>The value, or null for an expression this version does not evaluate.</returns>
        private string? ReadValue(string text)
        {
            if (text.Length >= 2 && (text[0] is '"' or '\'') && text[^1] == text[0] && text.IndexOf(text[0], 1) == text.Length - 1)
            {
                return text[1..^1];
            }

            if (text.Length > 0 && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                return text;
            }

            if (text.Length > 1 && text[0] == '$' && EndOfName(text, 1) == text.Length)
            {
                return _values.GetValueOrDefault(KeyOf(text));
            }

            return null;
        }

        /// <summary>
        ///     Applies <c>!define NAME [value]</c>. As in PlantUML, the names in the value are replaced now.
        /// </summary>
        /// <param name="statement">The statement.</param>
        /// <exception cref="PlantUmlException">
        ///     Thrown when the macro has no name or has parameters, its value calls a built-in function, or the values are
        ///     longer than the limit allows.
        /// </exception>
        private void Define(SourceStatement statement)
        {
            var text = statement.Text;
            var i = "!define".Length;
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }

            var nameStart = i;
            i = EndOfName(text, i);
            var name = text[nameStart..i];
            if (name.Length == 0 || (i < text.Length && text[i] == '('))
            {
                throw Unsupported(statement, name.Length == 0
                    ? "the '!define' has no name"
                    : $"the macro '{DiagramDetector.Shorten(name)}' has parameters, which are not supported");
            }

            // (as in PlantUML, a no-break space is a part of the value)
            while (i < text.Length && char.IsWhiteSpace(text[i]) && text[i] is not ('\u00a0' or '\u2007' or '\u202f'))
            {
                i++;
            }

            var written = statement.Slice(i, text.Length - i);
            var read = Substitute(written, isValue: true);
            var value = read.Indent + read.Text + read.Trail;
            _values[KeyOf(name)] = value;

            // (macros that double the one before would fill the memory)
            _defined += value.Length;
            if (_defined > limits.MaxTextSize)
            {
                throw ValuesTooLong(written);
            }
        }

        /// <summary>
        ///     Creates the exception of an unsupported preprocessor construct.
        /// </summary>
        /// <param name="statement">The statement.</param>
        /// <param name="reason">The reason.</param>
        /// <returns>The exception.</returns>
        private static PlantUmlException Unsupported(SourceStatement statement, string reason) =>
            new(
                PlantUmlDiagnosticCodes.PreprocessorUnsupported,
                reason,
                statement.Location,
                "use only !define (without parameters), !undef and !$variable = value");

        /// <summary>
        ///     Replaces the variables and macros of a diagram statement or of the value of a macro.
        /// </summary>
        /// <param name="statement">The statement or the value.</param>
        /// <param name="isValue">Whether it is a value.</param>
        /// <returns>The statement with the substitutions, or the statement itself when nothing changed.</returns>
        /// <exception cref="PlantUmlException">Thrown when the statement calls a built-in function or grows past the size limit.</exception>
        private SourceStatement Substitute(SourceStatement statement, bool isValue = false)
        {
            var text = statement.Text;
            if (text.Length == 0 || (_values.Count == 0 && !text.Contains('%')))
            {
                return statement;
            }

            var builder = new SourceStatement.Builder();
            var changed = false;
            var i = 0;
            while (i < text.Length)
            {
                // A word: a $variable, a macro, or a %function( call. Only a macro needs a word boundary before it, which the
                // end of a line break (\n) is too
                var isSign = text[i] is '$' or '%';
                var j = EndOfName(text, isSign ? i + 1 : i);
                var word = text[i..j];
                if (isSign || i == 0 || !IsIdentifierChar(text[i - 1]) || IsLineBreak(text, i - 1))
                {
                    if (text[i] == '%' && j < text.Length && text[j] == '(' && BuiltInFunctions.Contains(word[1..]))
                    {
                        throw new PlantUmlException(
                            PlantUmlDiagnosticCodes.PreprocessorUnsupported,
                            $"the built-in function '{word}()' is not supported",
                            statement.Locate(i),
                            "write the value in the diagram instead of calling the function");
                    }

                    if (_values.TryGetValue(word, out var value))
                    {
                        // (as in PlantUML, ## beside the name parts it from the letters there, and goes with it)
                        builder.RemoveHashes();
                        builder.AppendInserted(value, OffsetOf(statement, i));
                        if (builder.Length > limits.MaxTextSize)
                        {
                            // Stop here: a long value inserted at every word of a long line would fill the memory
                            throw isValue ? ValuesTooLong(statement) : TooLong();
                        }

                        changed = true;
                        i = string.CompareOrdinal(text, j, "##", 0, 2) == 0 ? j + 2 : j;
                        continue;
                    }
                }

                // Not substituted: copy the word (or the single character) as written; a sign or a line break is no part of
                // a word
                var copyEnd = isSign || IsLineBreak(text, i) ? i + 1 : Math.Max(j, i + 1);
                for (var k = i; k < copyEnd; k++)
                {
                    builder.Append(text[k], OffsetOf(statement, k));
                }

                i = copyEnd;
            }

            return changed ? builder.Build(statement.Lines, OffsetOf(statement, text.Length), statement.Indent, statement.Trail) : statement;
        }

        /// <summary>
        ///     Checks whether a letter is the end of a line break (<c>\n</c>) in a text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="index">The place of the letter.</param>
        /// <returns>True when it is.</returns>
        private static bool IsLineBreak(string text, int index) => index > 0 && text[index] == 'n' && text[index - 1] == '\\';

        /// <summary>
        ///     Adds a diagram statement within the size limit.
        /// </summary>
        /// <param name="statement">The statement.</param>
        /// <exception cref="PlantUmlException">Thrown when the statements are longer than the limit allows.</exception>
        private void Add(SourceStatement statement)
        {
            _total += statement.Text.Length;
            if (_total > limits.MaxTextSize)
            {
                throw TooLong();
            }

            _statements.Add(statement);
        }

        /// <summary>
        ///     Creates the exception of macros whose values are together longer than the limit allows.
        /// </summary>
        /// <param name="value">The value that goes over it.</param>
        /// <returns>The exception.</returns>
        private PlantUmlException ValuesTooLong(SourceStatement value) =>
            new(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"the values of the '!define' lines are together longer than the limit of {limits.MaxTextSize} characters"),
                value.Location);

        /// <summary>
        ///     Creates the exception of statements that are longer than the limit allows.
        /// </summary>
        /// <returns>The exception.</returns>
        private PlantUmlException TooLong() =>
            new(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"the diagram is longer than the limit of {limits.MaxTextSize} characters after preprocessing"),
                default);
    }
}
