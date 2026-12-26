namespace Sonatique.PlantUml.Tests.Dagre;

/// <summary>
///     The failure the test meter (<see cref="TestLayoutWorkMeter"/>) creates, standing in for the located exception of
///     a diagram.
/// </summary>
/// <param name="maxWork">The work budget of the meter that created the failure.</param>
public sealed class LayoutTestException(long maxWork) : Exception
{
    /// <summary>
    ///     Gets the work budget of the meter that created the failure.
    /// </summary>
    public long MaxWork { get; } = maxWork;
}
