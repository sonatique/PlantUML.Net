using System.Xml.Linq;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of the function in the documentation of <see cref="PlantUmlDiagram"/> and in the README, which callers copy.
/// </summary>
public class PlantUmlDiagramExampleTests
{
    /// <summary>
    ///     Gives the files in a folder. This is the text of the documentation, letter by letter.
    /// </summary>
    static string? ReadInFolder(string folder, string? name)
    {
        if (name is null || name.StartsWith("../", StringComparison.Ordinal))
        {
            return null;
        }

        // The folder ends with a separator, so that "docs" does not stand for "docs-old" too
        var root = Path.GetFullPath(folder);
        root = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Join(root, name));
        if (!path.StartsWith(root, StringComparison.Ordinal) || !File.Exists(path))
        {
            return null;
        }

        // The length of the open file, because FileInfo gives the one of a link and not of its target
        using var file = File.OpenText(path);
        return file.BaseStream.Length <= 800_000 ? file.ReadToEnd() : null;
    }

    /// <summary>
    ///     Validates that the function of this file is the one that a caller reads.
    /// </summary>
    [Fact]
    public void Example_IsTheFunctionOfTheseTests()
    {
        var documentation = XDocument.Load(Path.Join(AppContext.BaseDirectory, "Sonatique.PlantUml.xml"));
        var example = Assert.Single(documentation.Descendants("example"));

        // Assert
        Assert.Contains("ToSvg(source, name => ReadInFolder(folder, name))", example.Element("c")!.Value, StringComparison.Ordinal);
        Assert.Contains(Trimmed(example.Element("code")!.Value), Trimmed(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "PlantUmlDiagramExampleTests.cs"))), StringComparison.Ordinal);
        Assert.Contains(Trimmed(example.Element("code")!.Value), Trimmed(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Notices", "README.md"))), StringComparison.Ordinal);

        static string Trimmed(string code) => string.Join('\n', code.Split('\n').Select(line => line.Trim())).Trim();
    }

    /// <summary>
    ///     Validates that the function gives the files in the folder, and none beside it, whatever the name is: also one
    ///     that the library never asks for.
    /// </summary>
    [Fact]
    public void Example_ReadInFolder_StaysInTheFolder()
    {
        // Arrange
        var place = Directory.CreateTempSubdirectory("plantuml-net-").FullName;
        try
        {
            var folder = Path.Join(place, "docs");
            Directory.CreateDirectory(Path.Join(folder, "sub"));
            Directory.CreateDirectory(Path.Join(place, "docs-old"));
            File.WriteAllText(Path.Join(folder, "a.puml"), "a");
            File.WriteAllText(Path.Join(folder, "sub", "b.puml"), "A -> B : b");
            string[] secrets = [Path.Join(place, "secret.puml"), Path.Join(place, "\u0301secret.puml"), Path.Join(place, "docs-old", "secret.puml")];
            Assert.All(secrets, path => File.WriteAllText(path, "secret"));

            // Act / Assert
            Assert.Equal("a", ReadInFolder(folder, "a.puml"));
            Assert.Equal("a", ReadInFolder(folder + "/", "sub/../a.puml"));
            Assert.Equal("a", ReadInFolder(Path.GetPathRoot(folder)!, Path.GetRelativePath(Path.GetPathRoot(folder)!, Path.Join(folder, "a.puml"))));
            Assert.All(
                [null, "", "no.puml", "sub", "../secret.puml", "../\u0301secret.puml", "../docs-old/secret.puml", "sub/../../secret.puml", "sub/../../docs-old/secret.puml", .. secrets],
                name => Assert.Null(ReadInFolder(folder, name)));

            // (no folder is not the root)
            Assert.Throws<ArgumentException>(() => ReadInFolder(string.Empty, "a.puml"));

            // A file that no diagram can take is not read
            File.WriteAllText(Path.Join(folder, "long.puml"), new string('\'', 800_000));
            Assert.Equal(800_000, ReadInFolder(folder, "long.puml")!.Length);
            File.AppendAllText(Path.Join(folder, "long.puml"), "'");
            Assert.Null(ReadInFolder(folder, "long.puml"));
            if (TryLink(Path.Join(folder, "link.puml"), Path.Join(folder, "long.puml")))
            {
                Assert.Null(ReadInFolder(folder, "link.puml"));
            }

            Assert.Equal(PlantUmlDiagram.ToSvg("A -> B : b"), PlantUmlDiagram.ToSvg("!include sub/b.puml", name => ReadInFolder(folder, name)));
            Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg("!include ../\u0301secret.puml", name => ReadInFolder(folder, name)));
        }
        finally
        {
            Directory.Delete(place, recursive: true);
        }

        // Windows lets not every account make a link
        static bool TryLink(string path, string target)
        {
            try
            {
                File.CreateSymbolicLink(path, target);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
