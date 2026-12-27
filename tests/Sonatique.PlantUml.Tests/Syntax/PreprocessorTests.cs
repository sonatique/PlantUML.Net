using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Syntax;

/// <summary>
///     Unit tests for the <c>Preprocessor</c> unit: framing, comments, continued lines, the supported directives, the
///     refusal of the unsupported ones, the limits and the location map.
/// </summary>
public class PreprocessorTests
{
    /// <summary>
    ///     Runs the preprocessor with the default limits.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="limits">The limits, or null for the defaults.</param>
    /// <returns>The preprocessed source.</returns>
    private static PreprocessedSource Run(string text, PlantUmlLimits? limits = null) =>
        Preprocessor.Run(text, limits ?? PlantUmlLimits.Default, CancellationToken.None);

    /// <summary>
    ///     Validates that a line of a block keeps the blanks at its end when a comment stands after them, as in PlantUML.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="expected">What is left of it.</param>
    [Theory]
    [InlineData("| a | /' x '/", "| a | ")]
    [InlineData("| a |/' x '/  ", "| a |")]
    [InlineData("| a |  /'''m'''/", "| a |  ")]
    [InlineData("| a | ", "| a | ")]
    [InlineData("| a |", "| a |")]
    public void PlantUmlPreprocessor_BlanksBeforeAComment_AreKeptInABlock(string line, string expected)
    {
        // (A line in which a variable is replaced keeps them too)
        var statements = Run($"!$v = \"a\"\nnote\n{line}\n{line.Replace("a", "$v", StringComparison.Ordinal)}\nend note").Block.Statements;
        Assert.Equal([expected, expected], SourceStatement.BlockLines(statements, 1, 3, "end note"));
    }

    /// <summary>
    ///     Gets the non-empty statement texts of a run.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <returns>The texts.</returns>
    private static List<string> Texts(PreprocessedSource source) =>
        [.. source.Block.Statements.Select(s => s.Text).Where(t => t.Length > 0)];

    /// <summary>
    ///     Validates that a text without a tag is one diagram with no tag.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_BareText_IsOneDiagram()
    {
        // Arrange / Act
        var source = Run("A -> B\nB -> C\n");

        // Assert
        Assert.Null(source.Block.Tag);
        Assert.Equal(["A -> B", "B -> C"], Texts(source));
    }

    /// <summary>
    ///     Validates that the first block is the diagram: text before it is ignored, its tag is read in lowercase and
    ///     located.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_StartUmlBlock_TakesItsContent()
    {
        // Arrange / Act
        var source = Run("intro text\n  @StartUml name\nA -> B\n@enduml\ntrailing\n");

        // Assert
        Assert.Equal("uml", source.Block.Tag);
        Assert.Equal(new PlantUmlLocation(2, 3), source.Block.Location);
        Assert.Equal(["A -> B"], Texts(source));
    }

