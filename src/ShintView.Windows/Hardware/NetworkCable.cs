using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.IpHelper;
using Windows.Win32.NetworkManagement.Ndis;

namespace ShintView.Windows.Hardware;

internal static class NetworkCable
{
    private const byte RealCard = 1;
    private const byte Filter = 2;

    /// <summary>Reads the fastest cable that is plugged in. Wi-Fi, Bluetooth and virtual cards are not cables.</summary>
    public static unsafe CablePart? Read()
    {
        if (PInvoke.GetIfTable2(out var table) != WIN32_ERROR.NO_ERROR)
        {
            return null;
        }

        var isPlugged = false;
        ulong fastest = 0;
        foreach (ref readonly var card in table->Table.AsSpan((int)table->NumEntries))
        {
            if ((card.InterfaceAndOperStatusFlags._bitfield & (RealCard | Filter)) == RealCard
                && card.Type == PInvoke.IF_TYPE_ETHERNET_CSMACD
                && card.PhysicalMediumType == NDIS_PHYSICAL_MEDIUM.NdisPhysicalMedium802_3
                && card.MediaConnectState == NET_IF_MEDIA_CONNECT_STATE.MediaConnectStateConnected)
            {
                isPlugged = true;
                fastest = Math.Max(fastest, card.ReceiveLinkSpeed is ulong.MaxValue ? 0 : card.ReceiveLinkSpeed);
            }
        }

        PInvoke.FreeMibTable(table);
        return new CablePart { IsPlugged = isPlugged, BitsPerSecond = fastest == 0 ? null : (long)fastest };
    }
}
