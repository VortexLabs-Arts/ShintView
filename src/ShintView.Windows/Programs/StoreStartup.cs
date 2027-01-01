using System.Runtime.Versioning;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace ShintView.Windows.Programs;

internal sealed record StoreTask(string Family, string Task, string Name, string? Publisher, string? Program, StoreTaskState State)
{
    public bool IsOn => State is StoreTaskState.On or StoreTaskState.OnByPolicy;
}

internal enum StoreTaskState
{
    Off,
    OffByUser,
    On,
    OffByPolicy,
    OnByPolicy,
}

[SupportedOSPlatform("windows10.0.17763")]
internal static class StoreStartup
{
    private const string Packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";
    private const string StateName = "State";
    private const string LastDisabledName = "LastDisabledTime";

    public static IEnumerable<StoreTask> Find()
    {
        using var packages = Registry.CurrentUser.OpenSubKey(Packages);
        foreach (var family in packages?.GetSubKeyNames() ?? [])
        {
            using var package = packages!.OpenSubKey(family);
            var states = StatesOf(package);
            if (states.Count == 0 || Install(family) is not var (fullName, folder))
            {
                continue;
            }

            foreach (var task in ReadManifest(fullName, folder))
            {
                if (states.TryGetValue(task.Task, out var state))
                {
                    yield return task with { Family = family, State = state };
                }
            }
        }
    }

    public static void Change(string family, string task, bool isOn)
    {
        using var key = Registry.CurrentUser.OpenSubKey($@"{Packages}\{family}\{task}", writable: true)
            ?? throw new IOException($"{family} has no startup task {task}.");
        if (key.GetValue(StateName) is not int state || (StoreTaskState)state is StoreTaskState.OffByPolicy or StoreTaskState.OnByPolicy)
        {
            throw new UnauthorizedAccessException($"The startup of {family} is decided by a policy.");
        }

        if (!isOn)
        {
            key.SetValue(LastDisabledName, (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds(), RegistryValueKind.DWord);
        }

        key.SetValue(StateName, (int)(isOn ? StoreTaskState.On : StoreTaskState.OffByUser), RegistryValueKind.DWord);
    }

    private static Dictionary<string, StoreTaskState> StatesOf(RegistryKey? package)
    {
        var states = new Dictionary<string, StoreTaskState>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in package?.GetSubKeyNames() ?? [])
        {
            using var task = package!.OpenSubKey(name);
            if (task?.GetValue(StateName) is int state && Enum.IsDefined((StoreTaskState)state))
            {
                states[name] = (StoreTaskState)state;
            }
        }

        return states;
    }

    private static (string FullName, string Folder)? Install(string family)
    {
        uint count = 0;
        uint length = 0;
        if (PInvoke.GetPackagesByPackageFamily(family, ref count, null, ref length, null) != WIN32_ERROR.ERROR_INSUFFICIENT_BUFFER || count == 0)
        {
            return null;
        }

        var names = new PWSTR[count];
        var buffer = new char[length];
        if (PInvoke.GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != WIN32_ERROR.ERROR_SUCCESS)
        {
            return null;
        }

        var fullName = new string(buffer, 0, Array.IndexOf(buffer, '\0'));
        var path = new char[PInvoke.MAX_PATH * 4];
        var size = (uint)path.Length;
        return PInvoke.GetPackagePathByFullName(fullName, ref size, path) == WIN32_ERROR.ERROR_SUCCESS && size > 1
            ? (fullName, new string(path, 0, (int)size - 1))
            : null;
    }

    private static IEnumerable<StoreTask> ReadManifest(string fullName, string folder)
    {
        XDocument manifest;
        try
        {
            manifest = XDocument.Load(Path.Combine(folder, "AppxManifest.xml"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or XmlException)
        {
            yield break;
        }

        var properties = Named(manifest, "Properties").FirstOrDefault();
        var publisher = TextOf(fullName, properties?.Elements().FirstOrDefault(part => part.Name.LocalName == "PublisherDisplayName")?.Value);
        var package = TextOf(fullName, properties?.Elements().FirstOrDefault(part => part.Name.LocalName == "DisplayName")?.Value);
        foreach (var task in Named(manifest, "StartupTask"))
        {
            var extension = task.Parent!;
            var application = task.Ancestors().FirstOrDefault(part => part.Name.LocalName == "Application");
            var program = extension.Attribute("Executable")?.Value ?? application?.Attribute("Executable")?.Value;
            var visual = application?.Elements().FirstOrDefault(part => part.Name.LocalName == "VisualElements");
            yield return new StoreTask(
                "",
                task.Attribute("TaskId")?.Value ?? "",
                TextOf(fullName, visual?.Attribute("DisplayName")?.Value) ?? TextOf(fullName, task.Attribute("DisplayName")?.Value) ?? package ?? fullName.Split('_')[0],
                publisher,
                program is null ? null : Path.GetFullPath(Path.Combine(folder, program)),
                StoreTaskState.Off);
        }
    }

    private static IEnumerable<XElement> Named(XDocument manifest, string name) =>
        manifest.Descendants().Where(part => part.Name.LocalName == name);

    private static string? TextOf(string package, string? value)
    {
        const string Resource = "ms-resource:";
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!value.StartsWith(Resource, StringComparison.OrdinalIgnoreCase))
        {
            return value.Trim();
        }

        var name = value[Resource.Length..];
        var address = name.StartsWith("//", StringComparison.Ordinal) ? value
            : name.StartsWith('/') ? $"{Resource}//{package.Split('_')[0]}{name}"
            : name.Contains('/', StringComparison.Ordinal) ? $"{Resource}//{package.Split('_')[0]}/{name}"
            : $"{Resource}//{package.Split('_')[0]}/Resources/{name}";
        var text = new char[512];
        return PInvoke.SHLoadIndirectString($"@{{{package}?{address}}}", text).Succeeded
            ? new string(text, 0, Array.IndexOf(text, '\0'))
            : null;
    }
}
