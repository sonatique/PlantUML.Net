using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Unit tests for the <c>CommonStatements</c> unit: the page texts, <c>scale</c>, and the statements that change
///     nothing in the drawing.
/// </summary>
public class CommonStatementsTests
{
    /// <summary>
    ///     Reads every statement of a text.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="limits">The limits, or null for the default ones.</param>
    /// <returns>The reader, and what it answered for each statement.</returns>
    private static (CommonStatements Common, List<bool> Read) Read(string body, PlantUmlLimits? limits = null)
    {
        var common = new CommonStatements(limits ?? PlantUmlLimits.Default);
        var statements = Statements(body);
        var read = new List<bool>();
        for (var i = 0; i < statements.Count; i++)
        {
            read.Add(common.TryRead(statements, ref i));
        }

        return (common, read);
    }

    /// <summary>
    ///     Validates every page text: a title, an aligned header and footer, a caption, a legend block, and the main
    ///     frame; a statement of another kind is not read.
    /// </summary>
    [Fact]
    public void PlantUmlCommonStatements_TryRead_EveryPageText_IsRead()
    {
        // Act
        var (common, read) = Read("title The title\nleft header head\nright footer foot\ncaption cap\nlegend right\nleg\nendlegend\nmainframe \"m\" n\nclass A");

        // Assert
        var page = common.Page;
        Assert.Equal([true, true, true, true, true, true, false], read);
        Assert.Equal(("The title", TextAlign.Center), (page.Title!.Text, page.Title.Align));
        Assert.Equal(("head", TextAlign.Left), (page.Header!.Text, page.Header.Align));
        Assert.Equal(("foot", TextAlign.Right), (page.Footer!.Text, page.Footer.Align));
        Assert.Equal("cap", page.Caption!.Text);
        Assert.Equal(("leg", TextAlign.Right, false), (page.Legend!.Text, page.Legend.Align, page.LegendOnTop));
        Assert.Equal("\"m\" n", page.MainFrame!.Text);
        Assert.Null(common.Scale);
    }

    /// <summary>
    ///     Validates the text of a title on one line or on several lines.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="expected">The title.</param>
    [Theory]
    [InlineData("title one", "one")]
    [InlineData("TITLE: one", "one")]
    [InlineData("title :one", "one")]
    [InlineData("title \"one\"", "one")]
    [InlineData("title : “one”", "one")]
    [InlineData("title \"one\" two", "\"one\" two")]
    [InlineData("title \"", "\"")]
    [InlineData("title -> B", "-> B")]
    [InlineData("title\n\"one\"\ntwo\nend title", "\"one\"\ntwo")]
    [InlineData("Title\none\nEnd\tTitle", "one")]
    [InlineData("title one\ntitle \"\"", "one")]
    [InlineData("title one\ntitle two", "two")]
    public void PlantUmlCommonStatements_TryRead_Title_HasItsText(string body, string expected) =>
        Assert.Equal(expected, Read(body).Common.Page.Title!.Text);

    /// <summary>
    ///     Validates the text and the place of a legend: position words alone open a block, and other words are its text.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="text">The text.</param>
    /// <param name="align">The alignment.</param>
    /// <param name="top">Whether it is above the diagram.</param>
    [Theory]
    [InlineData("legend some text", "some text", TextAlign.Center, false)]
    [InlineData("legend left of it", "left of it", TextAlign.Center, false)]
    [InlineData("legend left right", "left right", TextAlign.Center, false)]
    [InlineData("legend\nx\nend legend", "x", TextAlign.Center, false)]
    [InlineData("legend top\nx\nend legend", "x", TextAlign.Center, true)]
    [InlineData("legend Top\t LEFT\nx\nendlegend", "x", TextAlign.Left, true)]
    [InlineData("legend bottom right\nx\nendlegend", "x", TextAlign.Right, false)]
    [InlineData("legend top\nx\nendlegend\nlegend y", "y", TextAlign.Center, false)]
    public void PlantUmlCommonStatements_TryRead_Legend_HasItsPlace(string body, string text, object align, bool top)
    {
        var page = Read(body).Common.Page;

        Assert.Equal((text, (TextAlign)align, top), (page.Legend!.Text, page.Legend.Align, page.LegendOnTop));
    }

