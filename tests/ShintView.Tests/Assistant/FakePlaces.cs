using ShintView.Core.Assistant;

namespace ShintView.Tests.Assistant;

internal sealed class FakePlaces : IAiPlaces
{
    public HashSet<AiSoftware> Installed { get; } = [];

    public HashSet<AiSoftware> Running { get; } = [];

    public Dictionary<AiSoftware, ModelFile[]> Files { get; } = [];

    public bool IsLmStudioAlone { get; set; } = true;

    public string[] LoneFiles { get; set; } = [];

    public Dictionary<string, long> ModelFiles { get; } = [];

    public bool IsInstalled(AiSoftware software) => Installed.Contains(software);

    public bool IsRunning(AiSoftware software) => Running.Contains(software);

    public IReadOnlyList<ModelFile> FindModelFiles(AiSoftware software) => Files.GetValueOrDefault(software) ?? [];

    public bool Open(AiSoftware software) => Installed.Contains(software);

    public long FreeSpaceFor(AiSoftware software) => 100L << 30;

    public IReadOnlyList<string> FindLoneFiles() => LoneFiles;

    public Task<bool> IsLmStudioAloneAsync(CancellationToken cancellation) => Task.FromResult(IsLmStudioAlone);

    public long? SizeOfModelFile(string path) => ModelFiles.TryGetValue(path, out var size) ? size : null;
}
