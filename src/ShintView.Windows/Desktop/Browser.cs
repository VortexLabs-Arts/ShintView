using System.Diagnostics;
using ShintView.Core.Services;

namespace ShintView.Windows.Desktop;

public sealed class Browser : IBrowser
{
    public void Open(Uri page)
    {
        if (page.Scheme == Uri.UriSchemeHttps)
        {
            Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
    }
}