    /// <summary>
    ///     Validates that a block without an end tag is a located syntax error.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_MissingEnd_ThrowsLocated()
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Run("\n@startuml\nA -> B\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, ex.Code);
        Assert.Equal(2, ex.Line);
        Assert.Contains("@enduml", ex.Hint, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a second block is refused at its start.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_SecondBlock_IsRefused()
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Run("@startuml\nA -> B\n@enduml\n@startuml\nC -> D\n@enduml\n@startuml\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.MultipleDiagrams, 4, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("the text holds more than one diagram", ex.Message);
    }

    /// <summary>
    ///     Validates that line comments and block comments over several lines are removed.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_Comments_AreRemoved()
    {
        // Arrange / Act
        var source = Run("' a comment\n  ' indented comment\nA -> B : hi\n/' block\nstill\n'/\nB -> C\n");

        // Assert
        Assert.Equal(["A -> B : hi", "B -> C"], Texts(source));
    }

    /// <summary>
    ///     Validates PlantUML's rules for <c>/'</c> and <c>'/</c> on one line: they mark a comment at the start or at the
    ///     end of a line, and they are text in the middle of it.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="expected">The statement, or null when the line is only a comment.</param>
    [Theory]
    [InlineData("A -> B : x /' y '/ z", "A -> B : x /' y '/ z")]
    [InlineData("A -> B : x /' y '/", "A -> B : x")]
    [InlineData("/' y '/ A -> B : x", "A -> B : x")]
    [InlineData("  /' y '/ A -> B : x /' z '/ ", null)]
    [InlineData("A -> B : x /' y '/ z /' w '/", "A -> B : x /' y '/ z")]
    [InlineData("A -> B : x /'''name-1'''/ z", "A -> B : x  z")]
    [InlineData("A -> B : x /'''a b'''/ z", "A -> B : x /'''a b'''/ z")]
    [InlineData("A -> B : x /' z", "A -> B : x /' z")]
    [InlineData("A -> B : it's '/", "A -> B : it's '/")]
    [InlineData("A -> B : x /' y '/\u00a0", "A -> B : x /' y '/")]
    [InlineData("\u00a0/' y '/ x", "/' y '/ x")]
    [InlineData("\u00a0/' y '/\u00a0", null)]
    [InlineData("'/ A -> B", null)]
    [InlineData("/' '/", null)]
    [InlineData("/'/", null)]
    public void PlantUmlPreprocessor_Run_CommentOnOneLine_IsRemovedAtItsEnds(string line, string? expected) =>
        Assert.Equal(expected is null ? ["C -> D"] : [expected, "C -> D"], Texts(Run(line + "\r\nC -> D")));

    /// <summary>
    ///     Validates that a comment over several lines lasts to the first line that ends with its closer.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_LongComment_EndsAtTheEndOfALine()
    {
        // Act
        var source = Run("A -> B\n/' one\ntwo '/ three\n' four '/  \nB -> C");

        // Assert
        Assert.Equal(["A -> B", "B -> C"], Texts(source));
        Assert.Equal(new PlantUmlLocation(5, 1), source.Block.Statements[1].Location);
    }

    /// <summary>
    ///     Validates that <c>!pragma</c> and <c>!assume</c> are statements, which are text in a text.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_PragmaAndAssume_AreStatements()
    {
        Assert.Equal(["!pragma teoz true", "!ASSUME  x", "A -> B"], Texts(Run("!$x = \"true\"\n!pragma teoz $x\n!ASSUME  x\nA -> B")));
    }

    /// <summary>
    ///     Validates that a commented-out diagram in a block comment over several lines before the real one does not
    ///     open the block: the real <c>@startuml</c> is the start, located on its own line.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_TagsInBlockCommentBeforeStart_AreIgnored()
    {
        // Arrange / Act
        var source = Run("/' old version\n@startuml\nX -> Y\n@enduml\n'/\n@startuml\nA -> B\n@enduml\n");

        // Assert
        Assert.Equal("uml", source.Block.Tag);
        Assert.Equal(new PlantUmlLocation(6, 1), source.Block.Location);
        Assert.Equal(["A -> B"], Texts(source));
    }

    /// <summary>
    ///     Validates that an <c>@enduml</c> inside a block comment within the diagram does not end it, and that the
    ///     statements after the comment keep their locations.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_EndInBlockCommentInsideDiagram_DoesNotEndIt()
    {
        // Arrange / Act
        var source = Run("@startuml\nA -> B\n/'\n@enduml\n'/\nB -> A\n@enduml\n");

        // Assert
        Assert.Equal(["A -> B", "B -> A"], Texts(source));
        var last = source.Block.Statements.Single(s => s.Text == "B -> A");
        Assert.Equal((6, 1), (last.Location.Line, last.Location.Column));
    }

    /// <summary>
    ///     Validates that tags in block comments on one line are not tags (before, inside, and after the diagram), and
    ///     that a block comment opened on the <c>@startuml</c> line hides the <c>@enduml</c> inside it.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_TagsInOneLineBlockComments_AreIgnored()
    {
        // Arrange / Act
        var source = Run("/' @startuml '/\n@startuml\nA -> B\n  /' @enduml '/\nB -> C\n@enduml\n/' @startuml '/\n");
        var opened = Run("@startuml /' title\n@enduml\n'/\nA -> B\n@enduml\n");

        // Assert
        Assert.Equal(new PlantUmlLocation(2, 1), source.Block.Location);
        Assert.Equal(["A -> B", "B -> C"], Texts(source));
        Assert.Equal(["A -> B"], Texts(opened));
        Assert.Equal(new PlantUmlLocation(4, 1), opened.Block.Statements.Single(s => s.Text == "A -> B").Location);
    }

    /// <summary>
    ///     Validates that tags after the apostrophe of a line comment are not tags (before, inside, and after the
    ///     diagram).
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_TagsInLineComments_AreIgnored()
    {
        // Arrange / Act
        var source = Run("' @startuml\n@startuml\nA -> B\n  ' @enduml\nB -> C\n@enduml\n' @startuml\n");

        // Assert
        Assert.Equal(new PlantUmlLocation(2, 1), source.Block.Location);
        Assert.Equal(["A -> B", "B -> C"], Texts(source));
    }

    /// <summary>
    ///     Validates that a block comment that is never closed, which holds everything after its start, is a syntax
    ///     error at that start, with and without tags.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the comment.</param>
    /// <param name="column">The column of the comment.</param>
    [Theory]
    [InlineData("@startuml\nA -> B\n/' open\n@enduml\n", 3, 1)]
    [InlineData("@startuml\nA -> B\n  /' block\nend '/ B -> A\n@enduml\n", 3, 3)]
    [InlineData("@startuml /' x\nA -> B\n@enduml\n", 1, 11)]
    [InlineData("/' x\n@startuml\nA -> B\n@enduml\n", 1, 1)]
    [InlineData("A -> B\n/' block\nend '/ B -> A", 2, 1)]
    [InlineData("A -> B\n/' one\n'/\n\t/'", 4, 2)]
    public void PlantUmlPreprocessor_Run_CommentWithoutEnd_IsRefusedAtItsStart(string text, int line, int column)
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Run(text));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.SyntaxError, "the comment that starts here with /' has no end"), (ex.Code, ex.Message));
        Assert.Equal((line, column), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that an open comment after the diagram takes nothing away.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_CommentWithoutEndAfterTheDiagram_IsPassedOver() =>
        Assert.Equal(["A -> B"], Texts(Run("@startuml\nA -> B\n@enduml\n/' x\n@startuml")));

    /// <summary>
    ///     Validates that a trailing backslash joins a line with the next one, keeping the location of every character.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_Continuation_JoinsLinesWithLocations()
    {
        // Arrange / Act
        var source = Run("A -> B : first \\\n  second\n");
        var statement = source.Block.Statements.Single(s => s.Text.Length > 0);

        // Assert
        Assert.Equal("A -> B : first   second", statement.Text);
        var second = statement.Text.IndexOf("second", StringComparison.Ordinal);
        Assert.Equal(new PlantUmlLocation(2, 3), statement.Locate(second));
        Assert.Equal((1, 1), (statement.Location.Line, statement.Location.Column));
    }

    /// <summary>
    ///     Validates that a line continues on the next one only when nothing stands after its backslash, not even a blank,
    ///     as in PlantUML. Otherwise the next statement would be lost in the text of this one.
    /// </summary>
    /// <param name="end">What stands after the backslash.</param>
    /// <param name="isJoined">Whether the next line belongs to this one.</param>
    [Theory]
    [InlineData("", true)]
    [InlineData("\r", true)]
    [InlineData("/' c '/", true)]
    [InlineData(" ", false)]
    [InlineData("\t", false)]
    [InlineData("\u00a0", false)]
    [InlineData(" \r", false)]
    [InlineData(" /' c '/", false)]
    public void PlantUmlPreprocessor_Run_BlankAfterTheBackslash_EndsTheLine(string end, bool isJoined)
    {
        Assert.Equal(isJoined ? ["A -> B : a B -> A : b"] : ["A -> B : a \\", "B -> A : b"], Texts(Run($"A -> B : a \\{end}\nB -> A : b\n")));
        Assert.Equal(isJoined ? ["note left", "a b", "end note"] : ["note left", "a \\", "b", "end note"], Texts(Run($"note left\na \\{end}\nb\nend note\n")));
    }

    /// <summary>
    ///     Validates that a macro replaces whole words only, once, and stops after <c>!undef</c>.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_Define_SubstitutesWholeWords()
    {
        // Arrange / Act
        var source = Run("!define Web Website\nClient -> Web : Webmaster\n!undef Web\nClient -> Web\n");

        // Assert
        Assert.Equal(["Client -> Website : Webmaster", "Client -> Web"], Texts(source));
    }

    /// <summary>
    ///     Validates that the names in the value of a macro are replaced when its line is read, as in PlantUML, so a macro
    ///     can name its own older value; a text in quotes stays as written.
    /// </summary>
    /// <param name="lines">The directives.</param>
    /// <param name="text">The text after them.</param>
    /// <param name="expected">The text that is drawn.</param>
    [Theory]
    [InlineData("!define VERSION 1.2\n!define TITLE Product VERSION", "TITLE", "Product 1.2")]
    [InlineData("!$version = \"1.2\"\n!define TITLE Product $version\n!$version = \"2\"", "TITLE", "Product 1.2")]
    [InlineData("!define TITLE Product VERSION\n!define VERSION 1.2", "TITLE", "Product VERSION")]
    [InlineData("!define S S x\n!define S S y", "S", "S x y")]
    [InlineData("!$b = \" b \"\n!define Q a$b", "|Q|", "|a b |")]
    [InlineData("!define Q \u00a0a\u00a0", "|Q|", "|\u00a0a|")]
    [InlineData("!define Q \u2003\u202fa", "|Q|", "|\u202fa|")]
    [InlineData("!$b = \"b\"\n!$a = $b\n!$c = \"x $b\"\n!$b = \"d\"", "$a $c", "b x $b")]
    [InlineData("!define P 5\n!$a = $P", "$a", "5")]
    public void PlantUmlPreprocessor_Run_ValueOfADefine_IsReadAtItsLine(string lines, string text, string expected) =>
        Assert.Equal(["A -> B : " + expected], Texts(Run($"{lines}\nA -> B : {text}\n")));

    /// <summary>
    ///     Validates that <c>!undef</c> takes a variable or a macro away. As in PlantUML, a name with a dollar sign and
    ///     without is the same variable.
    /// </summary>
    /// <param name="lines">The directives.</param>
    /// <param name="expected">What is left of <c>$x x</c>.</param>
    [Theory]
    [InlineData("!$x = \"v\"\n!undef $x", "$x x")]
    [InlineData("!$x = \"v\"\n!undef x", "$x x")]
    [InlineData("!define x v\n!undef $x", "$x x")]
    [InlineData("!define x v\n!undef x y", "$x x")]
    [InlineData("!$x = \"v\"\n!undef y", "v x")]
    [InlineData("!$x = \"v\"\n!define x w", "w x")]
    [InlineData("!define x v\n!$x ?= \"w\"", "$v v")]
    public void PlantUmlPreprocessor_Run_Undef_TakesTheNameAway(string lines, string expected) =>
        Assert.Equal(["A -> B : " + expected], Texts(Run($"{lines}\nA -> B : $x x\n")));

    /// <summary>
    ///     Validates that macros that double the one before are refused before they fill the memory, also blank ones.
    /// </summary>
    /// <param name="value">The value of the first.</param>
    [Theory]
    [InlineData("0123456789")]
    [InlineData("$blanks")]
    public void PlantUmlPreprocessor_Run_DefinesThatDouble_AreRefused(string value)
    {
        // Arrange
        var text = $"!$blanks = \"          \"\n!define A0 {value}\n" + string.Concat(Enumerable.Range(1, 40).Select(i => $"!define A{i} A{i - 1} A{i - 1}\n")) + "A -> B\n";

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => Run(text));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.Equal("the values of the '!define' lines are together longer than the limit of 50000 characters", ex.Message);
        Assert.Equal((14, 13), (ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that one value that grows over the limit is refused at its line, with the words of that limit.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_LongValueOfADefine_IsRefusedAtItsLine()
    {
        var ex = Assert.Throws<PlantUmlException>(() => Run($"!define A {new string('a', 30_000)}\n!define B A A\nC -> D : B\n"));

        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 2, 11), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("the values of the '!define' lines are together longer than the limit of 50000 characters", ex.Message);
    }

    /// <summary>
    ///     Validates the variables: quoted texts, numbers, other variables, and the conditional assignment.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_Variables_AreSubstituted()
    {
        // Arrange / Act
        var source = Run("!$who = \"Alice\"\n!$n = 3\n!$copy = $who\n!$who ?= \"Bob\"\n!$new ?= 'Carol'\n$who -> $new : $n $copy $unknown\n");

        // Assert
        Assert.Equal(["Alice -> Carol : 3 Alice $unknown"], Texts(source));
    }

    /// <summary>
    ///     Validates where a name is replaced beside other letters: a variable everywhere, and a macro as a whole word,
    ///     which a line break may precede.
    /// </summary>
    /// <param name="text">The text after <c>!$x = "v"</c>, <c>!$xy = "w"</c>, <c>!define X m</c> and <c>!define new k</c>.</param>
    /// <param name="expected">The text that is drawn.</param>
    [Theory]
    [InlineData("a$x", "av")]
    [InlineData("$x$xy$x", "vwv")]
    [InlineData("5$x", "5v")]
    [InlineData(@"a\n$x", @"a\nv")]
    [InlineData("$x_1 $xé $xyz", "$x_1 $xé $xyz")]
    [InlineData(@"a\nX", @"a\nm")]
    [InlineData(@"a\\nX", @"a\\nm")]
    [InlineData(@"a\new", @"a\k")]
    [InlineData(@"a\nXa", @"a\nXa")]
    [InlineData("aX Xa X1 _X éX Xé", "aX Xa X1 _X éX Xé")]
    [InlineData("$xX X$x", "$xX mv")]
    [InlineData("$X %X a$X $$x $Xa", "$m %m a$m $v $Xa")]
    [InlineData("$x##a X##a a##$x a##X ##$x##b", "va ma av am vb")]
    [InlineData("$x##$x $x####$x $x#a a#$x a##b", "vv vv v#a a#v a##b")]
    [InlineData("$x\U0001F642 X\U0001F642 \U0001F642X \U0001F642$x", "$x\U0001F642 X\U0001F642 \U0001F642X \U0001F642v")]
    public void PlantUmlPreprocessor_Run_NameBesideLetters_IsReplacedAsInPlantUml(string text, string expected) =>
        Assert.Equal(["A -> B : " + expected], Texts(Run($"!$x = \"v\"\n!$xy = \"w\"\n!define X m\n!define new k\nA -> B : {text}\n")));

    /// <summary>
    ///     Validates that a percent sign before a name that is no built-in function of PlantUML is a text.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("a%foo()b")]
    [InlineData("%foo(1) %5(x)")]
    [InlineData("f(%s) %d(x)")]
    [InlineData("%UPPER(\"b\")")]
    [InlineData("%upper (\"b\")")]
    public void PlantUmlPreprocessor_Run_NoFunction_IsAText(string text) => Assert.Equal(["A -> B : " + text], Texts(Run($"A -> B : {text}\n")));

    /// <summary>
    ///     Validates that the value of an expression (V1) and the mark of a function (R19) stand in the text.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_ExpressionAndFunction_AreReplaced() =>
        Assert.Equal(["B -> C : 3 a\uE100b"], Texts(Run("!$sum = 1 + 2\nB -> C : $sum a%newline()b")));

    /// <summary>
    ///     Validates that a substituted character is located at the name it replaces.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_Substitution_LocatesInsertedText()
    {
        // Arrange / Act
        var source = Run("!$who = \"Alice\"\nX -> $who\n");
        var statement = source.Block.Statements.Single(s => s.Text.Length > 0);

        // Assert
        Assert.Equal("X -> Alice", statement.Text);
        Assert.Equal(new PlantUmlLocation(2, 6), statement.Locate(7));
    }

    /// <summary>
    ///     Validates that an unsupported directive is refused at its line: a macro with parameters, a block, a function, a
    ///     theme, and a built-in function.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="code">The code.</param>
    /// <param name="column">The column.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("!define F(x) x", PlantUmlDiagnosticCodes.PreprocessorUnsupported, 1, "the macro 'F' has parameters, which are not supported")]
    [InlineData("!if %true()", PlantUmlDiagnosticCodes.PreprocessorUnsupported, 1, "the preprocessor directive '!if' is not supported")]
    [InlineData("!function $f()", PlantUmlDiagnosticCodes.PreprocessorUnsupported, 1, "the preprocessor directive '!function' is not supported")]
    [InlineData("!theme cerulean", PlantUmlDiagnosticCodes.ThemeUnsupported, 1, "'!theme' is not supported")]
    [InlineData("B -> C : %date()", PlantUmlDiagnosticCodes.PreprocessorUnsupported, 10, "the built-in function '%date()' is not supported (the drawing would change with the time)")]
    [InlineData("!define X a %date()", PlantUmlDiagnosticCodes.PreprocessorUnsupported, 13, "the built-in function '%date()' is not supported (the drawing would change with the time)")]
    public void PlantUmlPreprocessor_Run_UnsupportedDirective_IsRefused(string line, string code, int column, string reason)
    {
        // Arrange / Act
        var ex = Assert.Throws<PlantUmlException>(() => Run("A -> B\n" + line + "\n!endif\n"));

        // Assert
        Assert.Equal((code, 2, column, reason), (ex.Code, ex.Line, ex.Column, ex.Message));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates the size limits: the original text (four times the limit) and the statements after substitution.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_Run_SizeOverLimit_IsRefused()
    {
        // Arrange
        var limits = new PlantUmlLimits { MaxTextSize = 40 };
        var comments = string.Concat(Enumerable.Repeat("'c\n", 10));
        var growing = "!define X 0123456789012345678901234567890123456789\nA -> B : X\n";

        // Act / Assert: comments do not count, a text over four times the limit is refused, growth is counted
        Assert.Equal(["A -> B"], Texts(Run(comments + "A -> B\n", limits)));
        Assert.All([new string(' ', 161), growing], text =>
        {
            var ex = Assert.Throws<PlantUmlException>(() => Run(text, limits));
            Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 0, 0), (ex.Code, ex.Line, ex.Column));
            Assert.Contains("the limit of 40 characters", ex.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("PlantUmlLimits", ex.Message, StringComparison.Ordinal);
        });
    }

    /// <summary>
    ///     Validates the line table: every line ending, and columns in UTF-16 code units.
    /// </summary>
    [Fact]
    public void PlantUmlPreprocessor_SourceLines_LocatesEveryLineEnding()
    {
        // Arrange
        var lines = new SourceLines("a\r\nb\rc\nd");

        // Act / Assert
        Assert.Equal(4, lines.Count);
        Assert.Equal(new PlantUmlLocation(2, 1), lines.Locate(3));
        Assert.Equal(new PlantUmlLocation(3, 1), lines.Locate(5));
        Assert.Equal(new PlantUmlLocation(4, 1), lines.Locate(7));
        Assert.Equal("b", lines.LineText(1));
    }
}
