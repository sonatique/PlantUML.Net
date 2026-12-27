// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <summary>
///     The kind of an entity of a class or object diagram (PlantUML's <c>LeafType</c>), which chooses its circled
///     character, its spot color, and whether its name is italic.
/// </summary>
internal enum ClassKind
{
    /// <summary>A class (<c>class</c>), spot C.</summary>
    Class,

    /// <summary>An abstract class (<c>abstract</c>, <c>abstract class</c>), spot A, italic name.</summary>
    AbstractClass,

    /// <summary>An interface (<c>interface</c>), spot I, italic name.</summary>
    Interface,

    /// <summary>An enumeration (<c>enum</c>), spot E.</summary>
    Enum,

    /// <summary>An annotation (<c>annotation</c>), spot @.</summary>
    Annotation,

    /// <summary>An entity (<c>entity</c>), spot E.</summary>
    Entity,

    /// <summary>An exception (<c>exception</c>), spot X.</summary>
    Exception,

    /// <summary>A structure (<c>struct</c>), spot S.</summary>
    Struct,

    /// <summary>A protocol (<c>protocol</c>), spot P.</summary>
    Protocol,

    /// <summary>A metaclass (<c>metaclass</c>), spot M.</summary>
    Metaclass,

    /// <summary>A stereotype (<c>stereotype</c>), spot S.</summary>
    Stereotype,

    /// <summary>A record (<c>record</c>), spot R.</summary>
    Record,

    /// <summary>A data class (<c>dataclass</c>), spot D.</summary>
    DataClass,

    /// <summary>An object (<c>object</c>): a centered name and fields, no spot.</summary>
    Object,

    /// <summary>A map (<c>map</c>): a centered name and a two-column table of keys and values.</summary>
    Map,

    /// <summary>A JSON table (<c>json</c>): a centered name and a table of the value, with the tables inside it.</summary>
    Json,

    /// <summary>
    ///     A circle (<c>circle</c>, <c>() A</c>): a small circle with the name below it (its members are not drawn, as in
    ///     PlantUML).
    /// </summary>
    Circle,

    /// <summary>
    ///     A diamond (<c>diamond</c>, <c>&lt;&gt; A</c>): a small empty diamond (its name, stereotypes, color, and members
    ///     are not drawn, as in PlantUML).
    /// </summary>
    Diamond,

    /// <summary>A small circle on a short line at an element (<c>A -() foo</c>), with its name.</summary>
    Lollipop,

    /// <summary>The half of such a circle, open away from the element (<c>A -(( foo</c>).</summary>
    HalfLollipop,

    /// <summary>An element of a description diagram (<c>allowmixing</c>), drawn as there.</summary>
    Element,

    /// <summary>A state (<c>allowmixing</c>), drawn as in a state diagram with its members as its description.</summary>
    State,
}

/// <summary>
///     The visibility of a member (PlantUML's <c>VisibilityModifier</c>), drawn as an icon before it.
/// </summary>
internal enum MemberVisibility
{
    /// <summary>No visibility character.</summary>
    None,

    /// <summary><c>-</c>: a square, red.</summary>
    Private,

    /// <summary><c>#</c>: a diamond, yellow.</summary>
    Protected,

    /// <summary><c>~</c>: a triangle, blue.</summary>
    Package,

    /// <summary><c>+</c>: a circle, green.</summary>
    Public,

    /// <summary><c>*</c>: a black circle (an IE mandatory attribute).</summary>
    Mandatory,
}

