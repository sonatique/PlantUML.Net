// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <summary>
///     The declaration of an element of another kind in a class diagram.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Display">The text that is drawn, or null for the name.</param>
/// <param name="Symbol">The symbol, or null for a state.</param>
/// <param name="Stereotype">The stereotypes. The spot shows only when a class has the name already.</param>
/// <param name="Colors">The colors, or null.</param>
/// <param name="Tags">The tags, without their <c>$</c>.</param>
internal sealed record MixedElement(string Name, string? Display, DescriptionSymbol? Symbol, Stereotype Stereotype, ElementColors? Colors, IReadOnlyList<string> Tags);

/// <summary>
///     The elements that a graph diagram takes from another kind: those of description and state diagrams in a class
///     diagram, and the maps and tables of json in description and state diagrams.
/// </summary>
internal static class MixedElements
{
    /// <summary>What a keyword starts with to declare an element of another kind without <c>allowmixing</c>.</summary>
    private const string Prefix = "mix_";

    /// <summary>
    ///     Decides whether a statement lets the elements of other kinds into the class diagram.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for <c>allowmixing</c> and <c>allow_mixing</c>.</returns>
    public static bool AllowsMixing(string text) =>
        text.Equals("allowmixing", StringComparison.OrdinalIgnoreCase) || text.Equals("allow_mixing", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Decides whether a statement of a class diagram declares an element of another kind: <c>actor A</c> after
    ///     <c>allowmixing</c>, or <c>mix_actor A</c>. (<c>actor : text</c> is a member of the class <c>actor</c>.)
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="mixes">Whether the diagram allows mixing.</param>
    /// <returns>True when it does.</returns>
    public static bool Declares(string text, bool mixes)
    {
        var keyword = KeywordOf(text, out var end);
        return (mixes || end > keyword.Length) && (keyword == "state" || DescriptionParser.SymbolOf(keyword) is not null)
            && end < text.Length && char.IsWhiteSpace(text[end]) && !ClassParser.HasSpacedColon(text);
    }

    /// <summary>
    ///     Finds what closes the text of an element of a description diagram that goes on over the next lines, which a class
    ///     diagram has also without <c>allowmixing</c>, but not that of a business actor. A port has no such text.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The closer, or null when the statement opens no such text.</returns>
    public static string? TextCloser(string text) =>
        KeywordOf(text, out _) is var keyword and not "actor/" && DescriptionParser.SymbolOf(keyword) is not (null or DescriptionSymbol.Port or DescriptionSymbol.PortOut)
            ? DiagramDetector.ElementTextCloser(text)
            : null;

    /// <summary>
    ///     Reads a declaration (PlantUML's <c>CommandCreateElementFull2</c>): the keyword, <c>Name</c> or
    ///     <c>"Display" as Name</c>, tags, stereotypes, an address, and a color. The address is not drawn.
    ///     The marks around the name choose the symbol: <c>component (Buy)</c> is a use case.
    /// </summary>
    /// <param name="statement">The statement, which <see cref="Declares"/> accepts.</param>
    /// <param name="limits">The limits.</param>
    /// <returns>The declaration.</returns>
    /// <exception cref="PlantUmlException">Thrown when it cannot be read or is not drawn.</exception>
    public static MixedElement Read(SourceStatement statement, PlantUmlLimits limits)
    {
        var text = statement.Text;
        var keyword = KeywordOf(text, out var i);
        if (keyword == "circle")
        {
            throw SvekSyntax.Error("a circle is an element of a class diagram", statement.Location, "write 'circle Name'");
        }

        SvekSyntax.SkipSpaces(text, ref i);
        var start = i;
        var (name, symbol) = ReadName(statement, ref i);
        string? display = null;
        var at = i;
        IReadOnlyList<string> stereotypes = Stereotype.ReadNames(text, ref at, trim: false);
        SvekSyntax.SkipSpaces(text, ref at);
        if (name.Kind is not (SvekNameKind.Plain or SvekNameKind.Interface) && SvekSyntax.TryKeyword(text, ref at, "as"))
        {
            i = at;
            SvekSyntax.SkipSpaces(text, ref i);
            display = name.Text;

            // (The marks around the shown text count only inside its quotes, or with a slash after them)
            var shape = name.Kind == SvekNameKind.Quoted || display.EndsWith('/') ? ShapeOf(display) : null;
            var isQuoted = name.Kind == SvekNameKind.Quoted;
            (name, symbol) = ReadName(statement, ref i);
            symbol ??= shape;
            if (isQuoted && name.Kind == SvekNameKind.Quoted)
            {
                // PlantUML reads "a" as "b" as one name, from the first quote to the last
                (name, display, symbol, stereotypes) = (name with { Text = text[(start + 1)..i].TrimEnd()[..^1] }, null, null, []);
            }
        }
        else
        {
            stereotypes = [];
        }

        var tags = new List<string>();
        var tagged = SvekSyntax.ReadTags(text, ref i, tags);
        stereotypes = [.. stereotypes, .. Stereotype.ReadNames(text, ref i, trim: false)];
        SvekSyntax.ReadTags(text, ref i, tagged ? [] : tags);
        SvekSyntax.SkipAddress(text, ref i);
        SvekSyntax.SkipSpaces(text, ref i);
        var colorAt = i;
        var colors = ElementColors.Read(text, ref i, statement.Locate(i));
        if (text.AsSpan(colorAt, i - colorAt).ContainsAny(':', ';') || text.AsSpan(colorAt).StartsWith("##"))
        {
            throw SvekSyntax.Error("an element of another kind has only a background color here", statement.Locate(colorAt), "write one color, for example '#lightblue'");
        }

        if (i < text.Length)
        {
            throw SvekSyntax.Error(
                $"'{DiagramDetector.Shorten(text[i..])}' cannot follow the declaration of '{DiagramDetector.Shorten(name.Text)}'",
                statement.Locate(i),
                $"write '{keyword} Name' or '{keyword} \"Long name\" as Name', and then stereotypes and a color");
        }

        foreach (var part in stereotypes.Append(display))
        {
            SvekSyntax.CheckLabel(part, statement.Location, limits);
        }

        symbol ??= DescriptionParser.SymbolOf(keyword);
        if (symbol is DescriptionSymbol.Port or DescriptionSymbol.PortOut && stereotypes.Count > 0)
        {
            throw DescriptionParser.StereotypeOfPort(name.Text, statement.Location);
        }

        return new MixedElement(name.Text, display, symbol, Stereotype.From(stereotypes, statement.Location), colors, tags);
    }

    /// <summary>
    ///     Reads the declaration of an element whose text goes on over the next lines (PlantUML's
    ///     <c>CommandCreateElementMultilines</c>): <c>component C [</c> or <c>component C as "</c>, with stereotypes, an
    ///     address and colors after the name.
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the declaration; advanced to the last line of the text.</param>
    /// <param name="closer">What ends the text (<see cref="TextCloser"/>).</param>
    /// <param name="limits">The limits.</param>
    /// <returns>The declaration.</returns>
    /// <exception cref="PlantUmlException">Thrown when it cannot be read or is not drawn.</exception>
    public static MixedElement ReadWithText(IReadOnlyList<SourceStatement> statements, ref int index, string closer, PlantUmlLimits limits)
    {
        var statement = statements[index];
        var text = statement.Text;
        var keyword = KeywordOf(text, out var i);
        SvekSyntax.SkipSpaces(text, ref i);
        var start = i;
        while (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '.')
        {
            i++;
        }

        var name = text[start..i];
        var stereotypes = Stereotype.ReadNames(text, ref i, trim: false);
        SvekSyntax.SkipAddress(text, ref i);
        SvekSyntax.SkipSpaces(text, ref i);
        var colors = ElementColors.Read(text, ref i, statement.Locate(i));
        foreach (var part in stereotypes)
        {
            SvekSyntax.CheckLabel(part, statement.Location, limits);
        }

        var opener = closer == DiagramDetector.BracketCloser ? text.IndexOf('[', i) : text.LastIndexOfAny(['"', '\u201C', '\u201D']);
        (var lines, index) = DescriptionParser.ReadMultiline(statements, index, text[(opener + 1)..], closer, limits);
        return new MixedElement(name, lines, DescriptionParser.SymbolOf(keyword), Stereotype.From(stereotypes, statement.Location), colors, []);
    }

    /// <summary>
    ///     Reads the name or the shown text of a declaration. As in PlantUML, a name without marks has only letters,
    ///     digits, <c>_</c> and <c>.</c>, and marks with a slash after them are drawn: <c>(Buy)/</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index of the name; advanced past it and the white space after it.</param>
    /// <returns>The name, and the symbol that its marks choose, or null.</returns>
    /// <exception cref="PlantUmlException">Thrown when there is none.</exception>
    private static (SvekName Name, DescriptionSymbol? Symbol) ReadName(SourceStatement statement, ref int i)
    {
        var at = i;
        var isName = DescriptionParser.TryReadElementName(statement.Text, ref i, out var name);
        if (isName)
        {
            SvekSyntax.EndAtTag(statement.Text, ref i, ref name);
        }

        if (!isName || (name.Kind == SvekNameKind.Plain && !name.Text.All(c => char.IsLetterOrDigit(c) || c is '_' or '.')))
        {
            throw SvekSyntax.Error("the element needs a name", statement.Locate(at), "write for example 'actor Bob' or 'actor \"Long name\" as Bob'");
        }

        var written = statement.Text[at..i];
        SvekSyntax.SkipSpaces(statement.Text, ref i);
        return (written.EndsWith('/') ? name with { Text = written } : name, name.Kind == SvekNameKind.Interface ? DescriptionSymbol.Interface : ShapeOf(written));
    }

    /// <summary>
    ///     Gets the symbol that the first mark of a name chooses.
    /// </summary>
    /// <param name="written">The name with its marks.</param>
    /// <returns>The symbol, or null for none.</returns>
    private static DescriptionSymbol? ShapeOf(string written) => written.Length <= 2 ? null : written[0] switch
    {
        '(' => DescriptionSymbol.UseCase,
        ':' => DescriptionSymbol.Actor,
        '[' => DescriptionSymbol.Component,
        _ => null,
    };

    /// <summary>
    ///     Gets the keyword of a statement, in lower case, without <c>mix_</c> and with the slash of a business element.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="end">Receives the index after the keyword.</param>
    /// <returns>The keyword.</returns>
    private static string KeywordOf(string text, out int end)
    {
        end = SvekSyntax.FirstWord(text).Length;
        end += end < text.Length && text[end] == '/' ? 1 : 0;
        var start = text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? Prefix.Length : 0;
        return text[start..end].ToLowerInvariant();
    }

    /// <summary>The hint of a table whose name something has already.</summary>
    public const string TableHint = "write the table before the links that use it, or give it another name";

    /// <summary>
    ///     Reads a map or a table of json in a description or a state diagram.
    /// </summary>
    /// <typeparam name="T">What has a name in the diagram.</typeparam>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the declaration.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="find">Finds the place of a name, and whether the name may be one of another container.</param>
    /// <param name="add">Adds the table at its place.</param>
    /// <returns>The index of the last statement read.</returns>
    /// <exception cref="PlantUmlException">Thrown when the declaration cannot be read, or something has its name already.</exception>
    public static int ReadTable<T>(
        IReadOnlyList<SourceStatement> statements,
        int index,
        PlantUmlLimits limits,
        Func<string, bool, NamePlace<T>> find,
        Action<NamePlace<T>, ClassEntity> add)
        where T : class =>
        ClassParser.ReadTable(statements, index, limits, (name, kind, display, statement) =>
        {
            SvekSyntax.CheckLabel(display, statement.Location, limits);
            var place = find(name.Text, FindsTable(kind, statement));
            if (place.Data is not null)
            {
                throw SvekSyntax.Error($"the name '{DiagramDetector.Shorten(name.Text)}' is already used", statement.Location, TableHint, nextKindMayDraw: true);
            }

            var table = new ClassEntity(place.Id, display ?? ShownName(name, kind, place, statement), kind, statement.Location);
            add(place, table);
            return table;
        });

    /// <summary>
    ///     Decides whether the declaration of a map or a table of json finds a name of another container. As in PlantUML,
    ///     only the form of json on one line declares the name in the current one.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="statement">The declaration.</param>
    /// <returns>True when it does.</returns>
    public static bool FindsTable(ClassKind kind, SourceStatement statement) =>
        kind == ClassKind.Map || (kind == ClassKind.Json && statement.Text.EndsWith('{'));

    /// <summary>
    ///     Gets the name that is drawn for a map or a table of json without a display. As in PlantUML, it is the name as
    ///     written, but a block of json shows the last part of a name with dots.
    /// </summary>
    /// <typeparam name="T">What has a name in the diagram.</typeparam>
    /// <param name="name">The name as written.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="place">The place of the name.</param>
    /// <param name="statement">The declaration.</param>
    /// <returns>The name.</returns>
    public static string ShownName<T>(SvekName name, ClassKind kind, NamePlace<T> place, SourceStatement statement)
        where T : class =>
        kind == ClassKind.Json && statement.Text.EndsWith('{') ? place.Name : name.Text;
}
