// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The functions, the procedures and the macros with parameters that a text declares (PlantUML's <c>FunctionsSet</c>).
/// </summary>
/// <remarks>
///     Several of one name can stand beside each other when they have different numbers of parameters. An instance belongs
///     to one run on one thread.
/// </remarks>
internal sealed class FunctionTable
{
    /// <summary>The functions by their names, the one that was declared last at the end.</summary>
    private readonly Dictionary<string, List<PreprocessorFunction>> _functions = new(RandomHash<string>.Comparer);

    /// <summary>
    ///     Gets a value indicating whether nothing is declared.
    /// </summary>
    public bool IsEmpty => _functions.Count == 0;

    /// <summary>
    ///     Gets the functions of one name.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <returns>The functions, which are none for an unknown name.</returns>
    public IReadOnlyList<PreprocessorFunction> Named(string name) => _functions.GetValueOrDefault(name) ?? [];

    /// <summary>
    ///     Adds a function. It takes the place of an earlier one with its name and its number of parameters.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="location">The place of its declaration.</param>
    /// <exception cref="PlantUmlException">Thrown when there is an earlier one, and one of the two is <c>!final</c>.</exception>
    public void Declare(PreprocessorFunction function, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(function);
        if (!_functions.TryGetValue(function.Name, out var functions))
        {
            _functions[function.Name] = functions = [];
        }

        var earlier = functions.FindIndex(f => f.Parameters.Count == function.Parameters.Count);
        if (earlier >= 0)
        {
            // (as in PlantUML a macro does not ask)
            if (!function.IsMacro && (function.IsFinal || functions[earlier].IsFinal))
            {
                throw SvekSyntax.Error(
                    $"'{function.Name}' is declared already with this number of parameters, and one of the two is '!final'",
                    location,
                    "give one of them another name");
            }

            functions.RemoveAt(earlier);
        }

        functions.Add(function);
    }

    /// <summary>
    ///     Finds the function that a call means: the one with exactly this number of parameters, or else one that has
    ///     defaults for the rest. Among several of those PlantUML takes one by chance, and here it is the last one.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="count">The number of arguments without a name.</param>
    /// <param name="named">The arguments with a name.</param>
    /// <returns>The function, or null when none fits.</returns>
    public PreprocessorFunction? Find(string name, int count, IReadOnlyDictionary<string, PreprocessorValue> named)
    {
        var functions = Named(name);
        return functions.FirstOrDefault(f => f.Parameters.Count == count) ?? functions.LastOrDefault(f => f.Covers(count, named));
    }
}
