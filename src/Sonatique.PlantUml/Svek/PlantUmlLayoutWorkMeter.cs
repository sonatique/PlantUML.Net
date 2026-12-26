using System.Globalization;
using Sonatique.PlantUml.Dagre;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The work meter of the layout of one PlantUML diagram: the shared <see cref="LayoutWorkMeter"/> of the layout
///     package, whose failure is PlantUML's located <see cref="PlantUmlException"/>.
/// </summary>
/// <remarks>
///     <para>
///         The layout package knows nothing of PlantUML, so the failure of its meter is created here: a layout
///         past <see cref="PlantUmlLimits.MaxLayoutWork"/>, or one that needs more stack than the thread has, fails
///         with <see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>, located at the diagram's first statement. One
///         meter serves one <see cref="SvekLayout"/> call: the dagre runs of every cluster laid out on its own and the
///         loops of the engine's own post-processing charge it, so the whole layout of a diagram is bounded by one
///         budget.
///     </para>
///     <para>
///         One meter serves one diagram on one thread.
///     </para>
/// </remarks>
internal sealed class PlantUmlLayoutWorkMeter : LayoutWorkMeter
{
    /// <summary>The location the failure is reported at.</summary>
    private readonly PlantUmlLocation _location;

    /// <summary>
    ///     Initializes a meter.
    /// </summary>
    /// <param name="maxWork">The most work allowed; at least one (normally <see cref="PlantUmlLimits.MaxLayoutWork"/>).</param>
    /// <param name="location">The location a failure is reported at (the diagram's first statement).</param>
    /// <param name="cancellationToken">The cancellation token of the call.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxWork"/> is less than one.</exception>
    public PlantUmlLayoutWorkMeter(long maxWork, PlantUmlLocation location, CancellationToken cancellationToken)
        : base(maxWork, cancellationToken)
    {
        _location = location;
    }

    /// <summary>
    ///     Creates the failure of a layout that needs more work than allowed.
    /// </summary>
    /// <returns>The exception, located at the meter's location.</returns>
    public override PlantUmlException LimitExceeded() =>
        new(
            PlantUmlDiagnosticCodes.LimitExceeded,
            string.Create(CultureInfo.InvariantCulture, $"the layout needs more than {MaxWork} units of work"),
            _location,
            "simplify the diagram, or raise PlantUmlLimits.MaxLayoutWork when the source is trusted");

    /// <summary>
    ///     Creates the failure of a layout that needs more stack than the thread has.
    /// </summary>
    /// <returns>The exception, located at the meter's location.</returns>
    public override PlantUmlException StackTooShort() =>
        new(
            PlantUmlDiagnosticCodes.LimitExceeded,
            "the diagram is too large or nested too deeply for the stack of this thread",
            _location,
            "split the diagram, or draw it on a thread with a larger stack");
}
