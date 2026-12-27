// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     What a line is for the preprocessor (PlantUML's <c>TLineType</c>).
/// </summary>
internal enum LineKind
{
    /// <summary>A line of the diagram.</summary>
    Plain,

    /// <summary><c>!$name = value</c>.</summary>
    Assignment,

    /// <summary><c>!define NAME value</c>.</summary>
    Define,

    /// <summary><c>!undef</c>.</summary>
    Undef,

    /// <summary><c>!assert</c>.</summary>
    Assert,

    /// <summary><c>!log</c>.</summary>
    Log,

    /// <summary><c>!dump_memory</c>.</summary>
    DumpMemory,

    /// <summary><c>!option</c>.</summary>
    Option,

    /// <summary><c>!startsub</c> or <c>!endsub</c>.</summary>
    PartMark,

    /// <summary>A directive of PlantUML that is not supported.</summary>
    Unsupported,
}

/// <content>
///     The directives of one line, and the assignments (PlantUML's <c>Eater*</c>).
/// </content>
internal sealed partial class PreprocessorRun
{
    /// <summary>The total length of the values of the macros so far.</summary>
    private long _defined;

    /// <summary>
    ///     Decides what a line is. A word behind a <c>!</c> that PlantUML does not know makes no directive.
    /// </summary>
    /// <param name="text">The line, trimmed.</param>
    /// <returns>The kind. Large and small letters are one here, as in PlantUML, which then refuses the large ones.</returns>
    public static LineKind KindOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length < 2 || text[0] != '!')
        {
            return LineKind.Plain;
        }

        if (ReadAssignment(text) is not null)
        {
            return LineKind.Assignment;
        }

        var end = EndOfName(text, 1);
        switch (text[1..end].ToLowerInvariant())
        {
            case "define" when StartsName(text, end, canHaveDollar: false):
                var name = EndOfName(text, SkipBlanks(text, end));
                return name < text.Length && text[name] == '(' ? LineKind.Unsupported : LineKind.Define;
            case "undef":
                return LineKind.Undef;
            case "assert":
                return LineKind.Assert;
            case "log":
                return LineKind.Log;
            case "dump_memory":
                return LineKind.DumpMemory;
            case "option":
                return LineKind.Option;
            case "startsub" or "endsub":
                return LineKind.PartMark;
            case "if" or "ifdef" or "ifndef" or "else" or "elseif" or "endif" or "while" or "endwhile" or "foreach" or "endfor" or
                "return" or "endfunction" or "endprocedure" or "enddefinelong" or
                "theme" or "include" or "include_once" or "include_many" or "includeurl" or "includesub" or "includedef" or "import":
            case "definelong" when StartsName(text, end, canHaveDollar: false):
            case "function" or "procedure" when StartsName(text, end, canHaveDollar: true):
            case "unquoted" or "final" when DeclaresFunction(text, end):
            case "end" when text[SkipBlanks(text, end)..EndOfName(text, SkipBlanks(text, end))].ToLowerInvariant() is "function" or "procedure" or "definelong":
                return LineKind.Unsupported;
            default:
                return LineKind.Plain;
        }
    }

    /// <summary>
    ///     Carries out an assignment (PlantUML's <c>EaterAffectation</c>).
    /// </summary>
    /// <param name="line">The line, whose kind is <see cref="LineKind.Assignment"/>.</param>
    /// <param name="source">The reader that stands at the line. A JSON value over several lines moves it to its last line.</param>
    /// <exception cref="PlantUmlException">Thrown when the value has a mistake or is too large, or the variable cannot be local here.</exception>
    public void Assign(SourceStatement line, LineReader source)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        var (name, scope, isConditional, index) = ReadAssignment(line.Text) ?? throw new ArgumentException("The line is no assignment.", nameof(line));
        var end = EndOfName(name, name[0] == '$' ? 1 : 0);
        if (end < name.Length)
        {
            var place = line.Text.IndexOf(name, StringComparison.Ordinal) + end;
            throw SvekSyntax.Error($"'{name[end]}' cannot stand in a name", line.Locate(place), "a name has letters, digits, and '_'");
        }

        if (isConditional && _memory.Get(name) is not null)
        {
            return;
        }

        PreprocessorValue value;
        var rest = line.Text.AsSpan(index);
        if (rest is ['+', ..] or ['-', not (>= '0' and <= '9'), ..] && double.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            // PlantUML breaks at +5 and -.5. They are texts, as every number is that is not whole
            value = PreprocessorValue.Of(rest.ToString());
        }
        else
        {
            var statement = rest is ['{' or '[', ..] ? JoinJson(line, index, source) : line;
            value = Expressions.Read(statement, ref index);
        }

        Set(name, () => value, scope, line.Location);
    }

    /// <summary>
    ///     Reads the parts of an assignment.
    /// </summary>
    /// <param name="text">The line, trimmed.</param>
    /// <returns>
    ///     The name, the word before it, whether only a new name gets the value (<c>?=</c>), and the index of the value; or
    ///     null when the line is no assignment.
    /// </returns>
    private static (string Name, VariableScope Scope, bool IsConditional, int Value)? ReadAssignment(string text)
    {
        var start = SkipBlanks(text, 1);
        var end = EndOfVariable(text, start);
        var scope = text[start..end].ToUpperInvariant() switch { "LOCAL" => VariableScope.Local, "GLOBAL" => VariableScope.Global, _ => VariableScope.None };
        var next = SkipBlanks(text, end);
        if (scope != VariableScope.None && next < text.Length && EndOfVariable(text, next) is var second && second > next)
        {
            (start, end, next) = (next, second, SkipBlanks(text, second));
        }
        else
        {
            // A variable can have the name local
            scope = VariableScope.None;
        }

        var isConditional = next < text.Length && text[next] == '?';
        next += isConditional ? 1 : 0;
        return end > start && next < text.Length && text[next] == '=' ? (text[start..end], scope, isConditional, SkipBlanks(text, next + 1)) : null;
    }

    /// <summary>
    ///     Finds the end of what stands where a directive has a name. As in PlantUML, a <c>-</c> and the characters from
    ///     U+D800 on count here, so that <c>!$a-b = 1</c> is an assignment with a mistake, and not a line of the diagram.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index to start at, where a <c>$</c> may stand.</param>
    /// <returns>The index behind the name, or <paramref name="start"/> when none starts there.</returns>
    private static int EndOfVariable(string text, int start)
    {
        var first = start < text.Length && text[start] == '$' ? start + 1 : start;
        var end = first;
        while (end < text.Length && (IsNamePart(text[end]) || text[end] is '-' or >= '\uD800') && !(end == first && char.IsAsciiDigit(text[end])))
        {
            end++;
        }

        return end > first ? end : start;
    }

    /// <summary>
    ///     Checks whether a name can start at a character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the character.</param>
    /// <returns>True for a <c>$</c> and for a part of a name that is no digit.</returns>
    private static bool IsNameStart(string text, int index) =>
        index < text.Length && (text[index] == '$' || (IsNamePart(text[index]) && !char.IsAsciiDigit(text[index])));

    /// <summary>
    ///     Checks whether a name stands behind the word of a directive, with a blank between them.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="index">The index behind the word.</param>
    /// <param name="canHaveDollar">Whether the name may start with <c>$</c>.</param>
    /// <returns>True when one does.</returns>
    private static bool StartsName(string text, int index, bool canHaveDollar)
    {
        var start = SkipBlanks(text, index);
        return start > index && EndOfVariable(text, start) > start && (canHaveDollar || text[start] != '$');
    }

    /// <summary>
    ///     Checks whether <c>function</c> or <c>procedure</c> with a name follows the words <c>unquoted</c> and <c>final</c>.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="index">The index behind the first word.</param>
    /// <returns>True when it does.</returns>
    private static bool DeclaresFunction(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            var end = EndOfName(text, index + 1);
            switch (text[(index + 1)..end].ToLowerInvariant())
            {
                case "unquoted" or "final":
                    index = end;
                    break;
                case "function" or "procedure":
                    return StartsName(text, end, canHaveDollar: true);
                default:
                    return false;
            }
        }

        return false;
    }

    /// <summary>
    ///     Carries out a line that is no assignment.
    /// </summary>
    /// <param name="line">The line.</param>
    private void Execute(SourceStatement line)
    {
        var kind = KindOf(line.Text);
        if (kind is LineKind.Define or LineKind.Undef or LineKind.Assert or LineKind.Log or LineKind.DumpMemory or LineKind.Option
            && WordOf(line) is var word && word.Any(char.IsUpper))
        {
            throw SvekSyntax.Error($"'!{word}' is not written in small letters", line.Location, $"write '!{word.ToLowerInvariant()}'");
        }

        switch (kind)
        {
            case LineKind.Plain:
                AddPlain(line);
                break;
            case LineKind.Define:
                Define(line);
                break;
            case LineKind.Undef:
                var start = SkipBlanks(line.Text, "!undef".Length);
                CheckName(line, start);
                _ = _memory.Remove(line.Text[start..EndOfName(line.Text, start + 1)]);
                break;
            case LineKind.Assert:
                Assert(line);
                break;
            case LineKind.Log:
                // Nobody reads the log of a drawing, but a mistake in it is one
                _ = Replace(line.Slice("!log".Length, line.Text.Length - "!log".Length));
                break;
            case LineKind.Option:
                // The options are a language, a style by hand, and texts beside the drawing: none of them changes ours
                CheckName(line, SkipBlanks(line.Text, "!option".Length));
                break;
            case LineKind.DumpMemory or LineKind.PartMark:
                // The marks of the parts that !includesub takes from a file draw nothing
                break;
            default:
                throw NotSupported(line);
        }
    }

    /// <summary>
    ///     Applies <c>!define NAME [value]</c>. The names in the value are replaced now (PlantUML's <c>EaterAffectationDefine</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <exception cref="PlantUmlException">Thrown when the value has a mistake, or the values are longer than the limit allows.</exception>
    private void Define(SourceStatement line)
    {
        var text = line.Text;
        var start = SkipBlanks(text, "!define".Length);
        CheckName(line, start);
        var end = EndOfName(text, start);
        var name = text[start..end];

        // (as in PlantUML, a no-break space is a part of the value)
        while (end < text.Length && char.IsWhiteSpace(text[end]) && text[end] is not ('\u00a0' or '\u2007' or '\u202f'))
        {
            end++;
        }

        var written = line.Slice(end, text.Length - end);
        var result = new SourceStatement.Builder();
        var value = Replace(written, result, _ => TooLong()) ? result.ToString() : written.Text;

        // (macros that double the one before would fill the memory)
        _defined += value.Length;
        if (_defined > limits.MaxTextSize)
        {
            throw TooLong();
        }

        Set(name, () => PreprocessorValue.Of(value), VariableScope.Global, written.Location);

        PlantUmlException TooLong() => new(
            PlantUmlDiagnosticCodes.LimitExceeded,
            string.Create(CultureInfo.InvariantCulture, $"the values of the '!define' lines are together longer than the limit of {limits.MaxTextSize} characters"),
            written.Location);
    }

    /// <summary>
    ///     Checks <c>!assert condition [: message]</c> (PlantUML's <c>EaterAssert</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <exception cref="PlantUmlException">Thrown when the condition does not hold, or one of the two has a mistake.</exception>
    private void Assert(SourceStatement line)
    {
        var index = "!assert".Length;
        if (Expressions.ReadToColon(line, ref index).IsTrue)
        {
            return;
        }

        var message = string.Empty;
        if (index < line.Text.Length)
        {
            index++;
            message = $": {DiagramDetector.Shorten(Expressions.Read(line, ref index).ToString())}";
        }

        throw SvekSyntax.Error($"the '!assert' does not hold{message}", line.Location, "change the values that it looks at, or take the line out");
    }

    /// <summary>
    ///     Refuses a directive without a name.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The index where the name must start.</param>
    /// <exception cref="PlantUmlException">Thrown when no name can start there.</exception>
    private static void CheckName(SourceStatement line, int index)
    {
        if (!IsNameStart(line.Text, index))
        {
            throw SvekSyntax.Error($"the '!{WordOf(line)}' has no name", line.Locate(index), "a name starts with '$', a letter, or '_'");
        }
    }

    /// <summary>
    ///     Gives a variable a value.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="value">Creates the value.</param>
    /// <param name="scope">Where the variable belongs.</param>
    /// <param name="location">The place that a refusal gets.</param>
    private void Set(string name, Func<PreprocessorValue> value, VariableScope scope, PlantUmlLocation location)
    {
        try
        {
            _memory.Set(name, value(), scope);
        }
        catch (PlantUmlException e) when (e.Line == 0)
        {
            throw new PlantUmlException(e.Code, e.Reason, location, e.Hint, e.InnerException);
        }
    }

    /// <summary>
    ///     Joins a line with those after it that belong to its JSON value, up to the bracket that closes the value. As in
    ///     PlantUML, nothing stands between two lines, so a word may go on in the next one.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="start">The index of the value.</param>
    /// <param name="source">The reader that stands at the line; moved to the last one.</param>
    /// <returns>The joined line. Without a closing bracket it has all lines, and the reading of the value finds the mistake.</returns>
    /// <exception cref="PlantUmlException">Thrown at an empty line, where PlantUML gives up too.</exception>
    private SourceStatement JoinJson(SourceStatement line, int start, LineReader source)
    {
        var (depth, isText, isEscape) = (0, false, false);
        Follow(line.Text.AsSpan(start));
        if (depth <= 0)
        {
            return line;
        }

        var joined = new SourceStatement.Builder();
        var last = line;
        joined.Append(line);
        while (depth > 0)
        {
            source.Next();
            if (source.Peek() is not { } next)
            {
                break;
            }

            if (next.Text.Length == 0)
            {
                throw SvekSyntax.Error("an empty line stands in a JSON value", next.Location, "take the empty line out");
            }

            last = next;
            Charge(1 + next.Text.Length, next.Location);
            joined.Append(next);
            Follow(next.Text);
        }

        return joined.Build(line.Lines, last.OriginOf(last.Text.Length));

        void Follow(ReadOnlySpan<char> text)
        {
            foreach (var c in text)
            {
                (isText, isEscape) = (isEscape || c != '"' ? isText : !isText, isText && !isEscape && c == '\\');
                depth += isText ? 0 : c switch { '{' or '[' => 1, '}' or ']' => -1, _ => 0 };
            }
        }
    }

    /// <summary>
    ///     Gets the word of a directive as it is written.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The word without its <c>!</c>.</returns>
    private static string WordOf(SourceStatement line) => line.Text[1..EndOfName(line.Text, 1)];

    /// <summary>
    ///     Creates the error of a directive that is not supported.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException NotSupported(SourceStatement line)
    {
        var word = WordOf(line).ToLowerInvariant();
        switch (word)
        {
            case "theme":
                return new PlantUmlException(
                    PlantUmlDiagnosticCodes.ThemeUnsupported,
                    "'!theme' is not supported",
                    line.Location,
                    "remove '!theme' and set the look with 'skinparam' statements");
            case "import" or ['i', 'n', 'c', 'l', 'u', 'd', 'e', ..]:
                return new PlantUmlException(
                    PlantUmlDiagnosticCodes.IncludeUnsupported,
                    $"'!{word}' is refused: a diagram reads no file",
                    line.Location,
                    "copy what the file holds into the diagram");
        }

        var name = SkipBlanks(line.Text, 1 + word.Length);
        return new PlantUmlException(
            PlantUmlDiagnosticCodes.PreprocessorUnsupported,
            word == "define"
                ? $"the macro '{DiagramDetector.Shorten(line.Text[name..EndOfName(line.Text, name)])}' has parameters, which are not supported"
                : $"the preprocessor directive '!{word}' is not supported",
            line.Location,
            "use only variables, expressions, built-in functions, and '!define' without parameters");
    }
}
