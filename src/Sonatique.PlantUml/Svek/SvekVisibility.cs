// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The statements of a graph diagram that hide or remove elements: <c>hide</c>, <c>show</c>, <c>remove</c> and
///     <c>restore</c> with a name, a tag (<c>$x</c>), a stereotype (<c>&lt;&lt;x&gt;&gt;</c>), or <c>@unlinked</c>, where
///     <c>*</c> stands for any characters (PlantUML's <c>HideOrShow</c>).
/// </summary>
/// <remarks>
///     <para>
///         A hidden element keeps its place, a removed one has none. The last statement that finds an element decides, and
///         what holds for a group holds for all in it. A statement that finds nothing changes nothing, as in PlantUML.
///     </para>
///     <para>
///         A parser fills an instance, and nothing changes it afterwards: a model may be drawn on several threads.
///         <see cref="SvekVisibilityJudge"/> applies the statements to the diagram of one call.
///     </para>
/// </remarks>
internal sealed class SvekVisibility
{
    /// <summary>The signs that mean something else than themselves in the patterns PlantUML makes of a text with <c>*</c>.</summary>
    private const string PatternSigns = @"\[](){}+?^$|";

    /// <summary>The <c>hide</c> and <c>show</c> statements.</summary>
    private readonly List<SvekVisibilityRule> _hides = [];

    /// <summary>The <c>remove</c> and <c>restore</c> statements.</summary>
    private readonly List<SvekVisibilityRule> _removes = [];

    /// <summary>Gets the <c>hide</c> and <c>show</c> statements, in text order.</summary>
    public IReadOnlyList<SvekVisibilityRule> Hides => _hides;

    /// <summary>Gets the <c>remove</c> and <c>restore</c> statements, in text order.</summary>
    public IReadOnlyList<SvekVisibilityRule> Removes => _removes;

    /// <summary>
    ///     Decides whether a statement hides, shows, removes or restores elements: one word, or stereotypes, after
    ///     <c>hide</c> and <c>show</c>, and any text after <c>remove</c> and <c>restore</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    public static bool IsStatement(string text) => TrySplit(text, out _, out _);

    /// <summary>
    ///     Reads a statement that hides, shows, removes or restores elements.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="prefix">
    ///     What stands before the names of the group the statement is in (<see cref="NameTree{T}.PrefixIn"/>). PlantUML puts
    ///     it before a tag and a stereotype too, which then find nothing.
    /// </param>
    /// <returns>True when the statement is one.</returns>
    /// <exception cref="PlantUmlException">Thrown when a text with <c>*</c> has other signs of a pattern.</exception>
    public bool TryRead(SourceStatement statement, string prefix)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(prefix);
        if (!TrySplit(statement.Text, out var word, out var what))
        {
            return false;
        }

        // (PlantUML reads '[*]' as one character that no name is, so it finds nothing)
        if (what == "[*]")
        {
            return true;
        }

        var whole = prefix + what;
        var (test, pattern) = whole switch
        {
            ['$', .. var tag] => (SvekVisibilityTest.Tag, tag),
            ['<', '<', .. var label, '>', '>'] => (SvekVisibilityTest.Stereotype, label.Trim()),
            _ when whole.Equals("@unlinked", StringComparison.OrdinalIgnoreCase) => (SvekVisibilityTest.Unlinked, string.Empty),
            _ => (SvekVisibilityTest.Name, whole),
        };
        if (pattern.Contains('*', StringComparison.Ordinal) && pattern.AsSpan().IndexOfAny(PatternSigns) >= 0)
        {
            // (a tag in a group: PlantUML looks for a name with its dollar sign inside, which no pattern finds)
            return what[0] == '$' && prefix.Length > 0
                ? true
                : throw UnsupportedPattern(statement, word, what);
        }

