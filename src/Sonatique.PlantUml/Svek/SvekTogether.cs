// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Runtime.InteropServices;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     A <c>together</c> block (PlantUML's <c>abel/Together</c>): the layout keeps the elements declared in it side by
///     side.
/// </summary>
/// <param name="parent">The block directly around it, or null.</param>
internal sealed class SvekTogether(SvekTogether? parent)
{
    /// <summary>
    ///     Gets the <c>together</c> block directly around this one, or null.
    /// </summary>
    public SvekTogether? Parent { get; } = parent;

    /// <summary>
    ///     Gets the number of blocks from the outermost one to this one.
    /// </summary>
    public int Depth { get; } = (parent?.Depth ?? 0) + 1;
}

/// <summary>
///     The clusters of the <c>together</c> blocks of a diagram, which draw nothing.
/// </summary>
/// <remarks>
///     The elements of one block may lie in several containers (<c>class a.X</c>), so each container has its own cluster
///     for the block. A block with one member there gets none: it has nothing to keep together, and so the clusters stay
///     fewer than the elements.
/// </remarks>
internal sealed class SvekTogetherClusters
{
    /// <summary>The number of members of each block in each container: elements, and the blocks in it with members.</summary>
    private readonly Dictionary<(SvekTogether Together, object? Container), int> _members = [];

    /// <summary>The clusters made so far.</summary>
    private readonly Dictionary<(SvekTogether Together, object? Container), SvekCluster> _clusters = [];

    /// <summary>
    ///     Counts an element. Every element is counted before the first call of <see cref="ParentOf"/>.
    /// </summary>
    /// <param name="together">The block the element was declared in, or null.</param>
    /// <param name="container">The container of the element, or null at the top.</param>
    public void Count(SvekTogether? together, object? container)
    {
        for (; together is not null; together = together.Parent)
        {
            if (++CollectionsMarshal.GetValueRefOrAddDefault(_members, (together, container), out _) > 1)
            {
                // The block is already a member of the one around it
                return;
            }
        }
    }

    /// <summary>
    ///     Gets the cluster an element goes into.
    /// </summary>
    /// <param name="together">The block the element was declared in, or null.</param>
    /// <param name="container">The container of the element, or null at the top.</param>
    /// <param name="cluster">The cluster of the container, or null at the top.</param>
    /// <param name="clusters">The clusters of the diagram; new ones are added.</param>
    /// <returns>The cluster of the nearest block with several members, or the one of the container.</returns>
    public SvekCluster? ParentOf(SvekTogether? together, object? container, SvekCluster? cluster, List<SvekCluster> clusters)
    {
        while (together is not null && _members[(together, container)] < 2)
        {
            together = together.Parent;
        }

        if (together is null)
        {
            return cluster;
        }

        if (!_clusters.TryGetValue((together, container), out var found))
        {
            // The parent first: it takes the number before this one (no name holds a line feed)
            var parent = ParentOf(together.Parent, container, cluster, clusters);
            var id = "together\n" + (_clusters.Count + 1).ToString(CultureInfo.InvariantCulture);
            found = new SvekCluster(id)
            {
                Parent = parent,
                IsTogether = true,
                Image = new SvekClusterImage(ClusterSymbol.None, id, null, null, SkinTheme.Default[SkinElement.Container]),
            };
            _clusters[(together, container)] = found;
            clusters.Add(found);
        }

        return found;
    }
}
