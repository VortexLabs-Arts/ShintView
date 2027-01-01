using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;
using ShintView.Core.Hardware;
using ShintView.Windows.Hardware;

namespace ShintView.Windows.Tests;

public sealed class SecurityTests(ITestOutputHelper output)
{
    private const string Accounts = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
    private const string RemoteDesktop = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server";

    [Fact]
    public async Task TheSettingsAreTheOnesOfWindows()
    {
        var part = await ReadAsync<SecurityPart>(PartKind.Security);
        Assert.Equal(PowerShell.Run("Confirm-SecureBootUEFI"), $"{part.StartsSafely}");
        Assert.Equal(
            PowerShell.Run("(Get-CimInstance -Namespace root/cimv2/TerminalServices -ClassName Win32_TerminalServiceSetting).AllowTSConnections"),
            part.AcceptsRemoteDesktop switch { true => "1", false => "0", null => "" });
        var services = PowerShell.Run("(Get-CimInstance -Namespace root/Microsoft/Windows/DeviceGuard -ClassName Win32_DeviceGuard).SecurityServicesRunning -join ' '");
        Assert.Equal(services.Split(' ').Contains("2"), part.ProtectsMemory);
        var chip = PowerShell.Run("(Get-CimInstance -Namespace root/cimv2/Security/MicrosoftTpm -ClassName Win32_Tpm).SpecVersion");
        Assert.Equal(chip switch { "" => SecurityChip.Missing, ['2', ..] => SecurityChip.Current, _ => SecurityChip.Old }, part.Chip);
        var drive = PowerShell.Run("manage-bde -status $env:SystemDrive");
        output.WriteLine($"Services: {services}, chip: '{chip}'\n{drive}");
        Assert.Equal(drive.Contains("Protection On", StringComparison.Ordinal), part.IsEncrypted);
    }

    [Fact]
    public async Task TheAccountControlAndRemoteDesktopAreFollowed()
    {
        await FollowAsync(Accounts, "ConsentPromptBehaviorAdmin", part => part.AsksBeforeChanges, (5, true), (0, false), (99, null));
        await FollowAsync(RemoteDesktop, "fDenyTSConnections", part => part.AcceptsRemoteDesktop, (1, false), (0, true), (99, null));
    }

