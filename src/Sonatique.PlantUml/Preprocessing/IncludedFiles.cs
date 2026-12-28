// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The files that one text includes. Their texts come from the caller, who gets each name once.
/// </summary>
/// <remarks>
///     The name comes from the text of a stranger, so only a plain name that means the same on every computer reaches the
///     caller (<see cref="Combine"/>). An instance belongs to one run on one thread.
/// </remarks>
/// <param name="read">Gives the text of a file, or null when there is none; null when the caller gives no files.</param>
/// <param name="limits">The limits of the call.</param>
/// <param name="length">The length of the text that includes the files, which counts for the limit too.</param>
/// <param name="cancellationToken">A token that stops the run.</param>
internal sealed class IncludedFiles(Func<string, string?>? read, PlantUmlLimits limits, int length = 0, CancellationToken cancellationToken = default)
{
    /// <summary>The length of the longest name that the caller is asked for.</summary>
    public const int MaxNameLength = 1_000;

    /// <summary>How many names the caller is asked for.</summary>
    private const int MaxNames = 100;

    /// <summary>The texts so far, by their names.</summary>
    private readonly Dictionary<string, string> _texts = new(StringComparer.Ordinal);

    /// <summary>The length of the text and of its files so far.</summary>
    private long _length = length;

    /// <summary>
    ///     Gets a value indicating whether the caller gives files.
    /// </summary>
    public bool CanRead => read is not null;

    /// <summary>
    ///     Gets the name of a file for the caller: its path from the diagram, with <c>/</c> only, without <c>.</c>, and with
    ///     <c>..</c> only at its start.
    /// </summary>
    /// <param name="folder">The folder of the file that has the include, in the same form.</param>
    /// <param name="name">The name in the include.</param>
    /// <returns>
    ///     The name; or null for one that nobody is asked for: an address, an absolute path, one with a drive, and what the
    ///     systems read in different ways.
    /// </returns>
    public static string? Combine(string folder, string name)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(name);

        // A colon stands in every address, behind a drive, and before a hidden part of a file on Windows
        name = name.Replace('\\', '/');
        if (name is "" or ['/', ..] || name.Contains(':') || HasSpecialForm(name))
        {
            return null;
        }

        var parts = new List<string>();
        foreach (var part in $"{folder}/{name}".Split('/'))
        {
            if (part == ".." && parts.Count > 0 && parts[^1] != "..")
            {
                parts.RemoveAt(parts.Count - 1);
            }
            else if (part is not ("" or "."))
            {
                if (part != ".." && !IsPlain(part))
                {
                    return null;
                }

                parts.Add(part);
            }
        }

        var path = string.Join('/', parts);
        return path.Length is 0 or > MaxNameLength || parts[^1] == ".." || HasSpecialForm(path) ? null : path;

