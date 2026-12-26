using System.Diagnostics;
using System.Text.Json;

namespace ShintView.Windows.Tests;

public static class PowerShell
{
    public static string Run(string command)
    {
        var start = new ProcessStartInfo("powershell", ["-NoProfile", "-Command", $"[Console]::OutputEncoding = [Text.Encoding]::UTF8; {command}"])
        {
            RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        using var shell = Process.Start(start)!;
        var text = shell.StandardOutput.ReadToEnd();
        shell.WaitForExit();
        return text.Trim();
    }

    public static JsonElement[] Ask(string command)
    {
        var text = Run($"ConvertTo-Json -Compress -InputObject @({command})");
        using var answer = JsonDocument.Parse(text);
        return [.. answer.RootElement.Clone().EnumerateArray()];
    }
}
