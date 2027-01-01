using System.Diagnostics;
using System.Runtime.InteropServices;
using ShintView.Core.Hardware;
using Windows.Win32;
using Windows.Win32.System.SecurityCenter;

namespace ShintView.Windows.Hardware;

internal static class Protection
{
    public static ProtectionPart Read()
    {
        try
        {
            var hasAntivirus = IsActive(WSC_SECURITY_PROVIDER.WSC_SECURITY_PROVIDER_ANTIVIRUS);
            return new ProtectionPart
            {
                HasAntivirus = hasAntivirus,
                Antivirus = ReadName(hasAntivirus),
                HasFirewall = IsActive(WSC_SECURITY_PROVIDER.WSC_SECURITY_PROVIDER_FIREWALL),
            };
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return new ProtectionPart();
        }
    }

    private static string? ReadName(bool? isActive)
    {
        try
        {
            var list = (IWSCProductList)new WSCProductList();
            list.Initialize(WSC_SECURITY_PROVIDER.WSC_SECURITY_PROVIDER_ANTIVIRUS);
            var products = new SecurityProduct[list.Count];
            for (var at = 0; at < products.Length; at++)
            {
                list.get_Item((uint)at, out var product);
                var name = product.ProductName;
                products[at] = new SecurityProduct(name.ToString(), product.ProductState == WSC_SECURITY_PRODUCT_STATE.WSC_SECURITY_PRODUCT_STATE_ON);
                Marshal.FreeBSTR(name);
            }

            return ProtectionPart.NameOf(products, isActive);
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            Trace.TraceWarning("The name of the antivirus cannot be read: {0}", error.Message);
            return null;
        }
    }

    // When the security service of Windows is off, the function says "bad" for everything: only S_OK is an answer.
    private static bool? IsActive(WSC_SECURITY_PROVIDER provider)
    {
        const int Ok = 0;
        var health = WSC_SECURITY_PROVIDER_HEALTH.WSC_SECURITY_PROVIDER_HEALTH_NOTMONITORED;
        return PInvoke.WscGetSecurityProviderHealth((uint)provider, ref health).Value != Ok ? null : health switch
        {
            WSC_SECURITY_PROVIDER_HEALTH.WSC_SECURITY_PROVIDER_HEALTH_GOOD => true,
            WSC_SECURITY_PROVIDER_HEALTH.WSC_SECURITY_PROVIDER_HEALTH_POOR or WSC_SECURITY_PROVIDER_HEALTH.WSC_SECURITY_PROVIDER_HEALTH_SNOOZE => false,
            _ => null,
        };
    }
}
