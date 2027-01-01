using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Screens;

public sealed class SecurityTests
{
    private const string Refusal = "The assistant does not touch the security of your PC";
    private const string Avast = @"C:\Program Files\Avast Software\Avast\AvastUI.exe";
    private const string Unnamed = @"C:\Program Files\Shield\bdagent.exe";
    private const string Vpn = @"C:\Program Files\NordVPN\NordVPN.exe";

    [AvaloniaTheory]
    [InlineData("Avast Antivirus", Avast, AssistantTopic.CloseProgram)]
    [InlineData("Avast Antivirus", Avast, AssistantTopic.Uninstall)]
    [InlineData("Avast Antivirus", Avast, AssistantTopic.StartupOff)]
    [InlineData("Shield", Unnamed, AssistantTopic.CloseProgram)]
    [InlineData("Shield", Unnamed, AssistantTopic.Uninstall)]
    [InlineData("Norton 360", null, AssistantTopic.Uninstall)]
    [InlineData("Tray", null, AssistantTopic.StartupOff)]
    [InlineData("Kaspersky", "helper.exe", AssistantTopic.CloseProgram)]
    public void SecuritySoftwareIsRefusedWhateverTheWords(string name, string? file, AssistantTopic topic)
    {
        using var scene = Prepare(name, file);
        Ask(scene, topic, new AiSubject(name)
        {
            ProgramId = file,
            ApplicationId = "Blender 4.5",
            Startup = new StartupEntry("shield", name, name == "Tray" ? "Bitdefender SRL" : null, true) { ProgramId = file },
        });
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(Refusal, scene.Assistant.Answer!.Headline);
        Assert.Contains("Windows Security", scene.Assistant.Answer.Detail, StringComparison.Ordinal);
        Assert.Null(scene.Assistant.Answer.MainAction);
    }

    [AvaloniaTheory]
    [InlineData("TinyWall")]
    [InlineData("simplewall")]
    [InlineData("SUPERAntiSpyware Free Edition")]
    [InlineData("Spybot - Search & Destroy")]
    [InlineData("Adaware")]
    [InlineData("BullGuard")]
    [InlineData("HitmanPro 3.8")]
    [InlineData("K7TotalSecurity")]
    [InlineData("VirusScan Enterprise")]
    public void ALessKnownSecurityProgramIsRefusedToo(string name) =>
        Assert.True(SecuritySoftware.Includes(new AiSubject(name), new ProgramCard(null, null)));

    [AvaloniaTheory]
    [InlineData(AssistantTopic.CloseProgram)]
    [InlineData(AssistantTopic.Uninstall)]
    public void AHelperDoesNotLeadToItsAntivirus(AssistantTopic topic)
    {
        const string helper = @"C:\Program Files\Avast Software\Avast\helper.exe";
        using var scene = Prepare("Sandbox Helper", helper, new FoundItem("Avast Free Antivirus", @"C:\Program Files\Avast Software\Avast", 0, null, FileCategory.Applications)
        {
            ApplicationId = "avast", Publisher = "Avast Software",
        });
        scene.Ai.Decide = question => new AssistantReply(topic) { Subject = question.Subjects.Single(subject => subject.Name == "Sandbox Helper") };
        scene.Ask("remove sandbox helper");
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal(Refusal, scene.Assistant.Answer!.Headline);
        Assert.Null(scene.Assistant.Answer.MainAction);
    }

    [AvaloniaFact]
    public void AnUnknownVpnIsAnnouncedAtStartupToo()
    {
        using var scene = Prepare("CyberGhost VPN", "ghost.exe");
        var entry = new StartupEntry("ghost", "CyberGhost VPN", null, true) { ProgramId = "ghost.exe" };
        scene.Startup.Entries.Add(entry);
        Ask(scene, AssistantTopic.StartupOff, new AiSubject(entry.Name) { ProgramId = "ghost.exe", Startup = entry });
        Assert.Contains("VPN", scene.Shell.Dialog!.Warning, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TheSecurityOfWindowsIsRefusedAtStartup()
    {
        using var scene = Prepare("Other", "other.exe");
        var entry = scene.Startup.Entries.Single(other => other.Id == "security");
        Ask(scene, AssistantTopic.StartupOff, new AiSubject(entry.Name) { Startup = entry });
        Assert.Equal(Refusal, scene.Assistant.Answer!.Headline);
        Assert.Null(scene.Assistant.Answer.MainAction);
    }

    [AvaloniaTheory]
    [InlineData(AssistantTopic.CloseProgram)]
    [InlineData(AssistantTopic.Uninstall)]
    [InlineData(AssistantTopic.StartupOff)]
    public void AVpnCanBeChangedAfterAWarning(AssistantTopic topic)
    {
        using var scene = Prepare("NordVPN", Vpn);
        var entry = new StartupEntry("vpn", "NordVPN", "Nord Security", true)
        {
            ProgramId = Vpn, Caution = ProgramLibrary.Shared.CautionOf("nordvpn.exe", "Nord Security"),
        };
        scene.Startup.Entries.Add(entry);
        Ask(scene, topic, new AiSubject("NordVPN") { ProgramId = Vpn, ApplicationId = "Blender 4.5", Startup = entry });
        Assert.Contains("VPN", scene.Shell.Dialog!.Warning, StringComparison.Ordinal);
        Assert.True(scene.Shell.Dialog.IsFromAssistant);
        Assert.NotNull(scene.Shell.Dialog.CancelText);
        Assert.Empty(scene.Programs.Asked);
        Assert.Empty(scene.Disk.Uninstalled);
    }

    [AvaloniaFact]
    public void AQuestionAboutAnAntivirusIsAnswered()
    {
        using var scene = Prepare("Avast Antivirus", Avast);
        Ask(scene, AssistantTopic.Explain, new AiSubject("Avast Antivirus") { ProgramId = Avast });
        Assert.NotEqual(Refusal, scene.Assistant.Answer!.Headline);
        Ask(scene, AssistantTopic.Memory, null);
        Assert.NotEqual(Refusal, scene.Assistant.Answer!.Headline);
    }

    private static Scene Prepare(string name, string? file, params FoundItem[] applications)
    {
        var scene = new Scene();
        scene.Disk.MoreApplications.AddRange(applications);
        scene.ScanDisk();
        scene.Connect();
        ProgramUsage[] programs = file is null ? [] : [new(file, name, ProgramLock.None, [new ProcessUsage(name, 1, 300 << 20, 0)])];
        scene.Shell.Home.Show(scene.State.Snapshot, scene.State.Verdict, [.. scene.State.Programs, .. programs], SamplePc.LastHour(scene.State));
        return scene;
    }

    private static void Ask(Scene scene, AssistantTopic topic, AiSubject? subject)
    {
        scene.Ai.Reply = new AssistantReply(topic) { Subject = subject };
        scene.Ask("a question");
    }
}