    /// <summary>
    ///     Validates that a block without its end is a located syntax error and that a text over the label limit is a
    ///     located limit error.
    /// </summary>
    [Fact]
    public void PlantUmlCommonStatements_TryRead_UnclosedOrTooLong_Throws()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxLabelLength = 10 };

        // Act
        var notClosed = Assert.Throws<PlantUmlException>(() => Read("scale 2\ntitle\nline"));
        var overLimit = Assert.Throws<PlantUmlException>(() => Read("mainframe " + new string('x', 20), limits));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, "the title is not closed"), (notClosed.Code, notClosed.Message));
        Assert.Equal(3, notClosed.Line);
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, "a text is 20 characters long, more than the limit of 10"), (overLimit.Code, overLimit.Message));
    }

    /// <summary>
    ///     Validates the factor that each form of <c>scale</c> gives to a picture of 100 by 200 pixels.
    /// </summary>
    /// <param name="form">The text after the keyword.</param>
    /// <param name="factor">The factor.</param>
    [Theory]
    [InlineData("2", 2)]
    [InlineData("0.5", 0.5)]
    [InlineData(".5", 0.5)]
    [InlineData("1/2", 0.5)]
    [InlineData("3 / 2", 1.5)]
    [InlineData("100", 4)]
    [InlineData("200 width", 2)]
    [InlineData("200 Height", 1)]
    [InlineData("300*200", 1)]
    [InlineData("50x300", 0.5)]
    [InlineData("50 X 300", 0.5)]
    [InlineData("max 50 width", 0.5)]
    [InlineData("max 300 height", 1)]
    [InlineData("max 200*50", 0.25)]
    [InlineData("9999 width", 4)]
    [InlineData("0 width", 1)]
    [InlineData("max 0*0", 1)]
    [InlineData("99999999999999999999999999999999999999999", 4)]
    public void PlantUmlCommonStatements_TryRead_Scale_GivesItsFactor(string form, double factor)
    {
        var scale = Read("title x\nscale " + form).Common.Scale!;

        Assert.Equal(factor, scale.For(100, 200), 9);
        Assert.Equal(3, scale.Location.Line);
    }

    /// <summary>
    ///     Validates that a scale of zero, which has no picture, is refused at its line.
    /// </summary>
    /// <param name="form">The text after the keyword.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("0.0")]
    [InlineData("0/3")]
    [InlineData("3/0")]
    [InlineData("0/0")]
    public void PlantUmlCommonStatements_TryRead_ScaleOfZero_IsRefused(string form)
    {
        var error = Assert.Throws<PlantUmlException>(() => Read("title x\nscale " + form));

        Assert.Equal((3, "the scale must be above zero"), (error.Line, error.Message));
    }

    /// <summary>
    ///     Validates numbers with more digits than a number holds: a factor of zero or without a value is refused, and a
    ///     large one is the largest.
    /// </summary>
    [Fact]
    public void PlantUmlCommonStatements_TryRead_ScaleOfManyDigits_HasAFactorOrIsRefused()
    {
        var huge = new string('9', 400);

        Assert.Throws<PlantUmlException>(() => Read($"scale 1/{huge}"));
        Assert.Throws<PlantUmlException>(() => Read($"scale {huge}/{huge}"));
        Assert.Throws<PlantUmlException>(() => Read($"scale 0.{new string('0', 400)}1"));
        Assert.All([huge, $"{huge}/2", $"{huge} width", $"{huge}*{huge}"], form => Assert.Equal(4, Read($"scale {form}").Common.Scale!.For(100, 200)));
        Assert.Equal(1, Read($"scale max {huge} height").Common.Scale!.For(100, 200));
    }

    /// <summary>
    ///     Validates that a statement without effect is read in its full form.
    /// </summary>
    /// <param name="text">The statement.</param>
    [Theory]
    [InlineData("skin rose")]
    [InlineData("SKIN plantuml")]
    [InlineData("minwidth 300")]
    [InlineData("page 2x1")]
    [InlineData("page 2 X 1")]
    [InlineData("rotate")]
    [InlineData("hide footbox")]
    [InlineData("Show  Footbox")]
    [InlineData("footbox")]
    [InlineData("hide empty description")]
    public void PlantUmlCommonStatements_TryRead_StatementWithoutEffect_IsRead(string text)
    {
        var (common, read) = Read(text);

        Assert.Equal([true], read);
        Assert.Equal((PageTexts.None, null), (common.Page, common.Scale));
    }

    /// <summary>
    ///     Validates that a common word in another form is not read, and that <c>Mistake</c> says what is wrong with it.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="message">The message, or null when the word may be anything.</param>
    [Theory]
    [InlineData("left of it", "'left' must be followed by 'header' or 'footer'")]
    [InlineData("mainframe", "the main frame has no text")]
    [InlineData("mainframe --", "the main frame has no text")]
    [InlineData("scale", "'scale' is not a size")]
    [InlineData("scale.5", "'scale.5' is not a size")]
    [InlineData("scale -1", "'scale -1' is not a size")]
    [InlineData("scale 1,5", "'scale 1,5' is not a size")]
    [InlineData("scale 1e3", "'scale 1e3' is not a size")]
    [InlineData("scale 1.2.3", "'scale 1.2.3' is not a size")]
    [InlineData("scale NaN", "'scale NaN' is not a size")]
    [InlineData("scale 200width", "'scale 200width' is not a size")]
    [InlineData("scale 200 pixels", "'scale 200 pixels' is not a size")]
    [InlineData("scale 200*", "'scale 200*' is not a size")]
    [InlineData("scale max 2", "'scale max 2' is not a size")]
    [InlineData("scale max 1/2", "'scale max 1/2' is not a size")]
    [InlineData("scale 1/2/3", "'scale 1/2/3' is not a size")]
    [InlineData("skin Rose", "'skin Rose' is not drawn")]
    [InlineData("skin", "'skin' is not drawn")]
    [InlineData("minwidth -1", "'minwidth -1' is not a width")]
    [InlineData("minwidth 99999999999", "'minwidth 99999999999' is not a width")]
    [InlineData("page 2", "'page 2' is not a number of pages")]
    [InlineData("page 0x1", "'page 0x1' is not a number of pages")]
    [InlineData("page 2x1 x", "'page 2x1 x' is not a number of pages")]
    [InlineData("rotate 90", "'rotate' has text after it")]
    [InlineData("hide footboxes", "'hide footboxes' is not drawn")]
    [InlineData("title:", null)]
    [InlineData("title->B", null)]
    [InlineData("title.a -> B", null)]
    [InlineData("title\u00E9 --> B", null)]
    [InlineData("legend.Foo --> B", null)]
    [InlineData("title#one", null)]
    [InlineData("title\"one\"", null)]
    [InlineData("left header.x -> B", "'left' must be followed by 'header' or 'footer'")]
    [InlineData("mainframe.b;", null)]
    [InlineData("rotate.b;", null)]
    [InlineData("left.b;", null)]
    [InlineData("class A", null)]
    public void PlantUmlCommonStatements_Mistake_SaysWhatIsWrong(string text, string? message)
    {
        Assert.Equal([false], Read(text).Read);
        Assert.Equal(message, CommonStatements.Mistake(Statement(text))?.Message);
    }

    /// <summary>
    ///     Validates which <c>hide</c> and <c>show</c> statements are about the portions of a class.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="hides">Whether it is.</param>
    /// <param name="ofStereotypes">Whether the portion is the stereotypes.</param>
    [Theory]
    [InlineData("hide members", true, false)]
    [InlineData("Show Empty  Methods", true, false)]
    [InlineData("hide \"A b\" circle", true, false)]
    [InlineData("hide <<x y>> stereotype", true, true)]
    [InlineData("hide private,package fields", true, false)]
    [InlineData("hide stereotypes", true, true)]
    [InlineData("hide", false, false)]
    [InlineData("hide A", false, false)]
    [InlineData("hidemembers", false, false)]
    [InlineData("hide -> members", false, false)]
    [InlineData("hide \"A members", false, false)]
    [InlineData("hide <<x members", false, false)]
    [InlineData("members", false, false)]
    public void PlantUmlCommonStatements_HidesPortion_KnowsThePortions(string text, bool hides, bool ofStereotypes)
    {
        Assert.Equal(hides, CommonStatements.HidesPortion(text, out var stereotypes));
        Assert.Equal(ofStereotypes, hides && stereotypes);
    }

    /// <summary>
    ///     Validates the forms of <c>set namespaceSeparator</c>.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="expected">Whether it is one.</param>
    [Theory]
    [InlineData("set namespaceSeparator none", true)]
    [InlineData("SET Separator  ::", true)]
    [InlineData("set separator .", true)]
    [InlineData("set separator abc", false)]
    [InlineData("set separator a", false)]
    [InlineData("set separator", false)]
    [InlineData("set foo none", false)]
    public void PlantUmlCommonStatements_SetsSeparator_KnowsTheForms(string text, bool expected) =>
        Assert.Equal(expected, CommonStatements.SetsSeparator(text));
}
