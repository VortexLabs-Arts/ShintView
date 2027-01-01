using System.Diagnostics;

namespace ShintView.Windows.Programs;

internal sealed record ProgramFile(string Path, string? Description, string? Company)
{
    public string FileName => System.IO.Path.GetFileName(Path);

    public static ProgramFile Read(string path)
    {
        try
        {
            var version = FileVersionInfo.GetVersionInfo(path);
            return new ProgramFile(path, TextOf(version.FileDescription), TextOf(version.CompanyName));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new ProgramFile(path, null, null);
        }
    }

    private static string? TextOf(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
