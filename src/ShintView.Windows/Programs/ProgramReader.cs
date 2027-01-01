using System.Diagnostics;
using ShintView.Core.Assistant;
using ShintView.Core.Measures;

namespace ShintView.Windows.Programs;

public sealed class ProgramReader
{
    private const int LongestFamily = 8;

    private readonly Lock _gate = new();
    private Dictionary<ProcessKey, ProcessIdentity> _identities = [];
    private Dictionary<ProcessKey, RunningProcess> _previous = [];
    private Dictionary<string, List<ProcessKey>> _members = [];
    private long _previousTime = Stopwatch.GetTimestamp();

    public IReadOnlyList<ProgramUsage> Read()
    {
        lock (_gate)
        {
            var processes = ProcessList.Read();
            var now = Stopwatch.GetTimestamp();
            var seconds = Math.Max(0.001, Stopwatch.GetElapsedTime(_previousTime, now).TotalSeconds);
            Identify(processes);

            var byId = processes.ToDictionary(process => process.Key.Id);
            var programs = new Dictionary<string, (ProcessIdentity Identity, List<ProcessUsage> Processes)>(StringComparer.OrdinalIgnoreCase);
            var members = new Dictionary<string, List<ProcessKey>>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in processes)
            {
                var head = HeadOf(process, byId);
                var id = IdOf(head);
                if (!programs.TryGetValue(id, out var program))
                {
                    programs[id] = program = (_identities[head.Key], []);
                    members[id] = [];
                }

                program.Processes.Add(Measure(process, seconds));
                members[id].Add(process.Key);
            }

            _previous = processes.ToDictionary(process => process.Key);
            _previousTime = now;
            _members = members;
            return
            [
                .. programs.Select(program => new ProgramUsage(
                    program.Key, program.Value.Identity.Name, LockOf(program.Key), program.Value.Processes)
                {
                    IsNamedAfterItsFile = program.Value.Identity.IsNamedAfterItsFile,
                }),
            ];
        }
    }

    internal IReadOnlyList<ProcessKey> MembersOf(string programId)
    {
        lock (_gate)
        {
            return _members.TryGetValue(programId, out var members) ? [.. members] : [];
        }
    }

    private void Identify(List<RunningProcess> processes)
    {
        var identities = new Dictionary<ProcessKey, ProcessIdentity>(processes.Count);
        foreach (var process in processes)
        {
            identities[process.Key] = _identities.TryGetValue(process.Key, out var known) ? known : ProcessIdentity.Of(process);
        }

        _identities = identities;
    }

    private ProgramLock LockOf(string programId) => _members[programId]
        .Select(member => _identities[member].Lock)
        .FirstOrDefault(state => state != ProgramLock.None);

    private string IdOf(RunningProcess process) => _identities[process.Key].Path ?? process.ImageName;

    private RunningProcess HeadOf(RunningProcess process, Dictionary<int, RunningProcess> byId)
    {
        for (var step = 0; step < LongestFamily; step++)
        {
            if (!byId.TryGetValue(process.ParentId, out var parent)
                || parent.Key.Created > process.Key.Created
                || !IsHelper(_identities[process.Key], _identities[parent.Key]))
            {
                break;
            }

            process = parent;
        }

        return process;
    }

    private static bool IsHelper(ProcessIdentity child, ProcessIdentity parent) =>
        child is { Path: { } childPath, Lock: ProgramLock.None }
        && parent is { Path: { } parentPath, Lock: ProgramLock.None }
        && (child.Company is { Length: > 0 } company ? company == parent.Company : AiPrograms.Includes(parentPath))
        && childPath.StartsWith(Path.GetDirectoryName(parentPath)! + '\\', StringComparison.OrdinalIgnoreCase)
        && !childPath.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase);

    private ProcessUsage Measure(RunningProcess process, double seconds)
    {
        var name = _identities[process.Key].Path is { } path ? Path.GetFileName(path) : process.ImageName;
        if (!_previous.TryGetValue(process.Key, out var before))
        {
            return new ProcessUsage(name, 0, process.MemoryBytes, 0);
        }

        var processorSeconds = (process.ProcessorTicks - before.ProcessorTicks) / (double)TimeSpan.TicksPerSecond;
        return new ProcessUsage(
            name,
            Math.Clamp(100 * processorSeconds / (seconds * Environment.ProcessorCount), 0, 100),
            process.MemoryBytes,
            Math.Max(0, process.DiskBytes - before.DiskBytes) / seconds);
    }
}
