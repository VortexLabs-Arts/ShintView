using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace ShintView.Windows.Tests;

/// <summary>Puts test shortcuts in the Start menu, and leaves the startup of the PC as it was.</summary>
public sealed class StartMenu : IDisposable
{
    public const string Name = "ShintView test application";

    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

    private readonly string[] _before;

    public StartMenu()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "These tests add startup programs.");
        Clean();
        _before = Photograph();
    }

    public static string Mine { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), $"{Name}.lnk");

    public static string OfEveryone { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), $"{Name}.lnk");

    public static string Added { get; } = StartupPlace($"{Name}.lnk");

    public static string AddedBeside { get; } = StartupPlace($"{Name} (2).lnk");

    public static string Folder { get; } = Path.Combine(Path.GetTempPath(), Name);

    private static string[] Traces => [Mine, OfEveryone, Added, AddedBeside];

    public static void Write(string shortcut, string program, string arguments = "window") => PowerShell.Run(
        $"$link = (New-Object -ComObject WScript.Shell).CreateShortcut('{shortcut}'); $link.TargetPath = '{program}'; $link.Arguments = '{arguments}'; "
        + $"$link.WorkingDirectory = '{Path.GetTempPath()}'; $link.Description = 'A test'; $link.WindowStyle = 7; $link.Save()");

    public static void TurnOff(string shortcut)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Approved);
        key.SetValue(Path.GetFileName(shortcut), new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
    }

    public static string? InBin(string path) => NotesOf(path).Select(ContentOf).SingleOrDefault();

    public void CheckNothingIsLeft() => Assert.Equal(_before, Photograph());

    public void Dispose() => Clean();

    private static string StartupPlace(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), name);

    private static string[] Photograph()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Approved);
        return
        [
            .. from name in key?.GetValueNames() ?? [] select $"{name} {Convert.ToHexString((byte[])key!.GetValue(name)!)}",
            .. from place in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.CommonStartup }
               from file in Directory.GetFiles(Environment.GetFolderPath(place))
               select $"{file} {File.GetLastWriteTimeUtc(file):O}",
        ];
    }

    // Beside each item, the bin keeps a small file with its first place.
    private static string[] NotesOf(string path)
    {
        var bin = Path.Combine(Path.GetPathRoot(path)!, "$Recycle.Bin", WindowsIdentity.GetCurrent().User!.Value);
        return Directory.Exists(bin)
            ? [.. Directory.EnumerateFiles(bin, "$I*").Where(file => Encoding.Unicode.GetString(File.ReadAllBytes(file)[28..]).TrimEnd('\0') == path)]
            : [];
    }

    private static string ContentOf(string note) => Path.Combine(Path.GetDirectoryName(note)!, $"$R{Path.GetFileName(note)[2..]}");

    private static void Clean()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(Approved))
        {
            foreach (var trace in Traces)
            {
                key.DeleteValue(Path.GetFileName(trace), throwOnMissingValue: false);
            }
        }

        foreach (var trace in Traces)
        {
            File.Delete(trace);
            foreach (var note in NotesOf(trace))
            {
                File.Delete(ContentOf(note));
                File.Delete(note);
            }
        }

        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, recursive: true);
        }
    }
}
