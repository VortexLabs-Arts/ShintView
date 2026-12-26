using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ShintView.Core.Measures;
using ShintView.Core.Services;

namespace ShintView.App.Theme;

public sealed class ProgramPictures(IProgramIcons icons)
{
    private readonly ConcurrentDictionary<string, Bitmap?> _known = new(StringComparer.OrdinalIgnoreCase);

    public Bitmap? this[string programId] => _known.GetValueOrDefault(programId);

    public void Prepare(IEnumerable<ProgramUsage> programs)
    {
        foreach (var program in programs)
        {
            if (!_known.ContainsKey(program.Id))
            {
                _known[program.Id] = icons.Load(program.Id) is { } pixels ? ToBitmap(pixels) : null;
            }
        }
    }

    private static Bitmap ToBitmap(IconPixels pixels)
    {
        var handle = GCHandle.Alloc(pixels.Bgra, GCHandleType.Pinned);
        try
        {
            return new Bitmap(
                PixelFormat.Bgra8888,
                AlphaFormat.Unpremul,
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
