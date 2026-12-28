// Expands every .puml in a folder with the preprocessor, to compare the text with that of PlantUML (-preproc).
// Beside each file goes <name>.ours with its statements, or <name>.refused with "line:column reason". An error that is no
// refusal goes to <name>.failed. started.log has the names in the order in which they began: after an error that ends the
// program, such as a stack overflow, it is one of those without a result.
// An included file is read from the folder; one outside of it is not there.
// Usage: dotnet run tools/expand.cs -- <folder>
#:project ../src/Sonatique.PlantUml/Sonatique.PlantUml.csproj
// The library shows its internal types to the assembly with this name
#:property AssemblyName=Sonatique.PlantUml.Tests
using System.Text;
using Sonatique.PlantUml;
using Sonatique.PlantUml.Syntax;

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: expand.cs <folder>");
    return 2;
}

// Java writes half an emoji as a question mark
var utf8 = Encoding.GetEncoding("utf-8", new EncoderReplacementFallback("?"), DecoderFallback.ReplacementFallback);

using var started = TextWriter.Synchronized(new StreamWriter(Path.Join(args[0], "started.log")) { AutoFlush = true });

Parallel.ForEach(Directory.GetFiles(args[0], "*.puml"), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, file =>
{
    // A result of an earlier run must not stand for this one
    foreach (var ending in new[] { ".ours", ".refused", ".failed" })
    {
        File.Delete(Path.ChangeExtension(file, ending));
    }

    started.WriteLine(Path.GetFileNameWithoutExtension(file));

    try
    {
        using var limit = new CancellationTokenSource(10_000);
        var statements = Preprocessor.Run(File.ReadAllText(file), PlantUmlLimits.Default, limit.Token, Include).Block.Statements;

        // A line end inside a statement is a fault, so it must not look like two statements
        var lines = statements.Select(s => (s.Indent + s.Text + s.Trail).Replace('\n', '\u240A') + "\n");
        Write(".ours", string.Concat(lines));
    }
    catch (PlantUmlException e)
    {
        Write(".refused", $"{e.Line}:{e.Column} {e.Message}\n");
    }
    catch (Exception e)
    {
        Write(".failed", $"{e}\n");
    }

    void Write(string ending, string text) => File.WriteAllBytes(Path.ChangeExtension(file, ending), utf8.GetBytes(text));
});
return 0;

string? Include(string name) => !name.StartsWith("../", StringComparison.Ordinal) && Path.Join(args[0], name) is var path && File.Exists(path) ? File.ReadAllText(path) : null;
