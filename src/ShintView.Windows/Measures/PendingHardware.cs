using ShintView.Core.Hardware;
using ShintView.Core.Services;

namespace ShintView.Windows.Measures;

public sealed class PendingHardware : IHardware
{
    public Task<PcPart?> ReadAsync(PartKind kind) => Task.FromResult<PcPart?>(null);
}
