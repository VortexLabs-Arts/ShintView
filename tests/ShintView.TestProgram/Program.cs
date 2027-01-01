using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ShintView.Core.Hardware;
using ShintView.Windows.Desktop;
using ShintView.Windows.Hardware;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace ShintView.TestProgram;

internal static class Program
{
    [STAThread]
    private static void Main(string[] arguments)
    {
        switch (arguments[0])
        {
            case "processor":
                for (var index = 0; index < int.Parse(arguments[1], null); index++)
                {
                    new Thread(() => { while (true) { } }) { IsBackground = true }.Start();
                }

                Thread.Sleep(TimeSpan.FromMinutes(2));
                break;
            case "memory":
                var size = nuint.Parse(arguments[1], null) * 1024 * 1024;
                unsafe
                {
                    NativeMemory.Fill(NativeMemory.Alloc(size), size, 0x5A);
                }

                Thread.Sleep(TimeSpan.FromMinutes(2));
                break;
            case "consent-yes":
                SendKeys.SendWait("%y");
                break;
            case "consent-no":
                SendKeys.SendWait("{ESC}");
                break;
            case "window":
                Application.Run(new Form { Text = "ShintView test", ShowInTaskbar = true });
                break;
            case "uninstall":
                Process.Start(Environment.ProcessPath!, ["uninstall-window", arguments[1]]);
                break;
            case "uninstall-silent":
                Thread.Sleep(2000);
                Registry.CurrentUser.DeleteSubKey(arguments[1]);
                break;
            case "uninstall-window":
                Application.Run(new Form { Text = "ShintView test uninstaller" });
                Registry.CurrentUser.DeleteSubKey(arguments[1]);
                break;
            case "fullscreen":
                Application.Run(FullScreen(isTopmost: arguments.Contains("topmost")));
                break;
            case "update":
                Update(arguments[1], arguments[2], arguments[3]).Wait();
                break;
            case "preview":
                PreviewAndWidget.Run(arguments[1], arguments.Contains("dark"), int.Parse(arguments[3], null));
                break;
            case "security":
                ReadSecurity(arguments[1]).Wait();
                break;
            case "stubborn":
                var stubborn = new Form { Text = "ShintView stubborn test" };
                stubborn.FormClosing += (_, closing) => closing.Cancel = true;
                Application.Run(stubborn);
                break;
        }
    }

    private static async Task ReadSecurity(string file)
    {
        var hardware = new WindowsHardware();
        PartKind[] kinds = [PartKind.Windows, PartKind.Protection, PartKind.Update, PartKind.InstalledUpdates, PartKind.WaitingUpdates, PartKind.Security];
        var parts = new List<PcPart>();
        foreach (var kind in kinds)
        {
            if (await hardware.ReadAsync(kind) is { } part)
            {
                parts.Add(part);
            }
        }

        new AnalysisFile(file).Save(new ComponentsAnalysis(DateTimeOffset.Now, parts));
    }

    private static async Task Update(string installed, string version, string source)
    {
        var place = new TestVelopackLocator(
            "ShintView",
            version,
            Path.Combine(installed, "packages"),
            Path.Combine(installed, "current"),
            installed,
            Path.Combine(installed, "Update.exe"),
            channel: "win");
        var updates = new Updates(
            new UpdateManager(new SimpleFileSource(new DirectoryInfo(source)), null, place), () => Environment.Exit(0));
        File.WriteAllText(Path.Combine(source, "found.txt"), await updates.FindAsync());
        Environment.Exit(await updates.InstallAsync(new Progress<double>(), CancellationToken.None) ? 0 : 1);
    }

    private static Form FullScreen(bool isTopmost)
    {
        var clicks = 0;
        var form = new Form
        {
            Text = "Clicks: 0",
            BackColor = Color.FromArgb(40, 90, 60),
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Bounds = Screen.PrimaryScreen!.Bounds,
            TopMost = isTopmost,
        };
        form.MouseDown += (_, _) => form.Text = $"Clicks: {++clicks}";
        return form;
    }
}
