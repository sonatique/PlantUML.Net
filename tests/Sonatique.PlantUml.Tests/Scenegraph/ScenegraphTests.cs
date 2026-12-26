using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <summary>
///     Subsystem tests for the <c>Scenegraph</c> subsystem: text laid out and placed in a scene with shapes.
/// </summary>
public class ScenegraphTests
{
    /// <summary>
    ///     Validates that a laid-out label inside a box lies inside the box.
    /// </summary>
    [Fact]
    public void PlantUmlScenegraph_Layout_LabelInsideBox()
    {
        // Arrange
        var layout = new TextLayout();
        var block = layout.Layout("Alice", new SceneFont("SansSerif", 14, false, false), SkinColors.Black);
        var box = SceneShapes.Rect(10, 10, block.Width + 14, block.Height + 14, 2.5);
        var items = new List<SceneItem> { new ScenePath(box) { Role = "participant", Fill = SkinColors.GreyBlue } };
        items.AddRange(block.Draw(17, 17, TextAlign.Left, "label", default));

        // Act
        var bounds = Scene.BoundsOf(items)!.Value;
        var label = Assert.Single(items.OfType<SceneText>());

        // Assert: the box is 44.345 by 31.609 as PlantUML draws it, and the text is in it
        Assert.Equal(44.345, bounds.Width, 0.01);
        Assert.Equal(31.609, bounds.Height, 0.01);
        Assert.Equal("Alice", label.Text);
        Assert.True(label.Box.X > bounds.X && label.Box.Right < bounds.Right && label.Box.Y > bounds.Y && label.Box.Bottom < bounds.Bottom);
    }
}
