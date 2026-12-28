namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Unit tests for <see cref="PlantUmlLimits"/>: the defaults and the validation of
///     every property.
/// </summary>
public class PlantUmlLimitsTests
{
    /// <summary>
    ///     Validates the default limits.
    /// </summary>
    [Fact]
    public void PlantUmlLimits_Default_HasDocumentedValues()
    {
        // Arrange
        var limits = PlantUmlLimits.Default;

        // Act / Assert
        Assert.Equal(50_000, limits.MaxTextSize);
        Assert.Equal(500, limits.MaxEdges);
        Assert.Equal(2_000, limits.MaxNodes);
        Assert.Equal(4_096, limits.MaxLabelLength);
        Assert.Equal(32, limits.MaxNestingDepth);
        Assert.Equal(50_000_000L, limits.MaxLayoutWork);
        Assert.Equal((200, 100, 32, 1_000), (PlantUmlLimits.MaxCallDepth, PlantUmlLimits.MaxIncludes, PlantUmlLimits.MaxIncludeDepth, PlantUmlLimits.MaxIncludeNameLength));
    }

    /// <summary>
    ///     Validates that every limit refuses values below one and keeps a valid value.
    /// </summary>
    [Fact]
    public void PlantUmlLimits_Init_BelowOne_Throws()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxTextSize = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxEdges = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxNodes = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxLabelLength = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxLayoutWork = 0 });
        Assert.Equal(7, new PlantUmlLimits { MaxEdges = 7 }.MaxEdges);
    }

    /// <summary>
    ///     Validates the range of the depth limit, which bounds recursion.
    /// </summary>
    [Fact]
    public void PlantUmlLimits_Init_DepthOutsideRange_Throws()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxNestingDepth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlantUmlLimits { MaxNestingDepth = 257 });
        Assert.Equal(256, new PlantUmlLimits { MaxNestingDepth = 256 }.MaxNestingDepth);
    }
}
