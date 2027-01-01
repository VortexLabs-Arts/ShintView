using System.Text.RegularExpressions;

namespace ShintView.Core.Assistant;

public sealed partial record ModelFile(string Path, long Size)
{
    private const string Extension = ".gguf";
    private static readonly char[] Separators = ['\\', '/'];

    public static bool IsModel(string name) =>
        name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) && !name.StartsWith("mmproj", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<LocalModel> Read(IEnumerable<ModelFile> files, AiSoftware software, AiProblem problem) =>
    [
        .. files.GroupBy(file => Part().Replace(file.Path[..^Extension.Length], ""), StringComparer.OrdinalIgnoreCase)
            .Select(parts => Describe(parts.Key, parts.Sum(part => part.Size), software, problem))
            .OrderBy(model => model.Name, StringComparer.CurrentCultureIgnoreCase),
    ];

    private static LocalModel Describe(string path, long size, AiSoftware software, AiProblem problem)
    {
        var steps = path.Split(Separators);
        var name = steps[^1].Equals("model", StringComparison.OrdinalIgnoreCase) && steps.Length > 1 ? steps[^2] : steps[^1];
        return new LocalModel(path, AiConnection.ReadableName(Precision().Replace(name, "")), software, size, AiConnection.MemoryFor(size))
        {
            Problem = name.Contains("embed", StringComparison.OrdinalIgnoreCase) ? AiProblem.NotForText : problem,
        };
    }

    [GeneratedRegex(@"-\d{5}-of-\d{5}$")]
    private static partial Regex Part();

    [GeneratedRegex(@"[-._](UD[-._])?(I?Q\d\w*|B?F(16|32))$", RegexOptions.IgnoreCase)]
    private static partial Regex Precision();
}
