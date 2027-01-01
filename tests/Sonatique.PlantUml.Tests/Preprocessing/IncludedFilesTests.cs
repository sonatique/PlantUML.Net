using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Tests.Preprocessing;

/// <summary>
///     Tests of <see cref="IncludedFiles"/>: the name that the caller gets, and the lines of a file.
///     <see cref="PreprocessorRunTests"/> says what the marks in the comments are.
/// </summary>
public class IncludedFilesTests
{
    /// <summary>
    ///     Validates the name for the caller: relative to the diagram, with <c>/</c> only, without <c>.</c>, and with
    ///     <c>..</c> only at its start (I10, I21). Every other name is never asked for (decision 3).
    /// </summary>
    /// <param name="folder">The folder of the file that has the include.</param>
    /// <param name="name">The name in the include.</param>
    /// <param name="expected">The name for the caller, or null.</param>
    [Theory]
    [InlineData("", "a.puml", "a.puml")]
    [InlineData("sub", "a.puml", "sub/a.puml")]
    [InlineData("sub", "../b.puml", "b.puml")]
    [InlineData(".", "../x", "../x")]
    [InlineData("..", "../x", "../../x")]
    [InlineData("../lib", "x", "../lib/x")]
    [InlineData("../lib", "../x", "../x")]
    [InlineData("a/b", "../../../x", "../x")]
    [InlineData("", "sub\\a.puml", "sub/a.puml")]
    [InlineData("", ".\\sub//./deep/../a.puml/", "sub/a.puml")]
    [InlineData("", "Ä b/é 😀.puml", "Ä b/é 😀.puml")]
    [InlineData("", "A.puml", "A.puml")]
    [InlineData("", ".hidden/..x/x..y/...z", ".hidden/..x/x..y/...z")]
    [InlineData("", "\"x.puml\"", "\"x.puml\"")] // I13: a name that no caller finds
    [InlineData("", "x.puml ' c", "x.puml ' c")]
    [InlineData("", "a%2f..%2fb", "a%2f..%2fb")]
    [InlineData("", "console.puml/com10/nulls.x", "console.puml/com10/nulls.x")]
    [InlineData("", "http://example.org/x.puml", null)]
    [InlineData("", "https://example.org/x.puml", null)]
    [InlineData("", "HTTPS:\\\\example.org\\x.puml", null)]
    [InlineData("", "ftp://example.org/x.puml", null)]
    [InlineData("", "file:x.puml", null)]
    [InlineData("", "file:///C:/x.puml", null)]
    [InlineData("", "data:text/plain,x", null)]
    [InlineData("", "./http://example.org/x", null)]
    [InlineData("", "//server/share/x.puml", null)]
    [InlineData("", "\\\\server\\share\\x.puml", null)]
    [InlineData("", "\\\\?\\C:\\x.puml", null)]
    [InlineData("", "\\\\.\\pipe\\x", null)]
    [InlineData("", "/etc/passwd", null)]
    [InlineData("", "\\x.puml", null)]
    [InlineData("", "C:/x.puml", null)]
    [InlineData("", "C:\\x.puml", null)]
    [InlineData("", "C:x.puml", null)]
    [InlineData("", "sub/C:/x.puml", null)]
    [InlineData("", "x.puml::$DATA", null)]
    [InlineData("", "~/x.puml", null)]
    [InlineData("", "~user/x.puml", null)]
    [InlineData("", "sub/../~/x.puml", null)]
    [InlineData("sub", "~/x.puml", null)]
    [InlineData("sub", "[x]", null)]
    [InlineData("", "::/x.puml", null)]
    [InlineData("", "[x]", null)]
    [InlineData("", "<C4/C4_Context>", null)]
    [InlineData("", "", null)]
    [InlineData("", ".", null)]
    [InlineData("", "sub/..", null)]
    [InlineData("sub", "../..", null)]
    [InlineData("", "../..", null)]
    [InlineData("", "a/ x.puml", "a/ x.puml")]
    [InlineData("", "x.puml ", null)] // (Windows drops the blanks and the full stops at the end of a name)
    [InlineData("", "x.puml.", null)]
    [InlineData("", ".. /x.puml", null)]
    [InlineData("", " ../x.puml", null)]
    [InlineData("", ".../x.puml", null)]
    [InlineData("", "sub./x.puml", null)]
    [InlineData("", "a\u00a0/x", null)]
    [InlineData("", "a\tb", null)]
    [InlineData("", "a\nb", null)]
    [InlineData("", "a\0.puml", null)]
    [InlineData("", "a\u0085b", null)]
    [InlineData("", "a\u2028b", null)]
    [InlineData("", "a\ue100b", null)] // (%newline())
    [InlineData("", "a\ufdefb", null)] // (the mark of a nested diagram, as %chr(65007))
    [InlineData("", "a\ufffdb", null)]
    [InlineData("", "NUL", null)]
    [InlineData("", "sub/con.puml", null)]
    [InlineData("", "aux .x/a", null)]
    [InlineData("", "com1.tar.gz", null)]
    [InlineData("", "Lpt\u00b2", null)]
    [InlineData("", "CONIN$", null)]
    [InlineData("", "conout$.x", null)]
    public void IncludedFiles_Combine_GivesTheNameForTheCaller(string folder, string name, string? expected) =>
        Assert.Equal(expected, IncludedFiles.Combine(folder, name));

