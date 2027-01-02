using System.Runtime.InteropServices;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.Graphics.DXCore;

namespace ShintView.Windows.Hardware;

internal static class GraphicsCards
{
    // The drawing program that Windows uses without a graphics card is not always marked as software.
    private static readonly (uint, uint) BasicRenderDriver = (0x1414, 0x8C);

    public static unsafe IReadOnlyList<GraphicsCard> Read()
    {
        var wanted = typeof(IDXGIFactory1).GUID;
        PInvoke.CreateDXGIFactory1(&wanted, out var created).ThrowOnFailure();
        var factory = (IDXGIFactory1)created;
        var kinds = KindReader.TryCreate();
        var cards = new List<GraphicsCard>();
        var seen = new HashSet<(uint, int)>();
        for (uint index = 0; factory.EnumAdapters1(index, out var adapter).Succeeded; index++)
        {
            var about = adapter.GetDesc1();
            if (((DXGI_ADAPTER_FLAG)about.Flags).HasFlag(DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE)
                || (about.VendorId, about.DeviceId) == BasicRenderDriver
                || !seen.Add((about.AdapterLuid.LowPart, about.AdapterLuid.HighPart)))
            {
                continue;
            }

            var isIntegrated = kinds?.IsIntegrated(about.AdapterLuid);
            cards.Add(new GraphicsCard
            {
                Name = MakerText.CleanModel(about.Description.ToString()),
                IsDedicated = !isIntegrated,
                Memory = isIntegrated == true || about.DedicatedVideoMemory == 0 ? null : (long)about.DedicatedVideoMemory,
                DriverVersion = DriverOf(adapter),
                CardMaker = isIntegrated == false ? Brands.CardMakerOf(about.SubSysId & 0xFFFF) : null,
            });
        }

        return cards;
    }

    private static string? DriverOf(IDXGIAdapter1 adapter)
    {
        try
        {
            adapter.CheckInterfaceSupport(typeof(IDXGIDevice).GUID, out var version);
            return $"{(version >> 48) & 0xFFFF}.{(version >> 32) & 0xFFFF}.{(version >> 16) & 0xFFFF}.{version & 0xFFFF}";
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return null;
        }
    }

    // Windows refuses with a code that .NET turns into several kinds of exceptions.
    private static bool IsRefusal(Exception error) =>
        error is COMException or ArgumentException or InvalidCastException or NotImplementedException or NotSupportedException;

    // Windows says since version 2004 whether a graphics card is part of the processor.
    private sealed class KindReader(IDXCoreAdapterFactory factory)
    {
        public static unsafe KindReader? TryCreate()
        {
            try
            {
                var wanted = typeof(IDXCoreAdapterFactory).GUID;
                return PInvoke.DXCoreCreateAdapterFactory(&wanted, out var created).Succeeded
                    ? new KindReader((IDXCoreAdapterFactory)created)
                    : null;
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
            {
                return null;
            }
        }

        public unsafe bool? IsIntegrated(LUID place)
        {
            try
            {
                var wanted = typeof(IDXCoreAdapter).GUID;
                factory.GetAdapterByLuid(&place, &wanted, out var found);
                var adapter = (IDXCoreAdapter)Marshal.GetObjectForIUnknown((nint)found);
                Marshal.Release((nint)found);
                if (!adapter.IsPropertySupported(DXCoreAdapterProperty.IsIntegrated))
                {
                    return null;
                }

                Span<byte> isIntegrated = [0];
                adapter.GetProperty(DXCoreAdapterProperty.IsIntegrated, isIntegrated);
                return isIntegrated[0] != 0;
            }
            catch (Exception error) when (IsRefusal(error))
            {
                return null;
            }
        }
    }
}
