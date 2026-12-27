using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public static class SampleAnalysis
{
    public static AnalysisFile NewFile() => new(Path.Combine(Path.GetTempPath(), $"shintview-{Guid.NewGuid():N}", "components.json"));

    public static AnalysisServices Services() => new(NewFile(), new SamplePages());
}

public sealed class SamplePages : IWindowsPages
{
    public List<WindowsPage> Opened { get; } = [];

    public Action? WhenOpened { get; init; }

    public void Open(WindowsPage page)
    {
        Opened.Add(page);
        WhenOpened?.Invoke();
    }
}
