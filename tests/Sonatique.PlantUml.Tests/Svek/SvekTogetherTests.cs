using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Unit tests for the <c>SvekTogether</c> unit: the clusters that keep the elements of a <c>together</c> block side
///     by side.
/// </summary>
public class SvekTogetherTests
{
    /// <summary>
    ///     Validates that blocks in each other give clusters in each other, the outer one first, with ids of their own,
    ///     and that the members of the inner one count as one member of the outer one.
    /// </summary>
    [Fact]
    public void PlantUmlSvekTogether_ParentOf_NestedBlocks_AreNestedClusters()
    {
        // Arrange
        var outer = new SvekTogether(null);
        var inner = new SvekTogether(outer);
        var clusters = new List<SvekCluster>();
        var together = new SvekTogetherClusters();
        foreach (var block in new[] { inner, inner, outer })
        {
            together.Count(block, null);
        }

        // Act
        var member = together.ParentOf(inner, null, null, clusters);

        // Assert
        Assert.Equal((1, 2), (outer.Depth, inner.Depth));
        Assert.Equal(2, clusters.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Same(clusters[1], member);
        Assert.Same(clusters[0], member!.Parent);
        Assert.Same(clusters[0], together.ParentOf(outer, null, null, clusters));
        Assert.Equal(2, clusters.Count);
        Assert.All(clusters, c => Assert.Empty(c.Image!.Draw(new(0, 0, 10, 10))));
    }

    /// <summary>
    ///     Validates that a block with one member makes no cluster, and that one block has a cluster of its own in every
    ///     container with several members.
    /// </summary>
    [Fact]
    public void PlantUmlSvekTogether_ParentOf_CountsTheMembersOfEachContainer()
    {
        // Arrange
        var block = new SvekTogether(null);
        var (first, second) = (new SvekCluster("first"), new SvekCluster("second"));
        var clusters = new List<SvekCluster>();
        var together = new SvekTogetherClusters();
        foreach (var container in new[] { null, first, first, second, second })
        {
            together.Count(block, container);
        }

        // Act / Assert
        Assert.Null(together.ParentOf(block, null, null, clusters));
        Assert.Empty(clusters);
        Assert.Same(first, together.ParentOf(block, first, first, clusters)!.Parent);
        Assert.Same(second, together.ParentOf(block, second, second, clusters)!.Parent);
        Assert.Same(first, together.ParentOf(null, first, first, clusters));
        Assert.Equal(2, clusters.Count);
    }
}
