// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Activity;

/// <summary>
///     Reads the statements of an activity diagram of the new syntax into an <see cref="ActivityModel"/>.
/// </summary>
/// <remarks>
///     <para>
///         The parser reads PlantUML's activity statements one by one, by their leading keywords and punctuation,
///         without regular expressions, and builds the instruction tree as PlantUML's <c>ActivityDiagram3</c> does:
///         actions (<c>:text;</c>, on one line or many, with stereotypes and an address, or as a list, <c>- text</c>),
///         <c>start</c>, <c>stop</c>, <c>end</c>, <c>kill</c>, <c>detach</c>, ifs (<c>if</c>, <c>elseif</c>,
///         <c>else</c>, <c>endif</c>), switches (<c>switch</c>, <c>case</c>, <c>endswitch</c>), while and repeat loops
///         (with <c>backward</c>), forks (<c>end fork</c> or <c>end merge</c>), splits, swimlanes, partitions and
///         groups, notes, arrows (<c>-&gt; label;</c>, <c>-[#color,dashed]-&gt;</c>, <c>link #color</c>), connectors
///         (<c>(A)</c>), <c>break</c>, <c>label</c>, <c>goto</c>, page texts, <c>skinparam</c> and <c>scale</c>.
///     </para>
///     <para>
///         A statement PlantUML accepts but this version does not draw (an arrow with the option <c>norank</c>) is refused as
///         <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>, and a statement that is not valid PlantUML as
///         <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>. The instructions, label lengths and block
///         nesting are bounded by <see cref="PlantUmlLimits"/> (<see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>).
///     </para>
///     <para>
///         An instance reads one diagram on one thread; <see cref="Parse"/> is thread-safe.
///     </para>
/// </remarks>
internal sealed partial class ActivityParser
{
    /// <summary>The statements of the diagram.</summary>
    private IReadOnlyList<SourceStatement> _statements;

    /// <summary>The statements with the tests of several lines joined into their first line, or null when there is none.</summary>
    private SourceStatement[]? _joined;

    /// <summary>The limits of the call.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>The token that stops the reading.</summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>The skin parameters in order.</summary>
    private readonly List<SkinParamEntry> _skin = [];

    /// <summary>The swimlanes in order of declaration.</summary>
    private readonly List<ActivityLane> _lanes = [];

    /// <summary>The instructions of the diagram.</summary>
    private readonly ActivityList _root = new(null);

    /// <summary>The open blocks (if, switch, while, repeat, fork, split, group), innermost last.</summary>
    private readonly List<ActivityInstruction> _open = [];

    /// <summary>The notes.</summary>
    private readonly List<ActivityNote> _notes = [];

    /// <summary>The texts of the arrows.</summary>
    private readonly List<ActivityLink> _arrowTexts = [];

    /// <summary>The names of the labels.</summary>
    private readonly HashSet<string> _labels = new(StringComparer.Ordinal);

    /// <summary>The jumps.</summary>
    private readonly List<ActivityGoto> _jumps = [];

    /// <summary>The last break, label, or jump, or null.</summary>
    private ActivityPoint? _point;

    /// <summary>The arrow that leads into the next instruction.</summary>
    private ActivityLink _next = ActivityLink.None;

    /// <summary>The current swimlane, or null before the first one.</summary>
    private ActivityLane? _lane;

    /// <summary>Whether a swimlane may still be declared (only before the first instruction).</summary>
    private bool? _lanesAllowed;

    /// <summary>The next line that ends with a semicolon, as last searched (see <see cref="DiagramDetector.EndOfArrowText"/>).</summary>
    private int _semicolon;

    /// <summary>The number of nodes read so far.</summary>
    private int _nodes;

    /// <summary>The page texts and the size read so far.</summary>
    private readonly CommonStatements _common;