/// <summary>
///     One member of a class or an object as PlantUML reads it (<c>cucadiagram/Member</c>): its display text without
///     the visibility character and the modifiers, its visibility, and its modifiers.
/// </summary>
/// <param name="Text">The display text (one space for an empty member).</param>
/// <param name="Visibility">The visibility.</param>
/// <param name="IsStatic">Whether the member is static (<c>{static}</c> or <c>{classifier}</c>): underlined.</param>
/// <param name="IsAbstract">Whether the member is abstract (<c>{abstract}</c>): italic.</param>
internal sealed record ClassMember(string Text, MemberVisibility Visibility, bool IsStatic, bool IsAbstract)
{
    /// <summary>
    ///     Reads a member line.
    /// </summary>
    /// <param name="raw">The line as written.</param>
    /// <returns>The member.</returns>
    public static ClassMember Parse(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var text = RemoveTag(raw, "{method}");
        text = RemoveTag(text, "{field}");

        // An address in three brackets at the end belongs to the whole member, and is not drawn
        var url = text.LastIndexOf("[[[", StringComparison.Ordinal);
        var end = url;
        if (url >= 0 && AddressReader.TryRead(text, ref end, out _, out _) && string.IsNullOrWhiteSpace(text[end..]))
        {
            text = text[..url];
        }

        var lower = text.ToLowerInvariant();
        var isStatic = lower.Contains("{static}", StringComparison.Ordinal) || lower.Contains("{classifier}", StringComparison.Ordinal);
        var isAbstract = lower.Contains("{abstract}", StringComparison.Ordinal);
        foreach (var tag in new[] { "{static}", "{classifier}", "{abstract}" })
        {
            text = RemoveTag(text, tag);
        }

        var clean = text.Trim();
        if (clean.Length == 0)
        {
            return new ClassMember(" ", MemberVisibility.None, isStatic, isAbstract);
        }

        var visibility = VisibilityOf(clean);
        var display = visibility == MemberVisibility.None ? clean : clean[1..].Trim();

        // PlantUML reads the whole member first, and then each line of it
        display = SvekSyntax.Guillemets(SvekSyntax.Guillemets(display, acrossLines: true));
        return new ClassMember(display, visibility, isStatic, isAbstract);
    }

    /// <summary>
    ///     Gets the visibility character of a member line, as PlantUML's <c>isVisibilityCharacter</c> reads it: a line of
    ///     more than two characters whose first is <c>-</c>, <c>#</c>, <c>+</c>, <c>~</c>, or <c>*</c> and whose second
    ///     differs from it.
    /// </summary>
    /// <param name="text">The trimmed line.</param>
    /// <returns>The visibility; none when the line has no visibility character.</returns>
    public static MemberVisibility VisibilityOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length <= 2 || text[1] == text[0])
        {
            return MemberVisibility.None;
        }

        return text[0] switch
        {
            '-' => MemberVisibility.Private,
            '#' => MemberVisibility.Protected,
            '~' => MemberVisibility.Package,
            '+' => MemberVisibility.Public,
            '*' => MemberVisibility.Mandatory,
            _ => MemberVisibility.None,
        };
    }

    /// <summary>
    ///     Gets the visibility character of a visibility.
    /// </summary>
    /// <param name="visibility">The visibility.</param>
    /// <returns>The character, or an empty text for none.</returns>
    public static string CharacterOf(MemberVisibility visibility) => visibility switch
    {
        MemberVisibility.Private => "-",
        MemberVisibility.Protected => "#",
        MemberVisibility.Package => "~",
        MemberVisibility.Public => "+",
        MemberVisibility.Mandatory => "*",
        _ => string.Empty,
    };

    /// <summary>
    ///     Removes every occurrence of a modifier tag and the white space after it, without regard to case.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="tag">The tag (<c>{static}</c>, ...).</param>
    /// <returns>The text without the tag.</returns>
    private static string RemoveTag(string text, string tag)
    {
        var index = text.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
        while (index >= 0)
        {
            var end = index + tag.Length;
            while (end < text.Length && char.IsWhiteSpace(text[end]))
            {
                end++;
            }

            text = string.Concat(text.AsSpan(0, index), text.AsSpan(end));
            index = text.IndexOf(tag, index, StringComparison.OrdinalIgnoreCase);
        }

        return text;
    }
}

/// <summary>
///     The body lines of a class or an object: PlantUML's rules for separators and for telling methods from fields
///     (<c>BodierLikeClassOrObject</c>, <c>BodyEnhancedAbstract</c>).
/// </summary>
internal static class ClassBody
{
    /// <summary>The marks a separator line starts and ends with.</summary>
    private static readonly string[] SeparatorMarks = ["--", "==", "__", ".."];

    /// <summary>
    ///     Decides whether a body line is a separator: it starts and ends with <c>--</c>, <c>==</c>, <c>__</c>, or
    ///     <c>..</c> (but is not <c>...</c>).
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True when it is.</returns>
    public static bool IsSeparator(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var mark = SeparatorMarks
            .FirstOrDefault(m => line.StartsWith(m, StringComparison.Ordinal) && line.EndsWith(m, StringComparison.Ordinal));
        return mark is not null && (mark != ".." || line != "...");
    }