        (word is "remove" or "restore" ? _removes : _hides).Add(new SvekVisibilityRule(word is "show" or "show-class" or "restore", test, pattern));
        return true;
    }

    /// <summary>
    ///     Applies the statements to a diagram: takes the removed elements out and marks the hidden ones.
    /// </summary>
    /// <param name="diagram">The diagram.</param>
    /// <param name="context">The context of the call.</param>
    /// <returns>The diagram that is laid out.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when the statements need more work than a layout may.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the call is canceled.</exception>
    public SvekDiagram Apply(SvekDiagram diagram, DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        ArgumentNullException.ThrowIfNull(context);
        return _hides.Count + _removes.Count == 0
            ? diagram
            : new SvekVisibilityJudge(this, diagram, new PlantUmlLayoutWorkMeter(context.Limits.MaxLayoutWork, diagram.Location, context.CancellationToken)).Apply();
    }

    /// <summary>
    ///     Makes the error for a text with <c>*</c> and other signs of a pattern. <c>restore --&gt; [*]</c> may be meant as
    ///     a transition, but PlantUML reads it as a text to find.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="word">Its keyword.</param>
    /// <param name="what">The text to find.</param>
    /// <returns>The exception, at the text.</returns>
    private static PlantUmlException UnsupportedPattern(SourceStatement statement, string word, string what)
    {
        var location = statement.Locate(statement.Text.LastIndexOf(what, StringComparison.Ordinal));
        return what.EndsWith("[*]", StringComparison.Ordinal)
            ? new PlantUmlException(
                PlantUmlDiagnosticCodes.StatementUnsupported,
                $"'{word}' starts a statement about elements, so '{DiagramDetector.Shorten(what)}' is no link here",
                location,
                $"give the element another name, for example 'state \"{word}\" as S', and link that")
            : SvekSyntax.Unsupported($"'{DiagramDetector.Shorten(what)}' has other signs of a pattern beside '*', which is not supported", location);
    }

    /// <summary>
    ///     Splits a statement into its keyword and what it hides or removes.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="word">Receives the keyword, in lower case.</param>
    /// <param name="what">Receives the rest.</param>
    /// <returns>True when the statement has the form of one.</returns>
    private static bool TrySplit(string text, out string word, out string what)
    {
        ArgumentNullException.ThrowIfNull(text);
        var end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        word = text[..end].ToLowerInvariant();
        what = text[end..].Trim();
        return what.Length > 0 && word switch
        {
            "remove" or "restore" => true,
            "hide" or "hide-class" or "show" or "show-class" => !what.Any(char.IsWhiteSpace) || (what.StartsWith("<<", StringComparison.Ordinal) && what.EndsWith(">>", StringComparison.Ordinal)),
            _ => false,
        };
    }
}

/// <summary>
///     What a statement of <see cref="SvekVisibility"/> finds elements by.
/// </summary>
internal enum SvekVisibilityTest
{
    /// <summary>The whole name.</summary>
    Name,

    /// <summary>One of the tags.</summary>
    Tag,

    /// <summary>One of the stereotypes.</summary>
    Stereotype,

    /// <summary>That no link that is drawn ends at it (<c>@unlinked</c>).</summary>
    Unlinked,
}

/// <summary>
///     One statement of <see cref="SvekVisibility"/>.
/// </summary>
/// <param name="Shows">True for <c>show</c> and <c>restore</c>.</param>
/// <param name="Test">What it finds elements by.</param>
/// <param name="Pattern">The text to find, where <c>*</c> stands for any characters and then a dot for any one.</param>
internal sealed record SvekVisibilityRule(bool Shows, SvekVisibilityTest Test, string Pattern);

/// <summary>
///     Applies the statements of a <see cref="SvekVisibility"/> to the diagram of one call (PlantUML's
///     <c>CucaDiagram.isHidden</c> and <c>isRemoved</c>, and <c>Entity.isAloneAndUnlinked</c>).
/// </summary>
/// <remarks>
///     PlantUML draws a composite state that no link crosses first, the deepest one before the others, as a picture of its
///     own, which then stands in its parent as a simple state: the links inside it are gone from the diagram. It asks what
///     is removed while it lays a picture out, and what is hidden when it draws at the end. So <c>@unlinked</c> depends on
///     the turn of the picture an element is in, and the frame of such a picture is always drawn. An empty package or
///     container is also drawn as a simple element, so it has links of its own when the question is what is hidden.
/// </remarks>
internal sealed class SvekVisibilityJudge
{
    /// <summary>The turn of the whole diagram: after all the pictures inside it.</summary>
    private const int WholeTurn = int.MaxValue - 1;

    /// <summary>The turn when everything is laid out, and PlantUML asks what is hidden.</summary>
    private const int DrawingTurn = int.MaxValue;

    /// <summary>The statements.</summary>
    private readonly SvekVisibility _rules;

    /// <summary>The diagram.</summary>
    private readonly SvekDiagram _diagram;

    /// <summary>The meter of the work.</summary>
    private readonly PlantUmlLayoutWorkMeter _meter;

