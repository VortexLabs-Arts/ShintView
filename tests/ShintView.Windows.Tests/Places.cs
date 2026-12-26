using System.Reflection;

namespace ShintView.Windows.Tests;

public static class Places
{
    public static string App { get; } = Environment.GetEnvironmentVariable("SHINTVIEW_APP") ?? Of("App");

    public static string TestProgram { get; } = Of("TestProgram");

    public static string Scanner => Path.Combine(Path.GetDirectoryName(App)!, "ShintView.Scanner.exe");

    public static string Settings { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShintView");

    private static string Of(string name) => Path.GetFullPath(typeof(Places).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(data => data.Key == name).Value!);
}
