// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Where an assignment puts its variable.
/// </summary>
internal enum VariableScope
{
    /// <summary>The assignment does not say it.</summary>
    None,

    /// <summary><c>!local</c>: the function or the procedure that runs.</summary>
    Local,

    /// <summary><c>!global</c>: the whole text.</summary>
    Global,
}

/// <summary>
///     The variables of a text, and its macros without parameters, which are variables too (PlantUML's
///     <c>TMemoryGlobal</c> and <c>VariableAlias</c>), and the conditions that are open.
/// </summary>
/// <remarks>
///     <c>$x</c> and <c>x</c> are one variable. It has the name that its first assignment wrote, and only that name is
///     replaced in a line; an expression and a directive may write both. An instance belongs to one run on one thread.
/// </remarks>
internal sealed class PreprocessorMemory
{
    /// <summary>The values by the names that the first assignments wrote.</summary>
    private readonly Dictionary<string, PreprocessorValue> _values = new(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the conditions that are open, the last one on top. They stand here because an <c>!if</c> of a file goes on
    ///     behind its <c>!include</c>, and one of a procedure ends with the call (PlantUML's <c>ExecutionContexts</c>).
    /// </summary>
    public Stack<OpenCondition> Conditions { get; } = [];

    /// <summary>
    ///     Gets a value indicating whether there is no variable.
    /// </summary>
    public bool IsEmpty => _values.Count == 0;

    /// <summary>
    ///     Gets the value of a variable.
    /// </summary>
    /// <param name="name">The name, with its <c>$</c> or without.</param>
    /// <returns>The value, or null when there is no such variable.</returns>
    public PreprocessorValue? Get(string name) => _values.GetValueOrDefault(KeyOf(name));

    /// <summary>
    ///     Gets the value of a name in a line of the diagram.
    /// </summary>
    /// <param name="name">The name as it stands there.</param>
    /// <returns>The value, or null when no variable is written so.</returns>
    public PreprocessorValue? GetAsWritten(string name) => _values.GetValueOrDefault(name);

    /// <summary>
    ///     Gives a variable a value.
    /// </summary>
    /// <param name="name">The name, with its <c>$</c> or without.</param>
    /// <param name="value">The value.</param>
    /// <param name="scope">Where the variable belongs.</param>
    /// <exception cref="PlantUmlException">Thrown, without a place, for a local variable outside a function.</exception>
    public void Set(string name, PreprocessorValue value, VariableScope scope)
    {
        if (scope == VariableScope.Local)
        {
            throw SvekSyntax.Error("a '!local' variable needs a function or a procedure around it", default, "leave the word 'local' out");
        }

        _values[KeyOf(name)] = value;
    }

    /// <summary>
    ///     Removes a variable.
    /// </summary>
    /// <param name="name">The name, with its <c>$</c> or without.</param>
    /// <returns>True when there was one.</returns>
    public bool Remove(string name) => _values.Remove(KeyOf(name));

    /// <summary>
    ///     Gets the name that a variable has here.
    /// </summary>
    /// <param name="name">The name in a directive or an expression.</param>
    /// <returns>The other spelling when only that has a value, otherwise the name.</returns>
    private string KeyOf(string name)
    {
        var other = name.StartsWith('$') ? name[1..] : "$" + name;
        return !_values.ContainsKey(name) && _values.ContainsKey(other) ? other : name;
    }
}
