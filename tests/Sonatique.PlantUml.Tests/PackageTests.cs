namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Tests of what the package gives to other programs.
/// </summary>
public class PackageTests
{
    [Fact]
    public void PublicTypes_AreTheTwoPromised() =>
        Assert.Equal(["PlantUmlDiagram", "PlantUmlException"],
            typeof(PlantUmlDiagram).Assembly.GetExportedTypes().Select(type => type.Name).Order());

    [Fact]
    public void Notices_NameTheIcons()
    {
        var folder = Path.Join(AppContext.BaseDirectory, "Notices");
        var licence = File.ReadAllText(Path.Join(folder, "LICENSE-openiconic.txt"));
        Assert.Contains("The MIT License (MIT)", licence);
        Assert.Contains("Copyright (c) 2014 Waybury", licence);
        Assert.Contains("| Open Iconic (223 icons) | as in PlantUML 1.2026.10 | MIT | Copyright (c) 2014 Waybury | `licenses/LICENSE-openiconic.txt` |", File.ReadAllText(Path.Join(folder, "third-party-provenance.txt")));
    }
}
