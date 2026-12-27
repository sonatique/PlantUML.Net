using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <summary>
///     Tests of the icons.
/// </summary>
public class OpenIconicTests
{
    /// <summary>
    ///     Validates that every icon can be read, starts with a place, and is inside its box of 8 x 8, but for the control
    ///     points of some curves.
    /// </summary>
    [Fact]
    public void OpenIconic_TryGet_EveryIcon_IsInItsBox()
    {
        // Arrange
        using var reader = new StreamReader(typeof(OpenIconic).Assembly.GetManifestResourceStream("icons.txt")!);
        var names = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ')[0]).ToList();

        // Act and assert
        Assert.Equal(223, names.Count);
        Assert.All(names, name =>
        {
            Assert.True(OpenIconic.TryGet(name, out var outline, out var width, out var height));
            Assert.Equal((8, 8), (width, height));
            Assert.Equal(SceneSegmentKind.MoveTo, outline[0].Kind);
            Assert.True(outline.Count > 2);
            var bounds = Scene.BoundsOf([new ScenePath(outline) { Role = "icon" }])!.Value;
            Assert.True(bounds is { X: >= -0.3, Y: >= -0.3, Right: <= 8.3, Bottom: <= 8.3 }, $"{name} is at {bounds}");
        });
    }

    /// <summary>
    ///     Validates the forms of a path on some icons: lines, curves, and arcs.
    /// </summary>
    /// <param name="name">The icon.</param>
    /// <param name="expected">The kind and the end of its segments, or of the first ones.</param>
    [Theory]
    [InlineData("caret-left", "M6,0 L2,4 L6,8 L6,0 z")]
    [InlineData("star", "M4,0 L3,3 L0,3 L2.5,5 L1.5,8 L4,6 L6.5,8 L5.5,5 L8,3 L5,3 L4,0 z")]
    [InlineData("media-record", "M4,1 C1,4 C4,7 C7,4 C4,1 z")]
    [InlineData("link-broken", "M2,0 L2,1 L1,1 L1,2 L3,2 L3,0 L2,0 z M5.88,0.03 C5.35,0.12 C4.6,0.59 L4.16,1.03 C3.94,1.55 C4.33,1.94 C4.85,1.72 ")]
    [InlineData("pin", "M1.34,0 C0.92,0.58 C1.5,1 L2,1 L2,3 L1,3 ")]
    public void OpenIconic_TryGet_Outline_IsTheOneOfThePath(string name, string expected)
    {
        Assert.True(OpenIconic.TryGet(name, out var outline, out _, out _));
        Assert.StartsWith(expected, string.Join(' ', outline.Select(s => s.Kind == SceneSegmentKind.Close ? "z" : FormattableString.Invariant($"{s.Kind.ToString()[0]}{Math.Round(s.X, 2)},{Math.Round(s.Y, 2)}"))));
    }

    /// <summary>
    ///     Validates the first control point of a curve that the path leaves out: it mirrors the one before it, and after a
    ///     line it is the second one, as PlantUML draws it.
    /// </summary>
    [Fact]
    public void OpenIconic_TryGet_ShortCurve_HasItsFirstControlPoint()
    {
        Assert.True(OpenIconic.TryGet("media-record", out var record, out _, out _));
        Assert.True(OpenIconic.TryGet("timer", out var timer, out _, out _));
        var (first, second) = (record[1], record[2]);
        Assert.Equal((2 * first.X) - first.X2, second.X1, 0.001);
        Assert.Equal((2 * first.Y) - first.Y2, second.Y1, 0.001);
        var afterLine = timer.Where((s, i) => s.Kind == SceneSegmentKind.CubicTo && timer[i - 1].Kind == SceneSegmentKind.MoveTo).ToList();
        Assert.Contains(afterLine, s => (s.X1, s.Y1) == (s.X2, s.Y2));
    }

    /// <summary>
    ///     Validates that a name that is no icon has no outline. As in PlantUML, uppercase and lowercase are different.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("nothing")]
    [InlineData("Star")]
    [InlineData("")]
    public void OpenIconic_TryGet_UnknownName_IsFalse(string name)
    {
        Assert.False(OpenIconic.TryGet(name, out var outline, out _, out _));
        Assert.Empty(outline);
    }
}
