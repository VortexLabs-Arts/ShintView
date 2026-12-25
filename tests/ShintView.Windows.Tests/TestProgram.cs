using System.Diagnostics;
using System.Reflection;

namespace ShintView.Windows.Tests;

public sealed class TestProgram : IDisposable
{
    public TestProgram(params string[] arguments)
    {
        Process = Process.Start(Location, arguments);
    }

    public static string Location { get; } = Path.GetFullPath(typeof(TestProgram).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(data => data.Key == "TestProgram").Value!);

    public Process Process { get; }

    public void WaitForWindow()
    {
        Process.WaitForInputIdle(20_000);
        for (var turn = 0; turn < 100 && Process.MainWindowHandle == 0; turn++)
        {
            Thread.Sleep(100);
            Process.Refresh();
        }

        Assert.NotEqual(0, Process.MainWindowHandle);
    }

    public void Dispose()
    {
        if (!Process.HasExited)
        {
            Process.Kill();
            Process.WaitForExit();
        }

        Process.Dispose();
    }
}
