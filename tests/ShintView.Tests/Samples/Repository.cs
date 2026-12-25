namespace ShintView.Tests.Samples;

public static class Repository
{
    public static string Root { get; } = Find();

    public static IEnumerable<string> SourceFiles { get; } =
    [
        .. Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".axaml")
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)),
    ];

    private static string Find()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "ShintView.slnx")))
        {
            folder = folder.Parent ?? throw new DirectoryNotFoundException("ShintView.slnx");
        }

        return folder.FullName;
    }
}