    /// <summary>
    ///     Decides whether a body line is a line of a tree or a table.
    /// </summary>
    /// <param name="line">The line, with or without the blanks at its start.</param>
    /// <returns>True when it is.</returns>
    public static bool IsTreeOrTable(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        line = line.Trim();
        return line.StartsWith("|_", StringComparison.Ordinal) || TextLayout.IsTable(line);
    }

    /// <summary>
    ///     Decides whether a body line divides the body into blocks, so that it is not split into fields and methods.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True for a separator, for a line of a tree or a table without blanks before them, and for a nested diagram.</returns>
    public static bool StartsBlock(string line) =>
        IsSeparator(line) || line.StartsWith("|_", StringComparison.Ordinal) || TextLayout.IsTable(line) || NestedDiagrams.IndexOf(line) is not null;

    /// <summary>
    ///     Gets the title of a separator (the text between its marks), or null when it has none.
    /// </summary>
    /// <param name="line">The separator line.</param>
    /// <returns>The trimmed title, or null.</returns>
    public static string? SeparatorTitle(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Length <= 4)
        {
            return null;
        }

        var title = line[2..^2].Trim();
        return title.Length == 0 ? null : title;
    }

    /// <summary>
    ///     Decides whether a member line is a method: it holds <c>{method}</c>, or it holds no <c>{field}</c> and has a
    ///     parenthesis. An address in it does not count.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True for a method.</returns>
    public static bool IsMethod(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var purged = line;
        for (var i = purged.IndexOf("[[", StringComparison.Ordinal); i >= 0; i = purged.IndexOf("[[", i, StringComparison.Ordinal))
        {
            var end = i;
            purged = AddressReader.TryRead(purged, ref end, out _, out _) ? purged.Remove(i, end - i) : purged;
            i += end == i ? 1 : 0;
        }

        if (purged.Contains("{method}", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !purged.Contains("{field}", StringComparison.OrdinalIgnoreCase) && (purged.Contains('(') || purged.Contains(')'));
    }

    /// <summary>
    ///     Splits the body of a class without separators into its fields and its methods, as PlantUML does: an empty line
    ///     between two methods belongs to the methods, leading empty lines are dropped, and trailing ones removed.
    /// </summary>
    /// <param name="lines">The body lines.</param>
    /// <param name="hidden">The visibilities that are not shown (<see cref="ClassPortions.HiddenMembers"/>), or null.</param>
    /// <returns>The field lines and the method lines, in order.</returns>
    public static (IReadOnlyList<string> Fields, IReadOnlyList<string> Methods) Split(IReadOnlyList<string> lines, IReadOnlySet<(MemberVisibility Visibility, bool IsMethod)>? hidden = null)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var fields = new List<string>();
        var methods = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var betweenMethods = i > 0 && i < lines.Count - 1 && line.Length == 0 && IsMethod(lines[i - 1]) && IsMethod(lines[i + 1]);
            if ((betweenMethods || IsMethod(line)) && !(line.Length == 0 && methods.Count == 0) && !IsHidden(line, isMethod: true, hidden))
            {
                methods.Add(line);
            }

            if (!IsMethod(line) && !(line.Length == 0 && fields.Count == 0) && !IsHidden(line, isMethod: false, hidden))
            {
                fields.Add(line);
            }
        }

        TrimEnd(fields);
        TrimEnd(methods);
        return (fields, methods);
    }

    /// <summary>
    ///     Takes the members that are not shown out of a body that is drawn as one block: a class with separators, or an
    ///     object.
    /// </summary>
    /// <param name="lines">The body lines.</param>
    /// <param name="hidden">The visibilities that are not shown (<see cref="ClassPortions.HiddenMembers"/>), or null.</param>
    /// <returns>The lines that are shown.</returns>
    public static IReadOnlyList<string> Shown(IReadOnlyList<string> lines, IReadOnlySet<(MemberVisibility Visibility, bool IsMethod)>? hidden) =>
        hidden is null ? lines : lines.Where(l => !IsHidden(l, IsMethod(l), hidden)).ToList();

    /// <summary>
    ///     Decides whether a member is not shown because of its visibility.
    /// </summary>
    /// <param name="line">The member.</param>
    /// <param name="isMethod">Whether it is a method.</param>
    /// <param name="hidden">The visibilities that are not shown, or null.</param>
    /// <returns>True when it is not shown.</returns>
    private static bool IsHidden(string line, bool isMethod, IReadOnlySet<(MemberVisibility Visibility, bool IsMethod)>? hidden) =>
        hidden is not null && hidden.Contains((ClassMember.Parse(line).Visibility, isMethod));

    /// <summary>
    ///     Removes the trailing empty lines.
    /// </summary>
    /// <param name="lines">The lines.</param>
    private static void TrimEnd(List<string> lines)
    {
        while (lines.Count > 0 && lines[^1].Trim().Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }
    }
}

