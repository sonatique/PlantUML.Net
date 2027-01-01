namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The hash for tables whose keys come from the author of a diagram, such as the names of variables.
/// </summary>
/// <remarks>
///     It is another one in each process. A table with <see cref="StringComparer.Ordinal"/> starts with a hash that is
///     always the same, and a character is its own number, so a text can choose keys that share one place. The table then
///     looks at all of them for each question. No drawing may depend on the order of such a table.
/// </remarks>
/// <typeparam name="T">The kind of the keys. A 64-bit number is none: .NET always folds it into 32 bits in the same way.</typeparam>
internal static class RandomHash<T>
{
    /// <summary>
    ///     Gets the comparer. Keys are equal when all their characters are.
    /// </summary>
    public static IEqualityComparer<T> Comparer { get; } = EqualityComparer<T>.Create(EqualityComparer<T>.Default.Equals, key => HashCode.Combine(key));
}
