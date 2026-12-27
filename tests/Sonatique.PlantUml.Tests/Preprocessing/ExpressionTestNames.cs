using System.Text;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Variables and a few functions for the tests of expressions, as this text declares them:
///     <c>!function $f($a, $b=7)</c> with <c>!return "f(" + $a + "," + $b + ")"</c>, <c>!function $g($a=1)</c> with
///     <c>!return $a + 10</c>, <c>!function $h()</c> with <c>!return "h"</c>, <c>!function $set($a)</c> with
///     <c>!global $i = $a</c> and <c>!return $a</c>, and PlantUML's <c>%strlen</c>, <c>%size</c>, <c>%string</c>, and
///     <c>%not</c>.
/// </summary>
/// <param name="variables">The variables, each as its first assignment wrote it.</param>
internal sealed class ExpressionTestNames(IReadOnlyDictionary<string, PreprocessorValue> variables) : IExpressionNames
{
    /// <summary>The variables, which <c>$set</c> changes.</summary>
    private readonly Dictionary<string, PreprocessorValue> _variables = new(variables);

    /// <summary>The functions with the smallest and the largest number of their arguments.</summary>
    private static readonly Dictionary<string, (int Least, int Most)> Functions = new()
    {
        ["$f"] = (1, 2), ["$g"] = (0, 1), ["$h"] = (0, 0), ["$set"] = (1, 1), ["%strlen"] = (1, 1), ["%size"] = (1, 1), ["%string"] = (1, 1), ["%not"] = (1, 1),
    };

    /// <summary>Gets the units charged so far.</summary>
    public long Charged { get; private set; }

    /// <inheritdoc/>
    public PreprocessorValue? Variable(string name) =>
        _variables.GetValueOrDefault(name) ?? _variables.GetValueOrDefault(name.StartsWith('$') ? name[1..] : "$" + name);

    /// <inheritdoc/>
    public string Replace(SourceStatement text)
    {
        var line = text.Text;
        var result = new StringBuilder();
        for (var i = 0; i < line.Length;)
        {
            var end = i + 1;
            while (end < line.Length && IsNamePart(line[end]))
            {
                end++;
            }

            if ((line[i] != '$' && !IsNamePart(line[i])) || !_variables.TryGetValue(line[i..end], out var value))
            {
                // A name without its '$' starts only where a word starts
                end = IsNamePart(line[i]) ? end : i + 1;
                result.Append(line, i, end - i);
            }
            else
            {
                result.Append(value.Json is null ? value : JsonText.Follow(value.Json, text, i, ref end, Replace) is { } found ? PreprocessorValue.Of(found) : "");
            }

            i = end;
        }

        return result.ToString();

        static bool IsNamePart(char c) => char.IsLetter(c) || char.IsAsciiDigit(c) || c == '_' || char.IsSurrogate(c);
    }

    /// <inheritdoc/>
    public bool IsFunction(string name) => Functions.ContainsKey(name);

    /// <inheritdoc/>
    public PreprocessorValue Call(string name, CallArguments arguments, PlantUmlLocation location)
    {
        var (least, most) = Functions[name];
        var known = name switch { "$f" => new[] { "$a", "$b" }, "$g" => ["$a"], _ => [] };
        var values = arguments.Values.Concat(known.Skip(arguments.Values.Count).Select(k => arguments.Named.GetValueOrDefault(k))).ToList();
        if (arguments.Values.Count > most || values.Count < least || values.Take(least).Contains(null) || arguments.Named.Keys.Except(known.Skip(arguments.Values.Count)).Any())
        {
            throw new PlantUmlException(PlantUmlDiagnosticCodes.SyntaxError, $"the arguments do not fit {name}", location);
        }

        var first = values.ElementAtOrDefault(0);
        return name switch
        {
            "$f" => PreprocessorValue.Of($"f({first},{values[1] ?? PreprocessorValue.Of(7)})"),
            "$g" => first is null || first.Number is not null ? PreprocessorValue.Of((first?.Number ?? 1) + 10) : PreprocessorValue.Of($"{first}10"),
            "$h" => PreprocessorValue.Of("h"),
            "$set" => _variables["$i"] = first!,
            "%strlen" => PreprocessorValue.Of(first!.ToString().Length),
            "%string" => PreprocessorValue.Of(first!.ToString()),
            "%not" => PreprocessorValue.Of(!first!.IsTrue),
            _ => PreprocessorValue.Of(first!.Json switch
            {
                JsonObject o => o.Members.Count,
                JsonArray a => a.Items.Count,
                null when first.Number is null => first.Length,
                _ => 0,
            }),
        };
    }

    /// <inheritdoc/>
    public void Charge(long units, PlantUmlLocation location) => Charged += units;
}
