// Portions derived from dagre-d3-es (MIT); see NOTICES.md
using System.Runtime.CompilerServices;
using Sonatique.PlantUml.Graphlib;
using LayerGraph = Sonatique.PlantUml.Graphlib.Graph<
    Sonatique.PlantUml.Dagre.DagreOrdering.LayerGraphLabel,
    Sonatique.PlantUml.Dagre.DagreOrdering.LayerNode,
    Sonatique.PlantUml.Dagre.DagreOrdering.LayerEdge>;

namespace Sonatique.PlantUml.Dagre;

/// <summary>
///     The sort of one layer (<c>order/sort-subgraph.js</c>, <c>barycenter.js</c>, <c>resolve-conflicts.js</c> and
///     <c>sort.js</c>).
/// </summary>
internal static partial class DagreOrdering
{
    /// <summary>
    ///     Sorts the members of a cluster (or of the layer root) by barycenter, with each sub-cluster sorted first and
    ///     kept contiguous, and the cluster's border nodes at the ends (dagre's <c>sortSubgraph</c>).
    /// </summary>
    /// <param name="g">The layer graph.</param>
    /// <param name="v">The cluster, or the layer root.</param>
    /// <param name="cg">The constraint graph between sibling clusters.</param>
    /// <param name="biasRight">Whether ties go to the right.</param>
    /// <returns>The sorted nodes and their barycenter.</returns>
    public static SortResult SortSubgraph(LayerGraph g, string v, Graph<object, object, object> cg, bool biasRight)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        var movable = g.Children(v) ?? [];
        var node = g.Node(v);
        var bl = node?.BorderLeft;
        var br = node?.BorderRight;
        var subgraphs = new Dictionary<string, SortResult>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(bl))
        {
            movable = Array.FindAll(movable, w => w != bl && w != br);
        }

        // Sort the sub-clusters first and fold their barycenters in
        var barycenters = Barycenters(g, movable);
        foreach (var entry in barycenters.Where(entry => g.Children(entry.V)!.Length > 0))
        {
            var subgraphResult = SortSubgraph(g, entry.V, cg, biasRight);
            subgraphs[entry.V] = subgraphResult;
            if (subgraphResult.Barycenter is not null)
            {
                MergeBarycenters(entry, subgraphResult);
            }
        }

        var entries = ResolveConflicts(barycenters, cg);
        ExpandSubgraphs(entries, subgraphs);
        var result = Sort(entries, biasRight);

        // The borders go at the ends, and pull the barycenter toward the borders of the fixed rank
        if (!string.IsNullOrEmpty(bl))
        {
            result.Vs = [bl, .. result.Vs, br!];
            var blPreds = g.Predecessors(bl)!;
            if (blPreds.Length > 0)
            {
                var blPred = g.Node(blPreds[0])!.Node!;
                var brPred = g.Node(g.Predecessors(br!)![0])!.Node!;
                if (result.Barycenter is null)
                {
                    result.Barycenter = 0;
                    result.Weight = 0;
                }

                result.Barycenter = ((result.Barycenter.Value * Lodash.Num(result.Weight)) + blPred.Order + brPred.Order) /
                                    (Lodash.Num(result.Weight) + 2);
                result.Weight = Lodash.Num(result.Weight) + 2;
            }
        }

        return result;
    }

    /// <summary>
    ///     Computes the weighted average order of the predecessors of each node (dagre's <c>barycenter</c>).
    /// </summary>
    /// <param name="g">The layer graph.</param>
    /// <param name="movable">The nodes.</param>
    /// <returns>An entry per node, without a barycenter for a node with no in-edges.</returns>
    public static List<BarycenterEntry> Barycenters(LayerGraph g, IEnumerable<string> movable)
    {
        var result = new List<BarycenterEntry>();
        foreach (var v in movable)
        {
            var inV = g.InEdges(v)!;
            if (inV.Length == 0)
            {
                result.Add(new BarycenterEntry(v));
                continue;
            }

            var sum = 0.0;
            var weight = 0.0;
            foreach (var e in inV)
            {
                var edge = g.Edge(e)!;
                var nodeU = g.Node(e.V)!.Node!;
                sum += edge.Weight * nodeU.Order;
                weight += edge.Weight;
            }

            result.Add(new BarycenterEntry(v) { Barycenter = sum / weight, Weight = weight });
        }

        return result;
    }

    /// <summary>
    ///     Merges entries whose barycenters violate a constraint, so that the constraint holds after sorting (dagre's
    ///     <c>resolveConflicts</c>, from Forster's "A Fast and Simple Heuristic for Constrained Two-Level Crossing
    ///     Reduction").
    /// </summary>
    /// <remarks>
    ///     dagre leaves some constraints unmet: those between groups that a merge has changed since they were compared, and
    ///     those between two clusters whose common neighbor has no part in this rank. Sibling clusters then change sides
    ///     from one rank to the next, their constraints form a circle, and the next rank with all of them loses them.
    ///     Here every constraint holds, so no circle can form.
    /// </remarks>
    /// <param name="entries">The barycenter entries in order.</param>
    /// <param name="cg">The constraint graph, without a circle.</param>
    /// <returns>The resolved entries, each with its nodes, first index and barycenter.</returns>
    public static List<ConflictEntry> ResolveConflicts(List<BarycenterEntry> entries, Graph<object, object, object> cg)
    {
        // The entries by node, in JavaScript key order
        var mappedEntries = new ObjectKeyMap<ConflictEntry>();
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var tmp = new ConflictEntry([entry.V], i);
            if (entry.Barycenter is not null)
            {
                tmp.Barycenter = entry.Barycenter;
                tmp.Weight = entry.Weight;
            }

            mappedEntries[entry.V] = tmp;
        }

        foreach (var e in cg.Edges())
        {
            if (!mappedEntries.TryGetValue(e.V, out var entryV))
            {
                continue;
            }

            foreach (var entryW in EntriesFrom(e.W, mappedEntries, cg))
            {
                entryW.Indegree++;
                entryV.Out.Add(entryW);
            }
        }

        var sourceSet = Array.FindAll(mappedEntries.Values(), entry => entry.Indegree == 0).ToList();
        return DoResolveConflicts(sourceSet);
    }

    /// <summary>
    ///     Sorts entries by barycenter, placing the entries without one at their original index (dagre's <c>sort</c>).
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <param name="biasRight">Whether ties go to the right.</param>
    /// <returns>The nodes in order, with the overall barycenter when any entry has weight.</returns>
    public static SortResult Sort(List<ConflictEntry> entries, bool biasRight)
    {
        var sortable = entries.FindAll(entry => entry.Barycenter is not null);
        var unsortable = Lodash.SortBy(entries.FindAll(entry => entry.Barycenter is null), entry => -entry.I);
        var vs = new List<string>();
        var sum = 0.0;
        var weight = 0.0;

        Lodash.Sort(sortable, (entryV, entryW) =>
        {
            if (entryV.Barycenter < entryW.Barycenter)
            {
                return -1;
            }

            if (entryV.Barycenter > entryW.Barycenter)
            {
                return 1;
            }

            return !biasRight ? entryV.I - entryW.I : entryW.I - entryV.I;
        });

        // Interleave the unsortable entries at their indexes
        var vsIndex = ConsumeUnsortable(vs, unsortable, 0);
        foreach (var entry in sortable)
        {
            vsIndex += entry.Vs.Count;
            vs.AddRange(entry.Vs);
            sum += entry.Barycenter!.Value * Lodash.Num(entry.Weight);
            weight += Lodash.Num(entry.Weight);
            vsIndex = ConsumeUnsortable(vs, unsortable, vsIndex);
        }

        var result = new SortResult(vs);
        if (DagreLayout.Truthy(weight))
        {
            result.Barycenter = sum / weight;
            result.Weight = weight;
        }

        return result;
    }

    /// <summary>
    ///     Finds the entries that a constraint on a cluster is about: the entry of the cluster, or those that come after
    ///     it when the cluster has no part in this rank.
    /// </summary>
    /// <param name="w">The cluster at the head of the constraint.</param>
    /// <param name="mappedEntries">The entries by node.</param>
    /// <param name="cg">The constraint graph.</param>
    /// <returns>The entries.</returns>
    private static IEnumerable<ConflictEntry> EntriesFrom(string w, ObjectKeyMap<ConflictEntry> mappedEntries, Graph<object, object, object> cg)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>([w]);
        while (pending.TryPop(out var v))
        {
            if (mappedEntries.TryGetValue(v, out var entry))
            {
                yield return entry;
                continue;
            }

            foreach (var next in cg.Successors(v)!.Where(seen.Add))
            {
                pending.Push(next);
            }
        }
    }

    /// <summary>
    ///     Takes the entries off a constraint-ordered source set, merging each into the next when their barycenters are
    ///     out of order.
    /// </summary>
    /// <param name="sourceSet">The entries without unresolved predecessors.</param>
    /// <returns>The entries that were not merged away.</returns>
    private static List<ConflictEntry> DoResolveConflicts(List<ConflictEntry> sourceSet)
    {
        var entries = new List<ConflictEntry>();
        while (sourceSet.Count > 0)
        {
            var entry = sourceSet[^1];
            sourceSet.RemoveAt(sourceSet.Count - 1);
            entries.Add(entry);

            // Merge the predecessors whose barycenter is not less
            entry.In.Reverse();
            while (NextConflict(entry) is { } uEntry)
            {
                MergeEntries(entry, uEntry);
            }

            // Release the successors
            foreach (var wEntry in entry.Out)
            {
                wEntry.In.Add(entry);
                if (--wEntry.Indegree == 0)
                {
                    sourceSet.Add(wEntry);
                }
            }
        }

        return entries.FindAll(entry => entry.MergedInto is null);
    }

    /// <summary>
    ///     Finds the next predecessor to merge into an entry: of those whose barycenter is not less, the greatest one.
    /// </summary>
    /// <remarks>
    ///     From the greatest down, no merge lifts the entry above a predecessor merged before. In another order it can
    ///     pass the successors of that one, which must stay after it.
    /// </remarks>
    /// <param name="entry">The entry; its predecessors become the groups they are merged into.</param>
    /// <returns>The predecessor, or null when every constraint on the entry holds.</returns>
    private static ConflictEntry? NextConflict(ConflictEntry entry)
    {
        if (entry.In.Count == 0)
        {
            return null;
        }

        entry.In = entry.In.Select(Group).Where(u => u != entry).Distinct().ToList();
        return entry.In
            .Where(u => u.Barycenter is null || entry.Barycenter is null || u.Barycenter >= entry.Barycenter)
            .MaxBy(u => u.Barycenter ?? double.PositiveInfinity);
    }

    /// <summary>
    ///     Gets the entry that an entry is merged into, at the end of a chain of merges.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The entry that remains, or the entry itself.</returns>
    private static ConflictEntry Group(ConflictEntry entry)
    {
        while (entry.MergedInto is { } target)
        {
            entry = target;
        }

        return entry;
    }

    /// <summary>
    ///     Merges one entry into another: the nodes of the source go first, the barycenter is the weighted average, and
    ///     the constraints of the source are now on the target.
    /// </summary>
    /// <param name="target">The entry that remains.</param>
    /// <param name="source">The entry merged away.</param>
    private static void MergeEntries(ConflictEntry target, ConflictEntry source)
    {
        var sum = 0.0;
        var weight = 0.0;
        if (DagreLayout.Truthy(target.Weight))
        {
            sum += Lodash.Num(target.Barycenter) * target.Weight!.Value;
            weight += target.Weight.Value;
        }

        if (DagreLayout.Truthy(source.Weight))
        {
            sum += Lodash.Num(source.Barycenter) * source.Weight!.Value;
            weight += source.Weight.Value;
        }

        // Rounding must not put the average outside of the two, where it can pass an entry that comes after one of them
        var (a, b) = (Lodash.Num(target.Barycenter), Lodash.Num(source.Barycenter));
        target.Vs = [.. source.Vs, .. target.Vs];
        target.Barycenter = Math.Clamp(sum / weight, Math.Min(a, b), Math.Max(a, b));
        target.Weight = weight;
        target.I = Math.Min(source.I, target.I);
        target.In.AddRange(source.In);
        source.MergedInto = target;
    }

    /// <summary>
    ///     Replaces each sub-cluster in the entries with its sorted nodes.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <param name="subgraphs">The sort results of the sub-clusters.</param>
    private static void ExpandSubgraphs(List<ConflictEntry> entries, Dictionary<string, SortResult> subgraphs)
    {
        foreach (var entry in entries)
        {
            var vs = new List<string>();
            foreach (var v in entry.Vs)
            {
                if (subgraphs.TryGetValue(v, out var subgraph))
                {
                    vs.AddRange(subgraph.Vs);
                }
                else
                {
                    vs.Add(v);
                }
            }

            entry.Vs = vs;
        }
    }

    /// <summary>
    ///     Folds the barycenter of a sorted sub-cluster into its entry.
    /// </summary>
    /// <param name="target">The entry of the sub-cluster.</param>
    /// <param name="other">The sort result of the sub-cluster.</param>
    private static void MergeBarycenters(BarycenterEntry target, SortResult other)
    {
        if (target.Barycenter is { } barycenter)
        {
            var targetWeight = Lodash.Num(target.Weight);
            var otherWeight = Lodash.Num(other.Weight);
            target.Barycenter = ((barycenter * targetWeight) + (other.Barycenter!.Value * otherWeight)) / (targetWeight + otherWeight);
            target.Weight = targetWeight + otherWeight;
        }
        else
        {
            target.Barycenter = other.Barycenter;
            target.Weight = other.Weight;
        }
    }

    /// <summary>
    ///     Appends the unsortable entries whose index has been reached.
    /// </summary>
    /// <param name="vs">The nodes so far.</param>
    /// <param name="unsortable">The unsortable entries, the least index last.</param>
    /// <param name="index">The index reached.</param>
    /// <returns>The new index.</returns>
    private static int ConsumeUnsortable(List<string> vs, List<ConflictEntry> unsortable, int index)
    {
        while (unsortable.Count > 0 && unsortable[^1].I <= index)
        {
            var last = unsortable[^1];
            unsortable.RemoveAt(unsortable.Count - 1);
            vs.AddRange(last.Vs);
            index++;
        }

        return index;
    }

    /// <summary>
    ///     The barycenter of one node or cluster of a layer.
    /// </summary>
    /// <param name="v">The node.</param>
    internal sealed class BarycenterEntry(string v)
    {
        /// <summary>Gets the node.</summary>
        public string V { get; } = v;

        /// <summary>Gets or sets the barycenter, or null when the node has no in-edges.</summary>
        public double? Barycenter { get; set; }

        /// <summary>Gets or sets the total in-edge weight, or null.</summary>
        public double? Weight { get; set; }
    }

    /// <summary>
    ///     An entry of the conflict resolution: one or more nodes that stay together.
    /// </summary>
    /// <param name="vs">The nodes.</param>
    /// <param name="i">The original index.</param>
    internal sealed class ConflictEntry(List<string> vs, int i)
    {
        /// <summary>Gets or sets the nodes.</summary>
        public List<string> Vs { get; set; } = vs;

        /// <summary>Gets or sets the least original index.</summary>
        public int I { get; set; } = i;

        /// <summary>Gets or sets the barycenter; null when absent, possibly NaN when present.</summary>
        public double? Barycenter { get; set; }

        /// <summary>Gets or sets the weight; null when absent.</summary>
        public double? Weight { get; set; }

        /// <summary>Gets or sets the number of unresolved constraint predecessors.</summary>
        public int Indegree { get; set; }

        /// <summary>Gets or sets the resolved constraint predecessors.</summary>
        public List<ConflictEntry> In { get; set; } = [];

        /// <summary>Gets the constraint successors.</summary>
        public List<ConflictEntry> Out { get; } = [];

        /// <summary>Gets or sets the entry this one was merged into, or null.</summary>
        public ConflictEntry? MergedInto { get; set; }
    }

    /// <summary>
    ///     The result of sorting a layer or cluster.
    /// </summary>
    /// <param name="vs">The nodes in order.</param>
    internal sealed class SortResult(List<string> vs)
    {
        /// <summary>Gets or sets the nodes in order.</summary>
        public List<string> Vs { get; set; } = vs;

        /// <summary>Gets or sets the barycenter, or null.</summary>
        public double? Barycenter { get; set; }

        /// <summary>Gets or sets the weight, or null.</summary>
        public double? Weight { get; set; }
    }
}
