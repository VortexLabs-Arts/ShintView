using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ShintView.Windows.Programs;

public sealed class ProgramCloser(ProgramReader reader, TimeSpan? patience = null) : IProgramActions
{
    private readonly ConcurrentDictionary<string, HashSet<ProcessKey>> _asked = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeSpan _patience = patience ?? TimeSpan.FromSeconds(10);

    public async Task<bool> CloseAsync(string programId, CancellationToken cancellation)
    {
        var asked = reader.MembersOf(programId).ToHashSet();
        _asked[programId] = asked;
        var processes = Open(asked);
        try
        {
            AskWindowsToClose([.. processes.Select(process => (uint)process.Key.Id)]);
            var waiting = Stopwatch.StartNew();
            while (processes.Any(process => !HasEnded(process.Handle)))
            {
                if (waiting.Elapsed > _patience)
                {
                    return false;
                }

                await Task.Delay(200, cancellation);
            }

            return !HasOthers(asked, processes);
        }
        finally
        {
            processes.ForEach(process => process.Handle.Dispose());
        }
    }

    public async Task<bool> ForceCloseAsync(string programId, CancellationToken cancellation)
    {
        if (!_asked.TryRemove(programId, out var asked))
        {
            return false;
        }

        var processes = Open(asked);
        try
        {
            foreach (var (_, handle) in processes)
            {
                PInvoke.TerminateProcess(handle, 1);
            }

            for (var turn = 0; turn < 20 && processes.Any(process => !HasEnded(process.Handle)); turn++)
            {
                await Task.Delay(100, cancellation);
            }

            return processes.All(process => HasEnded(process.Handle)) && !HasOthers(asked, processes);
        }
        finally
        {
            processes.ForEach(process => process.Handle.Dispose());
        }
    }

    private static bool HasOthers(HashSet<ProcessKey> asked, List<(ProcessKey Key, SafeFileHandle Handle)> opened) =>
        ProcessList.Read().Any(process => asked.Contains(process.Key) && !opened.Exists(other => other.Key == process.Key));

    private static bool HasEnded(SafeFileHandle handle) => PInvoke.WaitForSingleObject(handle, 0) == WAIT_EVENT.WAIT_OBJECT_0;

    private static void AskWindowsToClose(HashSet<uint> processIds) => PInvoke.EnumWindows(
        (window, data) =>
        {
            _ = PInvoke.GetWindowThreadProcessId(window, out var owner);
            if (processIds.Contains(owner)
                && PInvoke.IsWindowVisible(window)
                && PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull)
            {
                PInvoke.PostMessage(window, PInvoke.WM_CLOSE, default, default);
            }

            return true;
        },
        default);

    private static List<(ProcessKey Key, SafeFileHandle Handle)> Open(HashSet<ProcessKey> asked)
    {
        var current = ProcessList.Read().ToDictionary(process => process.Key);
        var opened = new List<(ProcessKey, SafeFileHandle)>();
        foreach (var key in asked)
        {
            if (!current.TryGetValue(key, out var process) || ProcessIdentity.Of(process).Lock != ProgramLock.None)
            {
                continue;
            }

            var handle = PInvoke.OpenProcess_SafeHandle(
                PROCESS_ACCESS_RIGHTS.PROCESS_TERMINATE | PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE, false, (uint)key.Id);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                continue;
            }

            opened.Add((key, handle));
        }

        return opened;
    }
}
