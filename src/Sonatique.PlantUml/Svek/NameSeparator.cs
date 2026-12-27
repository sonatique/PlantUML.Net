// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     What separates the parts of a name in the graph diagrams: with a dot, <c>a.b</c> is <c>b</c> inside <c>a</c>.
/// </summary>
/// <param name="Text">The separator, or null when a name has no parts.</param>
internal sealed record NameSeparator(string? Text)
{
    /// <summary>Gets the separator a class, an object and a state diagram start with.</summary>
    public static NameSeparator Dot { get; } = new(".");

    /// <summary>Gets the separator a description diagram starts with: a dot is a letter of the name there.</summary>
    public static NameSeparator None { get; } = new((string?)null);

    /// <summary>
    ///     Reads <c>set separator X</c> or <c>set namespaceSeparator X</c>.
    /// </summary>
    /// <param name="statement">The statement, whose first word is <c>set</c>.</param>
    /// <returns>The separator.</returns>
    /// <exception cref="PlantUmlException">Thrown when the statement sets something else, or no separator.</exception>
    public static NameSeparator Read(SourceStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var words = statement.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length != 3 || words[1].ToLowerInvariant() is not ("separator" or "namespaceseparator"))
        {
            throw SvekSyntax.Unsupported($"'{DiagramDetector.Shorten(statement.Text)}' is not drawn", statement.Location);
        }

        var text = words[2];
        if (text.ToLowerInvariant() is "none" or "null")
        {
            return None;
        }

        // Two colons, two backslashes, or one character that no name has as a letter
        return text is "::" or @"\\" or ":" || (text.Length == 1 && SvekSyntax.IsSeparatorChar(text[0]))
            ? new NameSeparator(text)
            : throw SvekSyntax.Error($"'{DiagramDetector.Shorten(text)}' cannot separate names", statement.Location, "write for example 'set separator ::' or 'set separator none'");
    }

    /// <summary>
    ///     Splits a name into its parts. As in PlantUML, quotes around the name make no difference.
    /// </summary>
    /// <param name="name">The name, without quotes.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The parts; the first one is empty when the name starts with the separator.</returns>
    /// <exception cref="PlantUmlException">Thrown when another part is empty.</exception>
    public IReadOnlyList<string> Split(string name, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(name);
        var parts = Text is null ? [name] : name.Split(Text);
        return !parts.Skip(1).Contains(string.Empty)
            ? parts
            : throw SvekSyntax.Error(
                $"the name '{DiagramDetector.Shorten(name)}' has an empty part, because '{Text}' separates the parts of a name",
                location,
                "write another name, or 'set separator none' before it",
                nextKindMayDraw: true);
    }
}

/// <summary>
///     The place of a name in a <see cref="NameTree{T}"/>.
/// </summary>
/// <typeparam name="T">What a place holds.</typeparam>
/// <param name="parent">The place around it, or null for the top of the diagram.</param>
/// <param name="name">The name: the last part of the whole one.</param>
/// <param name="id">The id: the whole name.</param>
internal sealed class NamePlace<T>(NamePlace<T>? parent, string name, string id)
    where T : class
{
    /// <summary>Gets the place around it, or null for the top of the diagram.</summary>
    public NamePlace<T>? Parent { get; } = parent;

    /// <summary>Gets the name.</summary>
    public string Name { get; } = name;

    /// <summary>Gets the id, which no other place has.</summary>
    public string Id { get; } = id;

    /// <summary>
    ///     Gets or sets the whole name that <c>hide</c> and <c>remove</c> find. Without a separator it is the name alone.
    /// </summary>
    public string KnownName { get; set; } = name;

    /// <summary>Gets the number of places around it, the top of the diagram included.</summary>
    public int Depth { get; } = parent is null ? 0 : parent.Depth + 1;

    /// <summary>Gets or sets what has the name, or null.</summary>
    public T? Data { get; set; }

    /// <summary>Gets the places in it, by name.</summary>
    public Dictionary<string, NamePlace<T>> Children { get; } = new(StringComparer.Ordinal);
}

