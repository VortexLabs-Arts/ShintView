using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using ShintView.Core.Past;
using ShintView.Core.Services;
using ShintView.Windows.Hardware;

namespace ShintView.Windows.Programs;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WindowsInventory(IStartupPrograms startup) : IPcInventory
{
    public async Task<PcInventory> ReadAsync() => new(
        await ReadAsync(() => Task.FromResult(InstalledPrograms.Inventory())),
        await ReadAsync(() => Task.FromResult(InstalledDrivers.Read())),
        await ReadAsync(async () => (IReadOnlyList<InstalledItem>)[.. (await startup.FindAsync()).Select(entry => new InstalledItem(entry.Name))]));

    public async Task<IReadOnlyList<PcChange>> FindUpdatesAsync(DateTime since) =>
        await ReadAsync(() => Task.FromResult(WindowsUpdates.ReadHistory(since))) ?? [];

    private static Task<T?> ReadAsync<T>(Func<Task<T>> read)
        where T : class => Task.Run(async () =>
    {
        try
        {
            return await read();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or COMException or ManagementException)
        {
            Trace.TraceWarning("A part of the PC was not read: {0}", error.Message);
            return null;
        }
    });
}
