// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <content>
///     The readers of the declarations (classes, objects, maps, packages), their bodies and members, the notes, the
///     relationships, and <c>hide</c> and <c>show</c>, and the resolution of names into entities and packages.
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
    ///     Reads a class declaration: <c>[-] [abstract] class|interface|... Name [&lt;T&gt;] [&lt;&lt;S&gt;&gt;] [#color]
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
        ReadStereotypes(statement, ref i, entity);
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

            _lastEntity = entity;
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
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false);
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
            throw Error(
                $"'{Shorten(rest)}' cannot follow the declaration of '{Shorten(entity.Display)}'",
                statement.Locate(at),
                entity.IsShape
                    ? "a circle and a diamond have no body; write the declaration alone"
                    : "write the members on the lines after '{' up to '}', or with 'Name : member'");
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
        var entity = Declare(name, ClassKind.Map, display, statement);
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
        var entity = Declare(name, ClassKind.Json, display, statement);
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
                ReadMapLine(entity, line);
            }
            else if (kind != ClassKind.Object)
            {
                // As in PlantUML, the body loses the blanks of its first line; a line with more blanks starts no block
                entity.Body.Add(line.Indent[Math.Min(blanks, line.Indent.Length)..] + line.Text);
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
    ///     Reads a line of a map body: <c>key =&gt; value</c>.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="line">The line.</param>
    /// <exception cref="PlantUmlException">Thrown when the line is not an entry.</exception>
    private static void ReadMapLine(ClassEntity map, SourceStatement line)
    {
        var text = line.Text;
        var arrow = text.IndexOf("=>", StringComparison.Ordinal);
        if (arrow > 0)
        {
            map.Entries.Add((text[..arrow].Trim(), text[(arrow + 2)..].Trim()));
            return;
        }

        if (text.Length == 0)
        {
            return;
        }

        if (SvekSyntax.TryReadLink(line, out _))
        {
            throw Unsupported("a link from a map entry is not supported", line.Location);
        }

        throw Error($"'{Shorten(text)}' is not a map entry", line.Location, "write an entry as 'key => value'");
    }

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

        var member = text[(i + 1)..].TrimStart();
        CheckLabel(member, statement.Location);
        var entity = ResolveEnd(name, statement) is ClassEntity { Kind: not ClassKind.Json } owner
            ? owner
            : throw Error($"'{Shorten(name.Text)}' is not a class, so it has no members", statement.Location, "add members to classes, objects, and maps only");
        if (entity.Kind == ClassKind.Map)
        {
            ReadMapLine(entity, statement.Slice(i + 1, text.Length - i - 1));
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
    /// <returns>The name that identifies the entity, its display (or null for the name's), and the generic parameters (or null).</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no name.</exception>
    private (SvekName Name, string? Display, string? Generic) ReadEntityName(SourceStatement statement, ref int i, bool allowGeneric, bool anyCharacter = false)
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
            SvekName second;
            if (SvekSyntax.TryReadShownNameAfterAs(text, ref at, out shown))
            {
                second = new SvekName(shown, SvekNameKind.Quoted);
            }
            else if (!TryReadName(ref at, out second))
            {
                throw Error("'as' needs a name", statement.Locate(at), "write for example 'class \"Long name\" as L'");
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
        foreach (var stereotype in stereotypes)
        {
            CheckLabel(stereotype, statement.Location);
        }

        switch (PlaceOf(name, reuse: true, statement).Data)
        {
            case ClassEntity entity:
                (entity.SpotCharacter, entity.SpotColor) = (null, null);
                entity.Stereotypes.Clear();
                entity.Stereotypes.AddRange(stereotypes);
                break;
            case ClassPackage package:
                package.Stereotypes = stereotypes;
                break;
            case null:
                throw Error($"there is no class '{Shorten(name.Text)}' to give a stereotype to", statement.Location, "declare the class before this statement");
        }
    }

    /// <summary>
    ///     Reads the stereotypes of a declaration; a stereotype that starts with <c>(X,color)</c> gives the circled
    ///     character and its color.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index; advanced past the stereotypes.</param>
    /// <param name="entity">The entity that receives them.</param>
    private void ReadStereotypes(SourceStatement statement, ref int i, ClassEntity entity)
    {
        foreach (var raw in SvekSyntax.ReadStereotypes(statement.Text, ref i))
        {
            CheckLabel(raw, statement.Location);
            var label = raw;
            if (label.StartsWith('(') && label.IndexOf(')', StringComparison.Ordinal) is var close and > 0)
            {
                var spot = label[1..close].Split(',');
                if (spot.Length == 2 && spot[0].Trim().Length == 1)
                {
                    entity.SpotCharacter = spot[0].Trim()[0];
                    var color = spot[1].Trim();
                    if (SkinParams.TryParseColor(color.StartsWith('#') ? color : "#" + color, out var parsed))
                    {
                        entity.SpotColor = parsed;
                    }
                    else
                    {
                        throw Error($"'{Shorten(color)}' is not a color", statement.Location, "write a color such as #FF7700 or Orange");
                    }

                    label = label[(close + 1)..].Trim();
                }
            }

            entity.Stereotypes.Add(label);
        }
    }

    /// <summary>
    ///     Reads the colors of a declaration (see <see cref="ElementColors.Read"/>); a declaration without colors takes
    ///     those of an earlier one away, as in PlantUML.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index; advanced past the colors and the white space after them.</param>
    /// <param name="entity">The entity that receives them.</param>
    /// <exception cref="PlantUmlException">Thrown when a color or a line style cannot be read.</exception>
    private static void ReadColors(SourceStatement statement, ref int i, ClassEntity entity) =>
        entity.Colors = ElementColors.Read(statement.Text, ref i, statement.Locate(i));

    /// <summary>
    ///     Reads a package or namespace declaration: <c>package Name [as Alias] [$tag] [&lt;&lt;S&gt;&gt;] [$tag]
    ///     [[[address]]] [#color] [{]</c> (a namespace without tags; the brace of a package also alone on the next line).
    ///     Tags and the address are not drawn. One stereotype that names a symbol (<c>&lt;&lt;Rectangle&gt;&gt;</c>,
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
        var (name, display, _) = ReadEntityName(statement, ref i, allowGeneric: false);
        var place = PlaceOf(name, reuse: false, statement);
        var package = DeclarePackage(place, display, statement.Location);
        if (keyword == "package")
        {
            SvekSyntax.SkipTags(text, ref i);
        }

        var stereotypes = SvekSyntax.ReadStereotypes(text, ref i);
        if (stereotypes.Count > 0)
        {
            CheckLabels(stereotypes, statement.Location);
            var symbol = stereotypes.Count == 1 ? PackageSymbol(stereotypes[0]) : null;
            package.Symbol = symbol ?? package.Symbol;

            // (as in PlantUML, a symbol leaves the stereotypes that the package has)
            package.Stereotypes = symbol is null ? stereotypes : package.Stereotypes;
        }

        if (keyword == "package")
        {
            SvekSyntax.SkipTags(text, ref i);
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
    ///     Reads the opener of a frame in the shape of an element (PlantUML's <c>CommandPackageWithUSymbol</c>):
    ///     <c>node [Name] [$tag] [&lt;&lt;S&gt;&gt;] [$tag] [[[address]]] [#color] {</c>, with <c>"Title" as Name</c>,
    ///     <c>Name as "Title"</c>, or <c>Title as Name</c> for the name. Tags and the address are not drawn.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="keyword">The keyword of the symbol.</param>
    /// <param name="symbol">The symbol.</param>
    /// <exception cref="PlantUmlException">Thrown when the statement cannot be read or a limit is exceeded.</exception>
    private void ReadFrame(SourceStatement statement, string keyword, DescriptionSymbol symbol)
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
            stereotypes = SvekSyntax.ReadStereotypes(text, ref at);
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
            ? _names.Child(CurrentPlace, "frame\n" + (++_anonymousCount).ToString(CultureInfo.InvariantCulture))
            : PlaceOf(name with { Text = SvekSyntax.CleanName(name.Text) }, reuse: false, statement);
        var frame = DeclarePackage(place, title, statement.Location);
        SvekSyntax.SkipSpaces(text, ref i);
        SvekSyntax.SkipTags(text, ref i);
        var after = SvekSyntax.ReadStereotypes(text, ref i);
        SvekSyntax.SkipTags(text, ref i);
        SvekSyntax.SkipAddress(text, ref i);
        frame.Symbol = symbol;
        var colorsAt = i;
        frame.Colors = ElementColors.Read(text, ref i, statement.Locate(i));

        // PlantUML refuses the older form '##line' here: it is then what cannot follow
        var older = text.IndexOf("##", colorsAt, i - colorsAt, StringComparison.Ordinal);
        i = older < 0 ? i : older;
        stereotypes = stereotypes.Count > 0 ? stereotypes : after;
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
    ///     Reads a note statement and attaches the note to its entity, to the last link, or keeps it floating.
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
            var floating = new ClassNote(place?.Id ?? NextNoteId(), read.Text, read.Location) { Colors = read.Colors, Package = package, Together = CurrentTogether };
            _notes.Add(floating);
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
            Package = read.OnLink ? null : CurrentPackage,
        };
        if (read.OnLink)
        {
            note.OnLink = _lastLink ?? throw Error("'note on link' needs a link before it", statement.Location, "write the note after the link it describes");
        }
        else if (read.Target is { } target)
        {
            switch (ResolveEnd(target, statement))
            {
                case ClassEntity entity:
                    note.Target = entity;
                    break;
                case ClassPackage:
                    throw Unsupported("a note on a package is not supported", statement.Location);
                default:
                    throw Error($"'{Shorten(target.Text)}' is a note; a note cannot be attached to a note", statement.Location, "attach the note to a class");
            }
        }
        else
        {
            note.Target = _lastEntity ?? throw Error("the note needs an element before it", statement.Location, "write 'note left of A : text'");
        }

        _notes.Add(note);
        return index;
    }

    /// <summary>
    ///     Reads a relationship and adds it.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="read">The link statement.</param>
    private void ReadLink(SourceStatement statement, SvekLinkStatement read)
    {
        if (read.From.Kind == SvekNameKind.Parenthesized && read.From.Text.Contains(',', StringComparison.Ordinal))
        {
            throw Unsupported("association classes ('(A, B) .. C') are not drawn", read.Location);
        }

        var from = ResolveEnd(read.From, statement);
        var to = ResolveEnd(read.To, statement);
        AddLink(LinkFrom(read, from, to));
    }

    /// <summary>
    ///     Builds a link from a link statement, refusing the decorations, roles, qualifiers, middle decorations,
    ///     <c>norank</c>, and stereotypes that are not drawn.
    /// </summary>
    /// <param name="read">The link statement.</param>
    /// <param name="from">The first end.</param>
    /// <param name="to">The second end.</param>
    /// <returns>The link.</returns>
    private ClassLink LinkFrom(SvekLinkStatement read, ClassNode from, ClassNode to)
    {
        var arrow = read.Arrow;
        var location = read.Location;
        if (read.TailRole is not null || read.HeadRole is not null)
        {
            throw Unsupported("roles of a link ('/role') are not drawn", location);
        }

        if (read.TailQualifier is not null || read.HeadQualifier is not null)
        {
            throw Unsupported("qualifiers of a link ('[key]') are not drawn", location);
        }

        if (arrow.Middle is not null)
        {
            throw Unsupported("the middle decoration of a link is not drawn", location);
        }

        if (arrow.NoRank)
        {
            throw Unsupported("'norank' is not supported", location);
        }

        if (read.Stereotypes.Count > 0)
        {
            throw Unsupported("stereotypes of a link are not drawn", location);
        }

        foreach (var label in new[] { read.Label, read.TailLabel, read.HeadLabel })
        {
            CheckLabel(label, location);
        }

        if (SvekSyntax.EndNotDrawn(arrow) is { } end)
        {
            throw Unsupported($"the '{end}' end of a link is not drawn", location);
        }

        return new ClassLink(NextLinkId(), from, to, location)
        {
            TailDecor = arrow.TailDecor,
            HeadDecor = arrow.HeadDecor,
            Style = arrow.ResolveStyle(doubledIsBold: false),
            Thickness = arrow.Thickness,
            Color = arrow.Color ?? read.Color,
            Colors = arrow.Colors,
            TextColor = read.TextColor,
            Length = arrow.Length,
            Direction = arrow.Direction,
            Label = read.Label,
            LabelArrow = read.LabelArrow,
            TailLabel = read.TailLabel,
            HeadLabel = read.HeadLabel,
            Weight = read.Weight ?? 1,
        };
    }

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
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxEdges} links"),
                link.Location,
                "split the diagram, or raise PlantUmlLimits.MaxEdges when the source is trusted");
        }

        _links.Add(link);
        _lastLink = link;
    }

    /// <summary>
    ///     Reads a <c>hide</c> or <c>show</c> statement: <c>[hide|show] [kind|Name|&lt;&lt;S&gt;&gt;] [empty]
    ///     members|fields|attributes|methods|circle|stereotype</c>; anything else (hiding an element, by visibility,
    ///     <c>@unlinked</c>) is refused.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="command">The statement as the shared reader read it.</param>
    private void ReadHideShow(SourceStatement statement, SvekHideShow command)
    {
        var words = statement.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
        var portion = words[^1].ToLowerInvariant() switch
        {
            "member" or "members" => ClassPortion.Members,
            "field" or "fields" or "attribute" or "attributes" => ClassPortion.Fields,
            "method" or "methods" => ClassPortion.Methods,
            "circle" or "circles" or "circled" => ClassPortion.Circle,
            "stereotype" or "stereotypes" => ClassPortion.Stereotype,
            _ => (ClassPortion?)null,
        };
        var empty = words.Count >= 2 && words[^2].Equals("empty", StringComparison.OrdinalIgnoreCase);
        var genders = words.Take(words.Count - (empty ? 2 : 1)).ToList();
        if (portion is null || genders.Count > 1 || (genders.Count == 1 && genders[0].ToLowerInvariant() is "private" or "protected" or "package" or "public"))
        {
            throw Unsupported($"'{Shorten(statement.Text)}' is not supported; only the members, fields, methods, circle, and stereotype of kinds, names, and stereotypes are hidden or shown", statement.Location);
        }

        _rules.Add(new ClassHideRule(command.Show, genders.Count == 0 ? null : genders[0].Trim('"'), empty, portion.Value));
    }
}
