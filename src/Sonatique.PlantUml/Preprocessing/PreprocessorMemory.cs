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
///     The variables that lines see, and the macros without parameters, which are variables too, with the conditions that
///     are open (PlantUML's <c>TMemoryGlobal</c>, <c>TMemoryLocal</c> and <c>VariableAlias</c>).
/// </summary>
/// <remarks>
///     <para>
///         <c>$x</c> and <c>x</c> are one variable. It has the name that its first assignment wrote, and only that name is
///         replaced in a line; an expression and a directive may write both.
///     </para>
///     <para>
///         A call of a function or a procedure has a memory of its own on top of that of the text, and sees nothing of its
///         caller. Its parameters and <c>!local</c> variables hide those of the text. A variable that it makes without a
///         scope is its own too, but one of the text with this name comes before it, also when it is made later.
///     </para>
///     <para>
///         An instance belongs to one run on one thread.
///     </para>
/// </remarks>
internal sealed class PreprocessorMemory
{
    /// <summary>The variables of the text, or the parameters and the <c>!local</c> variables of a call, by the names that the first assignments wrote.</summary>
    private readonly Dictionary<string, PreprocessorValue> _values;

    /// <summary>The variables that a call made without a scope.</summary>
    private readonly Dictionary<string, PreprocessorValue> _unscoped = new(RandomHash<string>.Comparer);

    /// <summary>The memory of the text, or null when this is it.</summary>
    private readonly PreprocessorMemory? _text;

    /// <summary>
    ///     Initializes the memory of a text.
    /// </summary>
    public PreprocessorMemory() => _values = new Dictionary<string, PreprocessorValue>(RandomHash<string>.Comparer);

    /// <summary>
    ///     Initializes the memory of a call.
    /// </summary>
    /// <param name="text">The memory of the text.</param>
    /// <param name="parameters">The values of the parameters.</param>
    private PreprocessorMemory(PreprocessorMemory text, Dictionary<string, PreprocessorValue> parameters) => (_text, _values) = (text, parameters);

    /// <summary>
    ///     Gets the conditions that are open, the last one on top. They stand here because an <c>!if</c> of a file goes on
    ///     behind its <c>!include</c>, and one of a procedure ends with the call (PlantUML's <c>ExecutionContexts</c>).
    /// </summary>
    public Stack<OpenCondition> Conditions { get; } = [];

    /// <summary>
    ///     Gets a value indicating whether there is no variable.
    /// </summary>
    public bool IsEmpty => _values.Count == 0 && _unscoped.Count == 0 && _text is null or { IsEmpty: true };

    /// <summary>
    ///     Creates the memory of a call.
    /// </summary>
    /// <param name="parameters">The values of the parameters, by their names. The memory takes the dictionary.</param>
    /// <returns>The memory, which sees the variables of the text and none of this call.</returns>
    public PreprocessorMemory ForCall(Dictionary<string, PreprocessorValue> parameters) => new(_text ?? this, parameters);

    /// <summary>
    ///     Gets the value of a variable.
    /// </summary>
    /// <param name="name">The name, with its <c>$</c> or without.</param>
    /// <returns>The value, or null when there is no such variable.</returns>
    public PreprocessorValue? Get(string name) =>
        _values.GetValueOrDefault(KeyIn(_values, name)) ?? _text?.Get(name) ?? _unscoped.GetValueOrDefault(KeyIn(_unscoped, name));

    /// <summary>
    ///     Gets the value of a name in a line of the diagram.
    /// </summary>
    /// <param name="name">The name as it stands there.</param>
    /// <returns>The value, or null when no variable is written so.</returns>
    public PreprocessorValue? GetAsWritten(string name) => IsWritten(name) ? Get(name) : null;

    /// <summary>
    ///     Gives a variable a value. Without a scope it is the one that a line sees, or else a new one.
    /// </summary>
    /// <param name="name">The name, with its <c>$</c> or without.</param>
    /// <param name="value">The value.</param>
    /// <param name="scope">Where the variable belongs.</param>
    /// <exception cref="PlantUmlException">Thrown, without a place, for a local variable outside a function.</exception>
    public void Set(string name, PreprocessorValue value, VariableScope scope)
    {
        if (_text is null && scope == VariableScope.Local)
        {
            throw SvekSyntax.Error("a '!local' variable needs a function or a procedure around it", default, "leave the word 'local' out");
        }

        if (_text is not null && (scope == VariableScope.Global || (scope == VariableScope.None && !Has(_values, name) && _text.Get(name) is not null)))
        {
            _text.Set(name, value, scope);
            return;
        }

        var values = _text is null || scope == VariableScope.Local || Has(_values, name) ? _values : _unscoped;
        values[KeyIn(values, name)] = value;
    }

    /// <summary>
    ///     Removes a variable: the one that a line sees.
    /// </summary>
    /// <param name="name">The name, with its <c>$</c> or without.</param>
    /// <returns>True when there was one.</returns>
    public bool Remove(string name) =>
        _values.Remove(KeyIn(_values, name)) || _text?.Remove(name) == true || _unscoped.Remove(KeyIn(_unscoped, name));

    /// <summary>
    ///     Checks whether a variable is written so.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when one that the lines see is.</returns>
    private bool IsWritten(string name) => _values.ContainsKey(name) || _text?.IsWritten(name) == true || _unscoped.ContainsKey(name);

    /// <summary>
    ///     Checks whether there is a variable, in one of the two spellings.
    /// </summary>
    /// <param name="values">The variables.</param>
    /// <param name="name">The name.</param>
    /// <returns>True when there is.</returns>
    private static bool Has(Dictionary<string, PreprocessorValue> values, string name) => values.ContainsKey(KeyIn(values, name));

    /// <summary>
    ///     Gets the name that a variable has.
    /// </summary>
    /// <param name="values">The variables.</param>
    /// <param name="name">The name in a directive or an expression.</param>
    /// <returns>The other spelling when only that has a value, otherwise the name.</returns>
    private static string KeyIn(Dictionary<string, PreprocessorValue> values, string name)
    {
        if (values.Count == 0 || values.ContainsKey(name))
        {
            return name;
        }

        var other = name.StartsWith('$') ? name[1..] : "$" + name;
        return values.ContainsKey(other) ? other : name;
    }
}
