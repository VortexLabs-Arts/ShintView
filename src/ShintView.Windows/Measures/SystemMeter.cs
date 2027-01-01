using System.Runtime.InteropServices;
using Microsoft.Win32;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Windows.Programs;
using Windows.Win32;
using Windows.Win32.System.Performance;
using Windows.Win32.System.SystemInformation;

namespace ShintView.Windows.Measures;

public sealed class SystemMeter : IPcMeter
{
    private readonly Task<PerformanceCounters> _opening;
    private PDH_HCOUNTER? _processor;
    private PDH_HCOUNTER? _graphics;
    private readonly NetworkMeter _network = new();
    private readonly DriveInfo _systemDrive = new(Path.GetPathRoot(Environment.SystemDirectory)!);

    // Windows can need seconds to open its counters: the first window does not wait for them.
    public SystemMeter() => _opening = Task.Run(Open);

    public ProgramReader Programs { get; } = new();

    public SystemSnapshot? ReadSystem(DateTime now)
    {
        var counters = _opening.GetAwaiter().GetResult();
        if (!counters.Collect()
            || PerformanceCounters.Value(_processor) is not { } processor
            || ReadMemory() is not { } memory)
        {
            return null;
        }

        var (received, sent) = _network.Read();
        return new SystemSnapshot(
            now,
            Math.Clamp(processor, 0, 100),
            memory.Used,
            memory.Total,
            GraphicsLoad.From(counters.Values(_graphics)),
            _systemDrive.Name.TrimEnd('\\'),
            _systemDrive.TotalSize - _systemDrive.TotalFreeSpace,
            _systemDrive.TotalSize,
            received,
            sent);
    }

    public IReadOnlyList<ProgramUsage> ReadPrograms() => Programs.Read();

    public void Dispose() => _opening.ContinueWith(
        opened => opened.Result.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);

    private PerformanceCounters Open()
    {
        var counters = new PerformanceCounters();
        _processor = (UsesProcessorUtility() ? counters.Add(@"\Processor Information(_Total)\% Processor Utility") : null)
            ?? counters.Add(@"\Processor Information(_Total)\% Processor Time");
        _graphics = counters.Add(@"\GPU Engine(*)\Utilization Percentage");
        counters.Collect();
        _network.Read();
        return counters;
    }

    private static (long Used, long Total)? ReadMemory()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return PInvoke.GlobalMemoryStatusEx(ref status)
            ? ((long)(status.ullTotalPhys - status.ullAvailPhys), (long)status.ullTotalPhys)
            : null;
    }

    // Since May 2025 (Windows 11 26100.4202), Task Manager shows "% Processor Time" instead of "% Processor Utility".
    private static bool UsesProcessorUtility()
    {
        var build = Environment.OSVersion.Version.Build;
        var revision = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", 0) as int? ?? 0;
        return build < 26100 || (build == 26100 && revision < 4202);
    }
}
