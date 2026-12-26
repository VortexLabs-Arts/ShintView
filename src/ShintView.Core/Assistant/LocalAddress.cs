using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace ShintView.Core.Assistant;

public static class LocalAddress
{
    public static bool TryRead(string text, [NotNullWhen(true)] out Uri? address)
    {
        address = null;
        var written = text.Trim();
        if (!written.Contains("://", StringComparison.Ordinal))
        {
            written = $"http://{written}";
        }

        if (!Uri.TryCreate(written, UriKind.Absolute, out var read)
            || read.Scheme != Uri.UriSchemeHttp
            || read.UserInfo.Length > 0
            || read.Query.Length > 0
            || read.Fragment.Length > 0
            || !IsThisPc(read))
        {
            return false;
        }

        address = new UriBuilder(read) { Host = read.HostNameType == UriHostNameType.IPv6 ? "::1" : "127.0.0.1" }.Uri;
        return true;
    }

    private static bool IsThisPc(Uri address) =>
        address.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(address.DnsSafeHost, out var ip) && (ip.Equals(IPAddress.Loopback) || ip.Equals(IPAddress.IPv6Loopback)));
}
