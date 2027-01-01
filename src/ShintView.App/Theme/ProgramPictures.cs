using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ShintView.Core.Services;

namespace ShintView.App.Theme;

public sealed class ProgramPictures(IProgramIcons icons)
{
    private readonly ConcurrentDictionary<string, Bitmap?> _known = new(StringComparer.OrdinalIgnoreCase);

    public Bitmap? this[string programId] => _known.GetValueOrDefault(programId);

    public void Prepare(IEnumerable<string> programIds)
    {
        foreach (var id in programIds)
        {
            if (!_known.ContainsKey(id))
            {
                _known[id] = icons.Load(id) is { } pixels ? ToBitmap(pixels) : null;
            }
        }
    }

    public static Bitmap ToBitmap(IconPixels pixels, AlphaFormat alpha = AlphaFormat.Unpremul)
    {
        var handle = GCHandle.Alloc(pixels.Bgra, GCHandleType.Pinned);
        try
        {
            return new Bitmap(
                PixelFormat.Bgra8888,
                alpha,
                handle.AddrOfPinnedObject(),
                new PixelSize(pixels.Width, pixels.Height),
                new Vector(96, 96),
                pixels.Width * 4);
        }
        finally
        {
            handle.Free();
        }
    }
}
