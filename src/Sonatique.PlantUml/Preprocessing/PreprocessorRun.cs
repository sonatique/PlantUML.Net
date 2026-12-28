// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Expands the lines of one text: carries out the directives, and replaces the names and the calls in the other
///     lines (PlantUML's <c>TContext</c>).
/// </summary>
/// <remarks>
///     <para>
///         A line passes the readers of a chain (<see cref="LineReader"/>), and what they leave is carried out here. A
///         line that only looks like a directive is a line of the diagram: text in a note, and an error of its kind
///         outside one. What a value brings into a line is never read again, neither for names nor for directives.
///     </para>
///     <para>
///         Work and memory are bounded: an expression, a call, a declaration, an include, a value that is put into a
///         text, and the lines of each further turn of a loop are charged to the budget of the picture before they take
///         memory, and the lines have at most <see cref="PlantUmlLimits.MaxTextSize"/> characters. Outside a loop, a line
///         in which nothing is replaced costs nothing. An instance expands one text on one thread.
///     </para>
/// </remarks>
/// <param name="limits">The limits of the call.</param>
/// <param name="work">The work of the picture, which its layout goes on with.</param>
/// <param name="cancellationToken">A token that stops the work.</param>
/// <param name="files">The files that the text can include, or null for none.</param>
internal sealed partial class PreprocessorRun(PlantUmlLimits limits, LayoutWork work, CancellationToken cancellationToken, IncludedFiles? files = null) : IExpressionNames
{
    /// <summary>The files that the text can include.</summary>
    private readonly IncludedFiles _files = files ?? new IncludedFiles(null, limits);

    /// <summary>The expanded lines so far.</summary>
    private readonly List<SourceStatement> _lines = [];

    /// <summary>The variables that the lines see.</summary>
    private PreprocessorMemory _memory = new();

    /// <summary>What the lines belong to that are carried out: a function, a procedure, a macro, or null for the text itself.</summary>
    private FunctionKind? _kind;

    /// <summary>The length of the expanded lines so far.</summary>
    private long _length;

    /// <summary>The reader of the expressions.</summary>
    private ExpressionReader Expressions => field ??= new ExpressionReader(this);

    /// <summary>
    ///     Expands a text.
    /// </summary>
    /// <param name="lines">Its lines, without comments.</param>
    /// <returns>The lines of the diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown when a directive or a call has a mistake or is not supported, or a limit is exceeded.</exception>
    public List<SourceStatement> Run(IReadOnlyList<SourceStatement> lines)
    {
        _ = Execute(lines, _memory);
        CheckConditions();

        // As in PlantUML this comes last, so that a cut line can still be one with what stands before and after it
        return [.. _lines.SelectMany(CutAtBreaklines)];
    }

    /// <summary>
    ///     Carries out lines (PlantUML's <c>TContext.executeLines</c>).
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="memory">The variables that they see.</param>
    /// <param name="kind">What the lines are the body of, or null for lines of the text.</param>
    /// <returns>The value of a <c>!return</c>, which ends the lines, or null when they came to their end.</returns>
    /// <exception cref="PlantUmlException">Thrown as by <see cref="Run(IReadOnlyList{SourceStatement})"/>.</exception>
    public PreprocessorValue? Execute(IReadOnlyList<SourceStatement> lines, PreprocessorMemory memory, FunctionKind? kind = null)
    {
        var outer = (_memory, _kind);
        (_memory, _kind) = (memory, kind);
        try
        {
            // The order is that of PlantUML's buildCodeIterator. The comments are gone already
            var bodies = new PartReader(new ListReader(lines, this), this);
            LineReader reader = new DeclarationReader(bodies, this);
            reader = new ConditionReader(reader, this, memory.Conditions);
            reader = new MacroReader(reader, bodies, this);
            reader = new WhileReader(reader, this);
            reader = new ForeachReader(reader, this);
            reader = new AssignmentReader(reader, this);
            for (; reader.Peek() is { } line; reader.Next())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Execute(line) is { } value)
                {
                    return value;
                }
            }

            if (kind is not null)
            {
                // The conditions of a call end with it, so a part that they hide is lost
                CheckConditions();
            }

            return null;
        }
        finally
        {
            (_memory, _kind) = outer;
        }
    }

    /// <inheritdoc/>
    public PreprocessorValue? Variable(string name) => _memory.Get(name);

    /// <inheritdoc/>
    public void Charge(long units, PlantUmlLocation location)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (units > limits.MaxLayoutWork - work.Used)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                "the text needs too much work to expand",
                location,
                "simplify the diagram, or raise PlantUmlLimits.MaxLayoutWork when the source is trusted");
        }

        work.Used += units;
    }

    /// <summary>
    ///     Counts the length of a line of the diagram. A loop can make many lines without a character, so their number
    ///     has a limit too: that of a text without loops.
    /// </summary>
    /// <param name="length">The length.</param>
    /// <exception cref="PlantUmlException">Thrown when the lines are longer than the limit allows.</exception>
    private void Count(int length)
    {
        _length += length;
        if (_length > limits.MaxTextSize || _lines.Count > (long)limits.MaxTextSize * Preprocessor.SourceLengthFactor)
        {
            throw TooLong();
        }
    }

    /// <summary>
    ///     Creates the error of lines that are longer than the limit allows.
    /// </summary>
    /// <returns>The error, which has no place: it is the whole text that is too long.</returns>
    private PlantUmlException TooLong() => new(
        PlantUmlDiagnosticCodes.LimitExceeded,
        string.Create(CultureInfo.InvariantCulture, $"the diagram is longer than the limit of {limits.MaxTextSize} characters after preprocessing"),
        default);
}
