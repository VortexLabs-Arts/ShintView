using System.Text.Json;

namespace ShintView.Core.Programs;

public sealed record KnownProgram(IReadOnlyList<string> Files, IReadOnlyList<string> Publishers, LocalText About)
{
    public Uri? Site { get; init; }

    public StartupCaution Caution { get; init; }

    public IReadOnlyList<string> Brands { get; init; } = [];
}

public sealed class ProgramLibrary
{
    private static readonly Lazy<ProgramLibrary> Loaded = new(() => Load("programs.json"));

    private readonly ILookup<string, KnownProgram> _byFile;

    public ProgramLibrary(IReadOnlyList<KnownProgram> programs)
    {
        Programs = programs;
        _byFile = programs
            .SelectMany(program => program.Files.Select(file => (File: file, Program: program)))
            .ToLookup(pair => pair.File, pair => pair.Program, StringComparer.OrdinalIgnoreCase);
    }

    public static ProgramLibrary Shared => Loaded.Value;

    public IReadOnlyList<KnownProgram> Programs { get; }

    // A fake program can take a known name: the publisher has to match too.
    public KnownProgram? Find(string file, string? publisher) => publisher is null
        ? null
        : _byFile[file].FirstOrDefault(program => program.Publishers.Any(name => StartsWithWord(publisher, name)));

    public bool HasFile(string file) => _byFile.Contains(file);

    public StartupCaution CautionOf(string file, string? publisher) => Find(file, publisher)?.Caution ?? StartupCaution.None;

    private static bool StartsWithWord(string text, string word) =>
        text.StartsWith(word, StringComparison.OrdinalIgnoreCase) && (text.Length == word.Length || !char.IsLetterOrDigit(text[word.Length]));

    private static ProgramLibrary Load(string name)
    {
        using var file = typeof(ProgramLibrary).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing.");
        using var document = JsonDocument.Parse(file);
        return new ProgramLibrary([.. document.RootElement.EnumerateArray().Select(Read)]);
    }

    private static KnownProgram Read(JsonElement program) => new(
        TextsOf(program, "files"),
        TextsOf(program, "publishers"),
        new LocalText(program.GetProperty("en").GetString()!, program.GetProperty("fr").GetString()!))
    {
        Site = program.TryGetProperty("site", out var site) ? new Uri(site.GetString()!) : null,
        Caution = program.TryGetProperty("caution", out var caution) ? Enum.Parse<StartupCaution>(caution.GetString()!, ignoreCase: true) : StartupCaution.None,
        Brands = program.TryGetProperty("brands", out _) ? TextsOf(program, "brands") : [],
    };

    private static string[] TextsOf(JsonElement program, string name) => [.. program.GetProperty(name).EnumerateArray().Select(text => text.GetString()!)];
}
