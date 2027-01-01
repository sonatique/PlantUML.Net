// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <content>
///     The readers of the declarations (classes, objects, maps, packages), their bodies and members, the notes, the
///     relationships, and the statements that hide and remove, and the resolution of names into entities and packages.
/// </content>
internal sealed partial class ClassParser
{
    /// <summary>The keywords that declare a class or one of its kin, with their kinds.</summary>
    private static readonly Dictionary<string, ClassKind> ClassKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["class"] = ClassKind.Class,
        ["abstract"] = ClassKind.AbstractClass,
        ["interface"] = ClassKind.Interface,
        ["enum"] = ClassKind.Enum,
        ["annotation"] = ClassKind.Annotation,
        ["entity"] = ClassKind.Entity,
        ["exception"] = ClassKind.Exception,
        ["struct"] = ClassKind.Struct,
        ["protocol"] = ClassKind.Protocol,
        ["metaclass"] = ClassKind.Metaclass,
        ["stereotype"] = ClassKind.Stereotype,
        ["record"] = ClassKind.Record,
        ["dataclass"] = ClassKind.DataClass,
        ["static"] = ClassKind.Class,
        ["circle"] = ClassKind.Circle,
        ["diamond"] = ClassKind.Diamond,
    };

    /// <summary>
    ///     Decides whether a word is a keyword that declares a class or one of its kin.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True when it is.</returns>
    private static bool IsClassKeyword(string word) => ClassKeywords.ContainsKey(word);

    /// <summary>
    ///     Decides whether a statement that starts with a keyword is a declaration: the keyword is followed by white
    ///     space and a name (not an arrow, so that an element named like a keyword can be linked).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="word">The keyword.</param>
    /// <returns>True when it is.</returns>
    private static bool IsDeclaration(string text, string word)
    {
        var i = word.Length;
        if (i >= text.Length || !char.IsWhiteSpace(text[i]))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return i < text.Length && (SvekSyntax.IsIdentifierChar(text[i]) || SvekSyntax.IsQuote(text[i]) || SvekSyntax.IsDeclarationOfName(text));
    }

    /// <summary>
    ///     Reads a class declaration: <c>[-] [abstract] class|interface|... Name [&lt;T&gt;] [$tag] [&lt;&lt;S&gt;&gt;] [#color]
    ///     [##line] [extends A, B] [implements C] [{ ... }]</c>.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="start">The index of the keyword: not zero after a visibility character.</param>
    /// <returns>The index of the last statement read (the closing brace of a body).</returns>
    private int ReadDeclaration(int index, int start)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var word = SvekSyntax.FirstWord(text[start..]);
        var kind = ClassKeywords[word];
        var i = start + word.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        if (word is "abstract" or "static")
        {
            var afterKeyword = i;
            if (SvekSyntax.TryKeyword(text, ref afterKeyword, "class"))
            {
                i = afterKeyword;
                SvekSyntax.SkipSpaces(text, ref i);
            }
        }

        var (name, display, generic) = ReadEntityName(statement, ref i, allowGeneric: true, anyCharacter: true);
        var entity = Declare(name, kind, display, statement, hasBody: text.EndsWith('{') || BraceIsOnNextLine(index));
        entity.Visibility = start == 0 ? MemberVisibility.None : ClassMember.VisibilityOf(text);
        entity.Generic = generic ?? entity.Generic;
        CheckLabel(entity.Generic, statement.Location);
        var tagged = SvekSyntax.ReadTags(text, ref i, entity.Tags);
        ReadStereotypes(statement, ref i, entity);
        SvekSyntax.ReadTags(text, ref i, tagged ? [] : entity.Tags);
        ReadColors(statement, ref i, entity);

        // extends and implements: links from the parents, drawn as extensions (dashed from a class to an interface)
        foreach (var keyword in new[] { "extends", "implements" })
        {
            if (!SvekSyntax.TryKeyword(text, ref i, keyword))
            {
                continue;
            }

            var interfaces = keyword == "implements" || entity.Kind == ClassKind.Interface;
            foreach (var parentName in ReadParentNames(statement, ref i, keyword))
            {
                var place = PlaceOf(new SvekName(SvekSyntax.CleanName(parentName), SvekNameKind.Plain), reuse: false, statement);
                var parent = place.Data ?? Create(place, interfaces ? ClassKind.Interface : ClassKind.Class, statement.Location);
                var style = interfaces && entity.Kind != ClassKind.Interface ? LinkStyle.Dashed : LinkStyle.Solid;
                AddLink(new ClassLink(NextLinkId(), parent, entity, statement.Location) { TailDecor = LinkDecor.Extends, Style = style });
            }
        }

        return ReadBodyOpener(index, i, entity, kind);
    }

    /// <summary>
    ///     Reads the names after <c>extends</c> or <c>implements</c>: <c>A, B</c>, or <c>"A, B"</c>. As in PlantUML, the
    ///     generic parameters after them are not drawn, and only a declaration with a body has them.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index after the keyword; advanced past the names and the white space after them.</param>
    /// <param name="keyword">The keyword.</param>
    /// <returns>The names.</returns>
    /// <exception cref="PlantUmlException">Thrown when a name is missing.</exception>
    private static List<string> ReadParentNames(SourceStatement statement, ref int i, string keyword)
    {
        var text = statement.Text;
        var names = new List<string>();
        SvekName read;
        do
        {
            // (a comma without white space after it is a character of the name that is read)
            SvekSyntax.SkipSpaces(text, ref i);
            if (!SvekSyntax.TryReadName(text, ref i, out read) || read.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted)
                || read.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not { Length: > 0 } parts)
            {
                throw Error($"'{keyword}' needs the name of a class", statement.Locate(i), $"write for example 'class B {keyword} A'");
            }

            names.AddRange(parts);
            SvekSyntax.SkipSpaces(text, ref i);
        }
        while (read.Kind == SvekNameKind.Plain && i < text.Length && text[i] == ',' && ++i > 0);

        if (text.EndsWith('{'))
        {
            SvekSyntax.ReadGeneric(text, ref i);
            SvekSyntax.SkipSpaces(text, ref i);
        }

        return names;
    }

    /// <summary>
    ///     Reads a circle: <c>() Name</c>, <c>() "Display" as Name</c>, with stereotypes and a color.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadCircle(SourceStatement statement)
    {
        // PlantUML reads a color before the name and does not use it
        var i = 2;
        SvekSyntax.SkipSpaces(statement.Text, ref i);
        SvekSyntax.ReadColor(statement.Text, ref i, statement.Locate(i));
        var start = i;
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false, allowTwoQuoted: true);
        if (name.Kind == SvekNameKind.Quoted && display is not null)
        {
            // PlantUML reads "a" as "b" as one name, from the first quote to the last
            (name, display) = (name with { Text = statement.Text[(start + 1)..i].TrimEnd()[..^1] }, null);
        }

        var entity = Declare(name, ClassKind.Circle, display, statement);
        ReadStereotypes(statement, ref i, entity);
        ReadColors(statement, ref i, entity);
        CheckEnd(statement, i, entity);
    }

    /// <summary>
    ///     Reads a diamond: <c>&lt;&gt; Name</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the brackets are not followed by a name alone.</exception>
    private void ReadDiamond(SourceStatement statement)
    {
        var i = 2;
        SvekSyntax.SkipSpaces(statement.Text, ref i);
        if (!SvekSyntax.TryReadName(statement.Text, ref i, out var name) || name.Kind != SvekNameKind.Plain)
        {
            throw Error("a diamond needs a name", statement.Locate(i), "write for example '<> D'");
        }

        CheckEnd(statement, i, Declare(name, ClassKind.Diamond, null, statement));
    }

    /// <summary>
    ///     Checks that nothing follows a declaration.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="at">The index after the declaration.</param>
    /// <param name="entity">The entity declared.</param>
    /// <exception cref="PlantUmlException">Thrown when something else follows.</exception>
    private static void CheckEnd(SourceStatement statement, int at, ClassEntity entity)
    {
        var rest = statement.Text[at..].Trim();
        if (rest.Length > 0)
        {
            throw SvekSyntax.Error(
                $"'{Shorten(rest)}' cannot follow the declaration of '{Shorten(entity.Display)}'",
                statement.Locate(at),
                entity.IsShape
                    ? "a circle and a diamond have no body; write the declaration alone"
                    : "write the members on the lines after '{' up to '}', or with 'Name : member'",
                nextKindMayDraw: entity.Kind == ClassKind.Circle && rest.StartsWith('$'));
        }
    }

    /// <summary>
    ///     Reads an object declaration: <c>object Name [&lt;&lt;S&gt;&gt;] [#color] [{ ... }]</c>.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadObject(int index)
    {
        var statement = _statements[index];
        var i = "object".Length;
        SvekSyntax.SkipSpaces(statement.Text, ref i);
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false, anyCharacter: true);
        var entity = Declare(name, ClassKind.Object, display, statement, hasBody: statement.Text.EndsWith('{'));
        ReadStereotypes(statement, ref i, entity);
        ReadColors(statement, ref i, entity);
        return ReadBodyOpener(index, i, entity, ClassKind.Object);
    }

    /// <summary>
    ///     Reads a map or a table of json in a diagram of another kind (see <see cref="MixedElements"/>).
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the declaration.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="declare">Declares the name in that diagram, as <see cref="Declare"/> does in this one.</param>
    /// <returns>The index of the last statement read.</returns>
    internal static int ReadTable(IReadOnlyList<SourceStatement> statements, int index, PlantUmlLimits limits, Func<SvekName, ClassKind, string?, SourceStatement, ClassEntity> declare)
    {
        var parser = new ClassParser(statements, limits, []) { _declareTable = declare };
        return SvekSyntax.FirstWord(statements[index].Text) == "map" ? parser.ReadMap(index) : parser.ReadJson(index);
    }

    /// <summary>
    ///     Declares a map or a table of json in the diagram that is being read.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="display">The display written with <c>as</c>, or null.</param>
    /// <param name="statement">The statement.</param>
    /// <returns>The entity.</returns>
    private ClassEntity DeclareTable(SvekName name, ClassKind kind, string? display, SourceStatement statement) =>
        _declareTable?.Invoke(name, kind, display, statement) ?? Declare(name, kind, display, statement);

    /// <summary>
    ///     Reads a map declaration: <c>map Name [&lt;&lt;S&gt;&gt;] [#color] { key =&gt; value ... }</c>.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadMap(int index)
    {
        var statement = _statements[index];
        var i = "map".Length;
        SvekSyntax.SkipSpaces(statement.Text, ref i);
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false);
        var entity = DeclareTable(name, ClassKind.Map, display, statement);
        ReadStereotypes(statement, ref i, entity);
        ReadColors(statement, ref i, entity);
        return ReadBodyOpener(index, i, entity, ClassKind.Map);
    }

    /// <summary>
    ///     Reads a JSON table: <c>json Name [&lt;&lt;S&gt;&gt;] [#color] value</c>, or with a block that holds the
    ///     members of an object or one value.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadJson(int index)
    {
        var statement = _statements[index];
        var i = "json".Length;
        SvekSyntax.SkipSpaces(statement.Text, ref i);
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false);
        var entity = DeclareTable(name, ClassKind.Json, display, statement);
        ReadStereotypes(statement, ref i, entity);
        ReadColors(statement, ref i, entity);
        var value = statement.Slice(i, statement.Text.Length - i);
        if (value.Text == "{")
        {
            entity.Json = JsonReader.ReadBlock(_statements, ref index, _limits);
        }
        else
        {
            var line = 0;
            entity.Json = JsonReader.Read([value], ref line, _limits);
        }

        return index;
    }

    /// <summary>
    ///     Reads what ends a declaration: nothing, an empty body <c>{}</c>, or <c>{</c> (for a class also alone on the
    ///     next line) and the body lines up to the closing <c>}</c>.
    /// </summary>
    /// <param name="index">The index of the declaration.</param>
    /// <param name="at">The index in the statement after the declaration.</param>
    /// <param name="entity">The entity declared.</param>
    /// <param name="kind">The kind of the declaration; an object may add its fields to a class.</param>
    /// <returns>The index of the last statement read.</returns>
    /// <exception cref="PlantUmlException">Thrown when something else follows, or the body is not closed.</exception>
    private int ReadBodyOpener(int index, int at, ClassEntity entity, ClassKind kind)
    {
        var statement = _statements[index];
        var rest = statement.Text[at..].Trim();
        if (rest.Length == 0)
        {
            if (!BraceIsOnNextLine(index))
            {
                return index;
            }

            index++;
        }
        else if (rest.Replace(" ", string.Empty, StringComparison.Ordinal) == "{}" && !entity.IsShape)
        {
            return index;
        }
        else if (rest != "{" || entity.IsShape)
        {
            CheckEnd(statement, at, entity);
        }

        var i = index + 1;
        var blanks = i < _statements.Count ? _statements[i].Blanks : 0;
        for (; i < _statements.Count && _statements[i].Text != "}"; i++)
        {
            var line = _statements[i];
            CheckLabel(line.Text, line.Location);
            if (kind == ClassKind.Map)
            {
                ReadMapLine(entity, line, inBody: true);
            }
            else if (kind != ClassKind.Object)
            {
                // As in PlantUML, the body loses the blanks of its first line; a line with more blanks, or with blanks at
                // its end, starts no block
                entity.Body.Add(line.Indent[Math.Min(blanks, line.Indent.Length)..] + line.Text + (ClassBody.IsSeparator(line.Text) ? line.Trail : string.Empty));
            }
            else if (line.Text.Length > 0)
            {
                entity.Body.Add(line.Text);
            }
        }

        if (i >= _statements.Count)
        {
            throw Error($"the body of '{Shorten(entity.Display)}' is not closed", statement.Location, "close it with '}'");
        }

        return i;
    }

    /// <summary>
    ///     Decides whether the brace that opens the block of a declaration stands alone on the next line.
    /// </summary>
    /// <param name="index">The index of the declaration.</param>
    /// <returns>True when it does.</returns>
    private bool BraceIsOnNextLine(int index) =>
        index + 1 < _statements.Count && _statements[index + 1].Text == "{" && DiagramDetector.TakesBraceOfNextLine(_statements[index].Text);

    /// <summary>
    ///     Reads a line of a map body: <c>key =&gt; value</c>, or <c>key *-&gt; A</c> for a link from the entry to an element
    ///     that is already there.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="line">The line.</param>
    /// <param name="inBody">Whether the line is in the body: PlantUML draws no link for an entry that is added later.</param>
    /// <exception cref="PlantUmlException">Thrown when the line is not an entry, or no element has the name.</exception>
    private void ReadMapLine(ClassEntity map, SourceStatement line, bool inBody)
    {
        if (ReadMapEntry(map, line) is not { } link)
        {
            return;
        }

        if (_declareTable is not null)
        {
            throw LinkFromEntryError(line);
        }

        if (!inBody)
        {
            throw Unsupported("a link from a map entry is only drawn when the entry is inside the braces of the map", line.Location);
        }

        var text = line.Text;
        var (from, name) = (text[..link.Index].Trim(), text[(link.Index + link.Length)..].Trim());
        CheckLabel(name, line.Location);
        var to = _names.Get(CurrentPlace, name) ?? throw Error($"there is no element '{Shorten(name)}'", line.Location, "declare the element before the map that links to it");
        if (!map.Entries.Exists(e => e.Key == from))
        {
            map.Entries.Add((from, null));
        }

        AddLink(new ClassLink(NextLinkId(), map, to, line.Location) { FromMember = from, HeadDecor = LinkDecor.Arrow, Length = link.Length - 2 });
    }

    /// <summary>
    ///     Reads a line of a map: <c>key =&gt; value</c>, or the arrow of a link from the entry.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="line">The line.</param>
    /// <returns>The arrow, or null when the line is an entry or empty.</returns>
    /// <exception cref="PlantUmlException">Thrown when the line is neither.</exception>
    internal static Match? ReadMapEntry(ClassEntity map, SourceStatement line)
    {
        var text = line.Text;
        var arrow = text.IndexOf("=>", StringComparison.Ordinal);
        if (arrow > 0)
        {
            var (key, value) = (text[..arrow].Trim(), text[(arrow + 2)..].Trim());
            var linked = map.Entries.FindIndex(e => e.Value is null && e.Key == key);
            if (linked >= 0)
            {
                map.Entries[linked] = (key, value);
            }
            else
            {
                map.Entries.Add((key, value));
            }

            return null;
        }

        return text.Length == 0 ? null
            : MapLink().Match(text) is { Success: true } link ? link
            : throw Error($"'{Shorten(text)}' is not a map entry", line.Location, "write an entry as 'key => value', or as 'key *-> A' for a link");
    }

    /// <summary>
    ///     Creates the refusal of a link from a map entry outside a class diagram.
    /// </summary>
    /// <param name="line">The line of the link.</param>
    /// <returns>The exception.</returns>
    internal static PlantUmlException LinkFromEntryError(SourceStatement line) =>
        Unsupported("a link from a map entry is only drawn in a class diagram", line.Location);

    /// <summary>
    ///     Gets the arrow of a link from a map entry.
    /// </summary>
    [GeneratedRegex(@"\*-+_?>", RegexOptions.CultureInvariant)]
    private static partial Regex MapLink();

    /// <summary>
    ///     Reads a member added to an entity with <c>Name : text</c> (an object's field, a map's entry with
    ///     <c>=&gt;</c>); the entity is created as a class when it does not exist.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is such a member.</returns>
    private bool TryReadMemberStatement(SourceStatement statement)
    {
        var text = statement.Text;
        var i = 0;
        if (!SvekSyntax.TryReadName(text, ref i, out var name) || name.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        if (i >= text.Length || text[i] != ':')
        {
            return false;
        }

        if (name.Kind == SvekNameKind.Quoted && text[i..].StartsWith("::", StringComparison.Ordinal))
        {
            // (it looks like a member of the name, but only the quotes around both, "A::x", make one)
            throw SvekSyntax.Error($"'{Shorten(text)}' is not a class diagram statement", statement.Location, "write the member inside the quotes, \"Name::member\"", nextKindMayDraw: true);
        }

        var member = text[(i + 1)..].TrimStart();
        CheckLabel(member, statement.Location);
        if (name.Kind == SvekNameKind.Plain && SplitMember(name.Text).Member is not null)
        {
            // (PlantUML does not know the statement)
            throw Error($"'{Shorten(name.Text)}' is a member, so it has no members", statement.Location, "add a member with 'Name : member'");
        }

        var entity = ResolveEnd(name, statement) is ClassEntity { Kind: not ClassKind.Json } owner
            ? owner
            : throw Error($"'{Shorten(name.Text)}' is not a class, so it has no members", statement.Location, "add members to classes, objects, and maps only");
        _guessed.Remove(entity);
        if (entity.Kind == ClassKind.Map)
        {
            ReadMapLine(entity, statement.Slice(text.Length - member.Length, member.Length), inBody: false);
        }
        else if (entity.Kind == ClassKind.Element)
        {
            throw Unsupported($"'{Shorten(name.Text)}' is not a class, so its member is not drawn", statement.Location);
        }
        else
        {
            entity.Body.Add(member);
        }

        return true;
    }

    /// <summary>
    ///     Reads the name of a declared entity: <c>Name</c>, <c>"Display"</c>, <c>"Display" as Name</c>, or
    ///     <c>Name as "Display"</c>, with optional generic parameters after the name or in the display.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index of the name; advanced past it and the white space after it.</param>
    /// <param name="allowGeneric">Whether generic parameters may follow the name.</param>
    /// <param name="anyCharacter">Whether the name may hold more than letters, digits, and separators (see <see cref="SvekSyntax.DeclaredNameEnd"/>).</param>
    /// <param name="allowTwoQuoted">Whether both names may be in quotes, as PlantUML draws them for a package and a circle.</param>
    /// <returns>The name that identifies the entity, its display (or null for the name's), and the generic parameters (or null).</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no name, or two in quotes.</exception>
    private (SvekName Name, string? Display, string? Generic) ReadEntityName(SourceStatement statement, ref int i, bool allowGeneric, bool anyCharacter = false, bool allowTwoQuoted = false)
    {
        var text = statement.Text;
        bool TryReadName(ref int at, out SvekName read)
        {
            if (anyCharacter && at < text.Length && !SvekSyntax.IsQuote(text[at]))
            {
                var start = at;
                at = SvekSyntax.DeclaredNameEnd(text, at);
                read = new SvekName(text[start..at], SvekNameKind.Plain);
                return at > start;
            }

            return SvekSyntax.TryReadName(text, ref at, out read) && read.Kind is SvekNameKind.Plain or SvekNameKind.Quoted;
        }

        SvekName first;
        if (SvekSyntax.TryReadShownNameBeforeAs(text, ref i, out var shown))
        {
            first = new SvekName(shown, SvekNameKind.Quoted);
        }
        else if (!TryReadName(ref i, out first))
        {
            throw Error("the declaration needs a name", statement.Locate(i), "write for example 'class Car' or 'class \"Long name\" as L'");
        }

        string? generic = allowGeneric ? SvekSyntax.ReadGeneric(text, ref i) : null;
        string? display = null;
        var name = first;
        var at = i;
        SvekSyntax.SkipSpaces(text, ref at);
        if (SvekSyntax.TryKeyword(text, ref at, "as"))
        {
            SvekSyntax.SkipSpaces(text, ref at);
            var start = at;
            SvekName second;
            if (SvekSyntax.TryReadShownNameAfterAs(text, ref at, out shown))
            {
                second = new SvekName(shown, SvekNameKind.Quoted);
            }
            else if (!TryReadName(ref at, out second))
            {
                throw Error("'as' needs a name", statement.Locate(at), "write for example 'class \"Long name\" as L'");
            }

            if (!allowTwoQuoted && first.Kind == SvekNameKind.Quoted && second.Kind == SvekNameKind.Quoted)
            {
                throw SvekSyntax.TwoNamesInQuotes("class", statement.Locate(start));
            }

            // "Display" as Name, Display as Name, or Name as "Display"
            (name, display) = second.Kind == SvekNameKind.Plain
                ? (second, first.Text)
                : (first, second.Text);
            i = at;
            generic ??= allowGeneric ? SvekSyntax.ReadGeneric(text, ref i) : null;
            CheckLabel(display, statement.Location);
            if (allowGeneric)
            {
                (display, var shownGeneric) = SvekSyntax.SplitGeneric(display);
                generic = shownGeneric ?? generic;
            }
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return (name with { Text = SvekSyntax.CleanName(name.Text) }, display, generic);
    }

    /// <summary>
    ///     Gives stereotypes to an element that is already there (<c>Name &lt;&lt;S&gt;&gt;</c>). As in PlantUML, they
    ///     replace the ones it has and are drawn as they are written, and a note does not show them.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="stereotypes">The stereotypes.</param>
    /// <param name="statement">The statement.</param>
    /// <exception cref="PlantUmlException">Thrown when nothing has the name.</exception>
    private void ReadStereotypesOf(SvekName name, IReadOnlyList<string> stereotypes, SourceStatement statement)
    {
        CheckLabels(stereotypes, statement.Location);
        switch (PlaceOf(name, reuse: true, statement).Data)
        {
            case ClassEntity entity:
                (entity.SpotCharacter, entity.SpotColor) = (null, null);
                entity.Stereotypes = stereotypes;
                break;
            case ClassPackage package:
                package.Stereotypes = stereotypes;
                break;
            case null:
                throw SvekSyntax.Error($"there is no class '{Shorten(name.Text)}' to give a stereotype to", statement.Location, "declare the class before this statement", nextKindMayDraw: true);
        }
    }

    /// <summary>
    ///     Reads the stereotypes of a declaration; one that starts with <c>(X)</c> or <c>(X,color)</c> gives the circled
    ///     character and its color. As in PlantUML, they replace those of an earlier declaration.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index; advanced past the stereotypes.</param>
    /// <param name="entity">The entity that receives them.</param>
    private void ReadStereotypes(SourceStatement statement, ref int i, ClassEntity entity)
    {
        var names = Stereotype.ReadNames(statement.Text, ref i, trim: false);
        if (names.Count == 0)
        {
            return;
        }

        CheckLabels(names, statement.Location);
        var read = Stereotype.From(names, statement.Location);
        entity.Stereotypes = read.Labels;
        entity.SpotCharacter = read.Spot;
        entity.SpotColor = read.SpotColor;
    }

    /// <summary>
    ///     Reads the address of a declaration, which is not drawn, and its colors (see <see cref="ElementColors.Read"/>);
    ///     a declaration without colors takes those of an earlier one away, as in PlantUML.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index; advanced past the colors and the white space after them.</param>
    /// <param name="entity">The entity that receives them.</param>
    /// <exception cref="PlantUmlException">Thrown when a color or a line style cannot be read.</exception>
    private static void ReadColors(SourceStatement statement, ref int i, ClassEntity entity)
    {
        SvekSyntax.SkipAddress(statement.Text, ref i);
        entity.Colors = ElementColors.Read(statement.Text, ref i, statement.Locate(i));
    }

    /// <summary>
    ///     Reads a package or namespace declaration: <c>package Name [as Alias] [$tag] [&lt;&lt;S&gt;&gt;] [$tag]
    ///     [[[address]]] [#color] [{]</c> (a namespace without tags; the brace of a package also alone on the next line).
    ///     The address is not drawn. One stereotype that names a symbol (<c>&lt;&lt;Rectangle&gt;&gt;</c>,
    ///     <c>&lt;&lt;Node&gt;&gt;</c>, ...) chooses the outline.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="keyword">The keyword (<c>package</c> or <c>namespace</c>).</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadPackage(int index, string keyword)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = keyword.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        var start = i;
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false, allowTwoQuoted: keyword == "package");
        var place = PlaceOf(name, reuse: false, statement);
        if (display is null && text[^1] == '}')
        {
            // As in PlantUML, a namespace that opens and closes in one line shows its whole name (A.Name), and a package its
            // name as it is written (a.Name, "[Name]")
            var written = text[start..i].TrimEnd();
            written = SvekSyntax.IsQuote(written[0]) ? written[1..^1] : written;
            display = keyword == "namespace" ? place.KnownName : written;
        }

        var package = DeclarePackage(place, display, statement.Location);

        // (a namespace has no tags)
        var tagged = keyword == "package" && SvekSyntax.ReadTags(text, ref i, package.Tags);
        var stereotypes = Stereotype.ReadNames(text, ref i, trim: false);
        if (stereotypes.Count > 0)
        {
            // As in PlantUML, only a symbol that stands alone chooses the outline, and in a namespace that closes in its line
            // it is a label. Later labels do not change the outline, and a later symbol leaves the labels
            CheckLabels(stereotypes, statement.Location);
            var symbol = stereotypes.Count == 1 && (keyword == "package" || text[^1] != '}') ? PackageSymbol(stereotypes[0].Trim()) : null;
            package.Symbol = symbol ?? package.Symbol;
            package.Stereotypes = symbol is null ? stereotypes : package.Stereotypes;
        }

        if (keyword == "package")
        {
            SvekSyntax.ReadTags(text, ref i, tagged ? [] : package.Tags);
        }

        SvekSyntax.SkipAddress(text, ref i);
        var colors = ElementColors.Read(text, ref i, statement.Locate(i));
        var rest = text[i..].Trim();
        var onNextLine = rest.Length == 0 && BraceIsOnNextLine(index);

        // As in PlantUML, only a package that opens replaces the colors of an earlier one, also with none; a namespace
        // and an empty package add theirs
        package.Colors = keyword == "package" && (rest == "{" || onNextLine) ? colors : package.Colors?.With(colors) ?? colors;
        if (rest == "{" || onNextLine)
        {
            Open(new OpenBlock(package, place, null, statement.Location, keyword));
        }
        else if (rest.Length > 0 && rest.Replace(" ", string.Empty, StringComparison.Ordinal) != "{}")
        {
            throw Error($"'{Shorten(rest)}' cannot follow the {keyword} '{Shorten(package.Title)}'", statement.Locate(i), $"open the {keyword} with '{{' and close it with '}}'");
        }

        return onNextLine ? index + 1 : index;
    }

    /// <summary>
    ///     Gets the symbol that a stereotype gives a package. PlantUML shows <c>&lt;&lt;Component&gt;&gt;</c> as text.
    /// </summary>
    /// <param name="stereotype">The stereotype.</param>
    /// <returns>The symbol, or null for a stereotype that is drawn.</returns>
    private static DescriptionSymbol? PackageSymbol(string stereotype) =>
        stereotype.ToUpperInvariant() switch
        {
            "AGENT" => DescriptionSymbol.Agent,
            "COLLECTIONS" => DescriptionSymbol.Collections,
            _ => DescriptionParser.ContainerSymbol(stereotype) is { } symbol and not DescriptionSymbol.Component ? symbol : null,
        };

    /// <summary>
    ///     Decides whether a statement that starts with the keyword of a symbol is a frame: white space follows, and no
    ///     colon that stands alone (<c>node : text {</c> is a member of the class <c>node</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="word">The keyword.</param>
    /// <returns>True when it is.</returns>
    private static bool IsFrame(string text, string word)
    {
        var i = word.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        return i > word.Length && (text[i] != ':' || !char.IsWhiteSpace(text[i + 1]));
    }

    /// <summary>
    ///     Decides whether a package opens with a name that only a frame can have: one in brackets (<c>package [P] {</c>),
    ///     one with other signs than those of a package (<c>package a:b {</c>), or one with stereotypes before its
    ///     <c>as</c> (<c>package Title &lt;&lt;S&gt;&gt; as P {</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    private static bool HasNameOfFrame(string text)
    {
        var i = "package".Length;
        if (!text.EndsWith('{') || !char.IsWhiteSpace(text[i]))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        if (text[i] is '[' or '(' or ':')
        {
            return true;
        }

        if (!SvekSyntax.TryReadName(text, ref i, out var name))
        {
            return false;
        }

        if (name.Kind == SvekNameKind.Plain && !char.IsWhiteSpace(text[i]) && text[i] is not ('#' or '<' or '[' or '{' or '$'))
        {
            return true;
        }

        var hasStereotypes = Stereotype.ReadNames(text, ref i, trim: false).Count > 0;
        return hasStereotypes && SvekSyntax.TryKeyword(text, ref i, "as");
    }

    /// <summary>
    ///     Reads the opener of a frame in the shape of an element (PlantUML's <c>CommandPackageWithUSymbol</c>):
    ///     <c>node [Name] [$tag] [&lt;&lt;S&gt;&gt;] [$tag] [[[address]]] [#color] {</c>, with <c>"Title" as Name</c>,
    ///     <c>Name as "Title"</c>, or <c>Title as Name</c> for the name. The address is not drawn.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="keyword">The keyword of the symbol.</param>
    /// <param name="symbol">The symbol, or null for the one of a package.</param>
    /// <exception cref="PlantUmlException">Thrown when the statement cannot be read or a limit is exceeded.</exception>
    private void ReadFrame(SourceStatement statement, string keyword, DescriptionSymbol? symbol)
    {
        var text = statement.Text;
        var i = keyword.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        var start = i;
        var name = ReadFrameName(statement, ref i);
        string? title = null;
        IReadOnlyList<string> stereotypes = [];
        if (name.Text.Length == 0 || (name.Text.StartsWith("<<", StringComparison.Ordinal) && !name.Text.EndsWith(">>", StringComparison.Ordinal)))
        {
            // No name, or a stereotype with white space, which is no name
            i = start;
            title = string.Empty;
        }
        else
        {
            var at = i;
            stereotypes = Stereotype.ReadNames(text, ref at, trim: false);
            SvekSyntax.SkipSpaces(text, ref at);
            if (SvekSyntax.TryKeyword(text, ref at, "as"))
            {
                SvekSyntax.SkipSpaces(text, ref at);
                var second = ReadFrameName(statement, ref at);
                if (second.Text.Length == 0)
                {
                    throw Error("'as' needs a name", statement.Locate(at), $"write for example '{keyword} \"Long name\" as L {{'");
                }

                (name, title) = second.Kind == SvekNameKind.Quoted && name.Kind == SvekNameKind.Plain ? (name, second.Text) : (second, name.Text);
                i = at;
            }
            else
            {
                stereotypes = [];
            }
        }

        var place = title is { Length: 0 }
            ? _names.Child(CurrentPlace, "frame\n" + (++_anonymousCount).ToString(CultureInfo.InvariantCulture), found: "##")
            : PlaceOf(name with { Text = SvekSyntax.CleanName(name.Text) }, reuse: false, statement);
        var frame = DeclarePackage(place, title, statement.Location);
        SvekSyntax.SkipSpaces(text, ref i);
        var tagged = SvekSyntax.ReadTags(text, ref i, frame.Tags);
        var after = Stereotype.ReadNames(text, ref i, trim: false);
        SvekSyntax.ReadTags(text, ref i, tagged ? [] : frame.Tags);
        SvekSyntax.SkipAddress(text, ref i);
        frame.Symbol = symbol;
        var colorsAt = i;
        frame.Colors = ElementColors.Read(text, ref i, statement.Locate(i));

        // PlantUML refuses the older form '##line' here: it is then what cannot follow
        var older = text.IndexOf("##", colorsAt, i - colorsAt, StringComparison.Ordinal);
        i = older < 0 ? i : older;

        // (PlantUML loses those after the name when others stand before 'as')
        stereotypes = [.. stereotypes, .. after];
        if (stereotypes.Count > 0)
        {
            CheckLabels(stereotypes, statement.Location);
            frame.Stereotypes = stereotypes;
        }

        if (text[i..] != "{")
        {
            throw Error($"'{Shorten(text[i..])}' cannot follow the {keyword} '{Shorten(frame.Title)}'", statement.Locate(i), $"open the {keyword} with '{{' at the end of the line, and close it with '}}'");
        }

        Open(new OpenBlock(frame, place, null, statement.Location, keyword));
    }

    /// <summary>
    ///     Reads a name of a frame: a quoted text, or the characters up to white space, a color, or a brace, without
    ///     the brackets, parentheses, or colons around them.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index of the name; advanced past it.</param>
    /// <returns>The name; empty when none stands there.</returns>
    /// <exception cref="PlantUmlException">Thrown when a quoted text is empty or not closed.</exception>
    private static SvekName ReadFrameName(SourceStatement statement, ref int i)
    {
        var text = statement.Text;
        if (SvekSyntax.IsQuote(text[i]))
        {
            return SvekSyntax.TryReadName(text, ref i, out var quoted)
                ? quoted
                : throw Error("the frame needs a name", statement.Locate(i), "write for example 'node \"Long name\" as N {'");
        }

        var start = i;
        while (!char.IsWhiteSpace(text[i]) && text[i] is not ('#' or '{' or '}') && !SvekSyntax.IsQuote(text[i]))
        {
            i++;
        }

        return new SvekName(SvekSyntax.CleanName(text[start..i]), SvekNameKind.Plain);
    }

    /// <summary>
    ///     Reads a note statement and attaches the note to its element, to the last link, or keeps it floating.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadNote(int index)
    {
        var statement = _statements[index];
        if (!SvekSyntax.TryReadNote(_statements, ref index, out var read))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a note", statement.Location, "write 'note left of A : text', 'note on link : text', or 'note \"text\" as N'");
        }

        CheckLabel(read.Text, statement.Location);
        CountNode(statement.Location);
        if (read.IsFloating)
        {
            var place = read.Alias is { } alias ? PlaceOf(new SvekName(alias, SvekNameKind.Plain), reuse: false, statement) : null;
            if (place is { Data: not null })
            {
                throw SvekSyntax.Error($"the name '{Shorten(read.Alias!)}' is already used", statement.Location, "give the note another name", nextKindMayDraw: !IsUntitled(place.Data));
            }

            var package = place is null ? CurrentPackage : EnsurePackage(place.Parent!, statement.Location);
            var floating = new ClassNote(place?.Id ?? NextNoteId(), read.Text, read.Location) { Colors = read.Colors, Package = package, Together = CurrentTogether, KnownName = place?.KnownName ?? UnnamedNote(), Stereotypes = read.Stereotypes };
            floating.Tags.AddRange(read.Tags);
            _notes.Add(floating);
            _lastNode = floating;
            if (place is not null)
            {
                place.Data = floating;
            }

            return index;
        }

        // (a note on a link lies beside the link, not in the block)
        var note = new ClassNote(NextNoteId(), read.Text, read.Location)
        {
            Colors = read.Colors,
            Position = read.Position ?? NotePosition.Right,
            KnownName = UnnamedNote(),
        };
        note.Tags.AddRange(read.Tags);
        _notes.Add(note);
        if (read.OnLink)
        {
            note.OnLink = _lastLink ?? throw Error("'note on link' needs a link before it", statement.Location, "write the note after the link it describes");
            return index;
        }

        // ('A::B' can also be the whole name of an element: it is a member when 'A' is an element that shows one)
        note.Whole = _names.Get(CurrentPlace, read.WholeName);
        var onWhole = note.Whole is not null && _names.Get(CurrentPlace, read.Target?.Text) is not ClassEntity;
        note.Member = onWhole ? null : read.Member;
        note.Target = (onWhole ? note.Whole : read.Target is { } target ? ResolveEnd(target, statement, ofNote: true) : _lastNode)
            ?? throw Error("the note needs an element before it", statement.Location, "write 'note left of A : text'");

        // (as in PlantUML, a note on a member stands beside the element when the name says where that is)
        var isBeside = note.Member is not null && _names.Separator.Text is { } separator && read.Target!.Value.Text.Contains(separator, StringComparison.Ordinal);
        note.Package = isBeside ? note.Target.Package : CurrentPackage;

        // (PlantUML makes one node of the notes on the members of one side, when it reads the first, and names it after the
        // direction at that place)
        note.Rank = (_rankDir, note.Position) switch
        {
            (SvekRankDir.LeftToRight, NotePosition.Left) => NotePosition.Top,
            (SvekRankDir.LeftToRight, NotePosition.Right) => NotePosition.Bottom,
            _ => note.Position,
        };
        if (note.Member is null || _besideMembers.Add((note.Target, note.Rank)))
        {
            _lastNode = note;
        }

        return index;
    }

    /// <summary>
    ///     Reads a relationship and adds it.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="read">The link statement.</param>
    private void ReadLink(SourceStatement statement, SvekLinkStatement read)
    {
        var (couple1, couple2) = (SvekSyntax.CoupleOf(read.From), SvekSyntax.CoupleOf(read.To));
        if ((couple1 ?? couple2) is not null)
        {
            ReadAssociation(statement, read, couple1, couple2);
            return;
        }

        var (from, fromMember) = ResolveLinkEnd(read.From, statement);
        var (to, toMember) = ResolveLinkEnd(read.To, statement);
        AddLink(LinkFrom(read, from, to, fromMember, toMember));
    }

    /// <summary>
    ///     Builds a link from a link statement. A stereotype is not drawn: only <c>remove</c> uses it.
    /// </summary>
    /// <param name="read">The link statement.</param>
    /// <param name="from">The first end.</param>
    /// <param name="to">The second end.</param>
    /// <param name="fromMember">The member of the first end, or null.</param>
    /// <param name="toMember">The member of the second end, or null.</param>
    /// <returns>The link.</returns>
    private ClassLink LinkFrom(SvekLinkStatement read, ClassNode from, ClassNode to, string? fromMember = null, string? toMember = null)
    {
        var arrow = read.Arrow;
        var location = read.Location;
        foreach (var label in new[] { read.Label, read.TailLabel, read.HeadLabel, read.TailRole, read.HeadRole, read.TailQualifier, read.HeadQualifier })
        {
            CheckLabel(label, location);
        }

        return new ClassLink(NextLinkId(), from, to, location)
        {
            FromMember = fromMember,
            ToMember = toMember,
            TailDecor = arrow.TailDecor,
            HeadDecor = arrow.HeadDecor,
            Middle = arrow.Middle,
            Style = arrow.ResolveStyle(doubledIsBold: false),
            Thickness = arrow.Thickness,
            Color = arrow.Color ?? read.Color,
            Colors = arrow.Colors,
            TextColor = read.TextColor,
            Length = arrow.Length,
            Direction = arrow.Direction,
            NoRank = arrow.NoRank,
            Label = read.Label,
            LabelArrow = read.LabelArrow,
            TailLabel = read.TailLabel,
            HeadLabel = read.HeadLabel,
            TailRole = read.TailRole,
            HeadRole = read.HeadRole,
            TailQualifier = read.TailQualifier,
            HeadQualifier = read.HeadQualifier,
            Weight = read.Weight ?? 1,
            Stereotypes = read.Stereotypes,
        };
    }

    /// <summary>
    ///     Reads a small circle on a line at an element, which makes a new circle each time. Its keywords (<c>class A -()
    ///     interface x</c>) say nothing about it, as in PlantUML.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="read">The parts of the statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the element does not exist, or an end has a stereotype.</exception>
    private void ReadLollipop(SourceStatement statement, SvekLollipopStatement read)
    {
        var location = statement.Location;
        var element = _names.Get(CurrentPlace, read.Element)
            ?? throw SvekSyntax.Error($"there is no element '{Shorten(read.Element)}'", location, "declare the element before the circle on its line", nextKindMayDraw: true);
        if (read.StereotypeAt is { } at)
        {
            throw Unsupported("a stereotype is not drawn at a line with a circle", statement.Locate(at));
        }

        foreach (var label in new[] { read.Circle, read.TailLabel, read.HeadLabel, read.Label })
        {
            CheckLabel(label, location);
        }

        // PlantUML names it after the element (Alol2), in the place where that name leads from here
        var place = _names.Find(CurrentPlace, read.Element + "lol", reuse: false, location);
        var package = EnsurePackage(place.Parent!, location);
        CountNode(location);
        var circle = new ClassEntity("circle\"" + (_entities.Count + 1).ToString(CultureInfo.InvariantCulture), read.Circle, read.IsHalf ? ClassKind.HalfLollipop : ClassKind.Lollipop, location)
        {
            Package = package,
            Together = CurrentTogether,
            KnownName = place.KnownName,
        };
        _entities.Add(circle);
        _lastNode = circle;

        // Two circles stand beside their element; the next ones are a rank away
        var isCrowded = _links.Count(l => l.Length == 1 && ((l.From == element && IsLollipop(l.To)) || (l.To == element && IsLollipop(l.From)))) > 1;
        AddLink(new ClassLink(NextLinkId(), read.CircleFirst ? circle : element, read.CircleFirst ? element : circle, location)
        {
            Length = read.Length == 1 && isCrowded ? 2 : read.Length,
            TailLabel = read.TailLabel,
            HeadLabel = read.HeadLabel,
            Label = read.Label,
            Weight = read.Weight ?? 1,
        });
    }

    /// <summary>
    ///     Decides whether a node is a small circle on a line.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it is.</returns>
    private static bool IsLollipop(ClassNode node) => node is ClassEntity { Kind: ClassKind.Lollipop or ClassKind.HalfLollipop };

    /// <summary>
    ///     Adds a link, bounded by <see cref="PlantUmlLimits.MaxEdges"/>.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many links.</exception>
    private void AddLink(ClassLink link)
    {
        if (_links.Count >= _limits.MaxEdges)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxEdges} links"),
                link.Location,
                "split the diagram, or raise PlantUmlLimits.MaxEdges when the source is trusted");
        }

        _links.Add(link);
        _lastLink = link.TouchesNote ? _lastLink : link;
    }

    /// <summary>
    ///     Decides whether the text after a keyword is a member of a class with that name (<c>remove : text</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    private static bool IsTextOfKeyword(string text)
    {
        var rest = text.AsSpan(SvekSyntax.FirstWord(text).Length).TrimStart();
        return rest.StartsWith(":") && (rest.Length == 1 || char.IsWhiteSpace(rest[1]));
    }

    /// <summary>
    ///     Reads a statement that hides or shows portions of elements, or hides or removes elements.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is one.</returns>
    /// <exception cref="PlantUmlException">Thrown when it names no element, or its pattern is not supported.</exception>
    private bool ReadVisibility(SourceStatement statement)
    {
        if (SvekPortionStatement.Read(statement.Text) is not { } read)
        {
            return !IsTextOfKeyword(statement.Text) && _visibility.TryRead(statement, _names.PrefixIn(CurrentPlace));
        }

        if (read.Visibilities is null)
        {
            // As in PlantUML, a name is one element, declared before; but for the methods it is only compared
            ClassNode? element = null;
            if (read.Portion != SvekPortion.Methods && read.Gender is { } gender && !SvekPortionStatement.IsKind(gender) && !gender.StartsWith("<<", StringComparison.Ordinal))
            {
                element = PlaceOf(new SvekName(gender, SvekNameKind.Plain), reuse: true, statement).Data
                    ?? throw Error($"there is no element '{Shorten(gender)}'", statement.Location, "declare the element before the statement that names it");
            }

            _rules.Add(new ClassHideRule(read.Show, read.Gender, read.EmptyOnly, read.Portion) { Package = CurrentPackage, Element = element });
            return true;
        }

        foreach (var name in read.Visibilities)
        {
            var visibility = name switch
            {
                "private" => MemberVisibility.Private,
                "protected" => MemberVisibility.Protected,
                "package" => MemberVisibility.Package,
                _ => MemberVisibility.Public,
            };
            foreach (var isMethod in new[] { false, true }.Where(m => read.Portion == SvekPortion.Members || m == (read.Portion == SvekPortion.Methods)))
            {
                _ = read.Show ? _hiddenMembers.Remove((visibility, isMethod)) : _hiddenMembers.Add((visibility, isMethod));
            }
        }

        return true;
    }
}
