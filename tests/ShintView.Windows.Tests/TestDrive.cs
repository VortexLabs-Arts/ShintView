using System.Diagnostics;
using System.Runtime.InteropServices;
using ShintView.Core.Services;

namespace ShintView.Windows.Tests;

public sealed partial class TestDrive : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}.vhdx");

    public TestDrive()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "These tests create a virtual drive.");
        var letter = "RSTUVWXYZ".First(letter => !Directory.Exists($@"{letter}:\") && DriveInfo.GetDrives().All(drive => drive.Name[0] != letter));
        Root = $@"{letter}:\";
        Partition(
            $"create vdisk file=\"{_file}\" maximum=8192 type=expandable",
            $"select vdisk file=\"{_file}\"",
            "attach vdisk",
            "convert gpt",
            "create partition primary",
            "format fs=ntfs label=SHINTTEST quick",
            $"assign letter={letter}");
    }

    public string Root { get; }

    public DiskDrive Drive
    {
        get
        {
            var drive = new DriveInfo(Root);
            return new DiskDrive(drive.Name, drive.VolumeLabel, drive.TotalSize - drive.TotalFreeSpace, drive.TotalSize);
        }
    }

    public string VolumeId
    {
        get
        {
            var name = new char[64];
            Assert.True(GetVolumeNameForVolumeMountPoint(Root, name, name.Length));
            return new string(name)[@"\\?\Volume".Length..].TrimEnd('\0', '\\');
        }
    }

    public static void Run(string program, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var text = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"{program} {string.Join(' ', arguments)}: {text}");
    }

    public string Write(string name, int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return Write(name, bytes);
    }

    public string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public string Reserve(string name, long length, DateTime modified)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var file = File.Create(path))
        {
            file.SetLength(length);
        }

        File.SetLastWriteTimeUtc(path, modified);
        return path;
    }

    public string LinkTo(string existing, string name)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Assert.True(CreateHardLink(path, existing, 0));
        return path;
    }

    public void Dispose()
    {
        Partition($"select vdisk file=\"{_file}\"", "detach vdisk");
        File.Delete(_file);
    }

    private static void Partition(params string[] lines)
    {
        var script = Path.GetTempFileName();
        File.WriteAllLines(script, lines);
        Run("diskpart.exe", "/s", script);
        File.Delete(script);
    }

    [LibraryImport("kernel32.dll", EntryPoint = "GetVolumeNameForVolumeMountPointW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetVolumeNameForVolumeMountPoint(string root, [Out] char[] name, int length);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateHardLink(string path, string existing, nint security);
}