/// <summary>
///     An element of a class diagram that links connect and the layout places: an entity, a package, or a note.
/// </summary>
/// <param name="id">The id: the qualified name of an entity or a package, the alias of a floating note.</param>
/// <param name="location">The location of the statement that declared it.</param>
internal abstract class ClassNode(string id, PlantUmlLocation location)
{
    /// <summary>
    ///     Gets the id.
    /// </summary>
    public string Id { get; } = id ?? throw new ArgumentNullException(nameof(id));

    /// <summary>
    ///     Gets the location of the statement that declared it.
    /// </summary>
    public PlantUmlLocation Location { get; } = location;

    /// <summary>
    ///     Gets or sets the package that contains the node, or null at the top of the diagram; for a note at an entity or
    ///     on a link, the package it is written in.
    /// </summary>
    public ClassPackage? Package
    {
        get;
        set
        {
            field = value;
            if (value is not null)
            {
                value.HasMembers = true;
            }
        }
    }

    /// <summary>
    ///     Gets the <c>together</c> block that created the node, or null.
    /// </summary>
    public SvekTogether? Together { get; init; }

    /// <summary>
    ///     Gets the name that <c>hide</c> and <c>remove</c> find the node by.
    /// </summary>
    public string KnownName { get; init; } = id;

    /// <summary>
    ///     Gets the tags, without their <c>$</c>.
    /// </summary>
    public List<string> Tags { get; } = [];
}

/// <summary>
///     A class, an interface, an enumeration, ..., an object, or a map, with what its statements gave it.
/// </summary>
/// <param name="id">The qualified name.</param>
/// <param name="display">The name drawn in the header.</param>
/// <param name="kind">The kind.</param>
/// <param name="location">The location of the statement that declared it (or first named it).</param>
internal sealed class ClassEntity(string id, string display, ClassKind kind, PlantUmlLocation location) : ClassNode(id, location)
{
    /// <summary>
    ///     Gets or sets the name drawn in the header.
    /// </summary>
    public string Display { get; set; } = display ?? throw new ArgumentNullException(nameof(display));

    /// <summary>
    ///     Gets or sets the kind.
    /// </summary>
    public ClassKind Kind { get; set; } = kind;

    /// <summary>
    ///     Gets the last part of its name, which <c>hide A methods</c> finds it by, and which the tab of a package shows.
    /// </summary>
    public string Name { get; init; } = id;

    /// <summary>
    ///     Gets the symbol of an element of a description diagram, or null for another kind.
    /// </summary>
    public DescriptionSymbol? Symbol { get; init; }

    /// <summary>
    ///     Gets the side of its container that a port stands on, or null for any other entity.
    /// </summary>
    public BorderSide? Border => Symbol switch
    {
        DescriptionSymbol.Port => BorderSide.In,
        DescriptionSymbol.PortOut => BorderSide.Out,
        _ => null,
    };

    /// <summary>
    ///     Gets or sets the visibility written before its last declaration (<c>-class A</c>).
    /// </summary>
    public MemberVisibility Visibility { get; set; }

