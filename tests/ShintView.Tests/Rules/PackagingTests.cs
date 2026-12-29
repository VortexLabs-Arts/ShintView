using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class PackagingTests
{
    [Fact]
    public void NoFileThatShintViewNeedsIsLeftOut()
    {
        var needed = new HashSet<string>();
        var waiting = new Stack<string>(["ShintView", "System.Private.CoreLib"]);
        while (waiting.TryPop(out var name))
        {
            if (needed.Add($"{name}.dll") && FileOf(name) is { } file)
            {
                foreach (var reference in ReferencesOf(file))
                {
                    waiting.Push(reference);
                }
            }
        }

        var leftOut = File.ReadAllLines(Path.Combine(Repository.Root, "src", "ShintView.App", "unused-files.txt"));
        Assert.True(needed.Count > 60, $"{needed.Count} files");
        Assert.Contains("System.Linq.dll", needed);
        Assert.NotEmpty(leftOut);
        Assert.Empty(leftOut.Intersect(needed));
    }

    private static string? FileOf(string name) =>
        new[] { AppContext.BaseDirectory, Path.GetDirectoryName(typeof(object).Assembly.Location)! }
            .Select(folder => Path.Combine(folder, $"{name}.dll")).FirstOrDefault(File.Exists);

    private static string[] ReferencesOf(string file)
    {
        using var program = new PEReader(File.OpenRead(file));
        var content = program.GetMetadataReader();
        return [.. content.AssemblyReferences.Select(reference => content.GetString(content.GetAssemblyReference(reference).Name))];
    }
}
