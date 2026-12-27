// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     A note statement as written.
/// </summary>
/// <param name="Text">The text (lines joined with line feeds).</param>
/// <param name="Location">The location of the statement.</param>
internal sealed record SvekNoteStatement(string Text, PlantUmlLocation Location)
{
    /// <summary>
    ///     Gets the side of the target or of the link label, or null for a floating note (<c>note "text" as N</c>) and
    ///     for a note on a link without a side.
    /// </summary>
    public NotePosition? Position { get; init; }

    /// <summary>
    ///     Gets the element named after <c>of</c>, or null (for a floating note, a note on a link, and a note that
    ///     follows the last declared entity, <c>note left : text</c>).
    /// </summary>
    public SvekName? Target { get; init; }

    /// <summary>
    ///     Gets the member of the target that the note points at (<c>note left of A::member</c>), or null.
    /// </summary>
    public string? Member { get; init; }

    /// <summary>
    ///     Gets the target and the member as one name, because an element can have two colons in its name; or null when the
    ///     note names no member.
    /// </summary>
    public string? WholeName => Member is null ? null : $"{Target?.Text}::{Member}";

    /// <summary>
    ///     Gets a value indicating whether the note is on the last link (<c>note on link</c>).
    /// </summary>
    public bool OnLink { get; init; }

    /// <summary>
    ///     Gets the alias of a floating note (<c>as N</c>), or null.
    /// </summary>
    public string? Alias { get; init; }

    /// <summary>
    ///     Gets the colors that PlantUML draws: the background, and the line of a note on a link; or null.
    /// </summary>
    public ElementColors? Colors { get; init; }

    /// <summary>
    ///     Gets the tags of the note, without their <c>$</c>.
    /// </summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>
    ///     Gets the stereotypes of a floating note.
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; init; } = [];

    /// <summary>
    ///     Gets a value indicating whether the note is floating (neither attached to an entity nor on a link).
    /// </summary>
    public bool IsFloating => !OnLink && Position is null;
}

/// <summary>
///     The note grammar of <see cref="SvekSyntax"/>.
/// </summary>
internal static partial class SvekSyntax
{
    /// <summary>
    ///     Reads a note statement (PlantUML's note commands of the class, state, and description diagrams), on one line
    ///     or as a block up to <c>end note</c>:
    ///     <c>note left|right|top|bottom [of Name] [look] [[[address]]] [: text]</c> (its block may also stand in braces),
    ///     <c>note left|right of Name::member [look] [[[address]]]</c> with a block,
    ///     <c>note [left|right|top|bottom] on link [#color] [: text]</c>,
    ///     <c>note "text" as N [look]</c>, and <c>note as N [look]</c>, where a look is
    ///     <c>[$tag] [&lt;&lt;S&gt;&gt;] [#color]</c>, for an attached note also with the tags after the stereotypes.
    /// </summary>
    /// <remarks>
    ///     PlantUML shows neither the tags, nor the stereotypes, nor the address of a note.
    /// </remarks>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the statement; advanced to the last statement read when it is a note.</param>
    /// <param name="note">Receives the note.</param>
    /// <param name="tagEndsName">Whether the name of the element ends at a tag (<c>of A$x</c>); in a class diagram the sign belongs to it.</param>
    /// <returns>True when the statement is a note.</returns>
    /// <exception cref="PlantUmlException">Thrown when a note is not closed, its color cannot be read, or its form is not one PlantUML knows.</exception>
    public static bool TryReadNote(IReadOnlyList<SourceStatement> statements, ref int index, out SvekNoteStatement note, bool tagEndsName = false)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var statement = statements[index];
        var text = statement.Text;
        var i = 0;
        note = null!;
        var tags = new List<string>();
        if (!TryKeyword(text, ref i, "note"))
        {
            return false;
        }

        SkipSpaces(text, ref i);

        // A floating note: note "text" as N, or note as N ... end note
        if (i < text.Length && IsQuote(text[i]))
        {
            return ReadFloatingNote(statement, i, out note);
        }

        if (TryKeyword(text, ref i, "as"))
        {
            SkipSpaces(text, ref i);
            if (!TryReadName(text, ref i, out var alias))
            {
                throw Error("a note needs a name after 'as'", statement.Location, "write for example 'note as N1'");
            }

            EndAtTag(text, ref i, ref alias);
            SkipSpaces(text, ref i);
            ReadTags(text, ref i, tags);
            var stereotypes = Stereotype.ReadNames(text, ref i);
            var single = ReadColor(text, ref i, statement.Locate(i));
            if (i < text.Length)
            {
                throw Error($"'{Shorten(text)}' is not a note", statement.Locate(i), "write for example 'note as N1', and the text on the lines up to 'end note'");
            }

            var (block, last) = ReadBlock(statements, index, "end note", "the note");
            note = new SvekNoteStatement(block, statement.Location) { Alias = alias.Text, Colors = Background(single), Tags = tags, Stereotypes = stereotypes };
            index = last;
            return true;
        }