    /// <summary>
    ///     Gets or sets the stereotype labels, in order (without the brackets).
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; set; } = [];

    /// <summary>
    ///     Gets or sets the character of the spot written in a stereotype (<c>&lt;&lt; (S,#color) &gt;&gt;</c>), or null
    ///     for the kind's.
    /// </summary>
    public char? SpotCharacter { get; set; }

    /// <summary>
    ///     Gets or sets the color of the spot written in a stereotype, or null for the kind's.
    /// </summary>
    public Rgba32? SpotColor { get; set; }

    /// <summary>
    ///     Gets or sets the generic parameters (<c>&lt;T&gt;</c>), or null.
    /// </summary>
    public string? Generic { get; set; }

    /// <summary>
    ///     Gets the body lines (members and separators) in order.
    /// </summary>
    public List<string> Body { get; } = [];

    /// <summary>
    ///     Gets the entries of a map, in order; one that only a link leaves (<c>key *-> A</c>) has no value.
    /// </summary>
    public List<(string Key, string? Value)> Entries { get; } = [];

    /// <summary>
    ///     Gets or sets the value of a JSON table, or null for another kind.
    /// </summary>
    public JsonValue? Json { get; set; }

    /// <summary>
    ///     Gets or sets the colors and the line style of its last declaration, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; set; }

    /// <summary>
    ///     Gets or sets the side of a <see cref="ClassKind.Lollipop"/> that its line is at.
    /// </summary>
    public LinkDirection LineSide { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the entity is an object, a map, or a JSON box (drawn without a spot).
    /// </summary>
    public bool IsObjectLike => Kind is ClassKind.Object or ClassKind.Map or ClassKind.Json;

    /// <summary>
    ///     Gets a value indicating whether the entity is a shape without a body: a circle, a diamond, or an element of
    ///     another kind of diagram.
    /// </summary>
    public bool IsShape => Kind is ClassKind.Circle or ClassKind.Diamond or ClassKind.Element or ClassKind.State;

    /// <summary>
    ///     Gets or sets the package that a later block with its name made of it, or null.
    /// </summary>
    public ClassPackage? OpenedAs { get; set; }
}

/// <summary>
///     A package, a namespace, or a frame in the shape of an element (<c>node N {</c>): a cluster around its members, or
///     a box when it has none.
/// </summary>
/// <param name="id">The qualified name.</param>
/// <param name="title">The title drawn in the tab.</param>
/// <param name="location">The location of the statement that declared it (or first named it).</param>
internal sealed class ClassPackage(string id, string title, PlantUmlLocation location) : ClassNode(id, location)
{
    /// <summary>
    ///     Gets or sets the title.
    /// </summary>
    public string Title { get; set; } = title ?? throw new ArgumentNullException(nameof(title));

    /// <summary>
    ///     Gets or sets the stereotype labels (a stereotype that names a symbol chooses the outline instead).
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; set; } = [];

    /// <summary>
    ///     Gets or sets the stereotype labels that are drawn: all but those that <c>hide stereotype</c> hides.
    /// </summary>
    public IReadOnlyList<string> ShownStereotypes
    {
        get => field ?? Stereotypes;
        set;
    }

    /// <summary>
    ///     Gets or sets the symbol whose shape it has, or null for a package without one.
    /// </summary>
    public DescriptionSymbol? Symbol { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether it holds something.
    /// </summary>
    public bool HasMembers { get; set; }

    /// <summary>
    ///     Gets or sets the colors and the line style of its last declaration, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; set; }
}

/// <summary>
///     A note: attached to a side of another node, on a link, or floating (and then linked like an entity).
/// </summary>
/// <param name="id">The id: the alias of a floating note, a generated id otherwise.</param>
/// <param name="text">The text.</param>
/// <param name="location">The location of the statement.</param>
internal sealed class ClassNote(string id, string text, PlantUmlLocation location) : ClassNode(id, location)
{
    /// <summary>
    ///     Gets the text.
    /// </summary>
    public string Text { get; } = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>
    ///     Gets or sets the colors that are drawn, or null for the theme's.
    /// </summary>
    public ElementColors? Colors { get; set; }

    /// <summary>
    ///     Gets the stereotypes of a floating note, which are not drawn: <c>hide</c> and <c>remove</c> find it by them.
    /// </summary>
    public IReadOnlyList<string> Stereotypes { get; init; } = [];

    /// <summary>
    ///     Gets or sets the node the note is attached to, or null; the package when a later block made one of the element.
    /// </summary>
    public ClassNode? Target { get => (field as ClassEntity)?.OpenedAs ?? field; set; }

