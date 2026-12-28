// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <content>
///     The names and the calls in texts (PlantUML's <c>applyFunctionsAndVariables</c> and <c>VariableManager</c>).
/// </content>
internal sealed partial class PreprocessorRun
{
    /// <summary>The units of a text that is no line, such as a bracket in a path, on top of those for its characters.</summary>
    private const long UnitsOfText = 20;

    /// <summary>The units to put the value of a name into a text, on top of those for its characters: it can be empty.</summary>
    private const long UnitsOfValue = 3;

    /// <inheritdoc/>
    public string ReplaceInExpression(SourceStatement text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Replace(text, isExpression: true);
    }

    /// <summary>
    ///     Replaces the names and the calls of a text that becomes no line of the diagram.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="isExpression">Whether it is a word of an expression.</param>
    /// <param name="canAddLines">Whether a procedure can be called in it.</param>
    /// <returns>The text with the values, or an empty one when a procedure took it into its lines.</returns>
    /// <exception cref="PlantUmlException">Thrown when a call or a path has a mistake, or a limit is exceeded.</exception>
    private string Replace(SourceStatement text, bool isExpression, bool canAddLines = false)
    {
        // A bracket in a path has a text of its own, so a character can be looked at many times
        Charge(UnitsOfText + text.Text.Length, text.Location);
        try
        {
            Enter(ref _texts, text.Location);
            var result = new SourceStatement.Builder();
            var isChanged = Replace(
                text,
                result,
                index => new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(CultureInfo.InvariantCulture, $"a value is longer than the limit of {limits.MaxTextSize} characters"),
                    text.Locate(index),
                    "make the value shorter"),
                isExpression,
                canAddLines);
            return isChanged switch { true => result.ToString(), false => text.Text, null => string.Empty };
        }
        finally
        {
            _texts--;
        }
    }

    /// <summary>
    ///     Finds the end of a name.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of its first letter, after a sign.</param>
    /// <returns>The index behind its last letter.</returns>
    internal static int EndOfName(string text, int start)
    {
        while (start < text.Length && IsNamePart(text[start]))
        {
            start++;
        }

        return start;
    }

    /// <summary>
    ///     Checks whether a character can be a part of a name.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a letter of any language, a digit, an underscore, or a half of an emoji.</returns>
    internal static bool IsNamePart(char c) => char.IsLetter(c) || char.IsAsciiDigit(c) || c == '_' || char.IsSurrogate(c);

    /// <summary>
    ///     Adds a line of the diagram with the values of its names and calls. The line feeds in the values divide it. A line
    ///     of a function is not drawn, but its calls run, as in PlantUML.
    /// </summary>
    /// <param name="line">The line.</param>
    private void AddPlain(SourceStatement line)
    {
        var end = line.OriginOf(line.Text.Length);
        var text = new SourceStatement.Builder();
        text.AppendInserted(line.Indent, line.OriginOf(0));
        var isChanged = Replace(line, text, _ => TooLong(), isExpression: false, canAddLines: true);
        if (isChanged is null || _kind == FunctionKind.Return)
        {
            return;
        }

        if (isChanged == true)
        {
            // The blanks and the line feeds of the values count too: a value can have nothing else
            Count(text.Length - line.Indent.Length);
            text.AppendInserted(line.Trail, end);
        }
        else
        {
            Count(line.Text.Length);
            if (string.IsNullOrEmpty(_pending.Text))
            {
                _lines.Add(line);
                return;
            }

            text = new SourceStatement.Builder();
            text.Append(line);
        }

        if (_pending.Text is { Length: > 0 } before)
        {
            Count(before.Length);
            Charge(before.Length + text.Length, line.Location);
            var whole = new SourceStatement.Builder();
            whole.AppendInserted(before, line.OriginOf(0));
            whole.AppendFrom(text);
            text = whole;
        }

        _pending = default;

        // A function can make characters that the reading takes out of a source: the mark of a nested diagram, and a
        // carriage return, which PlantUML writes into its drawing, where it is shown as a blank
        text.Replace(NestedDiagrams.Mark, '\uFFFD');
        text.Replace('\r', ' ');
        _lines.AddRange(text.BuildLines(line.Lines, end));
    }

    /// <summary>
    ///     Replaces the names and the calls of a text in one pass. A value is not read again.
    /// </summary>
    /// <param name="statement">The text.</param>
    /// <param name="result">Receives the text; the characters of a value have the place of the name.</param>
    /// <param name="tooLong">Creates the error, for the index of a name, when the result exceeds <see cref="PlantUmlLimits.MaxTextSize"/>.</param>
    /// <param name="isExpression">Whether the text is a word of an expression, and not a line.</param>
    /// <param name="canAddLines">Whether a procedure can be called in the text: a line of the diagram, or the text of a macro.</param>
    /// <returns>True when something was replaced, false when nothing was, or null when a procedure took the text into its lines.</returns>
    /// <exception cref="PlantUmlException">Thrown when a call or a path has a mistake, or a limit is exceeded.</exception>
    private bool? Replace(SourceStatement statement, SourceStatement.Builder result, Func<int, PlantUmlException> tooLong, bool isExpression, bool canAddLines = false)
    {
        var text = statement.Text;
        if (_memory.IsEmpty && _functions.IsEmpty && !text.Contains('%'))
        {
            return false;
        }

        // Each sign can be a name of its own, which is looked for in up to three places
        Charge(text.AsSpan().Count('$') + text.AsSpan().Count('%'), statement.Location);
        var (start, isChanged) = (result.Length, false);
        for (var i = 0; i < text.Length;)
        {
            // A name with a sign starts anywhere, and another one where a word starts, which the end of \n is too. (A variable
            // that %set_variable_value gives no name stands nowhere)
            var isSign = text[i] is '$' or '%';
            var end = EndOfName(text, isSign ? i + 1 : i);
            if (end > i && (isSign || i == 0 || !IsNamePart(text[i - 1]) || IsLineBreak(text, i - 1)))
            {
                var name = text[i..end];
                if (end < text.Length && text[end] == '(' && IsFunction(name))
                {
                    var arguments = ReadArguments(statement, name, ref end);
                    var location = statement.Locate(i);
                    if (canAddLines && FindProcedure(name, arguments, location) is var (procedure, values))
                    {
                        var (before, behind) = procedure.IsMacro && name != "%invoke_procedure"
                            ? BesideMacro(statement, i, end)
                            : (result.ToString(), text[end..] + statement.Trail);
                        AddLinesOf(procedure, values, before, behind, location);
                        return null;
                    }

                    Insert(Call(name, arguments, arguments.Named, location), i);
                    i = end;
                    continue;
                }

                if (_memory.GetAsWritten(name) is { } value)
                {
                    // ## beside a name parts it from the letters there, and goes with it
                    result.RemoveHashes();
                    Insert(value.Json is { } json ? ValueOfPath(json, statement, i, ref end, isExpression) : value, i);
                    i = string.CompareOrdinal(text, end, "##", 0, 2) == 0 ? end + 2 : end;
                    continue;
                }
            }

            // A sign and a line break are no part of the word behind them
            end = isSign || IsLineBreak(text, i) ? i + 1 : Math.Max(end, i + 1);
            for (; i < end; i++)
            {
                result.Append(text[i], statement.OriginOf(i));
            }
        }

        return isChanged;

        void Insert(PreprocessorValue? value, int index)
        {
            isChanged = true;
            if (value is null)
            {
                return;
            }

            if (result.Length - start + (long)value.Length > limits.MaxTextSize)
            {
                throw tooLong(index);
            }

            Charge(UnitsOfValue + value.Length, statement.Locate(index));
            result.AppendInserted(value.ToString(), statement.OriginOf(index));
        }
    }

    /// <summary>
    ///     Gets what stands in a text for a name whose value is JSON, with the path behind the name.
    /// </summary>
    /// <param name="value">The value of the name.</param>
    /// <param name="statement">The text.</param>
    /// <param name="start">The index of the name.</param>
    /// <param name="index">The index behind the name; advanced behind the path.</param>
    /// <param name="isExpression">Whether the text is a word of an expression, and not a line.</param>
    /// <returns>The value, or null for a key that is not there.</returns>
    private PreprocessorValue? ValueOfPath(JsonValue value, SourceStatement statement, int start, ref int index, bool isExpression)
    {
        // A key is looked for one by one, which is quick beside the writing of a value of that length
        Charge(value.Length / JsonText.LengthOfSearch, statement.Locate(start));
        return JsonText.Follow(value, statement, start, ref index, ReplaceInExpression, isExpression) is { } found ? PreprocessorValue.Of(found) : null;
    }

    /// <summary>
    ///     Checks whether a letter is the end of a line break (<c>\n</c>) in a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the letter.</param>
    /// <returns>True when it is.</returns>
    private static bool IsLineBreak(string text, int index) => index > 0 && text[index] == 'n' && text[index - 1] == '\\';

    /// <summary>
    ///     Finds the next character that is no blank.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index to start at.</param>
    /// <returns>The index, or the length of the text.</returns>
    private static int SkipBlanks(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }

    /// <summary>
    ///     Cuts a line at the marks of <c>%breakline()</c>, but not between <c>{{</c> and <c>}}</c>, where they divide the
    ///     lines of a nested diagram (PlantUML's <c>Jaws.mutateExpandsBreakline</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The lines, with an empty one behind a mark at the end.</returns>
    private static IEnumerable<SourceStatement> CutAtBreaklines(SourceStatement line)
    {
        var text = line.Text;
        if (!text.Contains(LineMarks.Breakline))
        {
            return [line];
        }

        var lines = new List<SourceStatement>();
        var (start, level) = (0, 0);
        for (var i = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && text[i + 1] == text[i])
            {
                level += text[i] switch { '{' => 1, '}' => -1, _ => 0 };
            }

            if (text[i] == LineMarks.Breakline && level <= 0)
            {
                lines.Add(line.Line(start, i, start == 0 ? line.Indent : string.Empty));
                start = i + 1;
            }
        }

        lines.Add(line.Line(start, text.Length, start == 0 ? line.Indent : string.Empty, line.Trail));
        return lines;
    }
}