    [Fact]
    public void AnEncryptedDiskIsSeen()
    {
        using var drive = new TestDrive();
        Assert.False(SecuritySettings.IsEncrypted(SecurityReader.ReadEncryption(drive.Root)));
        var letter = drive.Root.TrimEnd('\\');
        PowerShell.Run($"Enable-BitLocker {letter} -PasswordProtector -Password ([Net.NetworkCredential]::new('', 'Aa1!' + [guid]::NewGuid()).SecurePassword) -UsedSpaceOnly");
        RunningApp.WaitFor("the end of the encryption", () =>
        {
            var answer = SecurityReader.ReadEncryption(drive.Root);
            output.WriteLine($"{answer}");
            return SecuritySettings.IsEncrypted(answer) == true ? "encrypted" : null;
        });
        Assert.Contains("Protection On", PowerShell.Run($"manage-bde -status {letter}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheVersionIsKnownByItsEdition()
    {
        var part = await ReadAsync<WindowsPart>(PartKind.Windows);
        Assert.Equal(PowerShell.Run("(Get-WindowsEdition -Online).Edition"), part.EditionId);
        Assert.Equal(PowerShell.Run("(Get-CimInstance Win32_OperatingSystem).ProductType") == "1", WindowsSupport.Find(part) is not null);
    }

    [Fact]
    public async Task TheLastInstalledUpdateIsTheOneOfWindows()
    {
        var part = await ReadAsync<InstalledUpdatesPart>(PartKind.InstalledUpdates);
        var last = PowerShell.Run("(Get-HotFix | Where-Object InstalledOn | Sort-Object InstalledOn | Select-Object -Last 1).InstalledOn.ToString('yyyy-MM-dd')");
        Assert.Equal(last, part.Last?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "");
    }

    [Fact]
    public async Task TheWaitingUpdatesAreTheOnesKnownByWindows()
    {
        var part = await ReadAsync<WaitingUpdatesPart>(PartKind.WaitingUpdates);
        var windows = PowerShell.Run(
            """
            $search = (New-Object -ComObject Microsoft.Update.Session).CreateUpdateSearcher()
            $search.Online = $false
            $found = @($search.Search("IsInstalled=0 and IsHidden=0 and Type='Software' and BrowseOnly=0").Updates)
            $found | ForEach-Object { [Console]::Error.WriteLine($_.Title) }
            @($found | Where-Object { @($_.Categories | Where-Object Name -match 'Defender').Count -eq 0 }).Count
            """);
        var searched = PowerShell.Run("$day = (New-Object -ComObject Microsoft.Update.AutoUpdate).Results.LastSearchSuccessDate; if ($day.Year -gt 2000) { $day.ToLocalTime().ToString('yyyy-MM-dd') }");
        Assert.Equal(windows, $"{part.Count}");
        Assert.Equal(searched, part.Searched?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "");
    }

    [Fact]
    public async Task TheAntivirusHasTheNameGivenByWindows()
    {
        var part = await ReadAsync<ProtectionPart>(PartKind.Protection);
        var name = PowerShell.Run("(Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue).displayName");
        output.WriteLine($"Windows says '{name}'");
        // This older list of Windows still uses the first name of its own antivirus.
        Assert.Equal(name == "Windows Defender" ? "Microsoft Defender Antivirus" : name, part.Antivirus ?? "");
        Assert.Equal(name.Length > 0, part.HasAntivirus is not null);
    }

    [Fact]
    public async Task AStandardUserReadsTheSameThings()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test creates a user.");
        const string User = "shintstandard";
        var password = $"Aa1!{Guid.NewGuid():N}"[..16];
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, $"shintview-{Guid.NewGuid():N}"));
        PowerShell.Run($"New-LocalUser {User} -Password ([Net.NetworkCredential]::new('', '{password}').SecurePassword); Add-LocalGroupMember -SID S-1-5-32-545 -Member {User} -ErrorAction SilentlyContinue");
        try
        {
            TestDrive.Run("icacls", folder.FullName, "/grant", $"{User}:(OI)(CI)F");
            var program = Path.Combine(folder.FullName, "program");
            PowerShell.Run($"Copy-Item -Recurse '{Path.GetDirectoryName(TestProgram.Location)}' '{program}'");
            var file = Path.Combine(folder.FullName, "security.json");
            using var reader = Process.Start(new ProcessStartInfo(Path.Combine(program, Path.GetFileName(TestProgram.Location)), ["security", file])
            {
                UserName = User,
                Domain = Environment.MachineName,
                PasswordInClearText = password,
                LoadUserProfile = true,
                WorkingDirectory = program,
            })!;
            Assert.True(reader.WaitForExit(TimeSpan.FromMinutes(1)), "The standard user gets no answer.");
            var analysis = new AnalysisFile(file).Load();
            output.WriteLine(File.Exists(file) ? File.ReadAllText(file) : $"No file, exit code {reader.ExitCode}");
            Assert.NotNull(analysis);
            output.WriteLine(string.Join('\n', PcChecks.Of(analysis).Where(check => PcChecks.IsAboutSecurity(check.Kind)).Select(check => $"{check.Kind}: {check.Result}")));
            Assert.Equal(await ReadAsync<WindowsPart>(PartKind.Windows), analysis.Find<WindowsPart>());
            Assert.Equal(await ReadAsync<ProtectionPart>(PartKind.Protection), analysis.Find<ProtectionPart>());
            Assert.Equal(await ReadAsync<UpdatePart>(PartKind.Update), analysis.Find<UpdatePart>());
            Assert.Equal(await ReadAsync<InstalledUpdatesPart>(PartKind.InstalledUpdates), analysis.Find<InstalledUpdatesPart>());
            Assert.Equal(await ReadAsync<WaitingUpdatesPart>(PartKind.WaitingUpdates), analysis.Find<WaitingUpdatesPart>());
            var security = analysis.Find<SecurityPart>()!;
            Assert.NotEqual(true, security.IsEncrypted);
            Assert.Equal(await ReadAsync<SecurityPart>(PartKind.Security) with { IsEncrypted = null }, security with { IsEncrypted = null });
        }
        finally
        {
            PowerShell.Run($"Remove-LocalUser {User}");
            folder.Delete(recursive: true);
        }
    }

    private async Task FollowAsync(string key, string name, Func<SecurityPart, bool?> answer, params (int Value, bool? Expected)[] cases)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true", "This test changes the settings of Windows.");
        var before = Registry.GetValue(key, name, null);
        Assert.NotNull(before);
        try
        {
            foreach (var (value, expected) in cases)
            {
                Registry.SetValue(key, name, value);
                Assert.Equal(expected, answer(await ReadAsync<SecurityPart>(PartKind.Security)));
            }
        }
        finally
        {
            Registry.SetValue(key, name, before);
        }
    }

    private async Task<T> ReadAsync<T>(PartKind kind)
        where T : PcPart
    {
        var watch = Stopwatch.StartNew();
        var part = Assert.IsType<T>(await new WindowsHardware().ReadAsync(kind));
        output.WriteLine($"{watch.ElapsedMilliseconds} ms: {part}");
        return part;
    }
}