    /// <summary>
    ///     Gets or sets the member of the target that the note points at, or null for a note on the whole target.
    /// </summary>
    public string? Member { get; set; }

    /// <summary>
    ///     Gets or sets the node that has the target and the member as its whole name (<c>std::string</c>), or null. The
    ///     note is on it when the target shows no such member.
    /// </summary>
    public ClassNode? Whole { get => (field as ClassEntity)?.OpenedAs ?? field; set; }

    /// <summary>
    ///     Gets or sets the link the note is on, or null.
    /// </summary>
    public ClassLink? OnLink { get; set; }

    /// <summary>
    ///     Gets or sets the side of the target or of the link label.
    /// </summary>
    public NotePosition Position { get; set; } = NotePosition.Right;

    /// <summary>
    ///     Gets or sets the side of the target in the direction of the diagram where the note was read: beside a member it
    ///     is above or below in <c>left to right direction</c>.
    /// </summary>
    public NotePosition Rank { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the note is floating (neither attached nor on a link).
    /// </summary>
    public bool IsFloating => Target is null && OnLink is null;
}

/// <summary>
///     A relationship between two nodes, with its decorations, style, labels, length, and direction.
/// </summary>
/// <param name="id">The id.</param>
/// <param name="from">The first end (written first).</param>
/// <param name="to">The second end.</param>
/// <param name="location">The location of the statement.</param>
internal sealed class ClassLink(string id, ClassNode from, ClassNode to, PlantUmlLocation location)
{
    /// <summary>Gets the id.</summary>
    public string Id { get; } = id ?? throw new ArgumentNullException(nameof(id));

    /// <summary>Gets the first end; the package when a later block made one of the element.</summary>
    public ClassNode From { get => (field as ClassEntity)?.OpenedAs ?? field; } = from ?? throw new ArgumentNullException(nameof(from));

    /// <summary>Gets the second end; the package when a later block made one of the element.</summary>
    public ClassNode To { get => (field as ClassEntity)?.OpenedAs ?? field; } = to ?? throw new ArgumentNullException(nameof(to));

    /// <summary>Gets the location of the statement.</summary>
    public PlantUmlLocation Location { get; } = location;

    /// <summary>Gets the member of the first end that the link starts at (<c>A::member --> B</c>), or null.</summary>
    public string? FromMember { get; init; }

    /// <summary>Gets the member of the second end that the link ends at, or null.</summary>
    public string? ToMember { get; init; }

    /// <summary>Gets or sets the decoration at the first end.</summary>
    public LinkDecor TailDecor { get; set; }

    /// <summary>Gets or sets the decoration at the second end.</summary>
    public LinkDecor HeadDecor { get; set; }

    /// <summary>Gets or sets the sign in the middle.</summary>
    public LinkMiddle Middle { get; set; }

    /// <summary>Gets or sets the line style.</summary>
    public LinkStyle Style { get; set; }

    /// <summary>Gets or sets the line width, or null for the style's.</summary>
    public double? Thickness { get; set; }

    /// <summary>Gets or sets the line color, or null for the theme's.</summary>
    public Rgba32? Color { get; set; }

    /// <summary>Gets or sets the colors of the lines beside the link, one for each (<c>-[#red;#green]-&gt;</c>).</summary>
    public IReadOnlyList<Rgba32> Colors { get; set; } = [];

    /// <summary>Gets or sets the color of the label, or null for the theme's.</summary>
    public Rgba32? TextColor { get; set; }

    /// <summary>Gets or sets the length of the arrow body; 2 by default.</summary>
    public int Length { get; set; } = 2;

    /// <summary>Gets or sets the direction hint.</summary>
    public LinkDirection Direction { get; set; }

    /// <summary>Gets or sets a value indicating whether the link moves neither of its ends (<c>norank</c>).</summary>
    public bool NoRank { get; set; }

    /// <summary>Gets or sets the middle label, or null.</summary>
    public string? Label { get; set; }

    /// <summary>Gets or sets the direction mark of the label.</summary>
    public LinkLabelArrow LabelArrow { get; set; }

    /// <summary>Gets or sets the label near the first end, or null.</summary>
    public string? TailLabel { get; set; }

    /// <summary>Gets or sets the label near the second end, or null.</summary>
    public string? HeadLabel { get; set; }

