using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public static class SecuritySoftware
{
    private const int ShortestWithoutSpaces = 6;
    private const string Vpn = "vpn";

    private static readonly string[] Kinds =
        ["antivirus", "anti virus", "antimalware", "anti malware", "antispyware", "anti spyware", "pare feu", "parefeu", "firewall", "bitlocker", "internet security", "total security", "totalsecurity", "virusscan"];

    private static readonly ILookup<string, KnownProgram> Files = ProgramLibrary.Shared.Programs
        .Where(program => program.Caution == StartupCaution.Security)
        .SelectMany(program => program.Files.Select(file => (File: file, Program: program)))
        .ToLookup(pair => pair.File, pair => pair.Program, StringComparer.OrdinalIgnoreCase);

    private static readonly string[] OtherBrands = ["tinywall", "simplewall", "spybot", "adaware", "bullguard", "hitmanpro", "trellix"];

    private static readonly string[] Brands = [.. OtherBrands, .. ProgramLibrary.Shared.Programs.SelectMany(program => program.Brands).Select(PlainWords.Of).Distinct()];

    public static bool IsNamedIn(string question)
    {
        var words = PlainWords.Of(question);
        return IsOfKind(words) || words.Contains("defender", StringComparison.Ordinal) || (HasBrand(words) && !PlainWords.Contains(words, Vpn));
    }

    public static bool Includes(AiSubject subject, ProgramCard card)
    {
        if (card.Caution == StartupCaution.Security || card.About is not null)
        {
            return card.Caution == StartupCaution.Security;
        }

        var file = subject.ProgramId is { } id ? id[(id.LastIndexOf('\\') + 1)..] : "";
        var publisher = card.Publisher ?? subject.Publisher;
        if (ProgramLibrary.Shared.Find(file, publisher) is { } known)
        {
            return known.Caution == StartupCaution.Security;
        }

        var name = PlainWords.Of(subject.Name);
        return subject.Startup?.Caution == StartupCaution.Security || Files.Contains(file) || IsOfKind(name)
            || (!PlainWords.Contains(name, Vpn) && (HasBrand(name) || HasBrand(PlainWords.Of(publisher ?? ""))));
    }

    public static bool IsVpn(AiSubject subject, ProgramCard card) =>
        card.Caution == StartupCaution.Vpn || PlainWords.Of(subject.Name).Contains(Vpn, StringComparison.Ordinal);

    private static bool IsOfKind(string words) => Kinds.Any(kind => words.Contains(kind, StringComparison.Ordinal));

    private static bool HasBrand(string words)
    {
        var letters = words.Replace(" ", "", StringComparison.Ordinal);
        return Brands.Any(brand => PlainWords.Contains(words, brand)
            || (brand.Replace(" ", "", StringComparison.Ordinal) is { Length: >= ShortestWithoutSpaces } joined && letters.Contains(joined, StringComparison.Ordinal)));
    }
}