    /// <summary>The other end of each link of a node, <c>[hidden]</c> or not; the line of a note at an element is a link too.</summary>
    private readonly Dictionary<SvekNode, List<SvekNode>> _others = new(ReferenceEqualityComparer.Instance);

    /// <summary>The members of each group.</summary>
    private readonly Dictionary<SvekNode, List<SvekNode>> _members = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     What lies directly in each cluster that is no group: the first region of a composite state, or a <c>together</c>
    ///     block.
    /// </summary>
    private readonly Dictionary<SvekNode, List<SvekNode>> _inside = new(ReferenceEqualityComparer.Instance);

    /// <summary>The clusters of the regions of each composite state that is drawn region by region.</summary>
    private readonly Dictionary<SvekNode, List<SvekNode>> _regions = new(ReferenceEqualityComparer.Instance);

    /// <summary>The turn of each composite state and each region that is a picture of its own.</summary>
    private readonly Dictionary<SvekNode, int> _turns = new(ReferenceEqualityComparer.Instance);

    /// <summary>What the statements say of a node itself, in the turn of <see cref="_turn"/>.</summary>
    private readonly Dictionary<(SvekNode Node, bool Removes), bool> _found = [];

    /// <summary>Whether a node is alone, in the turn of <see cref="_turn"/>.</summary>
    private readonly Dictionary<SvekNode, bool> _alone = new(ReferenceEqualityComparer.Instance);

    /// <summary>Whether a node is removed when <c>@unlinked</c> does not count.</summary>
    private readonly Dictionary<SvekNode, bool> _named = new(ReferenceEqualityComparer.Instance);

    /// <summary>Whether a node is removed.</summary>
    private readonly Dictionary<SvekNode, bool> _removed = new(ReferenceEqualityComparer.Instance);

    /// <summary>The turn that the answers kept are of.</summary>
    private int _turn = WholeTurn;

    /// <summary>
    ///     Initializes a judge.
    /// </summary>
    /// <param name="rules">The statements.</param>
    /// <param name="diagram">The diagram.</param>
    /// <param name="meter">The meter of the work.</param>
    public SvekVisibilityJudge(SvekVisibility rules, SvekDiagram diagram, PlantUmlLayoutWorkMeter meter)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(diagram);
        ArgumentNullException.ThrowIfNull(meter);
        (_rules, _diagram, _meter) = (rules, diagram, meter);
        foreach (var node in Nodes.Where(n => n.Handle is not null && GroupOf(n) is not null))
        {
            Add(_members, GroupOf(node)!, node);
        }

        foreach (var node in Nodes.Where(n => n.Parent is { Handle: null }))
        {
            Add(_inside, node.Parent!, node);
        }

        foreach (var region in diagram.Clusters.Where(IsStacked))
        {
            Add(_regions, region.Parent!, region);
        }

        // (a composite state with a point on its border is no picture of its own either)
        var crossed = new HashSet<SvekNode>(diagram.Entities.Where(e => e.Border is not null).Select(e => e.Parent!), ReferenceEqualityComparer.Instance);
        var links = diagram.Links.Select(l => (l.From, l.To))
            .Concat(diagram.Notes.Where(n => n.Target is not null && !n.IsOnMember).Select(n => (From: (SvekNode)n, To: n.Target!)));
        foreach (var (from, to) in links)
        {
            Add(_others, from, to);
            if (from != to)
            {
                Add(_others, to, from);
            }

            var around = new HashSet<SvekNode>(Groups(from), ReferenceEqualityComparer.Instance);
            around.SymmetricExceptWith(Groups(to));
            crossed.UnionWith(around);
        }

        // The deepest pictures first, each level in the order of the text. A region is always one, a frame never
        var levels = new List<List<SvekCluster>> { diagram.Clusters.Where(c => c.Handle is not null && GroupOf(c) is null).ToList() };
        while (levels[^1].Count > 0)
        {
            levels.Add(levels[^1].SelectMany(g => _members.GetValueOrDefault(g, [])).OfType<SvekCluster>().ToList());
        }

        foreach (var picture in Enumerable.Reverse(levels).SelectMany(l => l).Where(g => g.IsRegion || (g.IsState && _members.ContainsKey(g) && !crossed.Contains(g))))
        {
            _turns.Add(picture, _turns.Count);
        }

