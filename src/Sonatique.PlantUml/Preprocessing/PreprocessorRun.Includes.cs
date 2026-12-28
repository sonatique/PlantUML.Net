// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <content>
///     The parts of a text and the included files (PlantUML's <c>EaterStartsub</c>, <c>EaterIncludesub</c> and
///     <c>EaterInclude</c>).
/// </content>
internal sealed partial class PreprocessorRun
{
    /// <summary>How many files and parts can stand inside each other.</summary>
    private const int MaxIncludes = 32;

    /// <summary>The units of an include, also of one that passes over a file, on top of those for its path and its lines.</summary>
    private const long UnitsOfInclude = 500;

    /// <summary>The units of each character of a file or a path: a line of it is made anew, character by character.</summary>
    private const long UnitsOfReadCharacter = 4;

    /// <summary>The units of each line of a file, on top of those for its characters.</summary>
    private const long UnitsOfReadLine = 100;

    /// <summary>The parts so far, by their names.</summary>
    private readonly Dictionary<string, IReadOnlyList<SourceStatement>> _parts = new(StringComparer.Ordinal);

    /// <summary>The files that were included, each with what was chosen of it: the choice makes another file of it.</summary>
    private readonly HashSet<(string Name, string? Choice)> _included = [];

    /// <summary>The number of files and parts that run inside each other.</summary>
    private int _includes;

    /// <summary>
    ///     The folder of the file whose lines run, as <see cref="IncludedFiles.Combine"/> takes it. The lines of a procedure
    ///     run in the folder of its caller, as in PlantUML.
    /// </summary>
    private string _folder = string.Empty;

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
    ///     Carries out <c>!include file</c> or <c>!include file!choice</c>, and the same with <c>!include_many</c>,
    ///     <c>!include_once</c> and <c>!includeurl</c>: the lines of the file run in its place.
    /// </summary>
    /// <param name="line">The line.</param>
    private void Include(SourceStatement line)
    {
        if (!_files.CanRead)
        {
            throw NotSupported(line);
        }

        var word = CheckWord(line);
        var written = ReadIncluded(line);
        var end = written.LastIndexOf('!');
        var (name, choice) = end < 0 ? (PathOf(line, written), null) : (PathOf(line, written[..end]), written[(end + 1)..]);
        if (!_included.Add((name, choice)) && word != "include_many")
        {
            // Only !include_once finds a mistake in it. The others pass over a file that was read
            if (word == "include_once")
            {
                throw SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' is included already", line.Location, "write '!include', which passes over a file that was included");
            }

            return;
        }

        RunIncluded(line, FolderOf(name), () => IncludedFiles.Block(Open(line, name), choice, line.Location));
    }

    /// <summary>
    ///     Carries out <c>!includesub NAME</c>, where the lines of a part run again, with the values of now, and
    ///     <c>!includesub file!NAME</c>, where only those of the part of a file run, each time.
    /// </summary>
    /// <param name="line">The line.</param>
    private void IncludePart(SourceStatement line)
    {
        _ = CheckWord(line);
        var written = ReadIncluded(line);
        if (written.IndexOf('!') is >= 0 and var end)
        {
            if (!_files.CanRead)
            {
                throw NotSupported(line);
            }

            var name = PathOf(line, written[..end]);
            RunIncluded(line, FolderOf(name), () => IncludedFiles.Part(Open(line, name), written[(end + 1)..], line.Location));
            return;
        }

        RunIncluded(line, _folder, () =>
        {
            if (!_parts.TryGetValue(written, out var part))
            {
                throw SvekSyntax.Error($"there is no part '{DiagramDetector.Shorten(written)}' before this line", PlaceOfName(line), "write the part between '!startsub' and '!endsub' before it");
            }

            // As in PlantUML the comments are looked for a second time, which reads also the lines that it takes away
            Charge(part.Sum(ListReader.UnitsOf), line.Location);
            return WithoutComments(part);
        });
    }

    /// <summary>
    ///     Gets a file, and charges the reading of all its lines. This counts each time, because each time makes them anew.
    /// </summary>
    /// <param name="line">The include.</param>
    /// <param name="name">The name of the file.</param>
    /// <returns>Its lines.</returns>
    private SourceLines Open(SourceStatement line, string name)
    {
        var file = _files.Open(name, line.Location);
        Charge((UnitsOfReadCharacter * file.Text.Length) + (UnitsOfReadLine * file.Count), line.Location);
        return file;
    }

    /// <summary>
    ///     Runs lines in the place of an include, with the variables that the line of it sees.
    /// </summary>
    /// <param name="line">The include.</param>
    /// <param name="folder">The folder from which the names in the lines start.</param>
    /// <param name="read">Gets the lines.</param>
    private void RunIncluded(SourceStatement line, string folder, Func<IReadOnlyList<SourceStatement>> read)
    {
        var outer = _folder;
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
            Charge(lines.Sum(ListReader.UnitsOf), line.Location);
            _folder = folder;
            _ = Execute(lines, _memory);
        }
        finally
        {
            _includes--;
            _folder = outer;
        }
    }

    /// <summary>
    ///     Reads what an include names, with the values of the names and the calls in it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The text behind the word of the directive.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none, it is too long for a name, or the work is used up.</exception>
    private string ReadIncluded(SourceStatement line)
    {
        Charge(UnitsOfInclude, line.Location);
        var start = 1 + WordOf(line).Length;

        // (%chr can make the mark of a nested diagram, which would cut a message)
        var name = NestedDiagrams.WithoutMarks(Replace(line.Slice(start, line.Text.Length - start), isExpression: false).Trim());
        return name.Length == 0 ? throw NoName(line)
            : name.Length <= IncludedFiles.MaxNameLength ? name
            : throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the name '{DiagramDetector.Shorten(name)}' is longer than {IncludedFiles.MaxNameLength} characters"),
                line.Location,
                "write a shorter name");
    }

    /// <summary>
    ///     Gets the name of a file for the caller.
    /// </summary>
    /// <param name="line">The include.</param>
    /// <param name="name">The name in it.</param>
    /// <returns>The path of the file from the diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown for a name that the caller is never asked for, and when the work is used up.</exception>
    private string PathOf(SourceStatement line, string name)
    {
        // The folder can be much longer than the line
        Charge(UnitsOfReadCharacter * (_folder.Length + name.Length), line.Location);
        return IncludedFiles.Combine(_folder, name) ?? throw new PlantUmlException(
            PlantUmlDiagnosticCodes.IncludeUnsupported,
            name is ['<', .., '>']
                ? $"'!{WordOf(line)} {DiagramDetector.Shorten(name)}' is not supported yet: the library brings no files"
                : $"'{DiagramDetector.Shorten(name)}' is no name that a diagram can include",
            line.Location,
            "write the path of a file from the folder of the file that includes it, such as 'parts/a.puml': an address, a drive, '/' or '~' at the start, and a blank or a full stop at the end cannot stand in it");
    }

    /// <summary>
    ///     Gets the folder of a file.
    /// </summary>
    /// <param name="name">Its path.</param>
    /// <returns>The path up to its last <c>/</c>, or an empty text.</returns>
    private static string FolderOf(string name) => name[..Math.Max(0, name.LastIndexOf('/'))];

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
