using System.Runtime.Versioning;
using ShintView.Core.Disk;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class ProgramCards : IProgramCards
{
    private const string Microsoft = "Microsoft Corporation";
    private const int DeepestProgram = 2;
    private const int MostFiles = 500;

    // Only an administrator can put a file here: the publisher written in the file can be believed.
    private static readonly string[] GuardedFolders =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender"),
    ];

    private static readonly string[] OpenFoldersOfWindows = ["Temp", "Tasks", "Tracing", @"System32\spool\drivers\color", @"System32\Tasks"];

    public Task<ProgramCard> ReadAsync(string programId) => Task.Run(() => Read(programId));

    public Task<ProgramCard> FindAsync(string? folder, string? publisher) => Task.Run(() => Find(folder, publisher));

    // An install folder often holds several programs: without a single known one, nothing is guessed.
    internal static ProgramCard Find(string? folder, string? publisher)
    {
        var known = FilesIn(folder).Select(Read).Where(card => card.About is not null).DistinctBy(card => card.About).ToArray();
        return known is [var only]
            ? only with { Location = folder }
            : new ProgramCard(publisher, folder)
            {
                IsPublisherSure = false,
                Caution = known.Any(card => card.Caution == StartupCaution.Security) ? StartupCaution.Security : StartupCaution.None,
            };
    }

    internal static ProgramCard Read(string programId)
    {
        if (!Path.IsPathFullyQualified(programId))
        {
            return Describe(Microsoft, null, Path.HasExtension(programId) ? null : ProgramLibrary.Shared.Find(programId, Microsoft));
        }

        var file = ProgramFile.Read(Path.GetFullPath(programId));
        var signer = Signature.SignerOf(file.Path);
        var proven = signer ?? (IsGuarded(file.Path) ? file.Company : null);
        return Describe(proven ?? file.Company, Path.GetDirectoryName(file.Path), FindKnown(file, signer)) with
        {
            Description = file.Description,
            IsPublisherSure = proven is not null,
        };
    }

    internal static bool IsGuarded(string path)
    {
        var windows = GuardedFolders[0];
        return GuardedFolders.Any(folder => folder.Length > 0 && FolderPath.IsSameOrInside(path, folder))
            && !OpenFoldersOfWindows.Any(folder => FolderPath.IsSameOrInside(path, Path.Combine(windows, folder)));
    }

    private static string[] FilesIn(string? folder)
    {
        try
        {
            return folder is null || !Path.IsPathFullyQualified(folder) ? [] :
            [
                .. Directory.EnumerateFiles(folder, "*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = DeepestProgram })
                    .Take(MostFiles)
                    .Where(file => ProgramLibrary.Shared.HasFile(Path.GetFileName(file))),
            ];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static KnownProgram? FindKnown(ProgramFile file, string? signer) =>
        ProgramLibrary.Shared.Find(file.FileName, signer)
        ?? (IsGuarded(file.Path) ? ProgramLibrary.Shared.Find(file.FileName, file.Company) : null);

    private static ProgramCard Describe(string? publisher, string? location, KnownProgram? known) => new(publisher, location)
    {
        About = known?.About,
        Site = known?.Site,
        Caution = known?.Caution ?? StartupCaution.None,
    };
}
