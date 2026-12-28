using Sonatique.PlantUml.Syntax;
using static Sonatique.PlantUml.Tests.PlantUmlTestHelpers;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Tests of places: those in an included file, and those that several statements have in common.
/// </summary>
public class SourceLinesTests
{
    /// <summary>A file in a file: the outer one is included at line 7, and has the inner one at its line 2.</summary>
    private static readonly SourceLines Inner = new("[A]\r\n  \n[B]\n", "parts/b.puml", new SourceLines("x\n !include b.puml", "parts/a.puml", new PlantUmlLocation(7, 3)).Locate(3));

    /// <summary>
    ///     Validates that a place in a file is that of the <c>!include</c> in the text, with the name of the file and the
    ///     place in it.
    /// </summary>
    [Fact]
    public void SourceLines_Locate_InAFile_GivesTheIncludeAndTheFile()
    {
        // Arrange
        var file = new SourceLines("[A]\n[B]\n", "parts/a.puml", new PlantUmlLocation(7, 3));

        // Act
        var place = file.Locate(5);

        // Assert
        Assert.Equal((7, 3, new FilePlace("parts/a.puml", 2, 2)), (place.Line, place.Column, place.InFile));
        Assert.Equal("line 2 of 'parts/a.puml'", place.NameFor(place));
        Assert.Equal("line 2 of 'parts/a.puml'", place.NameFor(new PlantUmlLocation(9, 1)));
        Assert.Null(new SourceLines("[A]\n[B]\n").Locate(5).InFile);
        Assert.Equal("line 5", new PlantUmlLocation(5, 1).NameFor(new PlantUmlLocation(9, 1)));
        Assert.Equal("line 5 of the diagram", new PlantUmlLocation(5, 1).NameFor(place));
    }

    /// <summary>
    ///     Validates that a place in a file of a file is that of the outermost <c>!include</c>, with the innermost file.
    /// </summary>
    [Fact]
    public void SourceLines_Locate_InAFileOfAFile_GivesTheOuterIncludeAndTheInnerFile()
    {
        var place = Inner.Locate(8);

        Assert.Equal((7, 3, new FilePlace("parts/b.puml", 3, 1)), (place.Line, place.Column, place.InFile));
    }

    /// <summary>
    ///     Validates that the blanks of an empty line are read in the file that has the line. The line of the
    ///     <c>!include</c> is after the end of this file.
    /// </summary>
    [Fact]
    public void SourceStatement_Blanks_OfALineOfAFile_AreThoseInTheFile() =>
        Assert.Equal(2, new SourceStatement(string.Empty, [5], Inner).Blanks);

    /// <summary>
    ///     Validates that joined lines keep their places, and that a line of another file has that of the line before it.
    /// </summary>
    [Fact]
    public void SourceStatement_Join_LineOfAFile_HasThePlaceOfTheLineBefore()
    {
        // Arrange
        var text = new SourceLines("if (a\n!include b.puml\n) then");
        SourceStatement[] statements =
        [
            new("if (a", [0, 1, 2, 3, 4, 5], text), new("[A]", [0, 1, 2, 3], Inner, " "), new(") then", [22, 23, 24, 25, 26, 27, 28], text),
        ];

        // Act
        var joined = SourceStatement.Join(statements, 0, 2);

        // Assert
        Assert.Equal("if (a\n [A]\n) then", joined.Text);
        Assert.Equal([new(1, 5), new(1, 6), new(1, 6), new(1, 6), new(3, 1)], new[] { 4, 5, 6, 8, 11 }.Select(joined.Locate));
    }

    /// <summary>
    ///     Validates the messages that name the line of another statement: a line of a file has the name of the file, and one
    ///     of the text itself is not taken for a line of the file with the mistake.
    /// </summary>
    /// <param name="first">The statements before the mistake, from line 2 on.</param>
    /// <param name="mistake">The statement with the mistake.</param>
    /// <param name="reason">The reason; <c>#</c> stands for the place that it names.</param>
    [Theory]
    [InlineData("A -> B", "actor A", "the participant 'A' is in use since #, so its kind cannot change")]
    [InlineData("actor A", "database A", "the participant 'A' is declared in #, so its kind cannot change")]
    [InlineData("goto b", "note right: n", "the 'goto' in # takes no note")]
    [InlineData("node x.y", "class A", "'class' is not an element of a deployment diagram, which # makes this")]
    public void PlantUmlException_LineOfAnotherStatement_NamesItsFile(string first, string mistake, string reason)
    {
        // Arrange
        var text = new SourceLines("\n\n\n\n");
        var file = new SourceLines("\n\n\n\n", "parts/a.puml", new PlantUmlLocation(9, 1));
        (int, string)[] statements = first == "goto b" ? [(1, ":a;"), (1, "label b"), (2, first), (4, mistake)] : [(2, first), (4, mistake)];

        // Act
        var inText = Assert.Throws<PlantUmlException>(() => ParseStatements(null, statements));
        var inFile = Assert.Throws<PlantUmlException>(() => ParseStatements(file, statements));
        var inBoth = Assert.Throws<PlantUmlException>(() => ParseStatements([.. statements[..^1].Select(s => (text, s.Item1, s.Item2)), (file, 4, mistake)]));

        // Assert
        Assert.Equal((4, reason.Replace("#", "line 2", StringComparison.Ordinal)), (inText.Line, inText.Message));
        Assert.Equal(
            (9, "in 'parts/a.puml', line 4, column 1: " + reason.Replace("#", "line 2 of 'parts/a.puml'", StringComparison.Ordinal)),
            (inFile.Line, inFile.Message));
        Assert.Equal(
            (9, "in 'parts/a.puml', line 4, column 1: " + reason.Replace("#", "line 2 of the diagram", StringComparison.Ordinal)),
            (inBoth.Line, inBoth.Message));
    }

    /// <summary>
    ///     Validates that two statements of one line are two for the names of a class diagram, as on two lines: a name that
    ///     an earlier one made lets PlantUML try its next kind, and one that the same statement made does not.
    /// </summary>
    /// <param name="line">The line of the second statement, after the first one at line 2.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PlantUmlClass_TwoStatementsOfOnePlace_AreTwoStatements(int line)
    {
        // Act
        var document = ParseStatements(null, (2, "interface Store"), (line, "Store.Order --> Bill"));
        var error = Assert.Throws<PlantUmlException>(() => ParseStatements(null, (2, "interface Go"), (line, "Store --> Store.Order")));

        // Assert
        Assert.Equal(("component", 3), (document.DiagramType, document.NodeCount));
        Assert.Equal((line, "the name 'Store' is already used by an element; a package cannot have it"), (error.Line, error.Message));
    }
}