    /// <summary>
    ///     Initializes a parser.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    private ActivityParser(IReadOnlyList<SourceStatement> statements, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        _statements = statements;
        _limits = limits;
        _cancellationToken = cancellationToken;
        _common = new CommonStatements(limits);
    }

    /// <summary>
    ///     Gets the block that receives the instructions being read (the innermost open block, or the root list).
    /// </summary>
    private ActivityInstruction Current => _open.Count == 0 ? _root : _open[^1];

    /// <summary>
    ///     Gets the instruction read before in the same list, or null.
    /// </summary>
    private ActivityInstruction? LastRead => Current is ActivitySwitch { Current: null } ? null : ListOf(Current).Last;

    /// <summary>
    ///     Reads an activity diagram.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="detected">The detected type (activity).</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a statement is not valid or not drawn, or a limit is exceeded.</exception>
    public static ActivityModel Parse(PreprocessedSource source, DetectedDiagram detected, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(limits);
        var parser = new ActivityParser(source.Block.Statements, limits, cancellationToken);
        parser._skin.AddRange(source.Settings);
        parser.ReadAll();
        return parser.Build(detected.Location);
    }

    /// <summary>
    ///     Reads every statement and checks that every block is closed.
    /// </summary>
    private void ReadAll()
    {
        var i = 0;
        while (i < _statements.Count)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (_statements[i].Text.Length > 0)
            {
                var last = DiagramDetector.EndOfTest(_statements, i);
                if (last > i)
                {
                    _joined ??= [.. _statements];
                    _joined[i] = SourceStatement.Join(_statements, i, last);
                    _statements = _joined;
                }

                i = Math.Max(ReadStatement(i), last);
            }

            i++;
        }

        if (_open.Count > 0)
        {
            var block = _open[^1];
            var (what, closer) = block switch
            {
                ActivityIf => ("if", "endif"),
                ActivitySwitch => ("switch", "endswitch"),
                ActivityWhile => ("while loop", "endwhile"),
                ActivityRepeat => ("repeat loop", "repeat while (...)"),
                ActivityFork => ("fork", "end fork"),
                ActivitySplit => ("split", "end split"),
                _ => ("group", "}"),
            };
            throw Error($"the {what} is not closed", block.Location, $"close it with '{closer}'");
        }

        if (_jumps.Find(j => !_labels.Contains(j.Name)) is { } jump)
        {
            throw Error($"there is no label '{Shorten(jump.Name)}' to go to", jump.Location, $"write 'label {Shorten(jump.Name)}' where the flow goes on");
        }
    }

    /// <summary>
    ///     Builds the model and applies the skin parameters.
    /// </summary>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown when the diagram has more arrows than <see cref="PlantUmlLimits.MaxEdges"/>.</exception>
    private ActivityModel Build(PlantUmlLocation keywordLocation)
    {
        var theme = SkinParams.Apply(SkinTheme.Default, _skin);
        var model = new ActivityModel(_root, _lanes, _common.Page, theme, keywordLocation) { Notes = _notes, ArrowTexts = _arrowTexts, Scale = _common.Scale };
        if (model.EdgeCount > _limits.MaxEdges)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxEdges} arrows"),
                keywordLocation,
                "split the diagram, or raise PlantUmlLimits.MaxEdges when the source is trusted");
        }

        return model;
    }

    /// <summary>
    ///     Adds an instruction to the current block.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many nodes.</exception>
    private void Add(ActivityInstruction instruction)
    {
        if (Current is ActivitySwitch { Current: null })
        {
            throw Error("a switch cannot have an instruction before its first case", instruction.Location, "write for example 'case (first)' before it");
        }

        CountNode(instruction);
        ListOf(Current).Add(instruction);
    }

    /// <summary>
    ///     Counts an instruction against <see cref="PlantUmlLimits.MaxNodes"/>.
    /// </summary>
    /// <param name="instruction">The instruction.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many instructions.</exception>
    private void CountNode(ActivityInstruction instruction)
    {
        if (++_nodes > _limits.MaxNodes)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} instructions"),
                instruction.Location,
                "split the diagram, or raise PlantUmlLimits.MaxNodes when the source is trusted");
        }
    }

    /// <summary>
    ///     Gets the list that receives the instructions of a block.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>The list.</returns>
    private static ActivityList ListOf(ActivityInstruction block) => block switch
    {
        ActivityIf branches => branches.Current.List,
        ActivitySwitch { Current: { } branch } => branch.List,
        ActivityWhile loop => loop.Body,
        ActivityRepeat repeat => repeat.Body,
        ActivityFork fork => fork.Last,
        ActivitySplit split => split.Last,
        ActivityGroup group => group.Body,
        _ => (ActivityList)block,
    };

    /// <summary>
    ///     Gets the last instruction of a block (PlantUML's <c>InstructionCollection.getLast</c>), or null.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>The last instruction, or null.</returns>
    private static ActivityInstruction? LastOf(ActivityInstruction block) => block switch
    {
        ActivityList or ActivityIf or ActivitySwitch { Current: not null } or ActivityWhile or ActivityGroup => ListOf(block).Last,
        _ => null,
    };

    /// <summary>
    ///     Opens a block: adds it to the current block and makes it current.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <exception cref="PlantUmlException">Thrown when the blocks nest too deeply.</exception>
    private void Open(ActivityInstruction block)
    {
        if (_open.Count >= _limits.MaxNestingDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the blocks nest more than {_limits.MaxNestingDepth} deep"),
                block.Location,
                "nest fewer blocks, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
        }

        Add(block);
        _open.Add(block);
    }

    /// <summary>
    ///     Closes the current block.
    /// </summary>
    private void Close() => _open.RemoveAt(_open.Count - 1);

    /// <summary>
    ///     Marks that the diagram has started: swimlanes may only be declared before (PlantUML's
    ///     <c>manageSwimlaneStrategy</c>).
    /// </summary>
    private void Started() => _lanesAllowed ??= false;

    /// <summary>
    ///     Takes the pending arrow and resets it.
    /// </summary>
    /// <returns>The arrow.</returns>
    private ActivityLink TakeNext()
    {
        var next = _next;
        _next = ActivityLink.None;
        return next;
    }

    /// <summary>
    ///     Remembers the text of an arrow, to check that it is drawn.
    /// </summary>
    /// <param name="link">The arrow.</param>
    /// <returns>The arrow.</returns>
    private ActivityLink Keep(ActivityLink link)
    {
        if (!string.IsNullOrWhiteSpace(link.Label))
        {
            _arrowTexts.Add(link);
        }

        return link;
    }

    /// <summary>
    ///     Gets a value indicating whether the pending arrow has a text that no instruction has yet. PlantUML keeps the
    ///     arrow into some instructions for the next one as well.
    /// </summary>
    private bool HasNewText => !string.IsNullOrWhiteSpace(_next.Label) && !ReferenceEquals(_next.Label, (LastRead ?? Current).InLink.Label);

    /// <summary>
    ///     Checks a text against <see cref="PlantUmlLimits.MaxLabelLength"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="location">The location.</param>
    /// <exception cref="PlantUmlException">Thrown when the text is too long.</exception>
    private void CheckLabel(string? text, PlantUmlLocation location)
    {
        if (text is not null && SourceStatement.LengthOf(text) is var length && length > _limits.MaxLabelLength)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"a text is {length} characters long, more than the limit of {_limits.MaxLabelLength}"),
                location,
                "shorten the text, or raise PlantUmlLimits.MaxLabelLength when the source is trusted");
        }
    }

    /// <summary>
    ///     Creates the exception of a statement that is not drawn.
    /// </summary>
    /// <param name="reason">What is not drawn.</param>
    /// <param name="location">The location.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException Unsupported(string reason, PlantUmlLocation location) =>
        new(
            PlantUmlDiagnosticCodes.StatementUnsupported,
            reason,
            location,
            "remove the statement, or render the diagram with PlantUML itself");

    /// <summary>
    ///     Creates a located syntax error.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="location">The location.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException Error(string description, PlantUmlLocation location, string hint) =>
        new(PlantUmlDiagnosticCodes.SyntaxError, description, location, hint);

    /// <summary>
    ///     Shortens a statement for a message.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>At most 60 characters.</returns>
    private static string Shorten(string text) => DiagramDetector.Shorten(text);

    /// <summary>
    ///     Reads a color written as <c>#name</c> or <c>#RRGGBB</c> at the start of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the hash; advanced past the color and the white space after it.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The color, or null when the text does not start with a hash at the index.</returns>
    /// <exception cref="PlantUmlException">Thrown when the hash is not followed by a color.</exception>
    private static Rgba32? ReadLeadingColor(string text, ref int index, PlantUmlLocation location)
    {
        if (index >= text.Length || text[index] != '#')
        {
            return null;
        }

        var end = index + 1;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ':' and not '(' and not '|')
        {
            end++;
        }

        var token = text[index..end];
        if (!SkinParams.TryParseColor(token, out var color))
        {
            throw Error($"'{Shorten(token)}' is not a color", location, "write a color such as #LightBlue or #AABBCC");
        }

        index = end;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return color;
    }

    /// <summary>
    ///     Reads a text in parentheses at an index: the text up to the closing parenthesis whose remainder satisfies a
    ///     condition (PlantUML's lazy <c>\((.*?)\)</c> followed by the rest of the statement).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="open">The index of the opening parenthesis.</param>
    /// <param name="rest">The condition the text after the closing parenthesis must satisfy.</param>
    /// <returns>The text in the parentheses, or null when no closing parenthesis satisfies the condition.</returns>
    private string? ReadParenthesized(ReadOnlySpan<char> text, int open, Func<ReadOnlySpan<char>, bool> rest)
    {
        if (open >= text.Length || text[open] != '(')
        {
            return null;
        }

        for (var i = open + 1; i < text.Length; i++)
        {
            if (text[i] != ')')
            {
                continue;
            }

            // A line may hold many thousand parentheses
            _cancellationToken.ThrowIfCancellationRequested();
            if (rest(text[(i + 1)..]))
            {
                return text[(open + 1)..i].ToString();
            }
        }

        return null;
    }

    /// <summary>
    ///     Reads the label in parentheses that follows a test. <see cref="ReadParenthesized"/> tries each closing
    ///     parenthesis of a statement as the end of the test, from left to right. When one label has no end, no label
    ///     further right has one. So the search for it is not made again, and a long line takes little time.
    /// </summary>
    /// <param name="text">The text after the closing parenthesis of the test.</param>
    /// <param name="open">The index of the opening parenthesis.</param>
    /// <param name="rest">The condition the text after the closing parenthesis must satisfy.</param>
    /// <param name="noEnd">Whether an earlier search with the same condition found no end; updated.</param>
    /// <returns>The label, or null when there is none.</returns>
    private string? ReadLabel(ReadOnlySpan<char> text, int open, Func<ReadOnlySpan<char>, bool> rest, ref bool noEnd)
    {
        if (noEnd || open >= text.Length || text[open] != '(')
        {
            return null;
        }

        var label = ReadParenthesized(text, open, rest);
        noEnd = label is null;
        return label;
    }

    /// <summary>
    ///     Skips white space.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the white space.</param>
    private static void SkipSpace(ReadOnlySpan<char> text, ref int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }
    }

    /// <summary>
    ///     Reads a word at an index, without regard to case.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the word when it matches.</param>
    /// <param name="word">The word.</param>
    /// <returns>True when the word is at the index and is not followed by a letter or digit.</returns>
    private static bool TryWord(ReadOnlySpan<char> text, ref int index, string word)
    {
        if (!text[index..].StartsWith(word, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var end = index + word.Length;
        if (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
        {
            return false;
        }

        index = end;
        return true;
    }

    /// <summary>
    ///     Decides whether the end of a statement is empty or an optional semicolon.
    /// </summary>
    /// <param name="rest">The end of the statement.</param>
    /// <returns>True for nothing, white space, or a semicolon.</returns>
    private static bool IsEnd(ReadOnlySpan<char> rest) => rest.Trim() is "" or ";";
}
