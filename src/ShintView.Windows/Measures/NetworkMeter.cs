using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.IpHelper;
using Windows.Win32.NetworkManagement.Ndis;

namespace ShintView.Windows.Measures;

internal sealed class NetworkMeter
{
    private const byte RealCard = 1;
    private const byte Filter = 2;

    private Dictionary<ulong, (ulong Received, ulong Sent)>? _before;
    private long _moment;

    public unsafe (double? Received, double? Sent) Read()
    {
        if (PInvoke.GetIfTable2(out var table) != WIN32_ERROR.NO_ERROR)
        {
            _before = null;
            return (null, null);
        }

        var now = new Dictionary<ulong, (ulong Received, ulong Sent)>();
        var moment = Stopwatch.GetTimestamp();
        foreach (ref readonly var card in table->Table.AsSpan((int)table->NumEntries))
        {
            // A VPN or a virtual switch passes through a real card: only real cards are counted, once.
            if ((card.InterfaceAndOperStatusFlags._bitfield & (RealCard | Filter)) == RealCard)
            {
                now[card.InterfaceLuid.Value] = (card.InOctets, card.OutOctets);
            }
        }

        PInvoke.FreeMibTable(table);
        var speeds = _before is { } before && now.Count > 0 ? Compare(before, now, Stopwatch.GetElapsedTime(_moment, moment)) : (null, null);
        (_before, _moment) = (now, moment);
        return speeds;
    }

    private static (double? Received, double? Sent) Compare(
        Dictionary<ulong, (ulong Received, ulong Sent)> before, Dictionary<ulong, (ulong Received, ulong Sent)> now, TimeSpan time)
    {
        var (received, sent) = (0.0, 0.0);
        foreach (var (card, count) in now)
        {
            if (before.TryGetValue(card, out var old) && count.Received >= old.Received && count.Sent >= old.Sent)
            {
                received += count.Received - old.Received;
                sent += count.Sent - old.Sent;
            }
        }

        return (received / time.TotalSeconds, sent / time.TotalSeconds);
    }
}
