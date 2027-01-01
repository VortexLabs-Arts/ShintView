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

    /// <summary>Reads the fastest cable that is plugged in. Wi-Fi, Bluetooth and virtual cards are not cables. A card that does not say what it is has no known speed.</summary>
    public static unsafe CablePart? Read()
    {
        if (PInvoke.GetIfTable2(out var table) != WIN32_ERROR.NO_ERROR)
        {
            return null;
        }

        var (isPlugged, isUnsure) = (false, false);
        ulong fastest = 0;
        foreach (ref readonly var card in table->Table.AsSpan((int)table->NumEntries))
        {
            if ((card.InterfaceAndOperStatusFlags._bitfield & (RealCard | Filter)) == RealCard
                && card.Type == PInvoke.IF_TYPE_ETHERNET_CSMACD
                && card.PhysicalMediumType is NDIS_PHYSICAL_MEDIUM.NdisPhysicalMedium802_3 or NDIS_PHYSICAL_MEDIUM.NdisPhysicalMediumUnspecified
                && card.MediaConnectState == NET_IF_MEDIA_CONNECT_STATE.MediaConnectStateConnected)
            {
                if (card.PhysicalMediumType == NDIS_PHYSICAL_MEDIUM.NdisPhysicalMediumUnspecified)
                {
                    isUnsure = true;
                    continue;
                }

                isPlugged = true;
                fastest = Math.Max(fastest, card.ReceiveLinkSpeed is ulong.MaxValue ? 0 : card.ReceiveLinkSpeed);
            }
        }

        PInvoke.FreeMibTable(table);
        return new CablePart { IsPlugged = isPlugged || isUnsure, BitsPerSecond = fastest == 0 ? null : (long)fastest };
    }
}
