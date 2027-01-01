using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <content>
///     The functions and the procedures of a text.
/// </content>
public partial class PreprocessorRunTests
{
    /// <summary>Functions and procedures for the tests of calls, in the lines 1 to 13.</summary>
    private const string Declared = """
        !function $f($a, $b=7) return "<" + $a + $b + ">"
        !function $g($a) return $a
        !unquoted function $u($a) return "[" + $a + "]"
        !procedure $p($a)
        A -> B : $a
        !endprocedure
        !procedure $none()
        !endprocedure
        !procedure $outer($a)
        in $p($a)
        !endprocedure
        !$x = 3
        !$l = [1, 2]

        """;

    /// <summary>
    ///     Validates that a name without such a function, or with a blank before its <c>(</c>, is a text (F18, F19, F22).
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("foo(1)")]
    [InlineData("$nope(3)")]
    [InlineData("%nope()")]
    [InlineData("$f (\"a\")")]
    [InlineData("50% of (x)")]
    [InlineData("f(1)")]
    [InlineData("$F(1)")]
    [InlineData("$ff(1)")]
    public void PreprocessorRun_TextThatLooksLikeACall_IsText(string text) =>
        Assert.Equal($"A : {text}", Run($"{Declared}A : {text}")[^1].Text);

    /// <summary>
    ///     Validates that a name with a percent sign cannot be declared, so that nobody replaces a built-in function (F18).
    /// </summary>
    [Fact]
    public void PreprocessorRun_DeclarationWithAPercentSign_IsText() =>
        Assert.Equal(["!function %f() return 1", "%f()"], Run("!function %f() return 1\n!endfunction\n%f()").Select(s => s.Text));

    /// <summary>
    ///     Validates that a call that does not fit its function is refused at the call (F5, F8, F20 to F22), and so is a
    ///     call of a procedure where a value must stand (F17).
    /// </summary>
    /// <param name="text">The line of the call.</param>
    /// <param name="column">The column.</param>
    /// <param name="words">The reason, or its beginning.</param>
    [Theory]
    [InlineData("A : $f()", 5, "'$f' is not declared with 0 arguments")]
    [InlineData("A : $f(1, 2, 3)", 5, "'$f' is not declared with 3 arguments")]
    [InlineData("!$y = 1 + $g(1, 2)", 11, "'$g' is not declared with 2 arguments")]
    [InlineData("A : $f(1, $nope=2)", 5, "'$f' is not declared with 1 argument and '$nope'")]
    [InlineData("A : $g(1, $nope=2)", 5, "'$g($a)', which the number of the other arguments chooses, has no parameter '$nope'")]
    [InlineData("A : $f(1, 2, $a=3)", 5, "'$f' is not declared with 2 arguments and '$a'")]
    [InlineData("A : $f(1, b=2)", 5, "'$f' is not declared with 1 argument and 'b'")]
    [InlineData("!$y = $g($a=1)", 7, "'$g' is not declared with 0 arguments and '$a'")]
    [InlineData("A : $f($a=1, $a=2)", 14, "the argument '$a' is given twice")]
    [InlineData("A : $f($x == 3)", 8, "'$x' is taken for the name of an argument")]
    [InlineData("A : $f(1", 9, "the ')' of the call is missing")]
    [InlineData("$p(1", 5, "the ')' of the call is missing")]
    [InlineData("A : $f(a:b)", 9, "':' cannot stand in an expression")]
    [InlineData("A : $f(X##Y)", 9, "'#' cannot stand in an expression")]
    [InlineData("A : $f(1 2)", 10, "two values stand side by side")]
    [InlineData("A : $u(\"x\" y)", 12, "'y)' cannot follow the text in quotes")]
    [InlineData("A : $u(\"x)", 8, "the text is not closed")]
    [InlineData("A : $u(x (1)", 13, "the ')' of the call is missing")]
    [InlineData("A : $u('x'", 11, "the ')' of the call is missing")]
    [InlineData("A : $u()", 5, "'$u' is not declared with 0 arguments")]
    [InlineData("A : $u(1, 2)", 5, "'$u' is not declared with 2 arguments")]
    [InlineData("A : $u($p(1))", 8, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("!$y = $p(1)", 7, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("!define Y $p(1)", 11, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("!log $p(1)", 6, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("A : $l[$p(1)]", 8, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("A : %upper($p(1))", 12, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("A : %call_user_func(\"$p\", 1)", 5, "'$p' is a procedure, which gives lines and no value")]
    [InlineData("!$y = %invoke_procedure(\"$p\", 1)", 7, "'%invoke_procedure' is a procedure, which gives lines and no value")]
    [InlineData("A : %call_user_func(\"$nope\", 1)", 5, "there is no function '$nope'")]
    [InlineData("A : %call_user_func(\"$g\")", 5, "'$g' is not declared with 0 arguments")]
    [InlineData("A : %call_user_func(\"$g\", $a=1)", 5, "'$g' is not declared with 0 arguments and '$a'")]
    [InlineData("A : %call_user_func()", 5, "'%call_user_func' takes at least 1 argument, and not 0")]
    [InlineData("A : %upper(\"a\", $x=1)", 5, "'%upper' takes no argument with a name")]
    [InlineData("%invoke_procedure(\"$f\", 1)", 1, "'$f' is no procedure")]
    [InlineData("%invoke_procedure(\"%upper\", 1)", 1, "'%upper' is no procedure")]
    [InlineData("%invoke_procedure(\"$nope\")", 1, "'$nope' is no procedure")]
    [InlineData("%invoke_procedure()", 1, "'%invoke_procedure' takes at least 1 argument, and not 0")]
    [InlineData("%invoke_procedure(\"$p\", 1, 2)", 1, "'$p' is not declared with 2 arguments")]
    [InlineData("A : %retrieve_procedure(\"$f\", 1)", 5, "'$f' is no procedure")]
    [InlineData("A : %retrieve_procedure(\"$p\", $a=1)", 5, "'%retrieve_procedure' takes no argument with a name")]
    [InlineData("A : %eval(\"1 +\")", 5, "a value is missing at the end")]
    [InlineData("A : %eval(\"1 2\")", 5, "two values stand side by side")]
    [InlineData("A : %eval(\"\")", 5, "the expression is missing")]
    [InlineData("A : %eval(\"$g()\")", 5, "'$g' is not declared with 0 arguments")]
    [InlineData("A : %eval(\"%eval('$l[9]')\")", 5, "'[9]' leads nowhere")]
    public void PreprocessorRun_Call_ThatDoesNotFit_IsRefusedAtTheCall(string text, int column, string words)
    {
        var ex = Refused(Declared + text);
        Assert.StartsWith(words, ex.Message, StringComparison.Ordinal);
        Assert.Equal((14, column), (ex.Line, ex.Column));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that a text beside the call of a procedure is refused when no line takes it: the procedure has none
    ///     (F12), or its first one is a call too, with a text of its own. Blanks alone are nothing.
    /// </summary>
    [Fact]
    public void PreprocessorRun_ProcedureWithoutLines_BesideText_IsRefused()
    {
        foreach (var (text, lost) in new[] { ("A : pre $none()", "A : pre"), ("$none() post", "post"), ("$none() $p(1)", "$p(1)"), ("pre $outer(1)", "pre") })
        {
            var ex = Refused($"{Declared}C -> D\n{text}\nE -> F");
            Assert.Equal((15, $"the text '{lost}' beside the call of a procedure stands on no line"), (ex.Line, ex.Message));
            Assert.NotNull(ex.Hint);
        }

        Assert.Equal(["C -> D", "E -> F"], Run($"{Declared}C -> D\n  $none()  \nE -> F").Select(s => s.Text));
        Assert.Equal(["in A -> B : 1 post"], Run($"{Declared}  $outer(1) post").Select(s => s.Text));

        // (PlantUML keeps the blanks for the next line)
        Assert.Equal([("   ", "E -> F"), ("", "F -> E")], Run($"{Declared}   $none()\nE -> F\nF -> E").Select(s => (s.Indent, s.Text)));
    }

    /// <summary>
    ///     Validates that a name with an emoji, which a variable can have, is not that of an argument: PlantUML compares here.
    /// </summary>
    [Fact]
    public void PreprocessorRun_NameWithAnEmoji_IsNoNameOfAnArgument()
    {
        const string Text = "!$😀 = 5\n!function $f($a) return $a + 1\n";
        Assert.Equal("A : 2 1", Run(Text + "A : $f($😀 == 5) $f($😀==6)")[^1].Text);
        Assert.Equal((3, 8, "'$x' is taken for the name of an argument"), Refused(Text + "A : $f($x == 5)") is var ex ? (ex.Line, ex.Column, ex.Message) : default);
        Assert.Equal(3, Refused(Text + "A : $f($😀 = 5)").Line);
    }

    /// <summary>
    ///     Validates each mistake in a declaration: the line and the reason.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="word">Words of the reason.</param>
    [Theory]
    [InlineData("!final function $f() return 1\n!function $f() return 2", 2, "'$f' is declared already")] // F7
    [InlineData("!function $f() return 1\n!final function $f() return 2", 2, "'$f' is declared already")]
    [InlineData("!final procedure $f($a)\n!endprocedure\n!function $f($b)\n!return 1\n!endfunction", 3, "'$f' is declared already")]
    [InlineData("!foreach $i in [1, 2]\n!final function $f() return 1\n!endfor", 2, "'$f' is declared already")]
    [InlineData("!function $f()\nA\n!endfunction", 3, "the function '$f' has no '!return'")] // F14
    [InlineData("!function $f()\n!if 0\n!return 1\n!endif\n!endfunction\n\nA : $f()", 7, "'$f' came to its end without a '!return'")]
    [InlineData("!procedure $p()\nA\n  !return 1\n!endprocedure", 3, "a procedure cannot have a '!return'")] // F15
    [InlineData("A\n!return 1", 2, "a '!return' stands only in a function")]
    [InlineData("!function $f()\n!return\n!endfunction\n$f()", 2, "the expression is missing")]
    [InlineData("!function $f() return\n$f()", 1, "the expression is missing")]
    [InlineData("!function $f()\n!RETURN 1\n!endfunction\n$f()", 2, "'!RETURN' is not written in small letters")]
    [InlineData("!procedure $p()\n!function $f() return 1\n!endprocedure", 2, "a function cannot be declared in a procedure")] // F24
    [InlineData("!procedure $q()\n!procedure $p()\nA\n!endprocedure\n$q()", 2, "the procedure '$p' has no '!endprocedure'")]
    [InlineData("A\n!procedure $p()\nB", 2, "the procedure '$p' has no '!endprocedure'")] // F26
    [InlineData("A\n!unquoted function $f()\nB", 2, "the function '$f' has no '!endfunction'")]
    [InlineData("!procedure $p()\nA\n! endprocedure", 1, "the procedure '$p' has no '!endprocedure'")]
    [InlineData("!function $f return 1", 1, "the '(' behind the name '$f' is missing")]
    [InlineData("!procedure $p", 1, "the '(' behind the name '$p' is missing")]
    [InlineData("!function $a-b() return 1", 1, "the '(' behind the name '$a' is missing")]
    [InlineData("!procedure $p($a", 1, "the ')' behind the parameters is missing")]
    [InlineData("!procedure $p($a, 5)", 1, "a parameter cannot begin with '5)'")]
    [InlineData("!procedure $p($a, $a)", 1, "the parameter '$a' stands there twice")]
    [InlineData("!procedure $p($a=)", 1, "the expression is missing")]
    [InlineData("!procedure $p($a=1 2)", 1, "two values stand side by side")]
    [InlineData("!procedure $p() A -> B\n!endprocedure", 1, "'A -> B' cannot follow the declaration")]
    [InlineData("!function $f() A -> B\n!return 1\n!endfunction", 1, "'A -> B' cannot follow the declaration")]
    [InlineData("!Function $f() return 1", 1, "'!Function' is not written in small letters")]
    [InlineData("!final Procedure $p()", 1, "'!final Procedure' is not written in small letters")]
    [InlineData("!procedure $p()\nA\n/' a '/ /' b\nB\n!endprocedure", 3, "the comment that starts here with /' has no end")]
    [InlineData("!procedure $p()\n!if 0\nB\n!endprocedure\n$p()", 2, "the '!if' has no '!endif'")] // C10
    [InlineData("!procedure $p()\n!endif\n!endprocedure\n!if 1\n$p()\n!endif", 2, "no '!if' is open for this '!endif'")]
    [InlineData("!procedure $p()\n!while 1\n!endprocedure\n$p()\n!endwhile", 2, "the '!while' has no '!endwhile'")]
    public void PreprocessorRun_Declaration_Mistakes_AreRefused(string text, int line, string word)
    {
        var ex = Refused(text);
        Assert.StartsWith(word, ex.Message, StringComparison.Ordinal);
        Assert.Equal(line, ex.Line);
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Validates that a mistake in a body has the place in the body, and not that of the call (E1): in a function in a
    ///     procedure, by <c>%eval</c> too, and for a line that the kind of the diagram cannot read.
    /// </summary>
    [Fact]
    public void PreprocessorRun_MistakeInABody_HasTheLineOfTheBody()
    {
        const string Text = "!function $f($a)\n!$b = 6 / $a\n  !return $b + \n!endfunction\n!procedure $p($a)\nA -> B : #\n!endprocedure\n$p(1)\n$p(0)";
        foreach (var call in new[] { "$f($a)", "%eval(\"$f($a)\")", "%call_user_func(\"$f\", $a)" })
        {
            var ex = Refused(Text.Replace("#", call, StringComparison.Ordinal));
            Assert.Equal((3, 16, "a value is missing at the end"), (ex.Line, ex.Column, ex.Message));
            ex = Refused(Text.Replace("#", call, StringComparison.Ordinal).Replace("$b + ", "$b", StringComparison.Ordinal));
            Assert.Equal((2, 9, "a division by zero"), (ex.Line, ex.Column, ex.Message));
        }

        var error = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\nA -> B\n!procedure $p($a)\n  $a\n!endprocedure\n$p(\"A -> B\")\n$p(\"nope\")\n@enduml"));
        Assert.Equal((4, 3, "'nope' is not a statement of a sequence diagram"), (error.Line, error.Column, error.Message));
    }

    /// <summary>
    ///     Validates that a text before a call has the place of the first line of the body, and that behind it that of the
    ///     end of the last one.
    /// </summary>
    [Fact]
    public void PreprocessorRun_TextAroundACall_HasAPlaceInTheBody()
    {
        var lines = Run("!procedure $p()\n A -> B\n B -> A \n!endprocedure\npre $p() post");
        Assert.Equal(["pre  A -> B", "B -> A  post"], lines.Select(s => s.Text));
        Assert.Equal([new(2, 2), new(3, 2)], lines.Select(s => s.Location));
        Assert.Equal([new(2, 3), new(3, 9)], new[] { lines[0].Locate(6), lines[1].Locate(9) });
    }

    /// <summary>
    ///     Validates that 200 calls can stand inside each other on a stack of 1 MB, and no more (decision 8), whatever they
    ///     are: a function, a procedure, an argument that is replaced in an argument, and all of them mixed. The forms that
    ///     need more than 800 KB as long as the code is not optimized have 2 MB, and end without a crash on 1 MB.
    /// </summary>
    /// <param name="name">The name of the text.</param>
    /// <param name="megabytes">The size of the stack.</param>
    [Theory]
    [InlineData("function", 1)]
    [InlineData("procedure", 1)]
    [InlineData("condition", 1)]
    [InlineData("eval", 1)]
    [InlineData("value", 2)]
    [InlineData("argument", 1)]
    [InlineData("by name", 1)]
    [InlineData("invoke", 1)]
    [InlineData("retrieve", 2)]
    [InlineData("mixed", 2)]
    [InlineData("brackets", 1)]
    public void PreprocessorRun_TwoHundredCallsDeep_OnASmallStack(string name, int megabytes)
    {
        Assert.Null(On(200, megabytes));
        CheckRefusal(On(201, megabytes), "more than 200 calls stand inside each other");
        if (megabytes > 1 && On(200, 1) is { } error)
        {
            CheckRefusal(error, "the calls inside each other need more stack than the thread has");
        }

        static void CheckRefusal(Exception? error, string reason)
        {
            var ex = Assert.IsType<PlantUmlException>(error);
            Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, reason), (ex.Code, ex.Message));
            Assert.True(ex.Line > 0);
        }

        Exception? On(int depth, int size) => PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(TextOf(depth), PlantUmlLimits.Default, token), size << 20).Error;

        // ($n is the number of the calls that are still to come)
        string TextOf(int depth) => name switch
        {
            "function" => $"!function $f($n)\n!if $n == 0\n!return 0\n!endif\n!return 1 + $f($n - 1)\n!endfunction\n!$x = $f({depth - 1})\n!assert $x == {depth - 1}",
            "procedure" => $"!procedure $p($n)\n!if $n > 0\n$p($n - 1)\n!else\nA\n!endif\n!endprocedure\n$p({depth - 1})",
            "condition" => $"!function $f($n)\n!if $n == 0\n!return 1\n!endif\n!if $f($n - 1)\n!return 1\n!endif\n!return 0\n!endfunction\n!$x = $f({depth - 1})",
            "eval" => $"!function $f($n)\n!if $n == 0\n!return 0\n!endif\n!return %eval(\"1 + $f($n - 1)\")\n!endfunction\n!$x = {(depth % 2 == 0 ? $"%eval(\"$f({(depth / 2) - 1})\")" : $"$f({depth / 2})")}",
            "value" => $"!function $f($n)\n!$x = {{\"a\":\n!if $n > 0\n!if $f($n - 1)\n!endif\n!endif\n1}}\n!return 1\n!endfunction\n!$x = $f({depth - 1})",
            "argument" => $"!unquoted function $u($a) return $a\nA : {Repeat("$u(", depth)}x{Repeat(")", depth)}",
            "by name" => $"A : %call_user_func({Repeat("\"%call_user_func\", ", depth - 1)}\"%upper\", \"a\")",
            "invoke" => $"!procedure $p($n)\n!if $n > 0\n%invoke_procedure(\"$p\", $n - 1)\n!else\nA\n!endif\n!endprocedure\n%invoke_procedure(\"$p\", {depth - 1})",
            "retrieve" => $"!procedure $p($n)\n!if $n > 0\nA %retrieve_procedure(\"$p\", $n - 1)\n!else\nA\n!endif\n!endprocedure\n$p({depth - 1})",
            "mixed" => $"!unquoted function $u($a) return $a\n!function $f($n)\n!if $n == 0\n!return 0\n!endif\n$p($n - 1)\n!return $m\n!endfunction\n!procedure $p($n)\n!if $n > 0\nA : $u($u($f($n - 1)))\n!endif\n!global $m = 1\nA -> B\n!endprocedure\n$p({depth - 1})",
            _ => $"!$l = [0]\n!function $f($n)\n!if $n > 0\n$l[$l[$l[$f($n - 1)]]]\n!endif\n!return 0\n!endfunction\n!$x = $f({(depth == 200 ? 66 : 67)})",
        };
    }

    /// <summary>
    ///     Validates that a text which <c>%eval</c> works out again and again, without another call, comes to the same end.
    /// </summary>
    [Fact]
    public void PreprocessorRun_EvalOfItself_IsRefused()
    {
        var ex = Refused("!$e = \"%eval($e)\"\nA : %eval($e)");
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 2, "more than 200 calls stand inside each other"), (ex.Code, ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that the lines of <c>%retrieve_procedure</c> do not count as lines of the diagram.
    /// </summary>
    [Fact]
    public void PreprocessorRun_RetrievedLines_AreNotPartOfTheDiagram()
    {
        var text = $"!procedure $p()\n{new string('x', 1_000)}\n!endprocedure\n!$n = 0\n!while $n < 200\n!$x = %retrieve_procedure(\"$p\")\n!$n = $n + 1\n!endwhile\nA : %strlen($x)";
        Assert.Equal("A : 1000", Assert.Single(Run(text)).Text);
    }

    /// <summary>
    ///     Validates that calls for which the stack is too short are refused, and do not end the process.
    /// </summary>
    [Fact]
    public void PreprocessorRun_CallsThatNeedALongStack_AreRefused()
    {
        const string Text = "!unquoted function $u($a) return $a\n!procedure $p($n)\n!if $n > 0\n$u(%strlen(%upper(%retrieve_procedure(\"$p\", $n - 1))))\n!endif\n!endprocedure\n$p(199)";
        // Not 256 KB: on Linux a new thread can get the stack of an ended one that is up to four times as large, here 1 MB
        var ex = Assert.IsType<PlantUmlException>(PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(Text, PlantUmlLimits.Default, token), 3 << 16).Error);
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 4, "the calls inside each other need more stack than the thread has"), (ex.Code, ex.Line, ex.Message));
    }

    /// <summary>
    ///     Validates that a text whose work grows without much text ends on a small stack, with little memory: with a
    ///     result, or refused by a limit.
    /// </summary>
    /// <param name="name">The name of the text.</param>
    /// <param name="isDrawn">Whether it has a result.</param>
    [Theory]
    [InlineData("twice itself", false)]
    [InlineData("twice itself without lines", false)]
    [InlineData("long body in a loop", false)]
    [InlineData("long body that ends at once", false)]
    [InlineData("many arguments", true)]
    [InlineData("many arguments in a loop", false)]
    [InlineData("many parameters in a loop", false)]
    [InlineData("many names in a loop", false)]
    [InlineData("many declarations", true)]
    [InlineData("many functions of one name", false)]
    [InlineData("doubling value", false)]
    [InlineData("doubling text", false)]
    [InlineData("doubling eval", false)]
    [InlineData("long argument passed on", true)]
    [InlineData("arguments in arguments", true)]
    [InlineData("retrieved again and again", false)]
    [InlineData("line handed outwards", false)]
    [InlineData("long line handed outwards", false)]
    [InlineData("text behind each call", false)]
    [InlineData("text before each call", false)]
    [InlineData("blanks before each call", false)]
    [InlineData("blanks before each value", false)]
    [InlineData("endless", false)]
    [InlineData("names of names", false)]
    public void PreprocessorRun_GrowingCalls_EndOnASmallStack(string name, bool isDrawn)
    {
        const string Loop = "!$i = 0\n!while $i < 990\n!$i = $i + 1\n";
        var text = name switch
        {
            "twice itself" => "!procedure $p($n)\nA\n!if $n > 0\n$p($n - 1)\n$p($n - 1)\n!endif\n!endprocedure\n$p(190)",
            "twice itself without lines" => "!procedure $p($n)\n!if $n > 0\n$p($n - 1)\n$p($n - 1)\n!endif\n!endprocedure\n$p(190)",
            "long body in a loop" => $"!function $f()\n{Repeat("!$x = 1\n", 10_000)}!return 1\n!endfunction\n{Loop}!$y = $f()\n!endwhile",
            "long body that ends at once" => $"!function $f()\n!return 1\n{Repeat("x\n", 90_000)}!endfunction\n{Loop}!$y = $f()\n!endwhile",
            "many arguments" => $"!function $f({Numbers("$a#", 9_000)}) return $a7\nA : $f({Numbers("#", 9_000)})",
            "many arguments in a loop" => $"!function $f({Numbers("$a#", 9_000)}) return $a7\n{Loop}!$y = $f({Numbers("#", 9_000)})\n!endwhile",
            "many parameters in a loop" => $"!function $f({Numbers("$a#=1", 9_000)}) return $a7\n{Loop}!$y = {Repeat("$f()+", 2_000)}1\n!endwhile",
            "many names in a loop" => $"!function $f({Numbers("$a#=1", 9_000)}) return $a7\n{Loop}$f({Numbers("$a#=1", 9_000)})\n!endwhile",
            "many declarations" => Repeat("!function $f() return 1\n", 8_000),
            "many functions of one name" => $"{string.Concat(Enumerable.Range(1, 200).Select(n => $"!function $f({Numbers("$a#=1", n)}) return 1\n"))}{Loop}!$y = {Repeat("$f()+", 2_000)}1\n!endwhile",
            "doubling value" => "!function $f($n, $v)\n!if $n == 0\n!return $v\n!endif\n!return $f($n - 1, $v + $v)\n!endfunction\nA : $f(100, \"ab\")",
            "doubling text" => "!unquoted function $u($v) return $v\n!function $f($n, $v)\n!if $n == 0\n!return $v\n!endif\n!$w = $u(\"a\")\n!define W $u($v $v)\n!return $f($n - 1, W)\n!endfunction\nA : $f(100, \"ab\")",
            "doubling eval" => "!function $f($n) return %eval(\"$f($n + 1) + $f($n + 1)\")\nA : $f(1)",
            "long argument passed on" => $"!procedure $p($n, $v)\n!if $n > 0\n$p($n - 1, $v)\n!endif\n!endprocedure\n!$v = \"{new string('x', 40_000)}\"\n$p(190, $v)",
            "arguments in arguments" => $"!function $f($v) return $v\nA : {Repeat("$f(", 5_000)}1{Repeat(")", 5_000)}",
            "retrieved again and again" => $"!procedure $p()\n{Repeat("A -> B\n", 5_000)}!endprocedure\n{Loop}!$y = %retrieve_procedure(\"$p\")\n!endwhile",
            "line handed outwards" => $"!$v = \"0123456789\"\n!while %strlen($v) < 40000\n!$v = $v + $v\n!endwhile\n{Outwards("$p($n - 1)", "$v")}",
            "long line handed outwards" => $"!$v = \"{new string('x', 40_000)}\"\n{Outwards("$p($n - 1)", "$v")}",
            "text behind each call" => Outwards($"$p($n - 1) {new string('z', 250)}", "A"),
            "text before each call" => $"!procedure $one()\nA\n!endprocedure\n!procedure $p()\n{new string('x', 40_000)} $one()\n!endprocedure\n{Loop}{Repeat("!$y = %strlen(%retrieve_procedure(\"$p\"))\n", 50)}!endwhile",
            "blanks before each call" => $"!procedure $none()\n!endprocedure\n!procedure $p()\n{new string(' ', 40_000)}$none()\n!endprocedure\n{Loop}{Repeat("$p()\n", 50)}!endwhile",
            "blanks before each value" => $"!$one = 1\n!procedure $p()\n{new string(' ', 40_000)}$one\n!endprocedure\n{Loop}{Repeat("$p()\n", 45)}!endwhile",
            "endless" => "!procedure $p()\n$q()\n!endprocedure\n!procedure $q()\n$p()\n!endprocedure\n$q()",
            _ => $"{Loop}!$y = %call_user_func({Repeat("\"%call_user_func\",", 190)}\"%and\",{Repeat("\"\",", 50_000)}1)\n!endwhile",
        };

        var (error, bytes) = PlantUmlTestHelpers.OnSmallStack(token => Preprocessor.Run(text, PlantUmlLimits.Default, token));

        Assert.Equal(isDrawn ? null : PlantUmlDiagnosticCodes.LimitExceeded, error is null ? null : Assert.IsType<PlantUmlException>(error).Code);
        // (all that was allocated, most of it for one call only: the limit allows 50 million characters, each copied with its place)
        Assert.InRange(bytes, 0, 1_500_000_000);

        static string Outwards(string call, string end) =>
            $"!procedure $p($n)\n!if $n > 0\n{call}\n!else\n{end}\n!endif\n!endprocedure\n{Loop}!$y = %strlen(%retrieve_procedure(\"$p\", 190))\n!endwhile";

        static string Numbers(string pattern, int count) => string.Join(',', Enumerable.Range(1, count).Select(n => pattern.Replace("#", $"{n}", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Validates that only the calls inside each other have a limit, and not those one after the other, whatever they are.
    /// </summary>
    [Fact]
    public void PreprocessorRun_ManyCallsOneAfterTheOther_HaveNoLimit()
    {
        const string Functions = "!$l = [7]\n!function $f() return 0\n!procedure $p()\nB\n!endprocedure\n!unquoted function $u($a) return $a\n!$i = 0\n!while $i < 300\n!$i = $i + 1\n";
        foreach (var call in new[] { "$f()", "$p()", "$u($i)", "$l[$f()]", "%eval(\"$f()\")", "%call_user_func(\"$f\")", "%invoke_procedure(\"$p\")", "%retrieve_procedure(\"$p\")" })
        {
            var lines = Run($"{Functions}{call}\n!endwhile\nA : $i");
            Assert.Equal((301, "A : 300"), (lines.Count, lines[^1].Text));
        }
    }

    /// <summary>
    ///     Validates that the text beside the call of a procedure counts for the limit of the whole text.
    /// </summary>
    [Fact]
    public void PreprocessorRun_TextBesideACall_CountsForTheLimit()
    {
        var (before, behind) = (new string('x', 40) + " ", " " + new string('y', 40));
        foreach (var (text, length) in new[] { (before + "$p()", 42), ("$p()" + behind, 42), (before + "$p()" + behind, 83) })
        {
            var whole = $"!procedure $p()\nA\n!endprocedure\n{text}";
            Assert.Equal(length, Assert.Single(Preprocessor.Run(whole, new PlantUmlLimits { MaxTextSize = length }, default).Block.Statements).Text.Length);
            Assert.Contains($"longer than the limit of {length - 1} characters after", Refused(whole, new PlantUmlLimits { MaxTextSize = length - 1 }).Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Validates that a call is charged before it runs, with the length of its body.
    /// </summary>
    [Fact]
    public void PreprocessorRun_Call_IsChargedBeforeItRuns()
    {
        var text = $"!procedure $p()\n!if 0\n{new string('x', 10_000)}\n!endif\n!assert 0\n!endprocedure\n$p()";
        var ex = Refused(text, new PlantUmlLimits { MaxLayoutWork = 9_000 });
        Assert.Equal((7, 1, "the text needs too much work to expand"), (ex.Line, ex.Column, ex.Message));
        Assert.Equal((5, "the '!assert' does not hold"), (Refused(text) is var e ? e.Line : 0, e.Message));
    }

    /// <summary>
    ///     Validates that the comments of a body are looked for a second time, as at each call in PlantUML: the second one at
    ///     the end or the start of a line goes too. The lines keep their places.
    /// </summary>
    [Fact]
    public void PreprocessorRun_CommentsInABody_AreAllGone()
    {
        const string Body = "  A -> B /' c '/  /' d '/\n/' c '/ /' d '/ B -> A\n/' c '/ 'x\n/' c '/ /' d\nx '/\nC";
        Assert.Equal(["A -> B /' c '/", "/' d '/ B -> A", "'x", "/' d", "x '/", "C"], Run(Body).Select(s => s.Text));
        var lines = Run($"!procedure $p()\n{Body}\n!endprocedure\n$p()");
        Assert.Equal([("  ", "A -> B"), (" ", "B -> A"), ("", "C")], lines.Select(s => (s.Indent, s.Text)));
        Assert.Equal([new(2, 3), new(3, 17), new(7, 1)], lines.Select(s => s.Location));
        Assert.Equal("A : 5", Run("!function $f() return 5 /' c '/ /' d '/\nA : $f()")[0].Text);
    }

    /// <summary>
    ///     Validates that the blanks and the tabs of an empty line at the end of a procedure stay before the text behind the
    ///     call, and those in a text of <c>%retrieve_procedure</c>.
    /// </summary>
    [Fact]
    public void PreprocessorRun_EmptyLineOfAProcedure_KeepsItsBlanks()
    {
        const string Text = "!procedure $p()\nA\n \t \n!endprocedure\n";
        Assert.Equal([("", "A"), (" \t  ", "post")], Run(Text + "$p() post").Select(s => (s.Indent, s.Text)));
        Assert.Equal($"[A{LineMarks.Newline} \t ]", Assert.Single(Run(Text + "[%retrieve_procedure(\"$p\")]")).Text);
    }

    /// <summary>
    ///     Validates that a list of functions of one name is taken by the number of the arguments, then by the defaults,
    ///     where the one that was declared last counts (F6).
    /// </summary>
    [Fact]
    public void PreprocessorRun_SeveralFunctionsOfOneName_AreTakenByTheirArguments()
    {
        const string Functions = "!function $f($a) return \"one\"\n!function $f($a, $b, $c=1) return \"three\"\n!function $f($a, $b, $c=1, $d=2) return \"four\"\n";
        Assert.Equal("one four three four three", Run($"{Functions}$f(1) $f(1, 2) $f(1, 2, 3) $f(1, 2, 3, 4) $f(1, 2, 3)")[^1].Text);
        Assert.Equal("four three", Run($"{Functions}$f(1, 2, $d=1) $f(1, 2, 3)")[^1].Text);
        Assert.Equal("three", Run($"{Functions}!function $f($a, $b, $c=1) return \"three\"\n$f(1, 2)")[^1].Text);
    }

    /// <summary>
    ///     Validates that the variables of a call are gone behind it, and that those of the text are not, also when the
    ///     call ends in the middle of its blocks.
    /// </summary>
    [Fact]
    public void PreprocessorRun_Return_LeavesTheBlocksOfItsCallOnly()
    {
        const string Text = "!function $f($a)\n!foreach $i in [1, 2]\n!while 1\n!if 1\n!$own = $a\n!return $own\n!endif\n!endwhile\n!endfor\n!endfunction\n!if 1\nA : $f(5) $own $a $i\n!else\nB\n!endif\nC";
        Assert.Equal(["A : 5 $own $a 1", "C"], Run(Text).Select(s => s.Text));
    }

    /// <summary>
    ///     Validates the variables that a call sees and changes (V4 to V8, L10).
    /// </summary>
    [Fact]
    public void PreprocessorMemory_Call_HasItsOwnValues()
    {
        var text = new PreprocessorMemory();
        text.Set("$g", PreprocessorValue.Of("text"), VariableScope.None);
        var call = text.ForCall(new() { ["$a"] = PreprocessorValue.Of(1) }).ForCall(new() { ["$b"] = PreprocessorValue.Of(2) });
        Assert.Equal([null, "2", "2", "text", null], new[] { call.Get("$a"), call.Get("$b"), call.Get("b"), call.Get("g"), call.GetAsWritten("g") }.Select(v => v?.ToString()));

        // A value of the text counts before one of the call that has no scope, and after a local one
        call.Set("$c", PreprocessorValue.Of("own"), VariableScope.None);
        Assert.Null(text.Get("$c"));
        text.Set("c", PreprocessorValue.Of("later"), VariableScope.None);
        Assert.Equal(["later", "later"], new[] { call.GetAsWritten("$c"), call.GetAsWritten("c") }.Select(v => v?.ToString()));
        call.Set("$g", PreprocessorValue.Of("local"), VariableScope.Local);
        call.Set("$g", PreprocessorValue.Of("again"), VariableScope.None);
        call.Set("$b", PreprocessorValue.Of("changed"), VariableScope.None);
        call.Set("$n", PreprocessorValue.Of("new"), VariableScope.Global);
        Assert.Equal(["text", "again", "new"], new[] { text.Get("$g"), call.Get("$g"), text.Get("$n") }.Select(v => v?.ToString()));
        Assert.Null(text.Get("$b"));

        // Each !undef takes one away
        Assert.Equal([true, true, false], new[] { call.Remove("$g"), call.Remove("$g"), call.Remove("$g") });
        Assert.Null(text.Get("$g"));
        Assert.Equal([true, true, false], new[] { call.Remove("$c"), call.Remove("c"), call.Remove("c") });
        Assert.False(call.IsEmpty);
        Assert.True(new PreprocessorMemory().ForCall([]).IsEmpty);
    }

    /// <summary>
    ///     Validates that a path that leads nowhere is refused in a word with letters before it too, where the comparison
    ///     would be false in silence. A full stop behind a member in a line is a text.
    /// </summary>
    [Fact]
    public void PreprocessorRun_WrongPathBehindLetters_IsRefused()
    {
        var ex = Refused("!$o = {\"n\": 5}\n!if x$o..n == 5\n!endif");
        Assert.Equal((2, 8, "the name of a member is missing behind this full stop"), (ex.Line, ex.Column, ex.Message));
        Assert.Equal("see 5.. then a..b", Run("!$o = {\"n\": 5}\n!$t = a..b\nsee $o.n.. then $t")[^1].Text);
    }

    /// <summary>
    ///     Validates that the arguments of an <c>!unquoted</c> function are read as a line, where a full stop behind a JSON
    ///     value may end a sentence, and other arguments and a <c>!return</c> as expressions, where a key must follow it.
    /// </summary>
    [Fact]
    public void PreprocessorRun_FullStopBehindAJsonValue_StaysInAnUnquotedArgumentOnly()
    {
        const string Text = "!$o = {\"n\": [5]}\n!unquoted function $u($a) return $a\n!function $f($a) return $a\n";
        Assert.Equal("A : see {\"n\":[5]}. [5]. 1", Run(Text + "A : $u(see $o.) $u($o.n.) $u($a=1)")[^1].Text);
        foreach (var (call, column) in new[]
        {
            ("A : $f($o.)", 10), ("A : $f($o.n.)", 12), ("A : $f(x$o..n)", 11), ("A : $u(%strlen($o.))", 18), ("!$x = $u($o.n.)", 14),
            ("!function $g() return $o.\nA : $g()", 25), ("!function $g() return x$o.n.\nA : $g()", 28),
        })
        {
            var ex = Refused(Text + call);
            Assert.Equal((4, column, "the name of a member is missing behind this full stop"), (ex.Line, ex.Column, ex.Message));
        }
    }

    /// <summary>
    ///     Repeats a text.
    /// </summary>
    /// <param name="part">The text.</param>
    /// <param name="count">How often.</param>
    /// <returns>The long text.</returns>
    private static string Repeat(string part, int count) => string.Concat(Enumerable.Repeat(part, count));
}
