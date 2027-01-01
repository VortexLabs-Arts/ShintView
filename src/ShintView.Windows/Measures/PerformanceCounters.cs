using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.Performance;

namespace ShintView.Windows.Measures;

internal sealed class PerformanceCounters : IDisposable
{
    // PDH_FMT_NOCAP100 is missing from the Windows metadata.
    private const PDH_FMT WithoutLimit = (PDH_FMT)0x8000;

    private readonly PdhCloseQuerySafeHandle _query;
    private byte[] _buffer = new byte[16 * 1024];

    public PerformanceCounters()
    {
        var status = PInvoke.PdhOpenQuery(null, 0, out _query);
        if (status != 0)
        {
            throw new Win32Exception((int)status, "PdhOpenQuery");
        }
    }

    public PDH_HCOUNTER? Add(string englishPath) =>
        PInvoke.PdhAddEnglishCounter(_query, englishPath, 0, out var counter) == 0 ? counter : null;

    public bool Collect() => PInvoke.PdhCollectQueryData((PDH_HQUERY)_query.DangerousGetHandle()) == 0;

    public static double? Value(PDH_HCOUNTER? counter)
    {
        if (counter is not { } known)
        {
            return null;
        }

        var status = PInvoke.PdhGetFormattedCounterValue(
            known, PDH_FMT.PDH_FMT_DOUBLE | WithoutLimit, out PDH_FMT_COUNTERVALUE value);
        return status == 0 && value.CStatus <= 1 ? value.Anonymous.doubleValue : null;
    }

    public unsafe IReadOnlyList<(string Instance, double Value)>? Values(PDH_HCOUNTER? counter)
    {
        if (counter is not { } known)
        {
            return null;
        }

        while (true)
        {
            var size = (uint)_buffer.Length;
            uint count = 0;
            fixed (byte* start = _buffer)
            {
                var items = (PDH_FMT_COUNTERVALUE_ITEM_W*)start;
                var status = PInvoke.PdhGetFormattedCounterArray(known, PDH_FMT.PDH_FMT_DOUBLE, &size, &count, items);
                if (status == PInvoke.PDH_MORE_DATA)
                {
                    _buffer = new byte[size + (size / 4)];
                    continue;
                }

                if (status != 0)
                {
                    return null;
                }

                var values = new List<(string, double)>((int)count);
                for (var index = 0; index < count; index++)
                {
                    if (items[index].FmtValue.CStatus <= 1)
                    {
                        values.Add((Marshal.PtrToStringUni((nint)items[index].szName.Value) ?? "", items[index].FmtValue.Anonymous.doubleValue));
                    }
                }

                return values;
            }
        }
    }

    public void Dispose() => _query.Dispose();
}