        // An attached note: a side, then 'of Name', 'on link', or nothing (the last entity)
        var position = ReadPosition(text, ref i);
        SkipSpaces(text, ref i);
        SvekName? target = null;
        string? member = null;
        var onLink = false;
        if (position is not null && TryKeyword(text, ref i, "of"))
        {
            SkipSpaces(text, ref i);
            var besideMember = position is NotePosition.Left or NotePosition.Right && !DiagramDetector.HasTextAfterColon(text);
            if (!(besideMember && TryReadMember(text, ref i, out var name, out member)) && !TryReadName(text, ref i, out name))
            {
                throw Error("a note needs the name of an element after 'of'", statement.Location, "write for example 'note left of A : text'");
            }

            if (tagEndsName && member is null)
            {
                EndAtTag(text, ref i, ref name);
            }

            // (A::"x" : text would else be a note on A with the text ':"x" : text')
            if (string.CompareOrdinal(text, i, "::", 0, 2) == 0)
            {
                throw NoNoteOnMember(name.Text + text[i..], statement.Location);
            }

            target = name;
            SkipSpaces(text, ref i);
        }
        else if (TryKeyword(text, ref i, "on"))
        {
            SkipSpaces(text, ref i);
            if (!TryKeyword(text, ref i, "link"))
            {
                throw Error("a note must be 'on link'", statement.Location, "write for example 'note on link : text'");
            }

            onLink = true;
            SkipSpaces(text, ref i);
        }
        else if (position is null)
        {
            throw Error(
                $"'{Shorten(text)}' is not a note",
                statement.Location,
                "write 'note left of A : text', 'note on link : text', or 'note \"text\" as N'");
        }

        // Optional colors, then the text after a colon or a block
        if (!onLink)
        {
            // (its stereotypes change nothing: what happens to the element happens to the note)
            var tagged = ReadTags(text, ref i, tags, needsText: true);
            Stereotype.ReadNames(text, ref i);
            ReadTags(text, ref i, tagged ? [] : tags, needsText: true);
        }

        var colorsAt = i;
        var colors = ElementColors.Read(text, ref i, statement.Locate(i));

        // PlantUML refuses the older form '##line' here: it is then what cannot follow
        var older = text.IndexOf("##", colorsAt, i - colorsAt, StringComparison.Ordinal);
        i = older < 0 ? i : older;
        if (!onLink)
        {
            SkipAddress(text, ref i);
        }

        string value;
        var end = index;
        if (i < text.Length && text[i] == ':')
        {
            value = text[(i + 1)..].Trim();
        }
        else if (i == text.Length)
        {
            (value, end) = ReadBlock(statements, index, "end note", "the note");
        }
        else if (!onLink && text.AsSpan(i).TrimEnd() is "{")
        {
            (value, end) = ReadBlock(statements, index, DiagramDetector.NoteBraceCloser, "the note");
        }
        else
        {
            throw Error($"'{Shorten(text)}' is not a note", statement.Locate(i), "put the text of the note after a colon, or on the lines up to 'end note'");
        }

