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
}
