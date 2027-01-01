using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using ShintView.Core.Hardware;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed partial class ArchitectureTests
{
    private static readonly string Separator = Path.DirectorySeparatorChar.ToString();

    [Fact]
    public void TheCoreOnlyNeedsDotNet()
    {
        var project = File.ReadAllText(Path.Combine(Repository.Root, "src", "ShintView.Core", "ShintView.Core.csproj"));
        Assert.DoesNotContain("Reference", project, StringComparison.Ordinal);
        Assert.DoesNotContain("TargetFramework", project, StringComparison.Ordinal);
        Assert.All(typeof(PcChecks).Assembly.GetReferencedAssemblies(), needed =>
        {
            Assert.StartsWith("System", needed.Name, StringComparison.Ordinal);
            Assert.StartsWith(RuntimeEnvironment.GetRuntimeDirectory().TrimEnd('/', '\\'), Path.GetDirectoryName(System.Reflection.Assembly.Load(needed).Location)!, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void TheCoreNeverCallsWindows() => Assert.All(SourcesOf("ShintView.Core"), file =>
        Assert.DoesNotMatch(WindowsCall(), File.ReadAllText(file)));

    [Fact]
    public void OnlyTheStartOfTheInterfaceKnowsTheWindowsPart()
    {
        var knowing = SourcesOf("ShintView.App")
            .Where(file => File.ReadAllText(file).Contains("ShintView.Windows", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(Path.Combine(Repository.Root, "src", "ShintView.App"), file).Replace(Separator, "/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        Assert.Equal(["Desktop/DesktopHost.cs", "Desktop/WidgetHost.cs", "Program.cs"], knowing);
    }

    private static string[] SourcesOf(string project)
    {
        var files = Repository.SourceFiles.Where(file => file.Contains($"{Separator}{project}{Separator}", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(files);
        return files;
    }

    [GeneratedRegex(@"DllImport|LibraryImport|ComImport|Microsoft\.Win32|Windows\.Win32|System\.Management|ShintView\.Windows|ms-settings:|OperatingSystem\.Is|HKEY_")]
    private static partial Regex WindowsCall();
}
