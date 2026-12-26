using Sonatique.PlantUml.Dagre;

namespace Sonatique.PlantUml.Tests.Dagre;

/// <summary>
///     The work meter the layout tests run the layout with: a consumer of the abstract <see cref="LayoutWorkMeter"/>
///     whose failure is a <see cref="LayoutTestException"/>, so the tests need no diagram.
/// </summary>
/// <remarks>
///     It stands in for the meter of the diagrams, which creates its own located exception: the tests check that the
///     layout throws exactly what the consumer's meter creates.
/// </remarks>
internal sealed class TestLayoutWorkMeter : LayoutWorkMeter
{
    /// <summary>
    ///     Initializes a meter.
    /// </summary>
    /// <param name="maxWork">The most work allowed; at least one.</param>
    /// <param name="cancellationToken">The cancellation token of the call.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxWork"/> is less than one.</exception>
    public TestLayoutWorkMeter(long maxWork, CancellationToken cancellationToken)
        : base(maxWork, cancellationToken)
    {
    }

    /// <summary>
    ///     Creates the test failure of a layout past the work budget.
    /// </summary>
    /// <returns>A failure that records the budget.</returns>
    public override LayoutTestException LimitExceeded() => new(MaxWork);

    /// <summary>
    ///     Not used: no layout test runs on a short stack.
    /// </summary>
    /// <returns>Nothing.</returns>
    public override Exception NestedTooDeeply() => throw new NotSupportedException();
}
