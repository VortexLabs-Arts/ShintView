using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Windows.Programs;

/// <summary>
/// Runs winget without any right of its own. It checks the files it downloads, and nothing here turns that check off,
/// accepts a license or answers Windows in place of the user.
/// </summary>
public sealed class Winget(string? program = null) : ISoftwareUpdates
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    private readonly string _program = program ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");

    public async Task<SoftwareSearch> FindAsync()
    {
        if (!File.Exists(_program))
        {
            return new SoftwareSearch(SoftwareSearchResult.NoTool, []);
        }

        using var late = new CancellationTokenSource(Patience);
        try
        {
            var (code, text) = await RunAsync(["upgrade"], late.Token);
            return WingetAnswer.ReadSearch(code, text);
        }
        catch (Exception error) when (error is Win32Exception or IOException or OperationCanceledException)
        {
            Trace.TraceWarning("winget did not search: {0}", error.Message);
            return new SoftwareSearch(SoftwareSearchResult.Failed, []);
        }
    }

    public async Task<SoftwareOutcome> InstallAsync(SoftwareUpdate update)
    {
        try
        {
            var (code, _) = await RunAsync(["upgrade", "--id", update.Id, "--exact", "--version", update.NewVersion], CancellationToken.None);
            Trace.TraceInformation("winget ended with 0x{0:X8} for {1}", code, update.Id);
            return WingetAnswer.ReadOutcome(code);
        }
        catch (Exception error) when (error is Win32Exception or IOException)
        {
            Trace.TraceWarning("winget did not start: {0}", error.Message);
            return SoftwareOutcome.Failed;
        }
    }

    private async Task<(int Code, string Text)> RunAsync(IEnumerable<string> arguments, CancellationToken cancellation)
    {
        using var process = Process.Start(new ProcessStartInfo(_program, [.. arguments, "--source", "winget", "--disable-interactivity"])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        })!;
        try
        {
            var errors = process.StandardError.ReadToEndAsync(cancellation);
            var text = await process.StandardOutput.ReadToEndAsync(cancellation);
            await errors;
            await process.WaitForExitAsync(cancellation);
            return (process.ExitCode, text);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }
}
