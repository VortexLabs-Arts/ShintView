using System.Runtime.Versioning;
using ShintView.Core.Disk;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class ProgramCards : IProgramCards
{
    private const string Microsoft = "Microsoft Corporation";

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