    /// <summary>
    ///     Validates that a name with half an emoji is never asked for, and one that is too long with its folder is not
    ///     either.
    /// </summary>
    [Fact]
    public void IncludedFiles_Combine_HalfAnEmojiOrALongName_IsNoName()
    {
        // (a test row cannot hold half an emoji)
        Assert.Null(IncludedFiles.Combine(string.Empty, "a\ud83d.puml"));
        Assert.Null(IncludedFiles.Combine(string.Empty, "\ude00a.puml"));
        Assert.Equal(1_000, IncludedFiles.Combine("sub", new string('x', 996))!.Length);
        Assert.Null(IncludedFiles.Combine("sub", new string('x', 997)));
        Assert.Null(IncludedFiles.Combine(string.Empty, string.Concat(Enumerable.Repeat("../", 1_000)) + "x"));
    }

    /// <summary>
    ///     Validates what a caller may take for granted, with names made by chance: a careless join of a folder and a name
    ///     that does not start with <c>../</c> stays in the folder.
    /// </summary>
    [Fact]
    public void IncludedFiles_Combine_NameWithoutParent_StaysInTheFolder()
    {
        // Arrange
        string[] pieces = ["a", "b.puml", "../", "../", "..\\", ".", "..", "...", "/", "/", "\\", ":", "C:", "~", " ", "\0", "\t", "nul", "[", "]", "<", ">", "?", "*", "|", "\"", "%2e", "\u2028", "é"];
        var random = new Random(20261228);
        var root = Path.GetFullPath(Path.Join(Path.GetTempPath(), "one", "two", "three"));
        var (inside, outside) = (0, 0);

        // Act / Assert
        for (var i = 0; i < 20_000; i++)
        {
            var folder = IncludedFiles.Combine(string.Empty, Make()) ?? string.Empty;
            if (IncludedFiles.Combine(folder, Make()) is not { } name)
            {
                continue;
            }

            Assert.False(Path.IsPathRooted(name), name);
            var parts = name.Split('/');
            Assert.DoesNotContain(parts, p => p is "" or ".");
            Assert.DoesNotContain("..", parts.SkipWhile(p => p == ".."));
            Assert.NotEqual("..", parts[^1]);
            var path = Path.GetFullPath(Path.Combine(root, name));
            if (name.StartsWith("../", StringComparison.Ordinal))
            {
                outside++;
                Assert.False(path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal), name);
            }
            else
            {
                inside++;
                Assert.Equal(root + Path.DirectorySeparatorChar + name.Replace('/', Path.DirectorySeparatorChar), path);
            }

            // The name of a name is the same one, so "once for each name" holds
            Assert.Equal(name, IncludedFiles.Combine(string.Empty, name));
        }

