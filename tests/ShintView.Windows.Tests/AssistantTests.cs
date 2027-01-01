using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Settings;
using ShintView.Tests.Assistant;
using ShintView.Windows.Assistant;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class AssistantTests(ITestOutputHelper output)
{
    private const int OllamaPort = 11434;
    private static readonly AppSettings Settings = new() { HasFinishedWelcome = true, Language = "en", Quiet = Quiet.Always };

    [Fact]
    public void WithoutAnAiTheReadyQuestionsWork()
    {
        using var app = new RunningApp(settings: Settings);
        app.Click("Assistant", ControlType.ListItem);
        app.Find("Ask in your own words");
        app.Click("Which programs start with Windows?", ControlType.Button);
        app.Find("Manage startup", ControlType.Button);
        RunningApp.Capture("assistant sans ia");
        app.Quit();
    }

    [Fact]
    public async Task AProgramIsClosedOnlyAfterTheButtonOfShintView()
    {
        await using var server = new FakeAiServer(OllamaPort);
        server.Chats.Enqueue(FakeAiServer.Call("list_startup"));
        using var program = new TestProgram("window");
        program.WaitForWindow();
        using var app = new RunningApp(settings: Settings);
        app.Click("Assistant", ControlType.ListItem);
        app.Click("Choose an AI", ControlType.Button);
        app.Click("Connect", ControlType.Button);
        app.Find("Type your question about this PC");

        server.Decide = question => question.Split('\n').FirstOrDefault(line => line.Contains("TestProgram", StringComparison.Ordinal)) is { } line
            ? FakeAiServer.Call("close_program", $$"""{"number":{{line.Split(" = ")[0]}} }""")
            : FakeAiServer.Call("close_program", """{"number":999}""");
        Ask(app, "close ShintView TestProgram");
        app.Find("Requested by the assistant. Nothing happens unless you press the button.");
        RunningApp.Capture("assistant confirmation");
        Assert.False(program.Process.HasExited);
        app.Click("Cancel", ControlType.Button);
        Assert.False(program.Process.WaitForExit(1500));

        server.Decide = _ => FakeAiServer.Call("close_program", """{"number":999}""");
        Ask(app, "close the other one");
        app.Find("ShintView could not find this item. Nothing was done.");
        Assert.False(program.Process.HasExited);

        Assert.All(ConnectionsOf(app.Process.Id), place => Assert.StartsWith("127.0.0.1", place, StringComparison.Ordinal));
        app.Quit();
        Assert.Contains(server.Asked, asked => asked.Path == "/api/chat");
    }

    [Fact]
    public async Task TheAiIsRememberedAndItsDisappearanceIsAnnounced()
    {
        await using (new FakeAiServer(OllamaPort))
        {
            using var app = new RunningApp(settings: Settings with { ChosenAi = new ChosenAi(AiSoftware.Ollama, "small:3b", "Small 3B") });
            app.Click("Assistant", ControlType.ListItem);
            app.Find("Small 3B, on your PC");
            app.Quit();
        }

        using var alone = new RunningApp(isFirstLaunch: false);
        alone.Click("Assistant", ControlType.ListItem);
        alone.Find("Small 3B is no longer available. Its app may be closed. The ready-made questions still work.");
        RunningApp.Capture("assistant ia disparue");
        alone.Quit();
    }

    [Fact]
    public void TheirUsualFoldersAreKnown()
    {
        var places = new AiPlaces(() => null);
        Assert.False(places.IsInstalled(AiSoftware.LmStudio));
        Assert.False(places.Open(AiSoftware.LmStudio));
        Assert.True(places.FreeSpaceFor(AiSoftware.Ollama) > 0);
        Assert.Empty(places.FindLoneFiles());

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".lmstudio", "models", "maker", "shintview-test");
        Directory.CreateDirectory(folder);
        try
        {
            var model = Path.Combine(folder, "small.gguf");
            File.WriteAllText(model, "test");
            File.WriteAllText(Path.Combine(folder, "mmproj-small.gguf"), "test");
            Assert.Equal(["small.gguf"], places.FindLoneFiles());
            Assert.Equal(4, places.SizeOfModelFile(model));
            Assert.Null(places.SizeOfModelFile(@"\\other-pc\share\small.gguf"));
            Assert.Null(places.SizeOfModelFile("//other-pc/share/small.gguf"));
            Assert.Null(places.SizeOfModelFile(@"\\?\UNC\other-pc\share\small.gguf"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void BionicIsRecognizedWithItsAisWhileItIsClosed()
    {
        var programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        var bionic = Path.Combine(programs, "Bionic");
        var jan = Path.Combine(programs, "Jan");
        var maker = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".lmstudio", "models", "shintview-test");
        Assert.All([bionic, jan, maker], folder => Assert.False(Directory.Exists(folder)));
        var model = Directory.CreateDirectory(Path.Combine(maker, "Qwen4-4B-GGUF")).FullName;
        try
        {
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(bionic).FullName, "Bionic.exe"), "test");
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(jan).FullName, "Jan-Desktop.exe"), "test");
            File.WriteAllText(Path.Combine(model, "Qwen4-4B-Q4_K_M.gguf"), "test");
            var places = new AiPlaces(() => null);
            Assert.True(places.IsInstalled(AiSoftware.Bionic));
            Assert.True(places.IsInstalled(AiSoftware.Jan));
            Assert.False(places.IsInstalled(AiSoftware.LmStudio));
            Assert.False(places.IsRunning(AiSoftware.Bionic));
            Assert.Equal(4, Assert.Single(places.FindModelFiles(AiSoftware.Bionic)).Size);
            Assert.Empty(places.FindLoneFiles());

            using var app = new RunningApp(settings: Settings);
            app.Click("Assistant", ControlType.ListItem);
            app.Click("Choose an AI");
            app.Find("Qwen4 4B");
            app.Find("Installed. Bionic is not ready yet: follow the help below.");
            app.Find("Open Bionic");
            RunningApp.Capture("assistant bionic ferme");
            app.Quit();
        }
        finally
        {
            foreach (var folder in new[] { bionic, jan, maker }.Where(Directory.Exists))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private static void Ask(RunningApp app, string question)
    {
        app.Find("Type your question about this PC", ControlType.Edit).AsTextBox().Text = question;
        app.Click("Ask", ControlType.Button);
    }

    private string[] ConnectionsOf(int process)
    {
        var lines = PowerShell.Run($"Get-NetTCPConnection -OwningProcess {process} -ErrorAction SilentlyContinue | ForEach-Object {{ $_.RemoteAddress }}");
        output.WriteLine(lines);
        return lines.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(place => place is not ("0.0.0.0" or "::")).ToArray();
    }
}
