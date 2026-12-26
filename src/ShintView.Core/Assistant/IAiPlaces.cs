namespace ShintView.Core.Assistant;

public interface IAiPlaces
{
    bool IsInstalled(AiSoftware software);

    bool Open(AiSoftware software);

    long FreeSpaceFor(AiSoftware software);

    IReadOnlyList<string> FindLoneFiles();

    Task<bool> IsLmStudioAloneAsync(CancellationToken cancellation);

    long? SizeOfModelFile(string path);
}
