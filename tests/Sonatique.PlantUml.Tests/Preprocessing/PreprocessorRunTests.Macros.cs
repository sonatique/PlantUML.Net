using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <content>
///     The macros with parameters of a text.
/// </content>
public partial class PreprocessorRunTests
{
    /// <summary>Macros for the tests of calls, in the lines 1 to 9.</summary>
    private const string Macros = """
        !define P(a) [a]
        !define Q(a, b=7) <a-b>
        !definelong BOTH(a)
        A -> B : a
        B -> A : a
        !enddefinelong
        !definelong ONE(a)
        {a}
        !enddefinelong

        """;

    /// <summary>
    ///     Validates that a text that only looks like a call stays as it is written (M3, M15, M16).
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("P (1)")]
    [InlineData("p(1)")]
    [InlineData("PP(1)")]
    [InlineData("xP(1)")]
    [InlineData("5P(1)")]
    [InlineData("_P(1)")]
    [InlineData("P")]
    [InlineData("P[1]")]
    [InlineData("BOTH")]
    [InlineData("xBOTH(1)")]
    [InlineData("BOTH (1)")]
    public void PreprocessorRun_TextThatLooksLikeAMacro_IsText(string text) =>
        Assert.Equal($"A : {text}", Assert.Single(Run($"{Macros}A : {text}")).Text);

    /// <summary>
    ///     Validates that a line that gives a macro a name with a <c>$</c> declares none, and is a text as in PlantUML.
    /// </summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData("!define $M(a) x")]
    [InlineData("!definelong $M(a)")]
    public void PreprocessorRun_MacroWithADollar_IsText(string line) =>
        Assert.Equal([line, "$M(1)"], Run($"{line}\n$M(1)").Select(s => s.Text));

    /// <summary>
    ///     Validates that a text behind the call of a macro with several lines is refused at its place, because PlantUML
    ///     loses it (M11): behind the call itself, and behind one in another macro. With one line the text stays (M10).
    /// </summary>
    [Fact]
    public void PreprocessorRun_MacroOfSeveralLines_WithTextAfterIt_IsRefused()
    {
        foreach (var (text, line, column, tail) in new[]
        {
            ("A : BOTH(5) tail", 10, 13, "tail"), ("BOTH(1)BOTH(2)", 10, 8, "BOTH(2)"), ("  BOTH(1) .", 10, 11, "."),
            ("!define M(a) BOTH(a) x\n\nC : M(1)", 10, 22, "x"), ("!definelong M(a)\nBOTH(a)-\n!enddefinelong\nM(1)", 11, 8, "-"),
        })
        {
            var ex = Refused(Macros + text);
            Assert.Equal((line, column, $"the text '{tail}' cannot stand behind the call of 'BOTH', which has several lines"), (ex.Line, ex.Column, ex.Message));
            Assert.NotNull(ex.Hint);
        }

        Assert.Equal(["A : A -> B : 5|", "B -> A : 5|"], Run(Macros + "A : BOTH(5) \t").Select(s => $"{s.Text}{s.Trail}|"));
        Assert.Equal("A : {5} tail {6}", Assert.Single(Run(Macros + "A : ONE(5) tail ONE(6)")).Text);

        // (what stands beside a call goes by the one that is called, and not by another one with its name)
        const string Two = "!define L(a) <a>\n!definelong L(a, b)\nB : a\nC : b\n!enddefinelong\n!procedure G($a)\nB : $a\nC : $a\n!endprocedure\n!define G(a, b) <a>\n";
        Assert.Equal("A : <1> tail", Assert.Single(Run(Two + "A : L(1) tail")).Text);
        Assert.Equal("the text 'tail' cannot stand behind the call of 'L', which has several lines", Refused(Two + "A : L(1, 2) tail").Message);
        Assert.Equal(["A : B : x", "C : x tail"], Run(Two + "A : G(\"x\") tail").Select(s => s.Text));

        // (PlantUML keeps it here)
        Assert.Equal(["A : A -> B : 5", "B -> A : 5 tail"], Run(Macros + "A : %invoke_procedure(\"BOTH\", 5) tail").Select(s => s.Text));
    }

    /// <summary>
    ///     Validates that macros that call themselves end at the limit on a stack of 1 MB (M13), alone and mixed with each
    ///     other, with functions, with procedures and with <c>%eval</c>, and do not end the process as in PlantUML.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("!define A(x) A(x)\nB : A(1)")]
    [InlineData("!define A(x) A(x) A(x)\nB : A(1)")]
    [InlineData("!define A(x) A(A(x))\nB : A(1)")]
    [InlineData("!define A(x) A(\"x\")\n!$v = A(1)")]
    [InlineData("!definelong A(x)\nA(x)\n!enddefinelong\nA(1)")]
    [InlineData("!definelong A(x)\nB -> C\nA(x)\n!enddefinelong\nA(1)")]
    [InlineData("!define A(x) L(x)\n!definelong L(x)\nB -> C\nA(x)\n!enddefinelong\nL(1)")]
    [InlineData("!define A(x) $f(\"x\")\n!function $f($a) return A($a)\nB : A(1)")]
    [InlineData("!define A(x) $f(\"x\")\n!function $f($a)\nB : A($a)\n!return 1\n!endfunction\n!if A(1)\n!endif")]
    [InlineData("!define A(x) %eval(\"A(x)\")\nB : A(1)")]
    [InlineData("!define A(x) %call_user_func(\"A\", x)\nB : A(1)")]
    [InlineData("!define A(x) $p(x)\n!procedure $p($a)\nB\nA($a)\n!endprocedure\nA(1)")]
    [InlineData("!define A(x) %eval(\"$f(2)\")\n!function $f($a)\nL($a)\n!return 1\n!endfunction\n!definelong L(x)\nB\n$p(x)\n!enddefinelong\n!procedure $p($a)\nA(A($a))\n!endprocedure\nA(1)")]
    [InlineData("!definelong L(x)\nB\nC : %retrieve_procedure(\"L\", x)\n!enddefinelong\nL(1)")]
    public void PreprocessorRun_MacroThatCallsItself_IsRefused(string text)
    {
        var ex = Assert.IsType<PlantUmlException>(PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(text, PlantUmlLimits.Default, token)).Error);
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, "more than 200 calls stand inside each other"), (ex.Code, ex.Message));
        Assert.True(ex.Line > 0);
    }

    /// <summary>
    ///     Validates that 200 macros can stand inside each other on a stack of 1 MB, and no more.
    /// </summary>
    /// <param name="name">The name of the text.</param>
    [Theory]
    [InlineData("macro")]
    [InlineData("several lines")]
    [InlineData("argument")]
    [InlineData("expression")]
    [InlineData("mixed")]
    public void PreprocessorRun_TwoHundredMacrosDeep_OnASmallStack(string name)
    {
        Assert.Null(On(200));
        var ex = Assert.IsType<PlantUmlException>(On(201));
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, "more than 200 calls stand inside each other"), (ex.Code, ex.Message));

        Exception? On(int depth) => PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(TextOf(depth), PlantUmlLimits.Default, token)).Error;

        // (each macro calls the one before it)
        string TextOf(int depth) => name switch
        {
            "macro" => $"!define M1(a) a\n{Chain(depth, "!define M#(a) x M@(a)\n")}A : M{depth}(1)",
            "several lines" => $"!definelong M1(a)\nA\nB\n!enddefinelong\n{Chain(depth, "!definelong M#(a)\nM@(a)\nB\n!enddefinelong\n")}M{depth}(1)",
            "argument" => $"!define M(a) a\nA : {Repeat("M(", depth)}x{Repeat(")", depth)}",
            "expression" => $"!define M1(a) a\n{Chain(depth, "!function $f#($a) return M@($a)\n!define M#(a) $f@(a)\n!function $f#($a) return M@($a)\n")}!$v = M{depth}(1)".Replace("!define M2(a) $f1(a)", "!define M2(a) M1(a)", StringComparison.Ordinal),
            _ => $"!definelong M1(a)\nA\nB\n!enddefinelong\n{Chain(depth, "!define N#(a) M@(a)\n!definelong M#(a)\nN@(a)\nB\n!enddefinelong\n")}M{depth}(1)".Replace("\nN1(a)", "\nM1(a)", StringComparison.Ordinal),
        };

        static string Chain(int depth, string pattern) => string.Concat(Enumerable.Range(2, depth - 1).Select(n => pattern.Replace("#", $"{n}", StringComparison.Ordinal).Replace("@", $"{n - 1}", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Validates that macros whose work grows without much text end on a small stack, with little memory: with a result,
    ///     or refused by a limit.
    /// </summary>
    /// <param name="name">The name of the text.</param>
    /// <param name="isDrawn">Whether it has a result.</param>
    [Theory]
    [InlineData("twice the one before", false)]
    [InlineData("twice the one before, without a text", false)]
    [InlineData("twice the lines before", false)]
    [InlineData("twice its argument", false)]
    [InlineData("long text in a loop", false)]
    [InlineData("long body in a loop", false)]
    [InlineData("long default in a loop", false)]
    [InlineData("many calls without a text", true)]
    [InlineData("many declarations", true)]
    [InlineData("many declarations in a loop", true)]
    [InlineData("arguments in arguments", false)]
    public void PreprocessorRun_GrowingMacros_EndOnASmallStack(string name, bool isDrawn)
    {
        const string Loop = "!$i = 0\n!while $i < 990\n!$i = $i + 1\n";
        var text = name switch
        {
            "twice the one before" => $"!define M0(a) aa\n{Hundred("!define M#(a) M@(a)M@(a)\n")}A : M100(1)",
            "twice the one before, without a text" => $"!define M0(a)\n{Hundred("!define M#(a) M@(a)M@(a)\n")}A : M100(1)",
            "twice the lines before" => $"!definelong M0(a)\n!$x = a\n!$y = a\n!enddefinelong\n{Hundred("!definelong M#(a)\nM@(a)\nM@(a)\n!enddefinelong\n")}M100(1)",
            "twice its argument" => $"!define M0(a) x\n{Hundred("!define M#(a) M@(\"a a\")\n")}A : M100(1)",
            "long text in a loop" => $"!define M(a) {new string('x', 40_000)}\n{Loop}!$x = M(1) == M(2)\n!endwhile",
            "long body in a loop" => $"!definelong M(a)\n{Repeat("!$x = 1\n", 10_000)}!enddefinelong\n{Loop}M(1)\n!endwhile",
            "long default in a loop" => $"!define M(a=\"{new string('x', 40_000)}\") a\n{Loop}!$x = M() == M()\n!endwhile",
            "many calls without a text" => $"!define M()\nA : {Repeat("M()", 20_000)}",
            "many declarations" => Repeat("!define M(a) a\n", 12_000),
            "many declarations in a loop" => $"{Loop}!define M(a) {new string('x', 40_000)}\n!endwhile",
            _ => $"!define M(a) a\nA : {Repeat("M(", 5_000)}1{Repeat(")", 5_000)}",
        };

        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(text, PlantUmlLimits.Default, token));

        Assert.Equal(isDrawn ? null : PlantUmlDiagnosticCodes.LimitExceeded, error is null ? null : Assert.IsType<PlantUmlException>(error).Code);
        Assert.InRange(bytes, 0, 1_000_000_000);

        static string Hundred(string pattern) => string.Concat(Enumerable.Range(1, 100).Select(n => pattern.Replace("#", $"{n}", StringComparison.Ordinal).Replace("@", $"{n - 1}", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Validates that a call that does not fit its macro is refused at the call (M5), and so is one of several lines
    ///     where a value must stand.
    /// </summary>
    /// <param name="text">The line of the call.</param>
    /// <param name="column">The column.</param>
    /// <param name="words">The reason, or its beginning.</param>
    [Theory]
    [InlineData("A : P()", 5, "'P' is not declared with 0 arguments")]
    [InlineData("A : P( )", 5, "'P' is not declared with 0 arguments")]
    [InlineData("A : P(1, 2)", 5, "'P' is not declared with 2 arguments")]
    [InlineData("A : Q(,,)", 5, "'Q' is not declared with 3 arguments")]
    [InlineData("A : BOTH()", 5, "'BOTH' is not declared with 0 arguments")]
    [InlineData("A : P(1", 8, "the ')' of the call is missing")]
    [InlineData("A : P(x (1)", 12, "the ')' of the call is missing")]
    [InlineData("A : P(\"x)", 7, "the text is not closed")]
    [InlineData("A : P(\"x\" y)", 11, "'y)' cannot follow the text in quotes")]
    [InlineData("A : P(BOTH(1))", 7, "'BOTH' is a macro of several lines, which gives lines and no value")]
    [InlineData("!$y = BOTH(1)", 7, "'BOTH' is a macro of several lines, which gives lines and no value")]
    [InlineData("!define Y BOTH(1)", 11, "'BOTH' is a macro of several lines, which gives lines and no value")]
    [InlineData("!log BOTH(1)", 6, "'BOTH' is a macro of several lines, which gives lines and no value")]
    [InlineData("A : %call_user_func(\"BOTH\", 1)", 5, "'BOTH' is a macro of several lines, which gives lines and no value")]
    [InlineData("%invoke_procedure(\"P\", 1)", 1, "'P' is no procedure")]
    [InlineData("%invoke_procedure(\"ONE\", 1)", 1, "'ONE' is no procedure")]
    [InlineData("!$y = P(a:b)", 10, "':' cannot stand in an expression")]
    [InlineData("!$y = P(a=1)", 7, "'P' is not declared with 0 arguments and 'a'")]
    [InlineData("!$y = Q(1, b=2)", 7, "'Q' takes no argument with a name")] // (PlantUML leaves it out in silence)
    [InlineData("A : %call_user_func(\"Q\", 1, b=2)", 5, "'Q' takes no argument with a name")]
    [InlineData("!$y = Q(1, c=2)", 7, "'Q' takes no argument with a name")]
    public void PreprocessorRun_MacroCall_ThatDoesNotFit_IsRefusedAtTheCall(string text, int column, string words)
    {
        var ex = Refused(Macros + text);
        Assert.StartsWith(words, ex.Message, StringComparison.Ordinal);
        Assert.Equal((10, column), (ex.Line, ex.Column));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates each mistake in the declaration of a macro: the line and the reason.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="words">The reason, or its beginning.</param>
    [Theory]
    [InlineData("A\n!define M(a", 2, "the ')' behind the parameters is missing")]
    [InlineData("!define M(1) x", 1, "a parameter cannot begin with '1) x'")]
    [InlineData("!define M(a, a) x", 1, "the parameter 'a' stands there twice")]
    [InlineData("!define M(a=) x", 1, "the expression is missing")]
    [InlineData("!define M(a=1 2) x", 1, "two values stand side by side")]
    [InlineData("!DEFINE M(a) x", 1, "'!DEFINE' is not written in small letters")]
    [InlineData("!DefineLong M(a)\n!enddefinelong", 1, "'!DefineLong' is not written in small letters")]
    [InlineData("A\n!definelong M(a)\nA", 2, "the macro 'M' has no '!enddefinelong'")]
    [InlineData("!definelong M\nA\n! enddefinelong", 1, "the macro 'M' has no '!enddefinelong'")]
    [InlineData("!definelong M(a) x\n!enddefinelong", 1, "'x' cannot follow the declaration")]
    [InlineData("!definelong M x\n!enddefinelong", 1, "'x' cannot follow the declaration")]
    [InlineData("!definelong M(a)\n!function $f() return 1\n!enddefinelong", 2, "a function cannot be declared in a macro")]
    [InlineData("!definelong M(a)\nA\n!return a\n!enddefinelong\n\nM(1)", 3, "a '!return' stands only in a function")]
    [InlineData("!definelong M(a)\nA\n/' a '/ /' b\nB\n!enddefinelong", 3, "the comment that starts here with /' has no end")]
    [InlineData("!definelong M(a)\nA\n!if 0\nB\n!enddefinelong\nM(1)", 3, "the '!if' has no '!endif'")]
    [InlineData("!define M(a) x\n!final function M(a) return 1", 2, "'M' is declared already")]
    public void PreprocessorRun_DeclarationOfAMacro_Mistakes_AreRefused(string text, int line, string words)
    {
        var ex = Refused(text);
        Assert.StartsWith(words, ex.Message, StringComparison.Ordinal);
        Assert.Equal(line, ex.Line);
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that a line of a macro that cannot run harms nobody who does not call it, as in PlantUML.
    /// </summary>
    [Fact]
    public void PreprocessorRun_MacroWithMistakes_ThatIsNotCalled_IsNotLookedAt() =>
        Assert.Equal(["A"], Run("!define M(a) %upper() %nope(\n!definelong N(a)\n!return a\n!endif\n!enddefinelong\nA").Select(s => s.Text));

    /// <summary>
    ///     Validates the places: a mistake in the text of a macro has that in the declaration, a text that a macro gives
    ///     that of the call, and the lines of several their own.
    /// </summary>
    [Fact]
    public void PreprocessorRun_Macro_HasPlaces()
    {
        const string Text = "!define M(a) x %upper()\n!definelong N(a)\n   y %upper() \n!enddefinelong\n";
        foreach (var (call, line, column) in new[] { ("A : M(1)", 1, 16), ("!$x = M(1)", 1, 16), ("A : N(1)", 3, 6), ("A : %call_user_func(\"N\", 1)", 3, 6) })
        {
            var ex = Refused(Text + call);
            Assert.Equal((line, column, "'%upper' takes 1 argument, and not 0"), (ex.Line, ex.Column, ex.Message));
        }

        var one = Assert.Single(Run(Macros + "  A : P(5) B"));
        Assert.Equal(("  ", "A : [5] B"), (one.Indent, one.Text));
        Assert.Equal([new(10, 3), new(10, 7), new(10, 7), new(10, 11)], new[] { 0, 4, 6, 7 }.Select(one.Locate));
        Assert.Equal([new(4, 1), new(5, 1)], Run(Macros + "BOTH(5)").Select(s => s.Location));

        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\n!define M(a) a -> a\nM(A)\nM(A B)\n@enduml"));
        Assert.Equal(4, error.Line);
    }

    /// <summary>
    ///     Validates that a no-break space before the text of a macro is a part of it, as in PlantUML.
    /// </summary>
    [Fact]
    public void PreprocessorRun_NoBreakSpaceInAMacro_Stays() =>
        Assert.Equal("|\u00a0x 1|", Run("!define M(a) \u00a0x a\u00a0\n|M(1)|")[^1].Text);

    /// <summary>
    ///     Validates that a no-break space before an argument without quotes is a part of it, as in PlantUML, also when the
    ///     argument has nothing else, and so is U+0085. The other blanks go, also behind the name of an argument. A function
    ///     without <c>!unquoted</c> takes it for a blank. Behind quotes only the other blanks can stand, also U+001C to U+001F.
    /// </summary>
    /// <param name="space">The space.</param>
    [Theory]
    [InlineData('\u00a0')]
    [InlineData('\u2007')]
    [InlineData('\u202f')]
    [InlineData('\u0085')]
    public void PreprocessorRun_NoBreakSpaceBeforeAnArgument_IsAPartOfIt(char space)
    {
        const string Text = """
            !define M(a) <a>
            !define M(a, b) <a|b>
            !definelong L(a)
            B : <a>
            !enddefinelong
            !unquoted function $u($a, $b=2) return "<" + $a + "|" + $b + ">"
            !function $f($a, $b=2) return "<" + $a + "|" + $b + ">"
            !unquoted procedure $p($a)
            B : <$a>
            !endprocedure
            !function $none() return 1
            !define NONE() 1

            """;
        foreach (var (call, expected) in new[]
        {
            ("M(#x)", "<#x>"), ("M( #x )", "<#x>"), ("M(#)", "<#>"), ("M(# )", "<#>"), ("M(#,#x)", "<#|#x>"), ("M(1, #)", "<1|#>"), ("M(#\"x\")", "<#\"x\">"),
            ("M(\u3000x,\u3000y)", "<x|y>"), ("$u(#x)", "<#x|2>"), ("$u(#)", "<#|2>"), ("$u(#$b=1)", "<#$b=1|2>"), ("$u(\u3000x,\u3000y)", "<x|y>"), ("$f(#\"x\",#3)", "<x|3>"),
            ("$u(1, $b=#x)", "<1|#x>"), ("$u(1, $b=\u3000\"x\")", "<1|x>"), ("$u(1, $b=\u001f\"x\")", "<1|x>"), ("$u(1,\u001c$b=3)", "<1|3>"), ("$f(\u001f\"x\",\u001d3)", "<x|3>"),
            ("$f(\"x\"\u001f)", "<x|2>"), ("$f(1\u001f,\u001f3)", "<1|3>"), ("$u(\"x\"\u001c)", "<x|2>"), ("$u(\"x\"\u001f,3)", "<x|3>"),
        })
        {
            Assert.Equal($"B : {expected}".Replace('#', space), Assert.Single(Run($"{Text}B : {call}".Replace('#', space))).Text);
        }

        Assert.Equal([$"B : <{space}x>", $"B : <{space}>", $"B : <{space}x>", $"B : <{space}>"], Run($"{Text}L(#x)\nL(#)\n$p(#x)\n$p(#)".Replace('#', space)).Select(s => s.Text));

        foreach (var (call, words) in new[]
        {
            ("$f(#)", "the expression is missing"), ("$none(#)", "the expression is missing"), ("%true(#)", "the expression is missing"), ("NONE(#)", "'NONE' is not declared with 1 argument"),
            ("$u(\"x\"#)", "'#)' cannot follow the text in quotes"),
        })
        {
            Assert.Equal(words.Replace('#', space), Refused($"{Text}B : {call}".Replace('#', space)).Message);
        }
    }

    /// <summary>
    ///     Validates that a refusal by a limit has a place in the text, for each kind of call that can bring it. (Only the
    ///     limit of the whole diagram has none.)
    /// </summary>
    /// <param name="name">The name of what goes over the limit.</param>
    /// <param name="words">Words of the reason.</param>
    [Theory]
    [InlineData("text of a macro", "a value is longer than the limit of 50000 characters")]
    [InlineData("text of a macro behind a value", "a value is longer than the limit of 50000 characters")]
    [InlineData("argument", "a value is longer than the limit of 50000 characters")]
    [InlineData("argument in an argument", "a value is longer than the limit of 50000 characters")]
    [InlineData("argument of an unquoted function", "a value is longer than the limit of 50000 characters")]
    [InlineData("value of a function", "a value is longer than the limit of 50000 characters")]
    [InlineData("text of a procedure", "a value is longer than the limit of 50000 characters")]
    [InlineData("calls", "more than 200 calls stand inside each other")]
    [InlineData("work", "the text needs too much work to expand")]
    public void PreprocessorRun_Limit_InEachKindOfCall_HasAPlace(string name, string words)
    {
        var (half, whole) = (new string('x', 30_000), new string('x', 50_001));
        var (declaration, call) = name switch
        {
            "text of a macro" => ($"!define M(a) {whole}", "M(1)"),
            "text of a macro behind a value" => ($"!define M(a) a {whole[3..]}", "M(123)"),
            "argument" => ("!define M(a) x", $"M({whole})"),
            "argument in an argument" => ("!define M(a) x", $"M(M({whole}))"),
            "argument of an unquoted function" => ("!unquoted function $u($a) return 1", $"$u({whole})"),
            "value of a function" => ($"!function $f($a) return $a + $a\n!$h = \"{half}\"", "$f($h)"),
            "text of a procedure" => ($"!procedure $q()\n{half}\n{Repeat($"{half[..19]}\n", 1_040)}!endprocedure", "%retrieve_procedure(\"$q\")"),
            "calls" => ("!define M(a) M(a)", "M(1)"),
            _ => ($"!define M0(a)\n{string.Concat(Enumerable.Range(1, 60).Select(n => $"!define M{n}(a) M{n - 1}(a)M{n - 1}(a)\n"))}", "M60(1)"),
        };

        var limits = new PlantUmlLimits { MaxLayoutWork = name == "work" ? 100_000 : PlantUmlLimits.Default.MaxLayoutWork };
        foreach (var form in new[]
        {
            "A : #", "#", "!$v = #", "!define V #", "!log #", "!assert #", "!if #\n!endif", "!while #\n!endwhile", "!foreach $e in #\n!endfor", "!$v = [\n!if #\n!endif\n1]",
            "!define W(a) a\nA : W(#)", "!define W(a) #\nA : W(1)", "!define W(a=#) a\nA : W()", "!definelong W(a)\nB\nA : #\n!enddefinelong\nW(1)",
            "!function $w($a) return 1\nA : $w(#)", "!function $w()\nA : #\n!return 1\n!endfunction\nA : $w()", "!function $w()\n!return #\n!endfunction\n!$v = $w()",
            "!procedure $w($a)\n!endprocedure\n$w(#)", "!procedure $w()\nA : #\n!endprocedure\n$w()", "!procedure $w()\nA : #\n!endprocedure\nA : %retrieve_procedure(\"$w\")",
            "!procedure $w($a)\n!endprocedure\n%invoke_procedure(\"$w\", #)", "!function $w($a) return 1\nA : %call_user_func(\"$w\", #)", "!function $w()\n!return #\n!endfunction\nA : %eval(\"$w()\")",
            "!$z = [1]\nA : $z[#]", "!$v = %strlen(#)",
        })
        {
            var ex = Refused($"{declaration}\n{form.Replace("#", call, StringComparison.Ordinal)}", limits);
            Assert.Contains(words, ex.Message, StringComparison.Ordinal);
            Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, true), (ex.Code, ex is { Line: > 0, Column: > 0 }));
        }

        // (a value has its own limit when that of the text is higher)
        Assert.True(Refused($"{declaration}\nA : {call}", new PlantUmlLimits { MaxTextSize = 200_000, MaxLayoutWork = limits.MaxLayoutWork }).Line > 0);
    }

    /// <summary>
    ///     Validates that the text of a macro is read as a line and not as an expression: a full stop behind a JSON value
    ///     ends the sentence.
    /// </summary>
    [Fact]
    public void PreprocessorRun_FullStopInAMacro_IsThatOfALine() =>
        Assert.Equal("A : C. 1", Assert.Single(Run("!$o = {\"n\": \"C\"}\n!define M(a) $o.n. a\nA : M(1)")).Text);

    /// <summary>
    ///     Validates macros for the arrows of a diagram, as people write them: the drawing is that of the lines that they
    ///     stand for.
    /// </summary>
    [Fact]
    public void PlantUmlDiagram_ToSvg_MacroForAnArrow_DrawsTheArrow()
    {
        const string Text = """
            @startuml
            !define CALLS(from, to, what="calls") from -> to : what
            !define ANSWERS(from, to) from --> to
            !definelong ASKS(from, to, what)
            CALLS(from, to, what)
            activate to
            ANSWERS(to, from) : done
            deactivate to
            !enddefinelong
            participant Shop
            CALLS(Shop, Bank)
            ASKS(Shop, Store, "get (all), now")
            ANSWERS(Bank, Shop) : paid
            @enduml
            """;
        const string Lines = """
            @startuml
            participant Shop
            Shop -> Bank : calls
            Shop -> Store : get (all), now
            activate Store
            Store --> Shop : done
            deactivate Store
            Bank --> Shop : paid
            @enduml
            """;
        Assert.Equal(PlantUmlDiagram.ToSvg(Lines), PlantUmlDiagram.ToSvg(Text));
        Assert.Equal(
            PlantUmlDiagram.ToSvg("[Web] ..> [Api] : <<uses>>\n[Api] ..> [Data] : <<uses>>"),
            PlantUmlDiagram.ToSvg("!define USES(a, b) [a] ..> [b] : <<uses>>\nUSES(Web, Api)\nUSES(Api, Data)"));
    }
}
