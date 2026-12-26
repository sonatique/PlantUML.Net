// Draws every .puml below the given folders, to compare the drawings of two versions of the library.
// Each drawing goes to <out>/<folder name>/<relative path with - for />.svg, or .txt with the reason.
// Usage: dotnet run tools/draw.cs -- <out> <folder>...
#:project ../src/Sonatique.PlantUml/Sonatique.PlantUml.csproj
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Sonatique.PlantUml;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: draw.cs <out> <folder>...");
    return 2;
}

var output = args[0];
var files = args.Skip(1)
    .SelectMany(folder => Directory.GetFiles(folder, "*.puml", SearchOption.AllDirectories).Select(file => (Folder: folder, File: file)))
    .ToList();
var results = new ConcurrentBag<(string Set, string? Error, double Ms)>();

Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, f =>
{
    var set = Path.GetFileName(f.Folder.TrimEnd('/', '\\'));
    var name = Path.GetRelativePath(f.Folder, f.File).Replace('\\', '-').Replace('/', '-');
    var target = Path.Combine(output, set, name);
    Directory.CreateDirectory(Path.Combine(output, set));

    // A drawing of an earlier run must not stand for this one
    File.Delete(target + ".svg");
    File.Delete(target + ".txt");

    string? error = null;
    var watch = Stopwatch.StartNew();

    // A deep diagram is refused when the stack is too short, so a large one keeps that out of the comparison
    var thread = new Thread(
        () =>
        {
            try
            {
                using var limit = new CancellationTokenSource(10_000);
                File.WriteAllText(target + ".svg", PlantUmlDiagram.ToSvg(File.ReadAllText(f.File), limit.Token));
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message.Split('\n')[0];
                File.WriteAllText(target + ".txt", (e is PlantUmlException { Line: > 0 } p ? $"line {p.Line}, column {p.Column}: " : "") + error);
            }
        },
        64 << 20);
    thread.Start();
    thread.Join();
    results.Add((set, error, watch.Elapsed.TotalMilliseconds));
});

foreach (var set in results.GroupBy(r => r.Set).OrderBy(g => g.Key, StringComparer.Ordinal))
{
    Console.WriteLine($"{set.Key}: {set.Count(r => r.Error is null)} of {set.Count()} drawn, slowest {set.Max(r => r.Ms):0} ms");

    // Without the long quoted words, so that one reason counts once
    var reasons = set.Where(r => r.Error is not null)
        .GroupBy(r => Regex.Replace(r.Error!, "'[^']*'", m => m.Value.Length > 32 ? "'…'" : m.Value))
        .OrderByDescending(g => g.Count())
        .ThenBy(g => g.Key, StringComparer.Ordinal);
    foreach (var reason in reasons)
    {
        Console.WriteLine($"  {reason.Count(),3}  {reason.Key}");
    }
}

return 0;
