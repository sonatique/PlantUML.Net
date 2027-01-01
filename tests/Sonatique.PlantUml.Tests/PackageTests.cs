using System.Globalization;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of what the package gives to other programs.
/// </summary>
public class PackageTests
{
    private static readonly string Documents = Path.Join(AppContext.BaseDirectory, "Notices");

    // A sentence is found wherever its lines break
    private static readonly string Readme = Regex.Replace(File.ReadAllText(Path.Join(Documents, "README.md")), @"\s+", " ");

    [Fact]
    public void PublicTypes_AreTheTwoPromised() =>
        Assert.Equal(["PlantUmlDiagram", "PlantUmlException"],
            typeof(PlantUmlDiagram).Assembly.GetExportedTypes().Select(type => type.Name).Order());

    [Fact]
    public void Notices_NameTheIcons()
    {
        var licence = File.ReadAllText(Path.Join(Documents, "LICENSE-openiconic.txt"));
        Assert.Contains("The MIT License (MIT)", licence);
        Assert.Contains("Copyright (c) 2014 Waybury", licence);
        Assert.Contains("| Open Iconic (223 icons) | as in PlantUML 1.2026.10 | MIT | Copyright (c) 2014 Waybury | `licenses/LICENSE-openiconic.txt` |", File.ReadAllText(Path.Join(Documents, "third-party-provenance.txt")));
    }