        Assert.True(inside > 1_000 && outside > 500, $"{inside} and {outside}");

        string Make() => string.Concat(Enumerable.Range(0, random.Next(1, 7)).Select(_ => pieces[random.Next(pieces.Length)]));
    }

    /// <summary>
    ///     Validates the lines that <c>!include</c> takes from a file (I6 to I9, I23, R5).
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="choice">What stands behind the last <c>!</c>, or null.</param>
    /// <param name="expected">The lines.</param>
    [Theory]
    [InlineData("", null, "")]
    [InlineData("\n", null, "[]")]
    [InlineData("a\r\n b \rc\n", null, "[a][b][c]")]
    [InlineData("a\n\n", null, "[a][]")]
    [InlineData("a \\\nb", null, "[a \\][b]")] // R5
    [InlineData("' c\na /' c '/\n/' c\nc '/", null, "[a]")] // I9
    [InlineData("---\ntitle: x\n---\na", null, "[a]")] // I23
    [InlineData("---\na", null, "[---][a]")]
    [InlineData("a\n@pause\nb\n!exit\nc", null, "[a][@pause][b][!exit][c]")]
    [InlineData("@startuml\na\n@pause\nb\n!exit\nc\n@enduml", null, "[a][@pause][b][!exit][c]")]
    [InlineData("a", "7", "[a]")]
    [InlineData("a", "x", "[a]")]
    [InlineData("a\n@startuml\nb \\\nc\n@enduml\nd", null, "[b c]")] // I8
    [InlineData("  @startmindmap x\nb", null, "[b]")]
    [InlineData("@startuml\n---\nx\n---\nb\n@enduml", null, "[b]")]
    [InlineData("@startuml /' c\nc '/\nb\n@enduml", null, "[b]")]
    [InlineData("' @startuml\n/' c\n@startuml\n'/\na", null, "[a]")]
    [InlineData("@startuml\na\n@enduml\n@startuml(id=x)\nb\n@enduml\n@startuml(id=third)\nc\n@enduml", "0", "[a]")] // I6
    [InlineData("@startuml\na\n@enduml\n@startuml(id=x)\nb\n@enduml\n@startuml(id=third)\nc\n@enduml", "002", "[c]")]
    [InlineData("@startuml\na\n@enduml\n@startuml(id=x)\nb\n@enduml\n@startuml(id=third)\nc\n@enduml", "third", "[c]")] // I7
    [InlineData("@startuml\na\n@startuml\nb\n@enduml", null, "[a][@startuml][b]")]
    [InlineData("@startuml\na\n@startuml\nb\n@enduml", "1", "[b]")]
    [InlineData("@startuml(id=xy)\na\n@enduml\n@startuml(id=xy,id=x)\nb\n@enduml", "x", "[b]")]
    [InlineData("@startuml(id=\u0660)\na\n@enduml", "\u0660", "[a]")] // (a digit of another script is a letter of a name)
    public void IncludedFiles_Block_GivesTheLinesOfTheFile(string text, string? choice, string expected) =>
        Assert.Equal(expected, string.Concat(IncludedFiles.Block(FileOf(text), choice, new PlantUmlLocation(7, 3)).Select(s => $"[{s.Text}]")));

    /// <summary>
    ///     Validates the lines that <c>!includesub file!part</c> takes from a file (P3, P4).
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="expected">The lines of the part <c>A</c>.</param>
    [Theory]
    [InlineData("a\n!startsub A\nb \\\nc\n!endsub\nd\n!startsub B\ne\n!endsub", "[b c]")]
    [InlineData("@startuml\n!startsub A\na\n!endsub\n@enduml\n@startuml\n!startsub A\n' c\nb\n!endsub x\n@enduml", "[a][b]")]
    [InlineData("!startsub B\nx\n!startsub A\na\n!endsub", "[a]")]
    [InlineData("!startsub A\n' c\n!endsub", "")]
    [InlineData("!if 0\n!startsub A\n!endif\n!endsub", "[!endif]")]
    [InlineData("@pause\n!startsub A\na\n@pause\nb\n!exit\nc\n!endsub", "[a][@pause][b][!exit][c]")]
    [InlineData("---\n!startsub A\na\n!endsub\n---\n!startsub A\nb\n!endsub", "[a][b]")] // (a header is none here)
    public void IncludedFiles_Part_GivesTheLinesOfThePart(string text, string expected) =>
        Assert.Equal(expected, string.Concat(IncludedFiles.Part(FileOf(text), "A", new PlantUmlLocation(7, 3)).Select(s => $"[{s.Text}]")));

    /// <summary>
    ///     Validates what a file is refused for: what it does not have at the include, and a mistake in it at its place.
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="choice">The block, or a part behind a <c>#</c>.</param>
    /// <param name="message">The message.</param>
    [Theory]
    [InlineData("@startuml\na\n@enduml", "1", "'d/f.puml' has no diagram '1'")]
    [InlineData("@startuml\na\n@enduml", "99999999999999999999", "'d/f.puml' has no diagram '99999999999999999999'")]
    [InlineData("@startuml\na\n@enduml", "", "'d/f.puml' has no diagram ''")]
    [InlineData("@startuml\na\n@enduml", "-0", "'d/f.puml' has no diagram '-0'")]
    [InlineData("@startuml(id=x_y)\na", "x", "'d/f.puml' has no diagram 'x'")]
    [InlineData("@startuml id=x\na\n@startuml y\n@startuml(id=x2)", "x", "'d/f.puml' has no diagram 'x'")]
    [InlineData("a\n @enduml\nb", null, "in 'd/f.puml', line 2, column 2: '@enduml' ends a diagram that no '@start' begins")] // I25
    [InlineData("a\nb /' c\n/' d\ne", null, "in 'd/f.puml', line 3, column 1: the comment that starts here with /' has no end")]
    [InlineData("a", "#A", "'d/f.puml' has no part 'A'")]
    [InlineData("", "#A", "'d/f.puml' has no part 'A'")]
    [InlineData("!startsub B\n!endsub", "#A", "'d/f.puml' has no part 'A'")]
    [InlineData("!startsub a\n!endsub", "#A", "'d/f.puml' has no part 'A'")]
    [InlineData("!startsub A\na", "#A", "in 'd/f.puml', line 1, column 1: the '!startsub' has no '!endsub'")]
    [InlineData("!startsub A\na\n!startsub B\n!endsub\n!endsub", "#A", "in 'd/f.puml', line 1, column 1: the '!startsub' has no '!endsub' before the next one, in line 3 of 'd/f.puml'")]
    [InlineData("@startuml\n!startsub A\na\n@enduml", "#A", "in 'd/f.puml', line 4, column 1: '@enduml' stands in a part")]
    [InlineData("!startsub A\n!endsub\n!startsub b c\n!endsub", "#A", "in 'd/f.puml', line 3, column 11: 'b c' is no name of a part")]
    [InlineData("!STARTSUB A\n!endsub", "#A", "in 'd/f.puml', line 1, column 1: '!STARTSUB' is not written in small letters")]
    public void IncludedFiles_FileWithAMistake_IsRefused(string text, string? choice, string message)
    {
        var ex = Assert.Throws<PlantUmlException>(() => choice is ['#', ..]
            ? IncludedFiles.Part(FileOf(text), choice[1..], new PlantUmlLocation(7, 3))
            : IncludedFiles.Block(FileOf(text), choice, new PlantUmlLocation(7, 3)));
        Assert.Equal((7, 3, message), (ex.Line, ex.Column, ex.Message));
        Assert.NotNull(ex.Hint);
    }

    /// <summary>
    ///     Gets the line table of a file that the diagram includes in line 7.
    /// </summary>
    /// <param name="text">Its text.</param>
    /// <returns>The table.</returns>
    private static SourceLines FileOf(string text) => new(text, "d/f.puml", new PlantUmlLocation(7, 3));
}