    /// <summary>Gets or sets the role near the first end, or null.</summary>
    public string? TailRole { get; set; }

    /// <summary>Gets or sets the role near the second end, or null.</summary>
    public string? HeadRole { get; set; }

    /// <summary>Gets or sets the qualifier at the first end, or null.</summary>
    public string? TailQualifier { get; set; }

    /// <summary>Gets or sets the qualifier at the second end, or null.</summary>
    public string? HeadQualifier { get; set; }

    /// <summary>Gets or sets the weight; 1 by default.</summary>
    public double Weight { get; set; } = 1;

    /// <summary>Gets the labels of the stereotypes, which <c>remove</c> finds the link by.</summary>
    public IReadOnlyList<string> Stereotypes { get; init; } = [];

    /// <summary>Gets a value indicating whether the link touches a note.</summary>
    public bool TouchesNote => From is ClassNote || To is ClassNote;
}

/// <summary>
///     The point in the middle of a link that an association class hangs on (<c>(A, B) .. C</c>).
/// </summary>
/// <param name="id">The id.</param>
/// <param name="location">The location of the statement.</param>
internal sealed class ClassPoint(string id, PlantUmlLocation location) : ClassNode(id, location);

/// <summary>
///     A text between two links (<c>constraint on links : xor</c>).
/// </summary>
/// <param name="first">The first link.</param>
/// <param name="second">The second link.</param>
/// <param name="text">The text.</param>
/// <param name="location">The location of the statement.</param>
internal sealed class ClassConstraint(ClassLink first, ClassLink second, string text, PlantUmlLocation location)
{
    /// <summary>Gets or sets the first link: a later association class may split it.</summary>
    public ClassLink First { get; set; } = first;

    /// <summary>Gets or sets the second link.</summary>
    public ClassLink Second { get; set; } = second;

    /// <summary>Gets the text.</summary>
    public string Text { get; } = text;

    /// <summary>Gets the location of the statement.</summary>
    public PlantUmlLocation Location { get; } = location;
}

/// <summary>
///     A <c>hide</c> or <c>show</c> rule of a class diagram, applied in text order.
/// </summary>
/// <param name="Show">True for <c>show</c>.</param>
/// <param name="Gender">What the rule applies to: null for every entity, a kind keyword (<c>class</c>, <c>interface</c>, ...), a stereotype (<c>&lt;&lt;S&gt;&gt;</c>), or an entity name.</param>
/// <param name="EmptyOnly">Whether the rule applies only to empty compartments (<c>empty</c>).</param>
/// <param name="Portion">What it hides or shows.</param>
internal sealed record ClassHideRule(bool Show, string? Gender, bool EmptyOnly, SvekPortion Portion)
{
    /// <summary>
    ///     Gets the package the statement is written in, or null at the top: it is only about the elements right in it.
    /// </summary>
    public ClassPackage? Package { get; init; }

    /// <summary>
    ///     Gets the element that <see cref="Gender"/> names (the package when a later block made one of it), or null: also
    ///     for the methods, where the name is compared.
    /// </summary>
    public ClassNode? Element { get => (field as ClassEntity)?.OpenedAs ?? field; init; }
}

/// <summary>
///     What is shown of one entity once the <c>hide</c> and <c>show</c> rules are applied.
/// </summary>
/// <param name="Fields">Whether the fields compartment is shown.</param>
/// <param name="Methods">Whether the methods compartment is shown.</param>
/// <param name="Circle">Whether the circled character is shown.</param>
/// <param name="Stereotype">Whether the stereotypes are shown.</param>
internal readonly record struct ClassPortions(bool Fields, bool Methods, bool Circle, bool Stereotype)
{
    /// <summary>
    ///     Gets the portions of an entity when no rule applies: everything shown.
    /// </summary>
    public static ClassPortions All { get; } = new(true, true, true, true);

    /// <summary>
    ///     Gets the stereotype labels that are not shown while others are, or null for none.
    /// </summary>
    public IReadOnlySet<string>? HiddenLabels { get; init; }

    /// <summary>
    ///     Gets the visibilities whose fields (false) or methods (true) are not shown, or null for none.
    /// </summary>
    public IReadOnlySet<(MemberVisibility Visibility, bool IsMethod)>? HiddenMembers { get; init; }
}
