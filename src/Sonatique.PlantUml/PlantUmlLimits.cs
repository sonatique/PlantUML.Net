using System.Globalization;

namespace Sonatique.PlantUml;

/// <summary>
///     The resource limits that bound reading and rendering a PlantUML diagram.
/// </summary>
/// <remarks>
///     <para>
///         PlantUML text is untrusted input, so every resource the pipeline can consume is limited and exceeding a limit
///         fails closed rather than exhausting memory, time or the call stack: with a <see cref="PlantUmlException"/>
///         whose code is <see cref="PlantUmlDiagnosticCodes.LimitExceeded"/> and whose message says what was too much.
///         It has the place where the text crosses the limit. For the work of a layout and for the arrows of an activity
///         diagram this is the first statement of the diagram, and a text that is too long has no place. PlantUML itself
///         has no such limits, so a very large but valid diagram that PlantUML draws can fail here.
///     </para>
///     <para>
///         The limits bound the work, not the clock: the only wall-clock bound is the cancellation token of a call, and
///         the result of a rendering never depends on the speed of the machine.
///     </para>
///     <para>
///         Every property is validated when it is set (a value outside its documented range throws
///         <see cref="ArgumentOutOfRangeException"/>) and the instance is immutable after initialization, so a limits
///         object can be shared between threads and calls. <see cref="Default"/> holds the default values.
///     </para>
/// </remarks>
internal sealed class PlantUmlLimits
{
    /// <summary>The largest accepted <see cref="MaxNestingDepth"/>; recursion over nested blocks is bounded by it.</summary>
    private const int MaxNestingDepthCeiling = 256;

    /// <summary>
    ///     The longest name of a <c>skinparam</c> parameter in characters, the names of the blocks around it included.
    ///     The names that PlantUML knows are far shorter.
    /// </summary>
    public const int MaxSkinParamNameLength = 200;

    /// <summary>
    ///     How many calls of functions, procedures and macros can stand inside each other in the preprocessor, and how many
    ///     texts whose names are replaced: the arguments without quotes, and what stands between the brackets of a path.
    /// </summary>
    /// <remarks>
    ///     This protects the stack from a function that calls itself without an end, at which PlantUML crashes. A call for
    ///     which the stack of the thread is too short is refused earlier.
    /// </remarks>
    public const int MaxCallDepth = 200;

    /// <summary>
    ///     How many files one diagram can ask the function of the caller for.
    /// </summary>
    /// <remarks>
    ///     This protects the caller: a loop in the text could ask for thousands of names, and each one can be a read from a
    ///     disk. A file counts once, however often it is included.
    /// </remarks>
    public const int MaxIncludes = 100;

    /// <summary>
    ///     How many files and parts can stand inside each other.
    /// </summary>
    /// <remarks>
    ///     This protects the stack and the time from files that include each other with <c>!include_many</c>, at which
    ///     PlantUML crashes.
    /// </remarks>
    public const int MaxIncludeDepth = 32;

    /// <summary>
    ///     The longest name of a file or a part in characters, for a file with the folders before it.
    /// </summary>
    /// <remarks>This protects the caller, who gets the name, and the messages and places that hold it.</remarks>
    public const int MaxIncludeNameLength = 1_000;

    /// <summary>The backing field of <see cref="MaxTextSize"/>.</summary>
    private readonly int _maxTextSize = 50_000;

    /// <summary>The backing field of <see cref="MaxNodes"/>.</summary>
    private readonly int _maxNodes = 2_000;

    /// <summary>The backing field of <see cref="MaxEdges"/>.</summary>
    private readonly int _maxEdges = 500;

    /// <summary>The backing field of <see cref="MaxLabelLength"/>.</summary>
    private readonly int _maxLabelLength = 4_096;

    /// <summary>The backing field of <see cref="MaxNestingDepth"/>.</summary>
    private readonly int _maxNestingDepth = 32;

    /// <summary>The backing field of <see cref="MaxLayoutWork"/>.</summary>
    private readonly long _maxLayoutWork = 50_000_000;

    /// <summary>
    ///     Gets the shared instance that holds the default limits.
    /// </summary>
    public static PlantUmlLimits Default { get; } = new();

