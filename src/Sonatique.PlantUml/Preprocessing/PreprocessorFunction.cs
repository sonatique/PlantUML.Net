// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     What a call gives (PlantUML's <c>TFunctionType</c>).
/// </summary>
internal enum FunctionKind
{
    /// <summary><c>!function</c>: the value of its <c>!return</c>.</summary>
    Return,

    /// <summary><c>!procedure</c>: lines of the diagram.</summary>
    Procedure,

    /// <summary><c>!define NAME(a)</c>: a text.</summary>
    Macro,

    /// <summary><c>!definelong</c>: lines of the diagram.</summary>
    LongMacro,
}

/// <summary>
///     A parameter of a function (PlantUML's <c>TFunctionArgument</c>).
/// </summary>
/// <param name="Name">The name as written.</param>
/// <param name="Default">The value of a call that does not give one, or null when each call must.</param>
internal sealed record FunctionParameter(string Name, PreprocessorValue? Default);

/// <summary>
///     A function or a procedure of the text (PlantUML's <c>TFunctionImpl</c>).
/// </summary>
/// <param name="Name">The name as written, with its <c>$</c> or without.</param>
/// <param name="Kind">What a call gives.</param>
/// <param name="Parameters">The parameters.</param>
/// <param name="Body">The lines between the declaration and its end.</param>
/// <param name="IsUnquoted">Whether the arguments of a call in a line are texts without quotes.</param>
/// <param name="IsFinal">Whether it cannot be declared again.</param>
internal sealed record PreprocessorFunction(
    string Name,
    FunctionKind Kind,
    IReadOnlyList<FunctionParameter> Parameters,
    IReadOnlyList<SourceStatement> Body,
    bool IsUnquoted,
    bool IsFinal)
{
    /// <summary>
    ///     Gets the length of the names of all parameters, which each call looks up.
    /// </summary>
    public int NameLength { get; } = Parameters.Sum(p => p.Name.Length);

    /// <summary>
    ///     Gets a value indicating whether it is a macro, whose arguments in a line are texts and have no names.
    /// </summary>
    public bool IsMacro => Kind is FunctionKind.Macro or FunctionKind.LongMacro;

    /// <summary>
    ///     Gets a value indicating whether a call gives lines of the diagram, and no value.
    /// </summary>
    public bool GivesLines => Kind is FunctionKind.Procedure or FunctionKind.LongMacro;

    /// <summary>
    ///     Checks whether the arguments of a call and the defaults give each parameter a value (PlantUML's <c>canCover</c>).
    /// </summary>
    /// <param name="count">The number of arguments without a name.</param>
    /// <param name="named">The arguments with a name.</param>
    /// <returns>True when they do.</returns>
    public bool Covers(int count, IReadOnlyDictionary<string, PreprocessorValue> named) =>
        count <= Parameters.Count &&
        count >= Parameters.Count(p => p.Default is null && !named.ContainsKey(p.Name)) &&
        named.Count == Parameters.Count(p => named.ContainsKey(p.Name));

    /// <summary>
    ///     Gives the parameters their values: those with a name first, then the others from the left, then the defaults.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>
    ///     The values by the names of the parameters, or null when a parameter has none, where PlantUML breaks, or an
    ///     argument is left over, which PlantUML forgets in silence.
    /// </returns>
    public Dictionary<string, PreprocessorValue>? Bind(CallArguments arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var values = new Dictionary<string, PreprocessorValue>(Parameters.Count, RandomHash<string>.Comparer);
        var (next, names) = (0, 0);
        foreach (var (name, value) in Parameters)
        {
            if (arguments.Named.TryGetValue(name, out var given))
            {
                names++;
            }
            else
            {
                given = next < arguments.Values.Count ? arguments.Values[next++] : value;
            }

            if (given is null)
            {
                return null;
            }

            values[name] = given;
        }

        return next == arguments.Values.Count && names == arguments.Named.Count ? values : null;
    }
}
