namespace ShintView.Core.Assistant;

public static class AiPrograms
{
    private static readonly string[] Names = ["ollama", "ollama app", "lm studio"];

    public static bool Includes(string programId)
    {
        var name = programId[(programId.LastIndexOf('\\') + 1)..];
        return Names.Contains(
            name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name, StringComparer.OrdinalIgnoreCase);
    }
}
