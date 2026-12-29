using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ShintView.Windows.Programs;

/// <summary>Remembers which startup shortcuts ShintView created, and what they held.</summary>
[SupportedOSPlatform("windows10.0.17763")]
internal sealed class AddedShortcuts(string path)
{
    public bool Has(string shortcut) =>
        Load().TryGetValue(Path.GetFileName(shortcut), out var fingerprint) && fingerprint == FingerprintOf(shortcut);

    public void Add(string shortcut)
    {
        if (FingerprintOf(shortcut) is { } fingerprint)
        {
            var known = Load();
            known[Path.GetFileName(shortcut)] = fingerprint;
            Save(known);
        }
    }

    public void Forget(string shortcut)
    {
        var known = Load();
        known.Remove(Path.GetFileName(shortcut));
        Save(known);
    }

    // Windows can rewrite the bytes of a shortcut it opens. What it does and when it was created stay the same.
    private static string? FingerprintOf(string shortcut) => Shortcut.Read(shortcut) is { } content
        ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{File.GetCreationTimeUtc(shortcut).Ticks} {content}")))
        : null;

    private Dictionary<string, string> Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? [] : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning("The added startup shortcuts were not read: {0}", error.Message);
            return [];
        }
    }

    private void Save(Dictionary<string, string> known)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = $"{path}.new";
            File.WriteAllText(temporary, JsonSerializer.Serialize(known));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("The added startup shortcuts were not saved: {0}", error.Message);
        }
    }
}
