using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ShintView.Core.Services;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace ShintView.Windows.Disk;

[SupportedOSPlatform("windows10.0.17763")]
public sealed class WindowsBin : IRecycleBin
{
    public Task<long?> MeasureAsync() => Task.Run<long?>(() =>
    {
        var bin = new SHQUERYRBINFO { cbSize = (uint)Marshal.SizeOf<SHQUERYRBINFO>() };
        return PInvoke.SHQueryRecycleBin(null, ref bin).Succeeded ? bin.i64Size : null;
    });

    public void Open() => Process.Start("explorer.exe", "shell:RecycleBinFolder").Dispose();
}
