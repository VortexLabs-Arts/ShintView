using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Assistant;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class AiPlaces(Func<DiskTree?> tree) : IAiPlaces
{
    private const long SmallestModel = 50L << 20;
    private const int ShownFiles = 5;
    private const int MostModels = 30;
    private static readonly TimeSpan LinkPatience = TimeSpan.FromSeconds(8);

    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string RoamingData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static readonly string Programs = Path.Combine(LocalData, "Programs");
    private static readonly string AllPrograms = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    private static readonly string LmStudioHome = Path.Combine(Home, ".lmstudio");

    public bool IsInstalled(AiSoftware software) => ProgramOf(software) is not null;

    public bool IsRunning(AiSoftware software) => software switch
    {
        AiSoftware.LmStudio => IsOpen("LM Studio") || IsOpen("llmster"),
        AiSoftware.Bionic => IsOpen("Bionic"),
        _ => false,
    };

    public bool Open(AiSoftware software)
    {
        if (ProgramOf(software) is not { } program)
        {
            return false;
        }

        try
        {
            // Ollama looks for its engine in PATH, which lacks its folder when ShintView was opened before Ollama was installed.
            var start = new ProcessStartInfo(program);
            start.Environment["PATH"] = $"{Path.GetDirectoryName(program)};{Environment.GetEnvironmentVariable("PATH")}";
            using var opened = Process.Start(start);
            return true;
        }
        catch (Exception error) when (error is Win32Exception or IOException)
        {
            Trace.TraceWarning("{0} did not open: {1}", program, error.Message);
            return false;
        }
    }

    public long FreeSpaceFor(AiSoftware software)
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(ModelsOf(software) ?? Home))!).AvailableFreeSpace;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return 0;
        }
    }

    public IReadOnlyList<ModelFile> FindModelFiles(AiSoftware software)
    {
        try
        {
            return ModelsOf(software) is { } folder && Directory.Exists(folder)
                ? [.. new DirectoryInfo(folder).EnumerateFiles("*.gguf", SearchOption.AllDirectories)
                    .Where(file => ModelFile.IsModel(file.Name)).Take(MostModels).Select(file => new ModelFile(file.FullName, file.Length))]
                : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public IReadOnlyList<string> FindLoneFiles()
    {
        var known = IsInstalled(AiSoftware.LmStudio) || IsInstalled(AiSoftware.Bionic)
            ? []
            : FindModelFiles(AiSoftware.LmStudio).Select(file => Path.GetFileName(file.Path));
        return [.. known.Concat(tree() is { } scanned ? FilesIn(scanned) : []).Distinct(StringComparer.OrdinalIgnoreCase).Take(ShownFiles)];
    }

    public async Task<bool> IsLmStudioAloneAsync(CancellationToken cancellation)
    {
        var tool = Path.Combine(LmStudioHome, "bin", "lms.exe");
        if (!File.Exists(tool) || (IsRunning(AiSoftware.LmStudio) && IsRunning(AiSoftware.Bionic)))
        {
            return false;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(LinkPatience);
        using var asked = new Process
        {
            StartInfo = new ProcessStartInfo(tool, ["link", "status", "--json"])
            {
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        try
        {
            asked.Start();
            asked.BeginErrorReadLine();
            var status = await asked.StandardOutput.ReadToEndAsync(limit.Token).ConfigureAwait(false);
            return LmLink.IsOff(status);
        }
        catch (OperationCanceledException)
        {
            asked.Kill();
            cancellation.ThrowIfCancellationRequested();
            return false;
        }
        catch (Exception error) when (error is Win32Exception or IOException)
        {
            return false;
        }
    }

    public long? SizeOfModelFile(string path)
    {
        try
        {
            var file = Path.IsPathFullyQualified(path) ? new FileInfo(Path.GetFullPath(path)) : null;
            return file is not null && file.Extension.Equals(".gguf", StringComparison.OrdinalIgnoreCase)
                && Path.GetPathRoot(file.FullName) is [var letter, ':', ..] root && char.IsAsciiLetter(letter)
                && new DriveInfo(root).DriveType is DriveType.Fixed or DriveType.Removable
                && file.Exists
                ? file.Length
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static string? ProgramOf(AiSoftware software)
    {
        var (folders, programs) = software switch
        {
            AiSoftware.Ollama => (new[] { "Ollama" }, new[] { "ollama app.exe" }),
            AiSoftware.LmStudio => (["LM Studio", "LM-Studio"], ["LM Studio.exe"]),
            AiSoftware.Bionic => (["Bionic"], ["Bionic.exe"]),
            AiSoftware.Jan => (["Jan"], ["Jan-Desktop.exe", "Jan.exe"]),
            AiSoftware.Gpt4All => ([Path.Combine(Home, "gpt4all")], [Path.Combine("bin", "chat.exe")]),
            AiSoftware.AnythingLlm => (["AnythingLLM", "anythingllm-desktop"], ["AnythingLLM.exe"]),
            AiSoftware.Msty => (["MstyStudio", "Msty"], ["MstyStudio.exe", "Msty.exe"]),
            _ => ([], []),
        };
        return new[] { Programs, AllPrograms }.SelectMany(root => folders.Select(folder => Path.Combine(root, folder)))
            .Concat(InstalledPrograms.Folders)
            .SelectMany(folder => programs.Select(program => Path.Combine(folder, program)))
            .FirstOrDefault(File.Exists);
    }

    private static string? ModelsOf(AiSoftware software) => software switch
    {
        AiSoftware.LmStudio or AiSoftware.Bionic => Path.Combine(LmStudioHome, "models"),
        AiSoftware.Jan => Path.Combine(RoamingData, "Jan", "data", "llamacpp", "models"),
        AiSoftware.Gpt4All => Path.Combine(LocalData, "nomic.ai", "GPT4All"),
        AiSoftware.AnythingLlm => Path.Combine(RoamingData, "anythingllm-desktop", "storage", "models"),
        AiSoftware.Ollama => Environment.GetEnvironmentVariable("OLLAMA_MODELS") is { Length: > 0 } chosen && Path.IsPathFullyQualified(chosen)
            ? chosen
            : Path.Combine(Home, ".ollama", "models"),
        _ => null,
    };

    private static bool IsOpen(string program)
    {
        var found = Process.GetProcessesByName(program);
        foreach (var process in found)
        {
            process.Dispose();
        }

        return found.Length > 0;
    }

    private static IEnumerable<string> FilesIn(DiskTree tree) => DiskFinder.Files(tree, SmallestModel)
        .Where(node => ModelFile.IsModel(tree.Name(node)) && !IsOwned(tree.FullPath(node)))
        .Select(tree.Name);

    private static bool IsOwned(string path) => FolderPath.IsSameOrInside(path, LmStudioHome)
        || new[] { AiSoftware.Jan, AiSoftware.Gpt4All, AiSoftware.AnythingLlm }
            .Any(software => FolderPath.IsSameOrInside(path, ModelsOf(software)!) && ProgramOf(software) is not null);
}