/// <summary>
///     The names of a graph diagram, each at its place (PlantUML's <c>Plasma</c> and <c>CucaDiagram.quarkInContext</c>).
///     All graph kinds find their elements here.
/// </summary>
/// <typeparam name="T">What has a name in the diagram.</typeparam>
/// <param name="separator">The separator the diagram starts with.</param>
/// <param name="limits">The limits of the call.</param>
internal sealed class NameTree<T>(NameSeparator separator, PlantUmlLimits limits)
    where T : class
{
    /// <summary>The ids in use.</summary>
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    /// <summary>The first place of each name, and the number of its places.</summary>
    private readonly Dictionary<string, (NamePlace<T> First, int Count)> _byName = new(StringComparer.Ordinal);

    /// <summary>Gets the top of the diagram.</summary>
    public NamePlace<T> Root { get; } = new(null, string.Empty, string.Empty);

    /// <summary>Gets or sets the separator, which a statement may change in the middle of the text.</summary>
    public NameSeparator Separator { get; set; } = separator;

    /// <summary>
    ///     Gets what stands before a name in the whole names of a group.
    /// </summary>
    /// <param name="group">The place of the group.</param>
    /// <returns>The whole name of the group and the separator; empty at the top, and without a separator.</returns>
    public string PrefixIn(NamePlace<T> group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group == Root || Separator.Text is null ? string.Empty : group.KnownName + Separator.Text;
    }

    /// <summary>
    ///     Finds the place of a name, and makes it when it is new.
    /// </summary>
    /// <remarks>
    ///     Without a separator, a name has one place in the whole diagram. With one, a name of several parts starts at
    ///     the top when the top has its first part, else in the current group; a name of one part is in the current
    ///     group, but a use of it finds the only place of that name wherever it is.
    /// </remarks>
    /// <param name="current">The place of the group being read.</param>
    /// <param name="name">The name as written, without quotes.</param>
    /// <param name="reuse">Whether the statement uses the name; false when it declares it in the current group.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The place.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name has an empty part or too many parts.</exception>
    public NamePlace<T> Find(NamePlace<T> current, string name, bool reuse, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(current);
        var parts = Separator.Split(name, location);
        if (parts.Count == 1)
        {
            return Known(current, name, reuse) ?? Child(current, name);
        }

        if (parts.Count - 2 > limits.MaxNestingDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the name '{DiagramDetector.Shorten(name)}' nests more than {limits.MaxNestingDepth} deep"),
                location,
                "write a name of fewer parts, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
        }

        var place = parts[0].Length == 0 || Root.Children.ContainsKey(parts[0]) ? Root : current;
        return parts.Where(p => p.Length > 0).Aggregate(place, (at, part) => Child(at, part));
    }

    /// <summary>
    ///     Gets what a use of a name finds (see <see cref="Find"/>), without making a place for the name.
    /// </summary>
    /// <param name="current">The place of the group being read.</param>
    /// <param name="name">The name as written, without quotes, or null for none.</param>
    /// <returns>What has the name, or null.</returns>
    public T? Get(NamePlace<T> current, string? name)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (name is null)
        {
            return null;
        }

        var parts = Separator.Text is null ? [name] : name.Split(Separator.Text);
        if (parts.Length == 1 && Known(current, name, reuse: true) is { } known)
        {
            return known.Data;
        }

        var fromTop = parts.Length > 1 && parts[0].Length == 0;
        var place = fromTop || (parts.Length > 1 && Root.Children.ContainsKey(parts[0])) ? Root : current;
        foreach (var part in parts.Skip(fromTop ? 1 : 0))
        {
            if (!place.Children.TryGetValue(part, out place!))
            {
                return null;
            }
        }

        return place.Data;
    }

    /// <summary>
    ///     Decides whether a place has exactly this name, which is not split (PlantUML's <c>firstWithName</c>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when one has.</returns>
    public bool IsKnown(string name) => _byName.ContainsKey(name);

    /// <summary>
    ///     Gets the place that a name of one part has elsewhere in the diagram.
    /// </summary>
    /// <param name="current">The place of the group being read.</param>
    /// <param name="name">The name.</param>
    /// <param name="reuse">Whether the statement uses the name; false when it declares it.</param>
    /// <returns>The place, or null when the name is one of the current group.</returns>
    private NamePlace<T>? Known(NamePlace<T> current, string name, bool reuse) =>
        _byName.TryGetValue(name, out var known) && (Separator.Text is null || (reuse && known.Count == 1 && known.First != current)) ? known.First : null;

    /// <summary>
    ///     Gets the place of a name in a group, and makes it when it is new. The name is not split.
    /// </summary>
    /// <param name="parent">The place of the group.</param>
    /// <param name="name">The name.</param>
    /// <param name="shown">The name in the id, when it is another one.</param>
    /// <param name="found">The name that <c>hide</c> and <c>remove</c> find, when it is another one than in the id.</param>
    /// <returns>The place.</returns>
    public NamePlace<T> Child(NamePlace<T> parent, string name, string? shown = null, string? found = null)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(name);
        if (parent.Children.TryGetValue(name, out var place))
        {
            return place;
        }

        // Two places may have the same id when the separator changes: a.b is one name, or b in a. No name has a line feed
        var id = (parent == Root ? string.Empty : parent.Id + (Separator.Text ?? ".")) + (shown ?? name);
        if (!_ids.Add(id))
        {
            id += "\n" + _ids.Count.ToString(CultureInfo.InvariantCulture);
            _ids.Add(id);
        }

        // (mostly the id; one string for both keeps the names of a deep diagram small)
        var whole = PrefixIn(parent) + (found ?? shown ?? name);
        place = new NamePlace<T>(parent, name, id) { KnownName = whole == id ? id : whole };
        parent.Children.Add(name, place);
        _byName[name] = _byName.TryGetValue(name, out var known) ? (known.First, known.Count + 1) : (place, 1);
        return place;
    }
}