        note = new SvekNoteStatement(value, statement.Location)
        {
            Position = onLink ? position ?? NotePosition.Bottom : position,
            Target = target,
            Member = member,
            OnLink = onLink,
            Tags = tags,
            Colors = onLink ? colors is null ? null : colors with { Text = null, Pattern = null } : Background(colors?.Back),
        };
        index = end;
        return true;
    }

    /// <summary>
    ///     Reads the target of a note beside a member: the name of an element (without a colon, or in quotes), two colons,
    ///     and the member, in quotes when it has blanks.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the member when there is one.</param>
    /// <param name="owner">Receives the name of the element.</param>
    /// <param name="member">Receives the member, or null.</param>
    /// <returns>True when it is read.</returns>
    public static bool TryReadMember(string text, ref int index, out SvekName owner, out string? member)
    {
        ArgumentNullException.ThrowIfNull(text);
        var i = index;
        var quoted = ReadQuoted(text, ref i);
        while (quoted is null && i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('{' or '}' or '<' or '>' or ':') && !IsQuote(text[i]))
        {
            i++;
        }

        owner = new SvekName(quoted ?? text[index..i], quoted is null ? SvekNameKind.Plain : SvekNameKind.Quoted);
        member = null;
        if (owner.Text is "" or ['[' or '(', ..] || string.CompareOrdinal(text, i, "::", 0, 2) != 0)
        {
            return false;
        }

        i += 2;
        member = ReadQuoted(text, ref i);
        if (member is null)
        {
            // (a brace at the end opens the text of the note)
            var start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && !(text[i] == '{' && i == text.Length - 1))
            {
                i++;
            }

            member = i > start ? text[start..i] : null;
        }

        index = member is null ? index : i;
        return member is not null;

        static string? ReadQuoted(string text, ref int index)
        {
            var start = index + 1;
            var close = index < text.Length && IsQuote(text[index]) ? IndexOfQuote(text, start) : -1;
            if (close <= start)
            {
                return null;
            }

            index = close + 1;
            return text[start..close];
        }
    }

    /// <summary>
    ///     Creates the error of a note on a member in a form that PlantUML does not know: on one line, above, or below.
    /// </summary>
    /// <param name="member">The element and the member as written.</param>
    /// <param name="location">The location of the note.</param>
    /// <returns>The exception.</returns>
    public static PlantUmlException NoNoteOnMember(string member, PlantUmlLocation location) =>
        Error($"this is not a note on the member '{Shorten(member)}'", location, "write 'note left of A::member' or 'note right of A::member', and the text on the lines up to 'end note'");

    /// <summary>
    ///     Refuses a note on a member in a diagram whose elements have none.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="whole">The node that has <see cref="SvekNoteStatement.WholeName"/>, or null.</param>
    /// <exception cref="PlantUmlException">Thrown when the note names a member.</exception>
    public static void RefuseMember(SvekNoteStatement note, object? whole)
    {
        ArgumentNullException.ThrowIfNull(note);
        if (note.Member is not null && whole is null)
        {
            throw Error($"the elements of this diagram have no member '{Shorten(note.Member)}'", note.Location, "write 'note left of A', or draw a class diagram");
        }
    }

    /// <summary>
    ///     Creates the error of a note on a name that no element, frame or note has: PlantUML does not make one for it.
    /// </summary>
    /// <param name="target">The name.</param>
    /// <param name="location">The location of the note.</param>
    /// <returns>The exception.</returns>
    public static PlantUmlException NothingToNote(SvekName target, PlantUmlLocation location) =>
        Error($"the note is on '{Shorten(target.Text)}', but nothing has this name", location, "check the name, and write the note below the element that it is on", nextKindMayDraw: true);

    /// <summary>
    ///     Reads a floating note on one line: <c>note "text" as N [$tag] [&lt;&lt;S&gt;&gt;] [#color]</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index of the opening quote.</param>
    /// <param name="note">Receives the note.</param>
    /// <returns>True.</returns>
    /// <exception cref="PlantUmlException">Thrown when the quote is not closed, the alias is missing, or the color cannot be read.</exception>
    private static bool ReadFloatingNote(SourceStatement statement, int index, out SvekNoteStatement note)
    {
        var text = statement.Text;
        var close = IndexOfQuote(text, index + 1);
        if (close < 0)
        {
            throw Error("the text of the note is not closed", statement.Locate(index), "close it with a double quote");
        }

        var value = text[(index + 1)..close];
        var i = close + 1;
        if (!TryReadAlias(text, ref i, out var alias, tagged: true))
        {
            throw Error("a floating note needs a name", statement.Locate(close + 1), "write for example 'note \"text\" as N1'");
        }

        var tags = new List<string>();
        ReadTags(text, ref i, tags);
        var stereotypes = Stereotype.ReadNames(text, ref i);
        var color = ReadColor(text, ref i, statement.Locate(i));
        if (i < text.Length)
        {
            throw Error($"'{Shorten(text)}' is not a note", statement.Locate(i), "write for example 'note \"text\" as N1'");
        }

        note = new SvekNoteStatement(value, statement.Location) { Alias = alias, Colors = Background(color), Tags = tags, Stereotypes = stereotypes };
        return true;
    }

    /// <summary>
    ///     Gets the colors of a note that has a background alone.
    /// </summary>
    /// <param name="color">The background, or null.</param>
    /// <returns>The colors, or null without a background.</returns>
    private static ElementColors? Background(Rgba32? color) => color is null ? null : new(color, null, null, null, null);

    /// <summary>
    ///     Reads the side of a note.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the side when one is read.</param>
    /// <returns>The side, or null.</returns>
    private static NotePosition? ReadPosition(string text, ref int index)
    {
        if (TryKeyword(text, ref index, "left"))
        {
            return NotePosition.Left;
        }

        if (TryKeyword(text, ref index, "right"))
        {
            return NotePosition.Right;
        }

        if (TryKeyword(text, ref index, "top"))
        {
            return NotePosition.Top;
        }

        return TryKeyword(text, ref index, "bottom") ? NotePosition.Bottom : null;
    }

    /// <summary>
    ///     Shortens a statement for a message.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>At most 60 characters.</returns>
    private static string Shorten(string text) => DiagramDetector.Shorten(text);
}
