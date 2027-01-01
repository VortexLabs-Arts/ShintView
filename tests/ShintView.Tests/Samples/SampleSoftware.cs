using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public sealed class SampleSoftware : ISoftwareUpdates
{
    public static SoftwareSearch Found { get; } = new(SoftwareSearchResult.Done,
    [
        new("VideoLAN.VLC", "VLC media player", "3.0.20", "3.0.21"),
        new("7zip.7zip", "7-Zip 23.01 (x64)", "23.01", "24.09"),
        new("Notepad++.Notepad++", "Notepad++ (64-bit x64)", "8.6.9", "8.7.5"),
        new("Mozilla.Firefox", "Mozilla Firefox (x64)", "135.0", "136.0"),
        new("OBSProject.OBSStudio", "OBS Studio", "31.0.1", "31.0.2"),
    ]);

    public SoftwareSearch Answer { get; set; } = Found;

    public Dictionary<string, SoftwareOutcome> Outcomes { get; } = [];

    public int Searches { get; private set; }

    public List<string> Installed { get; } = [];

    public TaskCompletionSource? Gate { get; set; }

    public async Task<SoftwareSearch> FindAsync()
    {
        Searches++;
        await (Gate?.Task ?? Task.CompletedTask);
        return Answer;
    }

    public async Task<SoftwareOutcome> InstallAsync(SoftwareUpdate update)
    {
        Installed.Add(update.Id);
        await (Gate?.Task ?? Task.CompletedTask);
        return Outcomes.GetValueOrDefault(update.Id);
    }
}
