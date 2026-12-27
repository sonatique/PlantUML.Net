using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;
using Sonatique.PlantUml.Tests.Svek;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Unit tests of <see cref="Stereotype"/>: the texts between the brackets, the spot, and the colors.
/// </summary>
public class StereotypeTests
{
    /// <summary>
    ///     Validates that stereotypes are read as they are written, with the white space around them, and that brackets
    ///     without an end or without a text are none.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="names">The stereotypes, with a bar between them.</param>
    /// <param name="rest">What is left of the text.</param>
    [Theory]
    [InlineData(" <<a>> #red", "a", "#red")]
    [InlineData("<<a>><< b c >>  <<(C,red) d>>{", "a|b c|(C,red) d", "{")]
    [InlineData("<<  >> x", " ", "x")]
    [InlineData("<<a> b>>", "a> b", "")]
    [InlineData(" <<a", "", " <<a")]
    [InlineData("<<a>> <<b", "a", "<<b")]
    [InlineData("<<>> x", "", "<<>> x")]
    [InlineData("a", "", "a")]
    [InlineData("", "", "")]
    public void ReadNames_Brackets_GiveTheirTexts(string text, string names, string rest)
    {
        // Arrange
        var index = 0;

        // Act
        var read = Stereotype.ReadNames(text, ref index);

        // Assert
        Assert.Equal((names, rest), (string.Join('|', read), text[index..]));
    }

    /// <summary>
    ///     Validates the spot of an element: a character with an optional color, and the label after it with its white
    ///     space. As in PlantUML, a color with a hash has six digits, and anything else in parentheses is a label.
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <param name="spot">The character and the color, or null for a label alone.</param>
    /// <param name="label">The label, or null when there is none.</param>
    [Theory]
    [InlineData("(C,red) x", "C red", " x")]
    [InlineData("(C , #ADD1B2 ) x y", "C #ADD1B2", " x y")]
    [InlineData("(C) x", "C ", " x")]
    [InlineData("(C,red)", "C red", null)]
    [InlineData("(C,red), x", "C red", " x")]
    [InlineData("()) x", ") ", " x")]
    [InlineData("(C,#F70) x", null, "(C,#F70) x")]
    [InlineData("(C,#red) x", null, "(C,#red) x")]
    [InlineData("(CC,red) x", null, "(CC,red) x")]
    [InlineData("(,red) x", null, "(,red) x")]
    [InlineData("( C) x", null, "( C) x")]
    [InlineData("(C", null, "(C")]
    [InlineData("(C,", null, "(C,")]
    [InlineData("#red", null, "#red")]
    [InlineData(" ", null, " ")]
    public void From_Parentheses_GiveTheSpot(string name, string? spot, string? label)
    {
        // Act
        var read = Stereotype.From([name], default);

        // Assert
        Assert.Equal(spot, read.Spot is null ? null : $"{read.Spot} {NameOf(read.SpotColor)}");
        Assert.Equal(label, read.Labels.SingleOrDefault());
    }

    /// <summary>
    ///     Validates that the last spot counts, also when it has no color, and that every label stays.
    /// </summary>
    [Fact]
    public void From_SeveralSpots_TheLastCounts()
    {
        // Act
        var read = Stereotype.From(["(A,red) a", "b", "(C) c"], default);

        // Assert
        Assert.Equal(('C', null), (read.Spot, read.SpotColor));
        Assert.Equal([" a", "b", " c"], read.Labels);
    }

    /// <summary>
    ///     Validates that a word in the place of the color of a spot must be a color.
    /// </summary>
    [Fact]
    public void From_SpotWithoutAColorName_IsRefused()
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Stereotype.From(["(C,nocolor) x"], new PlantUmlLocation(3, 4)));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, 3, "'nocolor' is not a color"), (ex.Code, ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates which colors win at a state or an action: part by part, a stereotype over the colors beside it, and a
    ///     later stereotype over an earlier one. An unknown line, text color or line style after two or three hashes, and a
    ///     style, change nothing; an unknown value after a name takes the color away.
    /// </summary>
    /// <param name="names">The stereotypes, with a bar between them.</param>
    /// <param name="written">The colors beside the element, or null.</param>
    /// <param name="expected">The background, the line, and the text.</param>
    [Theory]
    [InlineData("a", null, "")]
    [InlineData("a", "#blue", "blue  ")]
    [InlineData("#red", null, "red  ")]
    [InlineData("#red", "#blue;line:blue", "red blue ")]
    [InlineData("#red|#line:red", "#blue;text:blue", "red red blue")]
    [InlineData("#red|a|#blue", null, "blue  ")]
    [InlineData("##red", "#blue", "blue red ")]
    [InlineData("###red", "#blue", "blue  red")]
    [InlineData("#red;line:blue;text:blue", null, "red blue blue")]
    [InlineData("##nocolor|###nocolor|##[dashed|###|LineColor:blue;FontColor:red|a:b;c", null, "  ")]
    [InlineData("##nocolor|###nocolor", "#red;line:red;text:red", "red red red")]
    [InlineData("##[wat]blue", "#red", "red blue ")]
    [InlineData("##[bold]#red", null, " red ")]
    [InlineData("##[bold]##red", null, " red ")]
    [InlineData("##[bold]###red", "#line:blue", " blue ")]
    [InlineData("####red", null, "  red")]
    [InlineData("#", "#blue", "blue  ")]
    [InlineData("#red;line.wat", null, "red  ")]
    [InlineData("#red;blue;x.y;arrow:red;Shadowing:true", null, "blue  ")]
    [InlineData("#RED;Line.x:Blue;Text:", null, "red blue ")]
    [InlineData("#line:nope", "#red;line:blue", "red  ")]
    [InlineData("#line:", "#red;line:blue", "red  ")]
    [InlineData("#back:nope", "#red;line:blue", " blue ")]
    [InlineData("#blue;text:nope", "#red;text:red", "blue  ")]
    [InlineData("#line:red|#line:nope", null, "  ")]
    public void ReadColors_StereotypesAndColors_AreCombined(string names, string? written, string expected)
    {
        // Arrange
        var index = 0;
        var beside = written is null ? null : ElementColors.Read(written, ref index, default);

        // Act
        var colors = Stereotype.ReadColors(names.Split('|'), beside, SvekTestHelpers.Statement("state A <<" + names.Replace("|", ">> <<", StringComparison.Ordinal) + ">>"), 8);

        // Assert
        Assert.Equal(expected, colors is null ? "" : $"{NameOf(colors.Back)} {NameOf(colors.Line)} {NameOf(colors.Text)}");
    }

    /// <summary>
    ///     Validates that a stereotype with one hash that is no color is refused, with its own place.
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("#nocolor", "'nocolor' is not a color")]
    [InlineData("# red", "' red' is not a color")]
    [InlineData("#red x", "'red x' is not a color")]
    public void ReadColors_NoColor_IsRefused(string name, string reason)
    {
        // Act
        var statement = SvekTestHelpers.Statement($"state A <<a>> << {name}>>");
        var ex = Assert.Throws<PlantUmlException>(() => Stereotype.ReadColors(["a", name], null, statement, 8));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, statement.Location.Line, 18, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Writes a color as the expectations do.
    /// </summary>
    /// <param name="color">The color, or null.</param>
    /// <returns>Its name, its digits, or an empty text for none.</returns>
    private static string NameOf(Rgba32? color) => color switch
    {
        null => "",
        { R: 255, G: 0, B: 0 } => "red",
        { R: 0, G: 0, B: 255 } => "blue",
        { } other => $"#{other.R:X2}{other.G:X2}{other.B:X2}",
    };
}
