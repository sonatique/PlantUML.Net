// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <content>
///     The parts of a text (PlantUML's <c>EaterStartsub</c> and <c>EaterIncludesub</c>).
/// </content>
internal sealed partial class PreprocessorRun
{
    /// <summary>How many files and parts can stand inside each other.</summary>
    private const int MaxIncludes = 32;

    /// <summary>The parts so far, by their names.</summary>
    private readonly Dictionary<string, IReadOnlyList<SourceStatement>> _parts = new(StringComparer.Ordinal);

    /// <summary>The number of files and parts that run inside each other.</summary>
    private int _includes;

    /// <summary>
    ///     Reads a part and keeps it. A later part takes the place of one with the same name.
    /// </summary>
    /// <param name="line">The <c>!startsub</c>.</param>
    /// <param name="source">The reader that stands at it; moved to the <c>!endsub</c>.</param>
    /// <returns>The lines of the part.</returns>
    /// <exception cref="PlantUmlException">Thrown at the <c>!startsub</c> when its name is none, or no <c>!endsub</c> comes before the next one.</exception>
    public IReadOnlyList<SourceStatement> ReadPart(SourceStatement line, LineReader source)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(source);
        var name = PartNameOf(line);
        var lines = new List<SourceStatement>();
        for (source.Next(); source.Peek() is { } next; source.Next())
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (KindOf(next.Text))
            {
                case LineKind.EndPart:
                    _parts[name] = lines;
                    return lines;
                case LineKind.StartPart:
                    throw PartNotClosed(line, next);
                default:
                    lines.Add(next);
                    break;
            }
        }

        throw PartNotClosed(line, null);
    }

    /// <summary>
    ///     Reads the name behind a <c>!startsub</c>.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The name.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none, or something else is there.</exception>
    public static string PartNameOf(SourceStatement line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var start = SkipBlanks(line.Text, 1 + CheckWord(line).Length);
        var name = line.Text[start..];
        return name.Length == 0 ? throw NoName(line)
            : name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ? name
            : throw SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' is no name of a part", line.Locate(start), "a name has the letters from A to Z, digits, and '_'");
    }

    /// <summary>
    ///     Creates the error of a part without an end.
    /// </summary>
    /// <param name="line">The <c>!startsub</c>.</param>
    /// <param name="next">The next one, or null when none comes.</param>
    /// <returns>The error.</returns>
    public static PlantUmlException PartNotClosed(SourceStatement line, SourceStatement? next)
    {
        ArgumentNullException.ThrowIfNull(line);
        return SvekSyntax.Error(
            $"the '!startsub' has no '!endsub'{(next is null ? null : $" before the next one, in {next.Location.NameFor(line.Location)}")}",
            line.Location,
            "write '!endsub' behind the last line of the part; no part can stand in another one");
    }

    /// <summary>
    ///     Carries out <c>!includesub NAME</c>: the lines of the part run again, with the values of now.
    /// </summary>
    /// <param name="line">The line.</param>
    private void IncludePart(SourceStatement line)
    {
        _ = CheckWord(line);
        var name = ReadIncluded(line);
        if (name.Contains('!'))
        {
            throw NotSupported(line);
        }

        // As in PlantUML the comments are looked for a second time
        RunIncluded(line, () => WithoutComments(_parts.TryGetValue(name, out var part)
            ? part
            : throw SvekSyntax.Error($"there is no part '{DiagramDetector.Shorten(name)}' before this line", PlaceOfName(line), "write the part between '!startsub' and '!endsub' before it")));
    }

    /// <summary>
    ///     Runs lines in the place of an include, with the variables that the line of it sees.
    /// </summary>
    /// <param name="line">The include.</param>
    /// <param name="read">Gets the lines.</param>
    private void RunIncluded(SourceStatement line, Func<IReadOnlyList<SourceStatement>> read)
    {
        try
        {
            Enter(ref _includes, line.Location);
            if (_includes > MaxIncludes)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(CultureInfo.InvariantCulture, $"more than {MaxIncludes} files and parts stand inside each other"),
                    line.Location,
                    "check that no file or part includes itself");
            }

            var lines = read();
            Charge(UnitsOfCall + lines.Sum(ListReader.UnitsOf), line.Location);
            _ = Execute(lines, _memory);
        }
        finally
        {
            _includes--;
        }
    }

    /// <summary>
    ///     Reads what an include names, with the values of the names and the calls in it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The text behind the word of the directive.</returns>
    private string ReadIncluded(SourceStatement line)
    {
        var start = 1 + WordOf(line).Length;
        var name = Replace(line.Slice(start, line.Text.Length - start), isExpression: false).Trim();
        return name.Length > 0 ? name : throw NoName(line);
    }

    /// <summary>
    ///     Gets the place of what stands behind the word of a directive.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The place.</returns>
    private static PlantUmlLocation PlaceOfName(SourceStatement line) => line.Locate(SkipBlanks(line.Text, 1 + WordOf(line).Length));

    /// <summary>
    ///     Creates the error of a part or an include without a name.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException NoName(SourceStatement line) =>
        SvekSyntax.Error($"the '!{WordOf(line)}' has no name", PlaceOfName(line), "write the name behind it");
}
