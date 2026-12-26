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

    private Dictionary<ulong, CardCount>? _before;
    private long _moment;

    public unsafe (double? Received, double? Sent) Read()
    {
        if (PInvoke.GetIfTable2(out var table) != WIN32_ERROR.NO_ERROR)
        {
            _before = null;
            return (null, null);
        }

        var now = new Dictionary<ulong, CardCount>();
        var moment = Stopwatch.GetTimestamp();
        foreach (ref readonly var card in table->Table.AsSpan((int)table->NumEntries))
        {
            // A VPN or a virtual switch passes through a real card: only real cards are counted, once.
            if ((card.InterfaceAndOperStatusFlags._bitfield & (RealCard | Filter)) == RealCard)
            {
                var address = card.PhysicalAddress.AsReadOnlySpan()[..(int)Math.Min(card.PhysicalAddressLength, (uint)card.PhysicalAddress.Length)];
                now[card.InterfaceLuid.Value] = new CardCount(Convert.ToHexString(address), card.InOctets, card.OutOctets);
            }
        }

        PInvoke.FreeMibTable(table);
        var speeds = _before is { } before && now.Count > 0 ? Compare(before, now, Stopwatch.GetElapsedTime(_moment, moment)) : (null, null);
        (_before, _moment) = (now, moment);
        return speeds;
    }

    private static (double? Received, double? Sent) Compare(
        Dictionary<ulong, CardCount> before, Dictionary<ulong, CardCount> now, TimeSpan time)
    {
        // Windows can show the same card twice, with the same address: its traffic is counted once.
        var cards = now.Where(card => before.TryGetValue(card.Key, out var old) && card.Value.Received >= old.Received && card.Value.Sent >= old.Sent)
            .Select(card => (card.Value.Address, Received: card.Value.Received - before[card.Key].Received, Sent: card.Value.Sent - before[card.Key].Sent))
            .GroupBy(card => card.Address)
            .ToArray();
        return (
            cards.Sum(card => (double)card.Max(one => one.Received)) / time.TotalSeconds,
            cards.Sum(card => (double)card.Max(one => one.Sent)) / time.TotalSeconds);
    }

    private readonly record struct CardCount(string Address, ulong Received, ulong Sent);
}
