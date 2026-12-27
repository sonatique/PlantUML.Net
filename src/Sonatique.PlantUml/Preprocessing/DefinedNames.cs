// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     Reads the condition of an <c>!ifdef</c>: names with <c>!</c>, <c>&amp;</c> or <c>&amp;&amp;</c>, <c>|</c> or
///     <c>||</c>, and parentheses (PlantUML's <c>EvalBoolean</c>).
/// </summary>
/// <remarks>
///     As in PlantUML the parentheses that are open at the end need not be closed. Nothing here is recursive, and the
///     class is stateless.
/// </remarks>
internal static class DefinedNames
{
    /// <summary>
    ///     Works out the condition that fills the rest of a statement.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index to start at.</param>
    /// <param name="isDefined">Decides whether a name has a value or is a function.</param>
    /// <returns>Whether the condition holds.</returns>
    /// <exception cref="PlantUmlException">Thrown where a name or a sign is missing.</exception>
    public static bool Read(SourceStatement statement, int index, Func<string, bool> isDefined)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(isDefined);
        var text = statement.Text;

        // For each open parenthesis what stands before it: whether a side of a | holds, whether the names behind that | do, and
        // whether a ! is there
        var open = new Stack<(bool Any, bool All, bool IsNot)>();
        var (any, all, isNot) = (false, true, false);
        while (true)
        {
            while (true)
            {
                if (Skip('!'))
                {
                    isNot = !isNot;
                }
                else if (Skip('('))
                {
                    open.Push((any, all, isNot));
                    (any, all, isNot) = (false, true, false);
                }
                else
                {
                    break;
                }
            }

            var start = index;
            while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] is '_' or '$'))
            {
                index++;
            }

            if (index == start)
            {
                throw Missing("a name");
            }

            all &= isDefined(text[start..index]) != isNot;
            bool isAnd;
            while (!(isAnd = Skip('&')) && !Skip('|'))
            {
                if (!open.TryPop(out var outer))
                {
                    return index == text.Length ? any | all : throw Missing("'&' or '|'");
                }

                _ = Skip(')');
                (any, all) = (outer.Any, outer.All & ((any | all) != outer.IsNot));
            }

            _ = Skip(isAnd ? '&' : '|');
            (any, all, isNot) = isAnd ? (any, all, false) : (any | all, true, false);
        }

        bool Skip(char sign)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index]))
            {
                index++;
            }

            if (index == text.Length || text[index] != sign)
            {
                return false;
            }

            index++;
            return true;
        }

        PlantUmlException Missing(string what) => SvekSyntax.Error(
            $"{what} is missing {(index == text.Length ? "at the end" : $"before '{DiagramDetector.Shorten(text[index..])}'")}",
            statement.Locate(index),
            "write names with '!', '&', '|', and parentheses, such as !ifdef A | (B & !C)");
    }
}
