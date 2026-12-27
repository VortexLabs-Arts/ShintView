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
            return new ProtectionPart
            {
                HasAntivirus = IsActive(WSC_SECURITY_PROVIDER.WSC_SECURITY_PROVIDER_ANTIVIRUS),
                HasFirewall = IsActive(WSC_SECURITY_PROVIDER.WSC_SECURITY_PROVIDER_FIREWALL),
            };
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return new ProtectionPart();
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
