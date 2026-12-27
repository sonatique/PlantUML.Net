// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Dagre;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The squares of <see cref="SvekLayout"/>: without a link nothing says where an element goes, so PlantUML puts the
///     unlinked elements of one container in a square, row by row (<c>CucaDiagram.applySingleStrategy</c>).
/// </summary>
internal sealed partial class SvekLayout
{
    /// <summary>The fewest elements, or packages, that stand in a square; fewer stay in one row.</summary>
    private const int LeastInSquare = 3;

    /// <summary>The nodes with a link or an attached note.</summary>
    private readonly HashSet<SvekNode> _linked = new(ReferenceEqualityComparer.Instance);

    /// <summary>The place of every element and floating note that nothing is linked to, in the order of the text.</summary>
    private readonly Dictionary<SvekNode, int> _places = new(ReferenceEqualityComparer.Instance);

    /// <summary>The elements and floating notes that nothing is linked to, by the container they are written in.</summary>
    private ILookup<SvekCluster?, SvekNode> _unlinked = Enumerable.Empty<SvekNode>().ToLookup(n => n.Parent);

    /// <summary>
    ///     Finds the elements that no link and no note is on. Those on the border of a container have their places there.
    /// </summary>
    private void FindUnlinked()
    {
        if (!_diagram.SquaresUnlinked)
        {
            return;
        }

        _linked.UnionWith(_diagram.Links.SelectMany(l => new[] { l.From, l.To }).Concat(_diagram.Notes.Select(n => n.Target).OfType<SvekNode>()));
        _unlinked = _diagram.Entities.Where(e => !e.IsEmptyGroup && e.Border is null).Concat<SvekNode>(_diagram.Notes.Where(n => n.Target is null && n.Link is null))
            .Where(n => !_linked.Contains(n))
            .ToLookup(ContainerOf);
        foreach (var node in _unlinked.SelectMany(group => group))
        {
            _places[node] = _places.Count;
        }
    }

    /// <summary>
    ///     Gets the container that a node is written in, past the <c>together</c> blocks.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The container, or null for the top of the diagram.</returns>
    private static SvekCluster? ContainerOf(SvekNode node) => Ancestors(node).FirstOrDefault(c => !c.IsTogether);

    /// <summary>
    ///     Puts the unlinked elements of each container in a square, and the packages that have such squares in one of
    ///     their own.
    /// </summary>
    /// <param name="work">The scope's work, with its edges.</param>
    private void PutInSquares(ScopeWork work)
    {
        static bool IsFrame(Unit unit) => unit.Node is SvekCluster { IsTogether: false };
        bool IsFree(Unit unit) => unit.Node switch
        {
            // (a together block with frames or with linked elements in them is none of its elements)
            SvekCluster { IsTogether: true } block => unit.Inner!.Entities is { Count: > 0 } inside
                && inside.TrueForAll(e => _places.ContainsKey(e.Entity) && ReferenceEquals(ContainerOf(e.Entity), ContainerOf(block))),
            SvekCluster frame => !_linked.Contains(frame) && _unlinked[frame].Count() >= LeastInSquare,
            _ => _places.ContainsKey(unit.Node),
        };
        foreach (var group in work.Units.Where(IsFree).GroupBy(u => (u.Parent, Container: ContainerOf(u.Node), IsFrame: IsFrame(u))))
        {
            _meter.Charge(group.Count());
            var count = group.Key.IsFrame ? group.Count() : _unlinked[group.Key.Container].Count();
            if (count < LeastInSquare)
            {
                continue;
            }

            // The rows; a together block takes the room of its elements
            var breadth = (int)Math.Ceiling(Math.Sqrt(count));
            var lines = new List<List<Unit>>();
            var filled = breadth;
            foreach (var unit in group.OrderBy(u => IsFrame(u) ? 0 : u.Inner is { } b ? b.Entities.Min(e => _places[e.Entity]) : _places[u.Node]))
            {
                var size = !IsFrame(unit) && unit.Inner is { } block ? block.Entities.Count : 1;
                if (lines.Count == 0 || filled + size > breadth)
                {
                    lines.Add([]);
                    filled = 0;
                }

                lines[^1].Add(unit);
                filled += size;
            }

            PlaceLines(work, lines, group.Key.IsFrame);
        }
    }

    /// <summary>
    ///     Places the rows of a square in the graph of its scope, all starting at one line. PlantUML's rows are ranks: so
    ///     are they here beside linked elements. The rows are one node when nothing is linked, or when a node as high as
    ///     all of them would tear them apart.
    /// </summary>
    /// <param name="work">The scope's work; the rows are added to it.</param>
    /// <param name="lines">The units, row by row.</param>
    /// <param name="atTop">Whether the units of a row start at one height, as frames do; else their middles do.</param>
    private void PlaceLines(ScopeWork work, List<List<Unit>> lines, bool atTop)
    {
        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        double Along(Unit unit) => leftToRight ? unit.Height : unit.Width;
        double Across(Unit unit) => leftToRight ? unit.Width : unit.Height;
        var length = lines.Max(line => line.Sum(Along) + ((line.Count - 1) * NodeSep));
        var gap = atTop ? NodeSep : RankSep;
        var isOneNode = work.Edges.Count == 0 || lines.Sum(line => line.Max(Across) + gap) - gap <= work.Units.Max(Across);
        Row? row = null;
        var top = 0.0;
        foreach (var line in lines)
        {
            if (row is null || !isOneNode)
            {
                var next = new Row("r" + work.Rows.Count.ToString(CultureInfo.InvariantCulture), line[0].Parent);
                if (row is not null)
                {
                    work.SquareEdges.Add((row.Id, next.Id));
                }

                work.Rows.Add(next);
                (row, top) = (next, 0);
            }

            var height = line.Max(Across);
            var offset = 0.0;
            foreach (var unit in line)
            {
                var inset = atTop ? 0 : (height - Across(unit)) / 2;
                (unit.RowX, unit.RowY) = leftToRight ? (top + inset, offset) : (offset, top + inset);
                (unit.Row, unit.RowIndex) = (row, row.Members.Count);
                row.Members.Add(unit);
                offset += Along(unit) + NodeSep;
            }

            (row.Width, row.Height) = leftToRight ? (top + height, length) : (length, top + height);
            top += height + gap;
        }
    }

    /// <summary>
    ///     Adds the edges that put the rows of the squares below each other.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private static void AddSquareEdges(ScopeWork work)
    {
        foreach (var (above, below) in work.SquareEdges)
        {
            work.Graph.SetEdge(above, below, new DagreEdge { MinLen = 1, Weight = 1, LabelPos = "c" }, "q");
        }
    }
}
