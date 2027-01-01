using System.Runtime.Versioning;
using ShintView.Windows.Disk;
using ShintView.Windows.Programs;

namespace ShintView.Windows.Tests;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class CardTests(ITestOutputHelper output)
{
    private static readonly string Edge = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");

    [Fact]
    public void AKnownProgramIsRecognisedByItsFileAndItsSignature()
    {
        Assert.StartsWith("Microsoft", Signature.SignerOf(Edge), StringComparison.Ordinal);
        var card = ProgramCards.Read(Edge);
        Assert.Contains("navigateur", card.About?.French, StringComparison.Ordinal);
        Assert.Equal("Microsoft Corporation", card.Publisher);
        Assert.True(card.IsPublisherSure);
    }

    [Fact]
    public void AFakeProgramWithAKnownNameIsNotRecognised()
    {
        var folder = Directory.CreateTempSubdirectory("shintview-fake");
        try
        {
            var fake = Path.Combine(folder.FullName, "discord.exe");
            File.Copy(Places.TestProgram, fake);
            Assert.Null(ProgramCards.Read(fake).About);

            var changed = Path.Combine(folder.FullName, "msedge.exe");
            File.Copy(Edge, changed);
            Assert.NotNull(ProgramCards.Read(changed).About);
            using (var file = File.OpenWrite(changed))
            {
                file.Position = file.Length / 2;
                file.WriteByte(0x42);
                file.WriteByte(0x17);
            }

            var card = ProgramCards.Read(changed);
            Assert.Null(card.About);
            Assert.False(card.IsPublisherSure);
            Assert.NotNull(card.Description);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AClosedProgramIsRecognisedFromItsFolder()
    {
        var card = ProgramCards.Find(Path.GetDirectoryName(Edge), "Someone");
        Assert.Contains("navigateur", card.About?.French, StringComparison.Ordinal);
        Assert.Equal(("Microsoft Corporation", Path.GetDirectoryName(Edge)), (card.Publisher, card.Location));

        var folder = Directory.CreateTempSubdirectory("shintview-closed");
        try
        {
            File.Copy(Places.TestProgram, Path.Combine(folder.FullName, "discord.exe"));
            var fake = ProgramCards.Find(folder.FullName, "Discord Inc.");
            Assert.Null(fake.About);
            Assert.Equal(("Discord Inc.", folder.FullName, false), (fake.Publisher, fake.Location, fake.IsPublisherSure));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        Assert.Null(ProgramCards.Find(Environment.SystemDirectory, "Microsoft Corporation").About);
        Assert.Null(ProgramCards.Find(null, null).About);
        Assert.Null(ProgramCards.Find(@"C:\no such folder", null).About);
    }

    [Fact]
    public void ThePartsOfWindowsAreExplained()
    {
        foreach (var name in new[] { "System", "Registry", "Memory Compression" })
        {
            Assert.NotNull(ProgramCards.Read(name).About);
        }

        Assert.Null(ProgramCards.Read("discord.exe").About);
        var system = Environment.SystemDirectory;
        foreach (var path in new[] { Path.Combine(system, "svchost.exe"), Path.Combine(system, "dwm.exe"), Path.Combine(system, "..", "explorer.exe") })
        {
            Assert.NotNull(ProgramCards.Read(path).About);
        }
    }

    [Fact]
    public void MostOpenProgramsAreKnown()
    {
        var ids = new ProgramReader().Read().Select(program => program.Id).ToArray();
        var unknown = ids.Where(id => ProgramCards.Read(id).About is null).ToArray();
        output.WriteLine($"{ids.Length - unknown.Length} known, {unknown.Length} unknown:\n{string.Join('\n', unknown)}");
        Assert.InRange(unknown.Length, 0, ids.Length / 2);
    }

    [Fact]
    public async Task TheBinIsMeasuredLikeWindowsAndNeverEmptied()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test adds a file to the Recycle Bin.");
        var bin = new WindowsBin();
        var before = await bin.MeasureAsync();
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "shintview-bin-test.bin");
        File.WriteAllBytes(path, new byte[3_000_000]);
        PowerShell.Run($"Add-Type -AssemblyName Microsoft.VisualBasic; [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile('{path}', 'OnlyErrorDialogs', 'SendToRecycleBin')");
        var after = await bin.MeasureAsync();
        output.WriteLine($"{before} then {after}");
        Assert.InRange(after!.Value - before!.Value, 3_000_000, 3_100_000);
        Assert.Equal(after, await bin.MeasureAsync());

        bin.Open();
        var seen = RunningApp.WaitFor("the window of the Recycle Bin", () => PowerShell.Run(
            "(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Document.Folder.Self.Path }") is { } places
            && places.Contains("645FF040-5081-101B-9F08-00AA002F954E", StringComparison.OrdinalIgnoreCase) ? places : null, seconds: 60);
        output.WriteLine($"Opened: {seen}");
        RunningApp.Capture("corbeille ouverte");
        Assert.Equal(after, await bin.MeasureAsync());
    }
}