        // ~ is the folder of a user, and the brackets are names of PlantUML
        static bool HasSpecialForm(string text) => text is ['~', ..] or ['[', .., ']'] or ['<', .., '>'];
    }

    /// <summary>
    ///     Gets the lines of a file.
    /// </summary>
    /// <param name="name">Its name, as <see cref="Combine"/> gives it.</param>
    /// <param name="location">The place of the include.</param>
    /// <returns>The lines, whose places have the include and the file.</returns>
    /// <exception cref="PlantUmlException">Thrown at the include when the file cannot be read, or a limit is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Thrown by the caller, or when the token is canceled behind the caller's work.</exception>
    public SourceLines Open(string name, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!_texts.TryGetValue(name, out var text))
        {
            if (_texts.Count == MaxNames)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(CultureInfo.InvariantCulture, $"the diagram asks for more than {MaxNames} files"),
                    location,
                    "put the lines of several files into one");
            }

            text = Read(name, location);
            _length += text.Length;
            if (_length > (long)limits.MaxTextSize * Preprocessor.SourceLengthFactor)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"with '{DiagramDetector.Shorten(name)}' the diagram and its files are longer than {Preprocessor.SourceLengthFactor} times the limit of {limits.MaxTextSize} characters"),
                    location,
                    "include less");
            }

            // (a mark of the encoding at the start is no part of the text)
            _texts.Add(name, text = NestedDiagrams.WithoutMarks(text.StartsWith('\ufeff') ? text[1..] : text));
        }

        return new SourceLines(text, name, location);
    }

    /// <summary>
    ///     Gets the lines that <c>!include</c> takes from a file (PlantUML's <c>PreprocessorUtils</c> and
    ///     <c>StartDiagramExtractReader</c>): those of one diagram, or all of a file without <c>@start</c>.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="choice">
    ///     The number of the diagram from 0 on, or the name in its <c>@startuml(id=name)</c>; null for the first one. A file
    ///     without <c>@start</c> has nothing to choose from.
    /// </param>
    /// <param name="location">The place of the include.</param>
    /// <returns>The lines, without the comments.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no such diagram, or lines would be lost.</exception>
    public static IReadOnlyList<SourceStatement> Block(SourceLines file, string? choice, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(file);
        var isNumber = !string.IsNullOrEmpty(choice) && choice.All(char.IsAsciiDigit);
        var number = isNumber && int.TryParse(choice, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
        var id = $"id={choice}";
        var (inComment, openedAt, count) = (false, -1, 0);
        for (var i = FindStart(0); i >= 0; i = FindStart(i + 1), count++)
        {
            if (IsChosen(file.LineText(i), count))
            {
                // As in PlantUML the diagram of a file needs no end
                var startsInComment = inComment;
                var end = Preprocessor.FindTag(file, i + 1, "@end", ref inComment, ref openedAt);
                return RawLines.Read(file, i + 1, end < 0 ? EndOf(file) : end, joinsLines: true, startsInComment, hasTags: false);
            }
        }

        if (count > 0)
        {
            throw NotThere(file, $"diagram '{DiagramDetector.Shorten(choice!)}'", location, "give the number of the diagram, from 0 on, or the name in its '@startuml(id=name)'");
        }

        (inComment, openedAt) = (false, -1);
        if (Preprocessor.FindTag(file, 0, "@end", ref inComment, ref openedAt) is >= 0 and var stray)
        {
            // PlantUML takes the lines behind it into the diagram, and the tag with them
            var line = file.LineText(stray);
            throw SvekSyntax.Error(
                $"'{TagOf(line)}' ends a diagram that no '@start' begins",
                file.Locate(file.StartOf(stray) + line.Length - line.TrimStart().Length),
                "write '@startuml' before the first line, or take this line out");
        }

        // (as in PlantUML a \ at the end of a line is a part of it here)
        return RawLines.Read(file, 0, EndOf(file), joinsLines: false, hasTags: false);

        int FindStart(int from) => Preprocessor.FindTag(file, from, "@start", ref inComment, ref openedAt);

        bool IsChosen(string line, int index)
        {
            if (choice is null || isNumber)
            {
                return choice is null || index == number;
            }

            // (something must follow the name: PlantUML reads "@startuml id=x" at the end of a line as another tag)
            for (var i = line.IndexOf(id, StringComparison.Ordinal); i >= 0 && choice.Length > 0; i = line.IndexOf(id, i + 1, StringComparison.Ordinal))
            {
                if (i + id.Length < line.Length && !char.IsAsciiLetterOrDigit(line[i + id.Length]) && line[i + id.Length] != '_')
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    ///     Gets the lines of a part of a file (PlantUML's <c>Sub.fromFile</c>): those of every part with the name, in all its
    ///     diagrams.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="part">The name of the part.</param>
    /// <param name="location">The place of the include.</param>
    /// <returns>The lines, without the comments.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no such part, or the marks of one have a mistake.</exception>
    public static IReadOnlyList<SourceStatement> Part(SourceLines file, string part, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(file);
        var lines = new List<SourceStatement>();
        var isFound = false;
        SourceStatement? open = null;

        // (as in PlantUML a header has no meaning here, and a part in it is one)
        foreach (var line in RawLines.Read(file, 0, EndOf(file), joinsLines: true, hasTags: false, hasHeader: false))
        {
            switch (PreprocessorRun.KindOf(line.Text))
            {
                case LineKind.StartPart when open is not null:
                    throw PreprocessorRun.PartNotClosed(open, line);
                case LineKind.StartPart when PreprocessorRun.PartNameOf(line) == part:
                    (open, isFound) = (line, true);
                    break;
                case LineKind.StartPart:
                    break;
                case LineKind.EndPart:
                    open = null;
                    break;
                default:
                    if (open is not null && Preprocessor.TagOf(line.Text, "@end") is not null)
                    {
                        throw SvekSyntax.Error($"'{TagOf(line.Text)}' stands in a part", line.Location, "write '!endsub' before it");
                    }

                    if (open is not null)
                    {
                        lines.Add(line);
                    }

                    break;
            }
        }

        return open is not null ? throw PreprocessorRun.PartNotClosed(open, null)
            : isFound ? lines
            : throw NotThere(file, $"part '{DiagramDetector.Shorten(part)}'", location, "write the part between '!startsub' and '!endsub' in the file");
    }

    /// <summary>
    ///     Decides whether a part of a path is the name of a file or a folder on every system.
    /// </summary>
    /// <param name="name">The part.</param>
    /// <returns>False for a character that is no letter of a name, and for a name that Windows reads as another one.</returns>
    private static bool IsPlain(string name)
    {
        // Half an emoji comes out as U+FFFD, which stands for a character that nobody knows
        foreach (var rune in name.EnumerateRunes())
        {
            if (rune.Value is '\ufffd' or NestedDiagrams.Mark
                || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse)
            {
                return false;
            }
        }

        // Windows drops the blanks and the full stops at the end, so ".. " could lead out of a folder
        if (name[^1] == '.' || char.IsWhiteSpace(name[^1]))
        {
            return false;
        }

        // A device, which has no end and can wait for ever, whatever ending its name has
        var device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return device is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" or ['C', 'O', 'M', (>= '1' and <= '9') or '¹' or '²' or '³'] or ['L', 'P', 'T', (>= '1' and <= '9') or '¹' or '²' or '³']);
    }

    /// <summary>
    ///     Asks the caller for a file.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="location">The place of the include.</param>
    /// <returns>Its text.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none, and around an exception of the caller.</exception>
    /// <exception cref="OperationCanceledException">Thrown by the caller, or when the token is canceled now.</exception>
    private string Read(string name, PlantUmlLocation location)
    {
        string? text = null;
        Exception? mistake = null;
        try
        {
            text = read!(name);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            mistake = e;
        }

        // A function that sees the cancel can end with no text or another exception, and that says nothing about the file
        cancellationToken.ThrowIfCancellationRequested();

        // The message of the caller's exception can hold a path of the computer, so it stays in the inner one
        // (a throw in the catch keeps the stack of this step, and a function that draws can come here again and again)
        return text ?? throw new PlantUmlException(
            PlantUmlDiagnosticCodes.IncludeUnsupported,
            mistake is null ? $"'{DiagramDetector.Shorten(name)}' is not there, or may not be read" : $"'{DiagramDetector.Shorten(name)}' cannot be read",
            location,
            "write the path of the file from the folder of the file that includes it, without quotes and without a comment behind it",
            mistake);
    }

    /// <summary>
    ///     Gets the number of lines of a file. What is behind the last line end is a line only when something is there.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>The number.</returns>
    private static int EndOf(SourceLines file) => file.StartOf(file.Count - 1) == file.Text.Length ? file.Count - 1 : file.Count;

    /// <summary>
    ///     Gets the tag of a line that ends a diagram, as it is written.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The tag with its <c>@</c>.</returns>
    private static string TagOf(string line) => DiagramDetector.Shorten(line.Trim()[..("@end".Length + Preprocessor.TagOf(line, "@end")!.Length)]);

    /// <summary>
    ///     Creates the error of something that a file does not have.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="what">What is not there.</param>
    /// <param name="location">The place of the include.</param>
    /// <param name="hint">How to write it.</param>
    /// <returns>The error.</returns>
    private static PlantUmlException NotThere(SourceLines file, string what, PlantUmlLocation location, string hint) =>
        SvekSyntax.Error($"'{DiagramDetector.Shorten(file.Locate(0).InFile!.Name)}' has no {what}", location, hint);
}
