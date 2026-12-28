using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <content>
///     The parts of a text, and the files.
/// </content>
public partial class PreprocessorRunTests
{
    /// <summary>
    ///     Validates what becomes of a part: its lines are drawn where they stand, and again at each <c>!includesub</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The lines of the diagram.</param>
    [Theory]
    [InlineData("!$x = 1\n!startsub A\nv $x\n!endsub\n!$x = 2\n!includesub A", "v 1|v 2")] // P2
    [InlineData("!startsub A\nx\n!endsub\n!startsub A\ny\n!endsub\n!includesub A", "x|y|y")]
    [InlineData("!if 0\n!startsub A\nx\n!endsub\n!endif\n!includesub A", "x")] // P6
    [InlineData("!procedure $p()\n!startsub A\nx\n!endsub\n!endprocedure\n!includesub A", "x")]
    [InlineData("!startsub A\nx\n!endsub\n!function $f()\n!includesub A\n!return 1\n!endfunction\ny $f()", "x|x|y 1")]
    [InlineData("!startsub A\n!if 0\n!endsub\nlost\n!endif\n!includesub A\nlost\n!endif\ny", "y")]
    [InlineData("!startsub A\nx\n!endsub\n!startsub B\ny\n!endsub\nz", "x|y|z")]
    [InlineData("!$n = \"A\"\n!startsub A\nx\n!endsub\n!includesub $n", "x|x")]
    [InlineData("a\n!startsub 5\n' c\n!endsub\nb\n!includesub 5\nc", "a|b|c")] // Ruling 12
    [InlineData("!startsub\tA /' c '/\nx\n!ENDSUB foo\n!includesub  A \nz", "x|x|z")]
    [InlineData("!startsubA\nx", "!startsubA|x")]
    [InlineData("!foreach $i in [1, 2]\n!startsub A\nv $i\n!endsub\n!endfor\n!includesub A", "v 1|v 2|v 2")]
    [InlineData("!startsub A\n!foreach $i in [1]\nv $i\n!endfor\n!while 0\nx\n!endwhile\n!endsub\ny", "v 1|y")]
    [InlineData("!startsub A\n!$a = {\"k\":\n!endsub\n1}\nv $a.k", "v 1")]
    [InlineData("!startsub A\nx /' c '/ /' d '/\n!endsub\n!includesub A", "x /' c '/|x")]
    public void PreprocessorRun_PartOfTheText_IsDrawnThereAndAgain(string text, string expected) =>
        Assert.Equal(expected.Split('|'), Run(text).Select(s => s.Text));

    /// <summary>
    ///     Validates the mistakes in the marks of parts (P5). A part without an end, and one in another, are refused at the
    ///     outer <c>!startsub</c>, as in PlantUML.
    /// </summary>
    /// <param name="text">The text, which stands from line 2 on.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">Its column.</param>
    /// <param name="words">The reason.</param>
    [Theory]
    [InlineData("!startsub a b\n!endsub", 2, 11, "'a b' is no name of a part")]
    [InlineData("!startsub  é\n!endsub", 2, 12, "'é' is no name of a part")]
    [InlineData("!startsub(A)\n!endsub", 2, 10, "'(A)' is no name of a part")]
    [InlineData("!startsub", 2, 10, "the '!startsub' has no name")]
    [InlineData("!if 0\n!startsub a b\n!endsub\n!endif", 3, 11, "'a b' is no name of a part")]
    [InlineData("!STARTSUB A\n!endsub", 2, 1, "'!STARTSUB' is not written in small letters")]
    [InlineData("!startsub A\nx\n!startsub B\n!endsub\n!endsub", 2, 1, "the '!startsub' has no '!endsub' before the next one, in line 4")]
    [InlineData("!startsub A\nx", 2, 1, "the '!startsub' has no '!endsub'")]
    [InlineData("!procedure $p()\n!startsub A\n!endprocedure", 3, 1, "the '!startsub' has no '!endsub'")]
    [InlineData("x\n !endsub", 3, 2, "no '!startsub' is open for this '!endsub'")]
    [InlineData("!includesub", 2, 12, "the '!includesub' has no name")]
    [InlineData("!$e = \"\"\n!includesub $e", 3, 13, "the '!includesub' has no name")]
    [InlineData("!INCLUDESUB A", 2, 1, "'!INCLUDESUB' is not written in small letters")]
    [InlineData("!includesub A\n!startsub A\n!endsub", 2, 13, "there is no part 'A' before this line")]
    [InlineData("!startsub A\n!endsub\n!includesub A B", 4, 13, "there is no part 'A B' before this line")]
    [InlineData("!startsub A\n!return 1\n!endsub", 3, 1, "a '!return' stands only in a function")]
    [InlineData("!startsub A\n!foreach $i in [1, 2]\nx\n!endfor\n!endsub", 5, 1, "a loop cannot go back in a '!startsub' part, or into one")]
    [InlineData("!$n = 0\n!startsub A\n!while $n < 2\n!endsub\n!$n = $n + 1\n!endwhile", 7, 1, "a loop cannot go back in a '!startsub' part, or into one")]
    [InlineData("!foreach $i in [1, 2]\n!startsub A\n!endfor\n!endsub", 4, 1, "a loop cannot go back in a '!startsub' part, or into one")]
    public void PreprocessorRun_PartWithAMistake_IsRefused(string text, int line, int column, string words)
    {
        var ex = Refused($"' c\n{text}");
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, line, column, words), (ex.Code, ex.Line, ex.Column, ex.Message));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that a line of a part has its own place, also when it is read again.
    /// </summary>
    [Fact]
    public void PreprocessorRun_LineOfAPart_KeepsItsPlace()
    {
        var lines = Run("!startsub A\n  x\n!endsub\n!includesub A");
        Assert.Equal([new(2, 3), new(2, 3)], lines.Select(s => s.Location));
        Assert.Equal(["  ", "  "], lines.Select(s => s.Indent));
    }

    /// <summary>
    ///     Validates that parts which read themselves end on a small stack with little memory: at 32 inside each other, or
    ///     when the work is used up.
    /// </summary>
    /// <param name="text">The text, in which <c>#</c> stands for many letters.</param>
    /// <param name="words">The reason.</param>
    [Theory]
    [InlineData("!startsub A\n!if $n > 0\n!includesub A\n!endif\n!endsub", "more than 32 files and parts stand inside each other")]
    [InlineData("!startsub A\n!$n = $n + 1\n!if $n < 31\n!includesub A\n!includesub A\n!endif\n!$n = $n - 1\n!endsub", "the text needs too much work to expand")]
    [InlineData("!startsub A\n!if 0\n#\n!endif\n!endsub\n!while 1\n!includesub A\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!startsub A\n$p()\n!endsub\n!procedure $p()\n!includesub A\n!endprocedure\n$p()", "more than 32 files and parts stand inside each other")]
    public void PreprocessorRun_PartsThatGrow_EndOnASmallStack(string text, string words)
    {
        text = "!$n = 1\n" + text.Replace("#", new string('x', 100_000), StringComparison.Ordinal);
        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(text, PlantUmlLimits.Default, token));
        Assert.Contains(words, Assert.IsType<PlantUmlException>(error).Message, StringComparison.Ordinal);
        Assert.InRange(bytes, 0, 1_000_000_000);
    }
}