    /// <summary>
    ///     Gets the maximum length of the diagram text in UTF-16 characters; 50,000 by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The limit applies to the statements of the diagram after the preprocessor removed the comments and the
    ///         directives and substituted the variables and macros, so comments do not count but text that a macro
    ///         produces does. The whole text, as supplied, may be at most four times the limit together with the files that
    ///         it includes, each counted once, so that a hostile text is refused before it is preprocessed.
    ///     </para>
    ///     <para>
    ///         One value of the preprocessor has at most the 50,000 characters of the default, a JSON value as it is
    ///         written. A text whose names are replaced by their values, and the values of all <c>!define</c> lines
    ///         together, have at most this limit. This bounds a value that doubles in a loop.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on initialization when the value is less than one.</exception>
    public int MaxTextSize
    {
        get => _maxTextSize;
        init => _maxTextSize = (int)RequireAtLeastOne(value);
    }

    /// <summary>
    ///     Gets the maximum number of nodes of a diagram (the participants of a sequence diagram, the instructions and
    ///     swimlanes of an activity diagram); 2,000 by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on initialization when the value is less than one.</exception>
    public int MaxNodes
    {
        get => _maxNodes;
        init => _maxNodes = (int)RequireAtLeastOne(value);
    }

    /// <summary>
    ///     Gets the maximum number of edges of a diagram (the messages of a sequence diagram, the arrows of an activity
    ///     diagram); 500 by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on initialization when the value is less than one.</exception>
    public int MaxEdges
    {
        get => _maxEdges;
        init => _maxEdges = (int)RequireAtLeastOne(value);
    }

    /// <summary>
    ///     Gets the maximum length of one label (the name of a participant, the text of a message, an action, a
    ///     condition, an arrow label, a note, a group header, a divider, a title or a legend) in UTF-16 characters;
    ///     4,096 by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on initialization when the value is less than one.</exception>
    public int MaxLabelLength
    {
        get => _maxLabelLength;
        init => _maxLabelLength = (int)RequireAtLeastOne(value);
    }

    /// <summary>
    ///     Gets the maximum nesting depth of blocks of a diagram (groups inside groups of a sequence diagram; ifs,
    ///     loops, forks, splits and partitions inside each other in an activity diagram; the values of a JSON table; blocks
    ///     of <c>skinparam</c>); 32 by default. The JSON values of the preprocessor always have the default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on initialization when the value is outside 1 to 256.</exception>
    public int MaxNestingDepth
    {
        get => _maxNestingDepth;
        init => _maxNestingDepth = RequireRange(value, 1, MaxNestingDepthCeiling);
    }

    /// <summary>
    ///     Gets the maximum number of units of work of one diagram, for its reading and its layout together; 50,000,000 by
    ///     default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The layout charges its iterative work (the ranks, orders and places of a graph and the ways of its links;
    ///         the constraint passes that place the participants, the rows of the messages, notes and blocks, and the
    ///         lines of their texts) to this budget, so a pathological diagram fails with
    ///         <see cref="PlantUmlDiagnosticCodes.LimitExceeded"/> instead of running for minutes.
    ///     </para>
    ///     <para>
    ///         The preprocessor charges to it first, and the layout has what is left: for the lines of each further turn
    ///         of a loop, of a call and of an included file with their characters, for the steps of an expression, the
    ///         arguments of a call, and the values that are put into a text or made anew. What it holds at one time is
    ///         bounded by this too: at most about 6 bytes for a unit, 300 MB for the default.
    ///     </para>
    ///     <para>
    ///         A unit stands for about 30 ns of the layout of a graph on a desktop computer, and for 5 to 40 ns of the
    ///         reading, so the default is at most about 2 seconds; the first diagrams of a process can take twice as long.
    ///         A diagram of 200 linked elements without packages seldom needs more than 25,000,000 units, and the reading
    ///         of a program with a large library of macros some 9,000,000. The same diagram always needs the same number,
    ///         on every computer.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on initialization when the value is less than one.</exception>
    public long MaxLayoutWork
    {
        get => _maxLayoutWork;
        init => _maxLayoutWork = RequireAtLeastOne(value);
    }

    /// <summary>
    ///     Validates a value that must be at least one.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="propertyName">The property name for the exception.</param>
    /// <returns>The value, unchanged.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is less than one.</exception>
    private static long RequireAtLeastOne(long value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (value < 1)
        {
            throw new ArgumentOutOfRangeException(propertyName, value, "The value must be at least 1.");
        }

        return value;
    }

    /// <summary>
    ///     Validates a value that must lie in an inclusive range.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="minimum">The smallest accepted value.</param>
    /// <param name="maximum">The largest accepted value.</param>
    /// <param name="propertyName">The property name for the exception.</param>
    /// <returns>The value, unchanged.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is outside the range.</exception>
    private static int RequireRange(int value, int minimum, int maximum, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(propertyName, value, string.Create(CultureInfo.InvariantCulture, $"The value must be between {minimum} and {maximum}."));
        }

        return value;
    }
}