    [Fact]
    public void Notices_NameEachFileWithPortedParts()
    {
        var notices = File.ReadAllText(Path.Join(Documents, "third-party-provenance.txt"));
        var ported = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Sources"), "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadLines(file).First().StartsWith("// Portions derived from ", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file))
            .ToArray();
        Assert.NotEmpty(ported);
        // A class in several files, such as 'ActivityLayout.Notes.cs', has one row
        Assert.DoesNotContain(ported, file =>
            !notices.Contains($"`{file}`", StringComparison.Ordinal) && !notices.Contains($"`{file.Split('.')[0]}`", StringComparison.Ordinal));
    }

    [Fact]
    public void Release_AsksForEachLicence()
    {
        var asked = Regex.Match(File.ReadAllText(Path.Join(Documents, "release.yml")), @"licenses/LICENSE-\{([a-z,]+)\}\.txt").Groups[1].Value.Split(',');
        Assert.Equal(
            Directory.GetFiles(Documents, "LICENSE-*.txt").Select(file => Path.GetFileNameWithoutExtension(file)["LICENSE-".Length..]).Order(StringComparer.Ordinal),
            asked.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Readme_Limits_AreThoseOfTheLibrary()
    {
        var limits = PlantUmlLimits.Default;
        Assert.Contains(
            string.Create(CultureInfo.InvariantCulture, $"{limits.MaxTextSize:N0} characters for a diagram, {limits.MaxLabelLength:N0} for one of its texts, {limits.MaxNodes:N0} elements, {limits.MaxEdges} links or messages, {limits.MaxNestingDepth} levels of nesting, and {SceneSvgWriter.MaxSide:N0} pixels for a side"),
            Readme);
        Assert.Contains(
            string.Create(CultureInfo.InvariantCulture, $"at most {4 * limits.MaxTextSize:N0} characters together. There can be {PlantUmlLimits.MaxIncludes} files, {PlantUmlLimits.MaxIncludeDepth} of them inside each other, and {PlantUmlLimits.MaxCallDepth} calls inside each other"),
            Readme);
    }

    // The two texts give the same drawing: that with the preprocessor, and its lines
    [Theory]
    [InlineData("`!$x = 1 + 2`, and `!$x ?= \"value\"` for one that has no value yet", "!$x = 1 + 2\n!$x ?= \"value\"\n!$y ?= \"value\"\nA -> B : $x $y", "A -> B : 3 value")]
    [InlineData("`!global`, `!local` and `!undef`", "!procedure $p()\n!global $x = 1\n!local $y = 2\n!endprocedure\n$p()\nA -> B : $x $y\n!undef $x\nA -> B : $x", "A -> B : 1 $y\nA -> B : $x")]
    [InlineData("JSON, which can take several lines, and `$x.name[0]` is a path into it", "!$x = {\n\"name\": [\"Ida\"]\n}\nA -> B : $x.name[0]", "A -> B : Ida")]
    [InlineData("`!define NAME value`, `!define NAME(a, b=\"x\") text`, and `!definelong` for several lines", "!define N 1\n!define M(a, b=\"x\") a-b\n!definelong L(a)\nA -> B : a\nB -> A : a\n!enddefinelong\nA -> B : N M(2)\nL(3)", "A -> B : 1 2-x\nA -> B : 3\nB -> A : 3")]
    [InlineData("`!while`, and `!foreach` over a list or the names in an object", "!$i = 0\n!while $i < 2\n!$i = $i + 1\nA -> B : $i\n!endwhile\n!foreach $j in [3]\nA -> B : $j\n!endfor\n!foreach $k in {\"a\": 4}\nA -> B : $k\n!endfor", "A -> B : 1\nA -> B : 2\nA -> B : 3\nA -> B : a")]
    [InlineData("with defaults (`$a=1`), arguments by their names (`$p(1, $b=2)`), `!unquoted` and `!final`", "!function $f($a=1) return $a\n!final procedure $p($a, $b=1)\nA -> B : $a $b\n!endprocedure\n!unquoted procedure $u($a)\nA -> B : $a\n!endprocedure\n$p(1, $b=2)\n$u(x y)\nA -> B : $f()", "A -> B : 1 2\nA -> B : x y\nA -> B : 1")]
    [InlineData("`!assert`, `!exit`, `@pause`, `@unpause` and `@append`. `!log` and `!dump_memory` are read, and write nothing", "!assert 1\n!log x\n!dump_memory\nA -> B\n@pause\nlost\n@append B -> A\n@unpause\n!exit\nlost", "A -> B\nB -> A")]
    [InlineData("such as `%upper(\"a\")`, `%splitstr(\"a,b\", \",\")` or `%json_add($x, \"name\", 1)`", "!$x = {}\nA -> B : %upper(\"a\") %splitstr(\"a,b\", \",\") %json_add($x, \"name\", 1)", "A -> B : A [\"a\",\"b\"] {\"name\":1}")]
    [InlineData("so `1.5 + 1` is `1.51`, and `10.5 > 9.5` is not true", "!$x = 1.5 + 1\n!if 10.5 > 9.5\nlost\n!else\nA -> B : $x\n!endif", "A -> B : 1.51")]
    [InlineData("`!else if x` is an `!else` with a remark, as in PlantUML. The word is `!elseif`", "!if 0\n!else if 0\nA -> B : a\n!endif\n!if 0\n!elseif 0\nlost\n!endif", "A -> B : a")]
    [InlineData("a line of the diagram inside a `!function`", "!function $f()\nlost\n!return 1\n!endfunction\nA -> B : $f()", "A -> B : 1")]
    [InlineData("behind `!else`, `@pause`, `@startuml`, `@enduml` and the end of a block (`!endif x`)", "@pause x\n@unpause\n!if 0\n!else x\nA -> B\n!endif x\n@enduml x", "A -> B")]
    [InlineData("a name without a value and the second name behind `!undef`", "!$a = 1\n!$b = 2\n!undef $a $b\n!undef $nope\nA -> B : $a $b", "A -> B : $a 2")]
    [InlineData("all lines behind an `@pause` without its `@unpause`", "A -> B\n@pause\nlost", "A -> B")]
    [InlineData("a header between two `---` at the start", "---\nlost\n---\nA -> B", "A -> B")]
    [InlineData("what stands between two comments in one line (`/' a '/ A -> B /' b '/`)", "A -> B\n/' a '/ A -> B /' b '/", "A -> B")]
    [InlineData("the lines of a `!foreach` over a name without a value, a number or a text", "!$o = {\"items\": [1]}\n!foreach $i in $nope\nlost\n!endfor\n!foreach $i in 5\nlost\n!endfor\n!foreach $i in \"a,b\"\nlost\n!endfor\n!foreach $i in $o.itmes\nlost\n!endfor\nA -> B", "A -> B")]
    [InlineData("those behind the name of an `!ifndef` (`!ifndef A && B` asks only for `A`)", "!define B 1\n!ifndef A && B\nA -> C : drawn\n!endif\n!define A 1\n!ifndef A && C\nlost\n!endif", "A -> C : drawn")]
    [InlineData("an `!endfunction` or `!endprocedure` that ends nothing", "!endfunction\n!endprocedure\nA -> B", "A -> B")]
    [InlineData("An `!if` whose last branch is drawn needs no `!endif`", "!if 0\nlost\n!else\nA -> B", "A -> B")]
    [InlineData("A name without a value is a text, so `!if $nope` holds, and `!if $nope == 1` does not", "!if $nope\nA -> B\n!endif\n!if $nope == 1\nlost\n!endif", "A -> B")]
    [InlineData("A key that is not in a JSON value (`$o.nmae`) and `%get_variable_value(\"$nope\")` give an empty text", "!$o = {\"name\": \"Ida\"}\nA -> B : [$o.nmae] [%get_variable_value(\"$nope\")]", "A -> B : [] []")]
    [InlineData("`%json_remove` and `%json_set` change nothing when the list has no such item, and `%json_remove` when the object has no such key", "!$l = [1]\n!$o = {\"a\": 1}\nA -> B : %json_remove($l, 9) %json_set($l, 9, 2) %json_remove($o, \"b\")", "A -> B : [1] [1] {\"a\":1}")]
    [InlineData("`%upper(\"ſ\")` is `S`, but `ſ` there", "A -> B : %upper(\"ſ\")", "A -> B : S")]
    public void Readme_Preprocessor_GivesTheseLines(string words, string text, string lines)
    {
        Assert.Contains(words, Readme);
        Assert.Equal(PlantUmlDiagram.ToSvg($"@startuml\n{lines}\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\n{text}\n@enduml"));
    }

    [Fact]
    public void Readme_MistakeInABodyOrAFile_HasThePlaceItSays()
    {
        Assert.Contains("A mistake in a function, a procedure or a macro has the line in it, not the one of the call. A mistake in what a function or a macro of one line gives has the place of the call. A mistake in a file has the line of its `!include`, and the message names the file and the line there", Readme);
        Assert.Equal(3, Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\n!procedure $p()\n!$x = 1 / 0\n!endprocedure\n$p()\n@enduml")).Line);
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\n!include a.puml\n@enduml", _ => "A -> B\n!$x = 1 / 0"));
        Assert.Equal((2, "in 'a.puml', line 2, column 9: a division by zero"), (ex.Line, ex.Message));

        // The mistake is in the line that the calls make
        Assert.Equal(5, LineOf("!define M(a) a nonsense\nA -> B\n\nM(1)"));
        Assert.Equal(5, LineOf("!function $f() return \"nonsense\"\nA -> B\n\n$f()"));
        Assert.Equal(5, LineOf("!definelong M(a)\na nonsense\n!enddefinelong\nM(1)"));
        Assert.Equal(4, LineOf("!definelong M(a)\nA -> B\na nonsense\n!enddefinelong\nM(1)"));

        static int LineOf(string text) => Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{text}\n@enduml")).Line;
    }

    [Fact]
    public void Readme_WordsBehindTheStartAndTheEnd_ChangeNothing()
    {
        Assert.Contains("those behind `!else`, `@pause`, `@startuml`, `@enduml`", Readme);
        Assert.Equal(PlantUmlDiagram.ToSvg("@startuml\nA -> B\n@enduml"), PlantUmlDiagram.ToSvg("@startuml x\nA -> B\n@enduml x"));
    }

    [Theory]
    [InlineData("mind maps", "* a", "'mindmap' diagrams are not drawn by this version", "mindmap")]
    [InlineData("`@startjson`", "{}", "'json' diagrams are not drawn by this version", "json")]
    [InlineData("`(*) --> \"a\"`", "(*) --> \"a\"", "activity diagrams of the old syntax are not drawn by this version")]
    [InlineData("`%date()`", "A -> B : %date()", "the built-in function '%date()' is not supported (the drawing would change with the time)")]
    [InlineData("`%random()`", "A -> B : %random()", "the built-in function '%random()' is not supported (the drawing would change by chance)")]
    [InlineData("`%getenv(\"X\")`", "A -> B : %getenv(\"X\")", "the built-in function '%getenv()' is not supported (it reads the environment of the computer)")]
    [InlineData("`%load_json(\"x.json\")`", "A -> B : %load_json(\"x.json\")", "the built-in function '%load_json()' is not supported (the library opens no file by itself)")]
    [InlineData("`%reverse_hsluv_color(\"red\")`", "A -> B : %reverse_hsluv_color(\"red\")", "the built-in function '%reverse_hsluv_color()' is not supported (it needs the colors of HSLuv; %reverse_color is supported)")]
    [InlineData("those that ask for the themes and the files that PlantUML brings along", "A -> B : %get_all_theme()", "the built-in function '%get_all_theme()' is not supported yet")]
    [InlineData("one of the two values in `!$x = 5 6`", "!$x = 5 6\nA -> B : $x", "two values stand side by side, without a sign before '6'")]
    [InlineData("a `!while` without its `!endwhile`", "!while 1\nA -> B", "the '!while' has no '!endwhile'")]
    [InlineData("a text behind the call of a macro of several lines", "!definelong M(a)\nA -> B\nB -> A\n!enddefinelong\nM(1) x", "the text 'x' cannot stand behind the call of 'M', which has several lines")]
    [InlineData("the second turn of a loop inside a `!startsub` part", "!startsub X\n!foreach $i in [1, 2]\nA -> B : $i\n!endfor\n!endsub", "a loop cannot go back in a '!startsub' part, or into one")]
    [InlineData("The loops of a text, a file or a body have about 1,000 turns together", "!while 1\nA -> B\n!endwhile", "the loops go back more than 999 times")]
    [InlineData("`!theme`", "!theme plain\nA -> B", "'!theme' is not supported")]
    [InlineData("`<style>`", "<style>\n</style>\nA -> B", "<style> blocks are not supported")]
    [InlineData("`<img:...>`", "A -> B : <img:x.png>", "the creole markup '<img:x.png>' is not supported")]
    [InlineData("`<qrcode:...>`", "A -> B : <qrcode:x>", "the creole markup '<qrcode:x>' is not supported")]
    [InlineData("sprites", "sprite $x [2x2/16] {\nFF\nFF\n}\nA -> B", "sprites are not supported")]
    [InlineData("`<:smile:>`", "A -> B : <:smile:>", "the creole markup '<:smile:>' is not supported")]
    [InlineData("`<math>`", "A -> B : <math>x</math>", "the creole markup '<math>x</math>' is not supported")]
    [InlineData("`<latex>`", "A -> B : <latex>x</latex>", "the creole markup '<latex>x</latex>' is not supported")]
    [InlineData("such as `loop` without `end`", "loop x\nA -> B", "the group 'loop' is not closed")]
    [InlineData("a second diagram in the same text", "A -> B\n@enduml\n@startuml\nA -> B", "the text holds more than one diagram")]
    [InlineData("a participant that gets another kind after its first message", "A -> B\nactor A", "the participant 'A' is in use since line 2, so its kind cannot change")]
    [InlineData("an arrow with two texts (`then (yes)` and then `-> x;`)", "if (a?) then (yes)\n-> x;\n:b;\nendif", "an arrow has room for one text: 'x' comes after 'yes'")]
    [InlineData("Without the function an `!include` is refused in every form", "!include x.puml\nA -> B", "'!include' is refused: a diagram reads no file")]
    public void Readme_WhatIsRefused_IsRefused(string words, string body, string reason, string kind = "uml")
    {
        Assert.Contains(words, Readme);
        Assert.Equal(reason, Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@start{kind}\n{body}\n@end{kind}")).Message);
    }

    [Theory]
    [InlineData("all diagrams of an included file but the first (`!include a.puml!NAME` takes another one)", "!include a.puml", "A -> B : 1")]
    [InlineData("all diagrams of an included file but the first (`!include a.puml!NAME` takes another one)", "!include a.puml!NAME", "A -> B : 2")]
    [InlineData("a second `!include` of the same file (`!include_many` takes it again)", "!include a.puml\n!include a.puml", "A -> B : 1")]
    [InlineData("a second `!include` of the same file (`!include_many` takes it again)", "!include a.puml\n!include_many a.puml", "A -> B : 1\nA -> B : 1")]
    [InlineData("the name in `!include a.puml!NAME` when the file has no `@startuml`", "!include b.puml!NAME", "A -> B : 3")]
    public void Readme_IncludedFile_GivesTheseLines(string words, string text, string lines)
    {
        Assert.Contains(words, Readme);
        Assert.Equal(PlantUmlDiagram.ToSvg($"@startuml\n{lines}\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\n{text}\n@enduml", name => name == "b.puml" ? "A -> B : 3" : "lost\n@startuml\nA -> B : 1\n@enduml\n@startuml(id=NAME)\nA -> B : 2\n@enduml"));
    }

    [Fact]
    public void Readme_AuthorOfTheDiagram_CanReadAFileThatIsNoDiagram()
    {
        Assert.Contains("its text stands in the drawing, or in the message of a refusal", Readme);
        Assert.Contains("a secret", Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("@startuml\n!include a.txt\n@enduml", _ => "a secret")).Message, StringComparison.Ordinal);
    }

    // With a function for the files, which is never asked for these
    [Theory]
    [InlineData("the files that PlantUML brings along (`!include <C4/C4>`)", "!include <C4/C4>", "'!include <C4/C4>' is not supported yet: the library brings no files")]
    [InlineData("`!import`", "!import x.zip", "'!import' is not supported")]
    [InlineData("`!includedef`", "!includedef x", "'!includedef' is not supported")]
    [InlineData("An address, a drive, a path from the root and a name with a `:` are refused before your function is asked", "!include http://example.org/x", "'http://example.org/x' is no name that a diagram can include")]
    [InlineData("An address, a drive, a path from the root and a name with a `:` are refused before your function is asked", "!include C:/x", "'C:/x' is no name that a diagram can include")]
    [InlineData("An address, a drive, a path from the root and a name with a `:` are refused before your function is asked", "!include /x", "'/x' is no name that a diagram can include")]
    [InlineData("An address, a drive, a path from the root and a name with a `:` are refused before your function is asked", "!include x:y", "'x:y' is no name that a diagram can include")]
    public void Readme_IncludeThatIsRefused_IsNeverAskedFor(string words, string body, string reason)
    {
        Assert.Contains(words, Readme);
        Assert.Equal(reason, Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml", _ => throw new InvalidOperationException())).Message);
    }

    // The two texts give the same drawing
    [Theory]
    [InlineData("`skin rose`", "class A", "skin rose\nclass A")]
    [InlineData("`!pragma`", "class A", "!pragma teoz true\nclass A")]
    [InlineData("`!option`", "class A", "!option handwritten true\nclass A")]
    [InlineData("So are `!assume`, `minwidth`, `page` and `rotate`, as in PlantUML", "class A", "!assume transparent dark\nminwidth 600\npage 2x2\nrotate\nclass A")]
    [InlineData("a `skinparam` for one stereotype (`BackgroundColor<<a>>`)", "class A <<a>>", "skinparam class {\nBackgroundColor<<a>> pink\n}\nclass A <<a>>")]
    [InlineData("such as `shadowing`, `roundCorner`, `handwritten`, `monochrome` or `wrapWidth`", "class A", "skinparam shadowing true\nskinparam roundCorner 20\nskinparam handwritten true\nskinparam monochrome true\nskinparam wrapWidth 20\nclass A")]
    [InlineData("A `skinparam` between two messages or two actions counts for the whole diagram", "skinparam arrowFontSize 30\nA -> B : x\nA -> B : y", "A -> B : x\nskinparam arrowFontSize 30\nA -> B : y")]
    [InlineData("Of a gradient (`#red/blue`) only the first colour is drawn", "class A #red", "class A #red/blue")]
    [InlineData("`hide [A]` does not hide the component `[A]`", "[A] --> [B]", "[A] --> [B]\nhide [A]")]
    [InlineData("in other places it is left out", "class A", "class A [[http://a.test]]")]
    [InlineData("the last `title`, `header`, `footer`, `caption`, `legend` and `mainframe`", "title two\nclass A", "title one\ntitle two\nclass A")]
    [InlineData("the last `title`, `header`, `footer`, `caption`, `legend` and `mainframe`", "header two\nclass A", "header one\nheader two\nclass A")]
    [InlineData("the last `title`, `header`, `footer`, `caption`, `legend` and `mainframe`", "footer two\nclass A", "footer one\nfooter two\nclass A")]
    [InlineData("the last `title`, `header`, `footer`, `caption`, `legend` and `mainframe`", "caption two\nclass A", "caption one\ncaption two\nclass A")]
    [InlineData("the last `title`, `header`, `footer`, `caption`, `legend` and `mainframe`", "legend two\nclass A", "legend one\nlegend two\nclass A")]
    [InlineData("the last `title`, `header`, `footer`, `caption`, `legend` and `mainframe`", "mainframe two\nclass A", "mainframe one\nmainframe two\nclass A")]
    [InlineData("the last name of a swimlane", "|a| y\n:b;\n|c|\n:d;\n|a| y\n:e;", "|a| x\n:b;\n|c|\n:d;\n|a| y\n:e;")]
    [InlineData("for an element that is declared twice the name, the stereotypes and the type parameter of one declaration", "class \"x\" as A", "class \"x\" as A\nclass \"y\" as A")]
    [InlineData("for an element that is declared twice the name, the stereotypes and the type parameter of one declaration", "state \"y\" as A", "state \"x\" as A\nstate \"y\" as A")]
    [InlineData("for an element that is declared twice the name, the stereotypes and the type parameter of one declaration", "component \"y\" as A", "component \"x\" as A\ncomponent \"y\" as A")]
    [InlineData("for an element that is declared twice the name, the stereotypes and the type parameter of one declaration", "package \"x\" as P {\nclass A\nclass B\n}", "package \"x\" as P {\nclass A\n}\npackage \"y\" as P {\nclass B\n}")]
    [InlineData("for an element that is declared twice the name, the stereotypes and the type parameter of one declaration", "class A <<y>>", "class A <<x>>\nclass A <<y>>")]
    [InlineData("for an element that is declared twice the name, the stereotypes and the type parameter of one declaration", "class A<Y>", "class A<X>\nclass A<Y>")]
    [InlineData("`A --> B` and then `class \"Order book\" as B` shows `B`", "A --> B\nclass B", "A --> B\nclass \"Order book\" as B")]
    [InlineData("In a class diagram `package \"Web shop\" as \"Shop\" {` shows `Shop`", "package \"Shop\" {\nclass A\n}", "package \"Web shop\" as \"Shop\" {\nclass A\n}")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "class A\nnote right of A : n", "class A\nnote right of A <<x>> : n")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "A --> B : t\nclass A", "A --> B <<x>> : t\nclass A")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "A -> B : t", "A -> B <<x>> : t")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "start\n:a;", "start\n:a; <<x>>")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "start\npartition P {\n:a;\n}", "start\npartition P <<x>> {\n:a;\n}")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "state A", "state A <<x>>")]
    [InlineData("the stereotype of a note, a link, a message, an action, a partition, a state or a box with its title in quotes", "box \"b\"\nparticipant A\nend box", "box \"b\" <<x>>\nparticipant A\nend box")]
    [InlineData("the tip of an address (`{tip}`)", "A -> B : [[http://a.test label]]", "A -> B : [[http://a.test{tip} label]]")]
    [InlineData("the name of a swimlane that stands alone", ":a;", "|x|\n:a;")]
    [InlineData("the members of a `circle` and all texts of a `diamond`", "class B\ncircle A", "class B\ncircle A\nA : x")]
    [InlineData("the members of a `circle` and all texts of a `diamond`", "class B\n() A", "class B\n() A\nA : x")]
    [InlineData("the members of a `circle` and all texts of a `diamond`", "class B\ndiamond A", "class B\ndiamond \"x\" as A <<s>>\nA : y")]
    [InlineData("in a text an icon or a colour that does not exist (`<&nope>`, `<color:nope>`)", "A -> B : a", "A -> B : a<&nope>")]
    [InlineData("in a text an icon or a colour that does not exist (`<&nope>`, `<color:nope>`)", "A -> B : a", "A -> B : <color:nope>a</color>")]
    [InlineData("A `~` before a mark keeps the mark as it is written", "A -> B : &#42;&#42;x&#42;&#42;", "A -> B : ~**x**")]
    [InlineData("A tag that is not closed counts to the end of its line", "A -> B : <b>x</b>\\ny", "A -> B : <b>x\\ny")]
    public void Readme_WhatIsPassedOver_ChangesNothing(string words, string without, string with)
    {
        Assert.Contains(words, Readme);
        Assert.Equal(PlantUmlDiagram.ToSvg($"@startuml\n{without}\n@enduml"), PlantUmlDiagram.ToSvg($"@startuml\n{with}\n@enduml"));
    }

    [Theory]
    [InlineData("The label of a link between a note and an element is drawn", "class A\nnote \"n\" as N\nN .. A : label", ">label<")]
    [InlineData("for example `List<String>`", "A -> B : List<String>", ">List&lt;String&gt;<")]
    public void Readme_WhatIsDrawn_IsDrawn(string words, string body, string svg)
    {
        Assert.Contains(words, Readme);
        Assert.Contains(svg, PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));
    }
}
