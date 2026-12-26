namespace Sonatique.PlantUml;

/// <summary>
///     Options that control one layout of a <see cref="PlantUmlDocument"/>.
/// </summary>
/// <remarks>
///     <para>
///         Every property is validated when it is set (fail-closed) and the instance is immutable after
///         initialization, so an options object can be shared between threads and calls.
///     </para>
///     <para>
///         <b>Reporting</b> is uniform: warnings go to <see cref="WarningHandler"/> and constructs that are recognized but
///         not supported go to <see cref="UnsupportedFeatureHandler"/>, once, in the order they were found, on the
///         thread that made the call, before the method returns or throws. <see cref="ThrowOnUnsupportedFeature"/> turns
///         the first unsupported construct into a <see cref="PlantUmlUnsupportedFeatureException"/>.
///     </para>
/// </remarks>
internal sealed class PlantUmlRenderOptions
{
    /// <summary>The backing field of <see cref="Limits"/>.</summary>
    private readonly PlantUmlLimits _limits = PlantUmlLimits.Default;

    /// <summary>
    ///     Gets the resource limits of the call; <see cref="PlantUmlLimits.Default"/> by default.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown on initialization when the value is <see langword="null"/>.</exception>
    public PlantUmlLimits Limits
    {
        get => _limits;
        init => _limits = value ?? throw new ArgumentNullException(nameof(Limits));
    }

    /// <summary>
    ///     Gets the callback that receives warnings, or <see langword="null"/> to drop them.
    /// </summary>
    /// <remarks>
    ///     Invoked on the calling thread, in order, after the work finished and before the method returns. When the call
    ///     fails, the reports recorded before the failure are still delivered but an exception thrown by the handler is
    ///     ignored so that the original failure is the one reported.
    /// </remarks>
    public Action<PlantUmlDiagnostic>? WarningHandler { get; init; }

    /// <summary>
    ///     Gets the callback that receives constructs that are recognized but not supported, or <see langword="null"/> to
    ///     drop them.
    /// </summary>
    /// <remarks>Delivered like <see cref="WarningHandler"/>.</remarks>
    public Action<PlantUmlUnsupportedFeature>? UnsupportedFeatureHandler { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the first unsupported construct aborts the call with a
    ///     <see cref="PlantUmlUnsupportedFeatureException"/>; <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    ///     Set this for builds that must never accept an approximate diagram. The report that caused the exception is
    ///     delivered to <see cref="UnsupportedFeatureHandler"/> first.
    /// </remarks>
    public bool ThrowOnUnsupportedFeature { get; init; }
}
