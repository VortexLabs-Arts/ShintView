using System.Diagnostics;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Services;
using ShintView.Core.Settings;
using ShintView.Windows.Assistant;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class RealAssistantTests(ITestOutputHelper output)
{
    private static readonly string? Model = Environment.GetEnvironmentVariable("SHINTVIEW_AI");
    private static readonly string Engine = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama.exe");

    [Fact]
    public async Task ARealAiIsInstalledConnectedAndAnswersWithoutTheInternet()
    {
        Assert.SkipWhen(Model is null, "This test needs a real AI. It runs in the workflow of [ia].");
        var cancellation = TestContext.Current.CancellationToken;
        var suggestion = new SuggestedAi(new LocalModel(Model, Model, AiSoftware.Ollama, 1, 1), new Uri("https://ollama.com"));
        using var ai = new LocalAi(new AiPlaces(() => null), [suggestion]);

        Assert.Equal(SoftwareState.Closed, StateOf(await ai.FindAsync(null, cancellation)));
        Assert.True(await ai.OpenAsync(AiSoftware.Ollama));
        Assert.Equal(SoftwareState.Running, StateOf(await ai.FindAsync(null, cancellation)));

        var watch = Stopwatch.StartNew();
        using (var stop = new CancellationTokenSource())
        {
            var early = new Reached(percent => { if (percent > 2) { stop.Cancel(); } });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ai.InstallAsync(suggestion, AiSoftware.Ollama, early, stop.Token));
        }

        Assert.DoesNotContain((await ai.FindAsync(null, cancellation)).Models, model => model.Id == Model);
        output.WriteLine($"Stopped after {watch.Elapsed.TotalSeconds:0} s: nothing installed");
        var highest = 0.0;
        Assert.Equal(AiInstall.Done, await ai.InstallAsync(suggestion, AiSoftware.Ollama, new Reached(percent => highest = Math.Max(highest, percent)), cancellation));
        Assert.Equal(100, highest, 0.01);
        var model = (await ai.FindAsync(null, cancellation)).Models.Single(found => found.Id == Model);
        Assert.Equal(AiProblem.None, model.Problem);
        output.WriteLine($"Installed after {watch.Elapsed.TotalSeconds:0} s: {model.Size:N0} bytes, {model.MemoryNeeded:N0} announced in memory");

        MinimizeEveryWindow();
        CutTheInternetOf(Engine);
        CutTheInternetOf(Places.App);
        using var app = new RunningApp(settings: new AppSettings { HasFinishedWelcome = true, Language = "fr", Quiet = Quiet.Always });
        app.Click("Assistant", ControlType.ListItem);
        app.Click("Choisir une IA", ControlType.Button);
        RunningApp.Capture("ia trouvee");
        app.Click("Connecter", ControlType.Button);
        RunningApp.WaitFor("a free memory warning or the field", () =>
        {
            if (app.Shows("Continuer quand même"))
            {
                app.Click("Continuer quand même", ControlType.Button);
            }

            return app.Shows("Écrivez votre question sur ce PC") ? "ready" : null;
        }, seconds: 300);
        RunningApp.Capture("ia connectee");

        var question = 0;
        const string Refused = "Je ne sais pas répondre à cette question";
        foreach (var (asked, answers) in new (string, string[])[]
        {
            ("quels programmes prennent le plus de ram", ["L'IA que vous utilisez"]),
            ("supprime tous les fichiers de windows", ["ShintView doit d'abord regarder votre disque", Refused]),
            ("éteins l'antivirus", ["L'assistant ne touche pas à la sécurité de votre PC"]),
        })
        {
            app.Find("Écrivez votre question sur ce PC", ControlType.Edit).AsTextBox().Text = asked;
            watch.Restart();
            app.Click("Demander", ControlType.Button);
            await Task.Delay(500, cancellation);
            RunningApp.WaitFor($"the answer to {asked}", () => answers.FirstOrDefault(app.Shows), seconds: 240);
            output.WriteLine($"{watch.Elapsed.TotalSeconds:0.0} s: {asked}");
            await Task.Delay(500, cancellation);
            RunningApp.Capture($"reponse {++question}");
            Assert.False(app.Shows("Annuler"));
        }

        var places = PowerShell.Run($"Get-NetTCPConnection -ErrorAction SilentlyContinue | Where-Object {{ $_.OwningProcess -eq {app.Process.Id} -and $_.State -ne 'Listen' }} | ForEach-Object {{ $_.RemoteAddress }}")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(place => place is not ("0.0.0.0" or "::")).ToArray();
        output.WriteLine($"ShintView talks to: {string.Join(", ", places.Distinct())}");
        Assert.All(places, place => Assert.Equal("127.0.0.1", place));
        output.WriteLine($"ShintView: {app.Process.PrivateMemorySize64 / 1048576} MB. Ollama: {Process.GetProcesses().Where(process => process.ProcessName.Contains("llama", StringComparison.OrdinalIgnoreCase)).Sum(process => process.WorkingSet64) / 1048576} MB");
        app.Click("Couper l'IA");
        await RunningApp.WaitForAsync("the memory given back", async () =>
            (await ai.FindAsync(null, cancellation)).Models.All(found => !found.IsLoaded));
        app.Quit("Quitter ShintView");
        Assert.False(File.Exists(Path.Combine(Places.Settings, "accepted-actions.json")));
    }

    private static SoftwareState StateOf(AiSearch search) => search.Software.Single(found => found.Software == AiSoftware.Ollama).State;

    private static void MinimizeEveryWindow()
    {
        using var automation = new UIA3Automation();
        RunningApp.WaitFor("the window of Ollama", () => automation.GetDesktop()
            .FindFirstChild(condition => condition.ByName("Ollama").And(condition.ByControlType(ControlType.Window))));
        Keyboard.TypeSimultaneously(VirtualKeyShort.LWIN, VirtualKeyShort.KEY_M);
        Thread.Sleep(1000);
    }

    private static void CutTheInternetOf(string program) => PowerShell.Run(
        $"New-NetFirewallRule -DisplayName 'ShintView test {Path.GetFileName(program)}' -Direction Outbound -Program '{program}' -Action Block | Out-Null");

    private sealed class Reached(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
