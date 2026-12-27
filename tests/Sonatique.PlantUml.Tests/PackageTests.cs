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
    }

    [Theory]
    [InlineData("mind maps", "* a", "'mindmap' diagrams are not drawn by this version", "mindmap")]
    [InlineData("`@startjson`", "{}", "'json' diagrams are not drawn by this version", "json")]
    [InlineData("`(*) --> \"a\"`", "(*) --> \"a\"", "activity diagrams of the old syntax are not drawn by this version")]
    [InlineData("`!if`", "!if (1 == 1)\nA -> B\n!endif", "the preprocessor directive '!if' is not supported")]
    [InlineData("`!procedure`", "!procedure $x()\n!endprocedure", "the preprocessor directive '!procedure' is not supported")]
    [InlineData("macros with parameters", "!define X(a) a", "the macro 'X' has parameters, which are not supported")]
    [InlineData("`%date()`", "A -> B : %date()", "the built-in function '%date()' is not supported (the drawing would change with the time)")]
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
    [InlineData("An `!include` in the diagram, in every form, is refused", "!include x.puml\nA -> B", "'!include' is refused: a diagram reads no file")]
    public void Readme_WhatIsRefused_IsRefused(string words, string body, string reason, string kind = "uml")
    {
        Assert.Contains(words, Readme);
        Assert.Equal(reason, Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@start{kind}\n{body}\n@end{kind}")).Message);
    }

    // The two texts give the same drawing
    [Theory]
    [InlineData("`skin rose`", "class A", "skin rose\nclass A")]
    [InlineData("`!pragma`", "class A", "!pragma teoz true\nclass A")]
    [InlineData("a `skinparam` for one stereotype (`BackgroundColor<<a>>`)", "class A <<a>>", "skinparam class {\nBackgroundColor<<a>> pink\n}\nclass A <<a>>")]
    [InlineData("such as `shadowing`, `roundCorner`, `handwritten`, `monochrome` or `wrapWidth`", "class A", "skinparam shadowing true\nskinparam roundCorner 20\nskinparam handwritten true\nskinparam monochrome true\nskinparam wrapWidth 20\nclass A")]
    [InlineData("A `skinparam` between two messages or two actions counts for the whole diagram", "skinparam arrowFontSize 30\nA -> B : x\nA -> B : y", "A -> B : x\nskinparam arrowFontSize 30\nA -> B : y")]
    [InlineData("Of a gradient (`#red/blue`) only the first colour is drawn", "class A #red", "class A #red/blue")]
    [InlineData("`hide [A]` does not hide the component `[A]`", "[A] --> [B]", "[A] --> [B]\nhide [A]")]
    [InlineData("in other places it is left out", "class A", "class A [[http://a.test]]")]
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