        // One picture after the other, because the answers of one turn are kept together
        foreach (var node in Nodes.OrderBy(n => TurnOf(PictureOf(n))))
        {
            _meter.Charge(1);
            IsRemoved(node);
        }
    }

    /// <summary>Gets all nodes of the diagram.</summary>
    private IEnumerable<SvekNode> Nodes => _diagram.Clusters.Concat<SvekNode>(_diagram.Entities).Concat(_diagram.Notes.Where(n => n.Link is null));

    /// <summary>
    ///     Decides whether a node is hidden, by itself or with a group around it.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it is.</returns>
    public bool IsHidden(SvekNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Groups(node).Prepend(node).Any(n => Finds(n, removes: false, DrawingTurn));
    }

    /// <summary>
    ///     Decides whether a node is removed, by itself or with a group around it.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it is.</returns>
    public bool IsRemoved(SvekNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (_removed.TryGetValue(node, out var known))
        {
            return known;
        }

        // A region that its composite state draws stays as long as that does: only what is in it goes
        var picture = PictureOf(node);
        var removed = IsStacked(node)
            ? IsRemoved(node.Parent!)
            : Groups(node).Prepend(node).Any(n => Finds(n, removes: true, TurnOf(picture))) || (picture is not null && IsRemoved(picture));
        _removed.Add(node, removed);
        return removed;
    }

    /// <summary>
    ///     Applies the statements.
    /// </summary>
    /// <returns>The diagram without the removed elements, with the hidden ones marked.</returns>
    public SvekDiagram Apply()
    {
        var links = _diagram.Links.Where(l => !IsRemoved(l.From) && !IsRemoved(l.To) && !IsRemovedByStereotype(l)).ToList();
        var linked = new HashSet<SvekNode>(links.SelectMany(l => new[] { l.From, l.To }), ReferenceEqualityComparer.Instance);

        // (a line of a note keeps a group too)
        linked.UnionWith(_diagram.Notes.Where(n => n.Target is not null && !n.IsOnMember && !IsRemoved(n)).Select(n => n.Target!));

        // Children first: a group is empty when all in it is gone
        var gone = new HashSet<SvekNode>(Nodes.Where(IsRemoved), ReferenceEqualityComparer.Instance);
        var emptied = new HashSet<SvekNode>(ReferenceEqualityComparer.Instance);
        foreach (var cluster in _diagram.Clusters.Reverse().Where(c => !gone.Contains(c)))
        {
            var members = MembersOf(cluster);
            if (members.Count == 0 || !members.TrueForAll(m => gone.Contains(m) || (IsStacked(m) && emptied.Contains(m))))
            {
                continue;
            }

            // PlantUML draws nothing of a composite state that links crossed when nothing of it is left, nor of a frame that
            // had only such states. A 'together' block draws nothing anyway
            var isTogether = cluster is { Handle: null, IsRegion: false };
            var draws = !cluster.IsState && members.TrueForAll(IsRemoved);
            if (isTogether || !(draws || IsStacked(cluster) || _turns.ContainsKey(cluster) || linked.Contains(cluster)))
            {
                gone.Add(cluster);
            }
            else
            {
                emptied.Add(cluster);
                if (draws || cluster.IsState)
                {
                    cluster.Image = cluster.EmptiedImage?.Invoke() ?? cluster.Image;
                }

                cluster.TakesPointers |= draws;
            }
        }

        foreach (var node in Nodes.Where(n => !gone.Contains(n)))
        {
            node.IsHidden = !_turns.ContainsKey(node) && IsHidden(node);
        }

        foreach (var link in links)
        {
            link.IsHidden = IsHidden(link.From) || IsHidden(link.To);
        }

        foreach (var note in _diagram.Notes)
        {
            // (a note that had several links does not point at the end of the one that is left)
            note.KeepsLinks = _others.GetValueOrDefault(note, []).Count > 1;

            // A note goes with its link. One whose element is gone stands alone in the group it is written in
            note.IsHidden = note.Link?.IsHidden ?? note.IsHidden;
            if (note.Target is { } target && gone.Contains(target))
            {
                (note.Target, note.Row) = (null, null);
            }
        }

        var kept = new HashSet<SvekLink>(links, ReferenceEqualityComparer.Instance);
        return new SvekDiagram
        {
            Entities = _diagram.Entities.Where(e => !gone.Contains(e)).ToList(),
            Clusters = _diagram.Clusters.Where(c => !gone.Contains(c)).ToList(),
            Notes = _diagram.Notes.Where(n => n.Link is { } link ? kept.Contains(link) : !gone.Contains(n)).ToList(),
            Links = links,
            Constraints = _diagram.Constraints.Where(c => kept.Contains(c.First) && kept.Contains(c.Second)).ToList(),
            RankDir = _diagram.RankDir,
            NodeSep = _diagram.NodeSep,
            RankSep = _diagram.RankSep,
            LineType = _diagram.LineType,
            SquaresUnlinked = _diagram.SquaresUnlinked,
            Theme = _diagram.Theme,
            Location = _diagram.Location,
        };
    }

    /// <summary>
    ///     Adds a node to the list of another one.
    /// </summary>
    /// <param name="lists">The lists.</param>
    /// <param name="key">The node whose list it is.</param>
    /// <param name="node">The node to add.</param>
    private static void Add(Dictionary<SvekNode, List<SvekNode>> lists, SvekNode key, SvekNode node)
    {
        if (!lists.TryGetValue(key, out var list))
        {
            lists.Add(key, list = []);
        }

        list.Add(node);
    }

    /// <summary>
    ///     Decides whether a node is a region of a composite state that is drawn region by region. A frame and a composite
    ///     state that links cross are one box, in which a region is a node like others.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it is.</returns>
    private static bool IsStacked(SvekNode node) => node.Parent is { Concurrency: not ClusterConcurrency.None };

    /// <summary>
    ///     Gets the groups around a node, the nearest first. The first region of a composite state is no group in PlantUML,
    ///     and neither is a <c>together</c> block.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The groups.</returns>
    private static IEnumerable<SvekCluster> Groups(SvekNode node)
    {
        for (var cluster = node.Parent; cluster is not null; cluster = cluster.Parent)
        {
            if (cluster.Handle is not null)
            {
                yield return cluster;
            }
        }
    }

    /// <summary>
    ///     Gets the group a node is in.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The group, or null at the top.</returns>
    private static SvekCluster? GroupOf(SvekNode node) => Groups(node).FirstOrDefault();

    /// <summary>
    ///     Gets the members of a cluster whose loss leaves it empty: the regions of a composite state that has some.
    /// </summary>
    /// <param name="cluster">The cluster.</param>
    /// <returns>The members.</returns>
    private List<SvekNode> MembersOf(SvekCluster cluster) => cluster switch
    {
        { Concurrency: not ClusterConcurrency.None } => _regions.GetValueOrDefault(cluster, []),
        { Handle: null } => _inside.GetValueOrDefault(cluster, []),
        _ => _members.GetValueOrDefault(cluster, []),
    };

    /// <summary>
    ///     Gets the picture a node is in.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The nearest group that is a picture of its own, or null for the whole diagram.</returns>
    private SvekCluster? PictureOf(SvekNode node) => Groups(node).FirstOrDefault(_turns.ContainsKey);

    /// <summary>
    ///     Gets the turn of a picture.
    /// </summary>
    /// <param name="picture">The picture, or null for the whole diagram.</param>
    /// <returns>The turn.</returns>
    private int TurnOf(SvekCluster? picture) => picture is null ? WholeTurn : _turns[picture];

    /// <summary>
    ///     Gets the other ends of the links that a node has in a turn.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="turn">The turn.</param>
    /// <returns>The ends; none in a picture that was drawn before.</returns>
    private List<SvekNode> OthersOf(SvekNode node, int turn) =>
        PictureOf(node) is { } picture && _turns[picture] < turn ? [] : _others.GetValueOrDefault(node, []);

    /// <summary>
    ///     Decides whether the statements find a node itself, and the last one that does hides or removes it.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="removes">Whether to ask <c>remove</c> and <c>restore</c> instead of <c>hide</c> and <c>show</c>.</param>
    /// <param name="turn">The turn.</param>
    /// <returns>True when it does.</returns>
    private bool Finds(SvekNode node, bool removes, int turn)
    {
        if (_turn != turn)
        {
            _found.Clear();
            _alone.Clear();
            _turn = turn;
        }

        // A note with one link has no fate of its own, but one on a member has
        if (node is SvekNote { IsOnMember: false } && OthersOf(node, turn) is [not SvekNote { IsOnMember: false } and var other])
        {
            node = other;
        }

        if (!_found.TryGetValue((node, removes), out var found))
        {
            var last = (removes ? _rules.Removes : _rules.Hides).LastOrDefault(r => Matches(r, node, turn));
            found = last is { Shows: false };
            _found.Add((node, removes), found);
        }

        return found;
    }

    /// <summary>
    ///     Decides whether a statement finds a node.
    /// </summary>
    /// <param name="rule">The statement.</param>
    /// <param name="node">The node.</param>
    /// <param name="turn">The turn.</param>
    /// <returns>True when it does.</returns>
    private bool Matches(SvekVisibilityRule rule, SvekNode node, int turn)
    {
        _meter.Charge(1);
        return node.Handle is { } handle && rule.Test switch
        {
            SvekVisibilityTest.Tag => handle.Tags.Any(t => Matches(t, rule.Pattern)),
            SvekVisibilityTest.Stereotype => handle.Stereotypes.Any(s => Matches(s.Trim(), rule.Pattern)),
            SvekVisibilityTest.Unlinked => IsAlone(node, turn),
            _ => Matches(handle.Name, rule.Pattern),
        };
    }

    /// <summary>
    ///     Decides whether a text is the one a statement names.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="pattern">The pattern.</param>
    /// <returns>True when it is.</returns>
    private bool Matches(string text, string pattern)
    {
        if (!pattern.Contains('*', StringComparison.Ordinal))
        {
            return text == pattern;
        }

        // Each star takes as little as it can; when the rest does not fit, the last one takes one more
        var (i, j, star, taken) = (0, 0, -1, 0);
        while (i < text.Length)
        {
            _meter.Charge(1);
            if (j < pattern.Length && pattern[j] == '*')
            {
                (star, taken) = (j++, i);
            }
            else if (j < pattern.Length && (pattern[j] == '.' || pattern[j] == text[i]))
            {
                (i, j) = (i + 1, j + 1);
            }
            else if (star >= 0)
            {
                (i, j) = (++taken, star + 1);
            }
            else
            {
                return false;
            }
        }

        return pattern.AsSpan(j).TrimStart('*').IsEmpty;
    }

    /// <summary>
    ///     Decides whether no link ends at a node, or at any element of a group, but those to removed elements.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="turn">The turn.</param>
    /// <returns>True when it is alone.</returns>
    private bool IsAlone(SvekNode node, int turn)
    {
        if (_alone.TryGetValue(node, out var alone))
        {
            return alone;
        }

        var isGroup = !IsSimple(node, turn);
        var near = isGroup ? _members.GetValueOrDefault(node, []) : OthersOf(node, turn);
        _meter.Charge(near.Count);
        alone = near.TrueForAll(isGroup ? m => IsAlone(m, turn) : IsRemovedByName);
        _alone.Add(node, alone);
        return alone;
    }

    /// <summary>
    ///     Decides whether PlantUML takes a node for a simple element in a turn. Of the groups those are a picture that was
    ///     drawn before, a composite state without states, and, when everything is laid out, an empty package, container or
    ///     frame.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="turn">The turn.</param>
    /// <returns>True when it does.</returns>
    private bool IsSimple(SvekNode node, int turn) => node switch
    {
        SvekCluster { IsState: true } => !_members.ContainsKey(node) || (_turns.TryGetValue(node, out var own) && own < turn),
        SvekCluster or SvekEntity { IsEmptyGroup: true } => turn == DrawingTurn && !IsRemoved(node) && _members.GetValueOrDefault(node, []).TrueForAll(IsRemoved),
        _ => true,
    };

    /// <summary>
    ///     Decides whether a node itself is removed when <c>@unlinked</c> does not count.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it is.</returns>
    private bool IsRemovedByName(SvekNode node)
    {
        if (!_named.TryGetValue(node, out var named))
        {
            named = _rules.Removes.LastOrDefault(r => r.Test != SvekVisibilityTest.Unlinked && Matches(r, node, WholeTurn)) is { Shows: false };
            _named.Add(node, named);
        }

        return named;
    }

    /// <summary>
    ///     Decides whether a link is removed by its stereotype.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>True when it is.</returns>
    private bool IsRemovedByStereotype(SvekLink link)
    {
        if (link.Stereotypes.Count == 0)
        {
            return false;
        }

        _meter.Charge(_rules.Removes.Count);
        return _rules.Removes.LastOrDefault(r => r.Test == SvekVisibilityTest.Stereotype && link.Stereotypes.Any(s => Matches(s, r.Pattern))) is { Shows: false };
    }
}
