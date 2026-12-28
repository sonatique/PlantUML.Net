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
    [InlineData("!startsub A\nx\n!endsub\n!startsub a\ny\n!endsub\n!includesub A", "x|y|x")]
    [InlineData("!$n = \"A\"\n!startsub A\nx\n!endsub\n!includesub $n", "x|x")]
    [InlineData("a\n!startsub 5\n' c\n!endsub\nb\n!includesub 5\nc", "a|b|c")] // (a part without lines does not end the text, as it does in PlantUML)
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
    /// <param name="text">The text, in which <c>#</c> stands for many letters, <c>~</c> for many lines, and <c>*</c> for many includes of a part.</param>
    /// <param name="words">The reason.</param>
    [Theory]
    [InlineData("!startsub A\n!if $n > 0\n!includesub A\n!endif\n!endsub", "more than 32 files and parts stand inside each other")]
    [InlineData("!startsub A\n!$n = $n + 1\n!if $n < 31\n!includesub A\n!includesub A\n!endif\n!$n = $n - 1\n!endsub", "the text needs too much work to expand")]
    [InlineData("!startsub A\n!if 0\n#\n!endif\n!endsub\n!while 1\n!includesub A\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!if 0\n!startsub A\n/' '/ /' x\n~z'/\n!endsub\n!endif\n!while 1\n!includesub A\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!startsub A\n!endsub\n!while 1\n*!endwhile", "the text needs too much work to expand")]
    [InlineData("!if 0\n!startsub A\n!if 0\n*****!endif\n!endsub\n!endif\n!while 1\n!includesub A\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!startsub A\n$p()\n!endsub\n!procedure $p()\n!includesub A\n!endprocedure\n$p()", "more than 32 files and parts stand inside each other")]
    public void PreprocessorRun_PartsThatGrow_EndOnASmallStack(string text, string words)
    {
        text = "!$n = 1\n" + text
            .Replace("#", new string('x', 100_000), StringComparison.Ordinal)
            .Replace("~", string.Concat(Enumerable.Repeat("a\n", 45_000)), StringComparison.Ordinal)
            .Replace("*", string.Concat(Enumerable.Repeat("!includesub A\n", 200)), StringComparison.Ordinal);
        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(text, PlantUmlLimits.Default, token));
        Assert.Contains(words, Assert.IsType<PlantUmlException>(error).Message, StringComparison.Ordinal);
        Assert.InRange(bytes, 0, 1_000_000_000);
    }

    /// <summary>The files for the tests of includes.</summary>
    private static readonly Dictionary<string, string> Files = new(StringComparer.Ordinal)
    {
        ["a.puml"] = "a $x\n",
        ["A.puml"] = "large\n",
        ["set.puml"] = "!$x = 2\n!function $f($v) return $v + 1\n!define M(v) <v>\n!startsub P\np $x\n!endsub\n",
        ["blocks.puml"] = "@startuml\nzero\n@enduml\n@startuml(id=one)\n!$only = 5\none\n!startsub P\ntwo $only \\\nthree\n!endsub\n!startsub E\n' c\n!endsub\n@enduml\n",
        ["sub/a.puml"] = "sub a\n!include b.puml\n!include ../a.puml\n!procedure $late()\n!include b.puml\n!endprocedure\n",
        ["sub/b.puml"] = "sub b\n",
        ["b.puml"] = "b\n",
        ["we!rd.puml"] = "w\n",
        ["open.puml"] = "!if 0\n",
        ["close.puml"] = "!endif\n",
        ["empty.puml"] = "",
        ["while.puml"] = "!while 1\n",
        ["json.puml"] = "x\n!$o = [1,\n!while 1\n!endwhile\n",
        ["end.puml"] = "!endwhile\n",
        ["loop.puml"] = "!startsub L\n!$i = 0\n!while $i < 3\n!$i = $i + 1\ni $i\n!endwhile\n!endsub\n",
        ["return.puml"] = "x\n!return 1\n",
        ["bad.puml"] = "x\n  !assert 0\n",
        ["sub/bad.puml"] = "x\ny\n !include ../bad.puml\n",
        ["bom.puml"] = "\ufeff---\nname: x\n---\nx\n",
        ["cycle.puml"] = "x\n!include cycle.puml\ny\n",
        ["self.puml"] = "!include_many self.puml\n",
        ["deep.puml"] = "!$n = $n + 1\n!if $n < $most\n!include_many deep.puml\n!else\nx $n\n!endif\n",
        ["sub/part.puml"] = "!startsub Q\n!include_many b.puml\n!endsub\n!includesub Q\n",
    };

    /// <summary>
    ///     Validates what an include gives: the lines of the file in its place, with the same variables, functions, parts and
    ///     conditions before and after it (I1 to I14, I19, C10).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The lines of the diagram.</param>
    [Theory]
    [InlineData("!$x = 1\n!include a.puml\ny", "a 1|y")] // I1
    [InlineData("!include set.puml\nx $x $f(2) M(3)\n!includesub P", "p 2|x 2 3 <3>|p 2")]
    [InlineData("!$x = 1\n!include a.puml\n!include ./a.puml\n!include .\\a.puml\n!include x/../a.puml", "a 1")] // I2
    [InlineData("!$x = 1\n!include a.puml\n!$x = 2\n!include_many a.puml\n!include a.puml", "a 1|a 2")] // I3
    [InlineData("!$x = 1\n!include_many a.puml\n!include a.puml", "a 1")]
    [InlineData("!$x = 1\n!include_once a.puml\n!include a.puml", "a 1")] // I4
    [InlineData("!$x = 1\n!includeurl a.puml\n!include a.puml", "a 1")] // I5
    [InlineData("!include blocks.puml\n!include blocks.puml!0\n!include blocks.puml!00\n!include blocks.puml!1\n!include blocks.puml!one", "zero|zero|zero|one|two 5 three|one|two 5 three")] // I6, I7
    [InlineData("!$x = 1\n!include a.puml!7\n!include a.puml!\n!include a.puml", "a 1|a 1|a 1")]
    [InlineData("!include we!rd.puml!1", "w")]
    [InlineData("!$x = 1\n!include sub/a.puml\n$late()", "sub a|sub b|a 1|b")] // I10
    [InlineData("!$d = \"sub\"\n!$n = 1\n!include $d/b.puml\n!include blocks.puml!$n", "sub b|one|two 5 three")] // I12
    [InlineData("!function $f() return \"b\"\n!include $f().puml\n!include %lower(\"B.PUML\")", "b")]
    [InlineData("!include a.puml\n!include A.puml", "a $x|large")] // I22
    [InlineData("!include_many empty.puml\n!include_many empty.puml\nx", "x")]
    [InlineData("!include open.puml\nlost\n!endif\nx\n!if 0\n!include nothing\n!include close.puml\n!endif\ny", "x|y")] // C10
    [InlineData("!if 1\n!include close.puml\nx", "x")]
    [InlineData("!include cycle.puml", "x|y")] // I11
    [InlineData("!include bom.puml", "x")]
    [InlineData("note over A\n  !include b.puml\nend note", "note over A|b|end note")] // I19
    [InlineData("!procedure $p($x)\n!include_many a.puml\n!endprocedure\n$p(1)\n$p(2)", "a 1|a 2")]
    [InlineData("!function $f()\nx\n!include b.puml\n!return 1\n!endfunction\ny $f()", "b|y 1")]
    [InlineData("!startsub Q\n!include_many b.puml\n!endsub\n!includesub Q", "b|b")]
    [InlineData("!include sub/part.puml\n!includesub Q", "sub b|sub b|b")]
    [InlineData("!$n = 0\n!$most = 32\n!include deep.puml", "x 32")]
    [InlineData("!includesub blocks.puml!P\n!include_once blocks.puml\n!includesub ./blocks.puml!P\n!includesub blocks.puml!E\nx", "two $only three|zero|two $only three|x")] // P3
    [InlineData("!includesub loop.puml!L", "i 1|i 2|i 3")] // (the lines of the part alone are a text, so its loop can go back)
    [InlineData("!includeurlx a\n!include_x a\n! include a", "!includeurlx a|!include_x a|! include a")]
    [InlineData("!include a.puml /' c '/ ", "a $x")]
    public void PreprocessorRun_Include_GivesTheLinesOfTheFile(string text, string expected) =>
        Assert.Equal(expected.Split('|'), Run(text, include: Files.GetValueOrDefault).Select(s => s.Text));

    /// <summary>
    ///     Validates the refusals of an include, at its place, and those in a file: at the place of the outermost include,
    ///     with the file and the place in it in the message.
    /// </summary>
    /// <param name="text">The text, which stands from line 2 on.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">Its column.</param>
    /// <param name="message">The message.</param>
    [Theory]
    [InlineData("x\n !include no.puml", 3, 2, "'no.puml' is not there, or may not be read")] // I14
    [InlineData("!include \"a.puml\"", 2, 1, "'\"a.puml\"' is not there, or may not be read")] // I13
    [InlineData("!include a.puml ' c", 2, 1, "'a.puml ' c' is not there, or may not be read")]
    [InlineData("!include sub", 2, 1, "'sub' is not there, or may not be read")] // I24
    [InlineData("!include", 2, 9, "the '!include' has no name")]
    [InlineData("!include_many /' c '/", 2, 22, "the '!include_many' has no name")]
    [InlineData("!INCLUDE a.puml", 2, 1, "'!INCLUDE' is not written in small letters")]
    [InlineData("!include a.puml\n!include_once ./a.puml", 3, 1, "'a.puml' is included already")]
    [InlineData("!include_once a.puml\n!include_once a.puml", 3, 1, "'a.puml' is included already")]
    [InlineData("!include blocks.puml!2", 2, 1, "'blocks.puml' has no diagram '2'")]
    [InlineData("!include blocks.puml !1", 2, 1, "'blocks.puml ' is no name that a diagram can include")]
    [InlineData("!include http://example.org/x!0", 2, 1, "'http://example.org/x' is no name that a diagram can include")]
    [InlineData("!includesub C:/x!A", 2, 1, "'C:/x' is no name that a diagram can include")]
    [InlineData("!include !1", 2, 1, "'' is no name that a diagram can include")]
    [InlineData("!include <C4/C4_Context>", 2, 1, "'!include <C4/C4_Context>' is not supported yet: the library brings no files")]
    [InlineData("!includesub <C4/C4>!A", 2, 1, "'!includesub <C4/C4>' is not supported yet: the library brings no files")]
    [InlineData("!includedef a.puml", 2, 1, "'!includedef' is not supported")]
    [InlineData("!import a.zip", 2, 1, "'!import' is not supported")]
    [InlineData("!theme plain", 2, 1, "'!theme' is not supported")]
    [InlineData("!includesub blocks.puml!X", 2, 1, "'blocks.puml' has no part 'X'")]
    [InlineData("!includesub blocks.puml!P!1", 2, 1, "'blocks.puml' has no part 'P!1'")]
    [InlineData("!includesub P", 2, 13, "there is no part 'P' before this line")]
    [InlineData("!include while.puml\n!endwhile", 2, 1, "in 'while.puml', line 1, column 1: the '!while' has no '!endwhile'")]
    [InlineData("!include json.puml\n]", 2, 1, "in 'json.puml', line 2, column 7: the JSON value that starts here is still open, and the loops go back more than 999 times (line 4 of 'json.puml')")]
    [InlineData("!while 1\n!include end.puml\n!endwhile", 3, 1, "in 'end.puml', line 1, column 1: no '!while' is open for this '!endwhile'")]
    [InlineData("!include loop.puml", 2, 1, "in 'loop.puml', line 6, column 1: a loop cannot go back in a '!startsub' part, or into one")]
    [InlineData("!function $f()\n!include return.puml\n!return 2\n!endfunction\nx $f()", 3, 1, "in 'return.puml', line 2, column 1: a '!return' stands only in a function")]
    [InlineData("!include bad.puml", 2, 1, "in 'bad.puml', line 2, column 3: the '!assert' does not hold")] // E2
    [InlineData("!procedure $p()\n  !include sub/bad.puml\n!endprocedure\nx\n$p()", 3, 3, "in 'bad.puml', line 2, column 3: the '!assert' does not hold")]
    [InlineData("!include open.puml\nx", 2, 1, "in 'open.puml', line 1, column 1: the '!if' has no '!endif'")]
    [InlineData("!$n = 0\n!$most = 33\n!include deep.puml", 4, 1, "in 'deep.puml', line 3, column 1: more than 32 files and parts stand inside each other")]
    [InlineData("!include a%chr(65007)b.puml", 2, 1, "'a\ufffdb.puml' is no name that a diagram can include")]
    [InlineData("!includesub a%chr(65007)b", 2, 13, "there is no part 'a\ufffdb' before this line")]
    [InlineData("!include self.puml", 2, 1, "in 'self.puml', line 1, column 1: more than 32 files and parts stand inside each other")]
    public void PreprocessorRun_IncludeWithAMistake_IsRefused(string text, int line, int column, string message)
    {
        var ex = Refused($"' c\n{text}", include: Files.GetValueOrDefault);
        Assert.Equal((line, column, message), (ex.Line, ex.Column, ex.Message));
        Assert.NotNull(ex.Hint);
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    ///     Validates that the function gets the name that a value has with its values replaced, and never one that is too
    ///     long.
    /// </summary>
    [Fact]
    public void PreprocessorRun_LongName_IsNeverAskedFor()
    {
        var asked = new List<string>();
        Assert.Contains("is longer than 1000 characters", Refused($"!$x = \"{new string('x', 990)}\"\n!include $x/$x!1", include: Ask).Message, StringComparison.Ordinal);
        Assert.Contains("is longer than 1000 characters", Refused($"!includesub {new string('x', 1_001)}", include: Ask).Message, StringComparison.Ordinal);
        Assert.Empty(asked);
        Assert.Contains($"'{new string('x', 57)}...' is not there", Refused($"!include {new string('x', 1_000)}", include: Ask).Message, StringComparison.Ordinal);
        Assert.Equal([new string('x', 1_000)], asked);

        string? Ask(string name)
        {
            asked.Add(name);
            return null;
        }
    }

    /// <summary>
    ///     Validates the limits of decision 8: 100 names, and four times the length of a diagram for the text and all its
    ///     files, each counted once.
    /// </summary>
    [Fact]
    public void PreprocessorRun_FilesOverTheLimit_AreRefusedAtTheInclude()
    {
        const string Loop = "!$i = 0\n!while $i < {0}\n!$i = $i + 1\n!include f$i\n!endwhile\nx";
        Assert.Equal("x", Assert.Single(Run(string.Format(null, Loop, 100), include: _ => string.Empty)).Text);
        var many = Refused(string.Format(null, Loop, 101), include: _ => string.Empty);
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 4, 1, "the diagram asks for more than 100 files"), (many.Code, many.Line, many.Column, many.Message));

        const string Twice = "!include a\n!include_many a\n!include b\nx";
        var limits = new PlantUmlLimits { MaxTextSize = 100 };
        Assert.Equal("x", Assert.Single(Run(Twice, limits, name => Comment(name == "a" ? 300 : 100 - Twice.Length))).Text);
        var large = Refused(Twice, limits, name => Comment(name == "a" ? 300 : 101 - Twice.Length));
        Assert.Equal(
            (PlantUmlDiagnosticCodes.LimitExceeded, 3, 1, "with 'b' the diagram and its files are longer than 4 times the limit of 100 characters"),
            (large.Code, large.Line, large.Column, large.Message));

        static string Comment(int length) => "'" + new string('c', length - 1);
    }

    /// <summary>
    ///     Validates that a text whose files make much work ends on a small stack with little memory, though the text is
    ///     short.
    /// </summary>
    /// <param name="text">The text, in which <c>#</c> stands for many folders, and <c>~</c> for a way into one and out again, many times.</param>
    /// <param name="words">The reason.</param>
    [Theory]
    [InlineData("!include #far", "the text needs too much work to expand")]
    [InlineData("!$x = \"~x\"\n!include near", "the text needs too much work to expand")]
    [InlineData("!include twice", "the text needs too much work to expand")]
    [InlineData("!include_many long\n!while 1\n!include_many long\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!while 1\n!include_many lines\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!while 1\n!include_many lines!1\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!while 1\n!includesub lines!A\n!endwhile", "the text needs too much work to expand")]
    [InlineData("!while 1\n!include_many empty\n!endwhile", "the loops go back more than 999 times")]
    [InlineData("!while 1\n!include long\n!endwhile", "the loops go back more than 999 times")]
    [InlineData("!$i = 0\n!while $i < 1000\n!$i = $i + 1\n!include f$i\n!endwhile", "the diagram asks for more than 100 files")]
    [InlineData("!procedure $p()\n!include_many call\n!endprocedure\n$p()", "more than 32 files and parts stand inside each other")]
    [InlineData("!include_many down/deep", "more than 32 files and parts stand inside each other")]
    public void PreprocessorRun_FilesThatGrow_EndOnASmallStack(string text, string words)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["twice"] = "!$n = $n + 1\n!if $n < 31\n!include_many twice\n!include_many twice\n!endif\n!$n = $n - 1\n",
            ["long"] = "'" + new string('c', 190_000),
            ["lines"] = $"@startuml\n@enduml\n@startuml\n{string.Concat(Enumerable.Repeat("'\n", 40_000))}!startsub A\n!endsub\n@enduml",
            ["empty"] = string.Empty,
            ["call"] = "$p()",
            ["near"] = $"!while 1\n{string.Concat(Enumerable.Repeat("!include $x\n", 1_000))}!endwhile",
        };
        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(
            "!$n = 1\n" + text.Replace("#", string.Concat(Enumerable.Repeat("a/", 490)), StringComparison.Ordinal).Replace("~", string.Concat(Enumerable.Repeat("a/../", 196)), StringComparison.Ordinal),
            PlantUmlLimits.Default,
            token,
            name => name.EndsWith("deep", StringComparison.Ordinal) ? "!include_many down/deep"
                : name.EndsWith("far", StringComparison.Ordinal) ? $"!while 1\n{string.Concat(Enumerable.Repeat("!include b\n", 1_000))}!endwhile"
                : files.GetValueOrDefault(name, string.Empty)));
        Assert.Contains(words, Assert.IsType<PlantUmlException>(error).Message, StringComparison.Ordinal);
        Assert.InRange(bytes, 0, 1_000_000_000);
    }
}
