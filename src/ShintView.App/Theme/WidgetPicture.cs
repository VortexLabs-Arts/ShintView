using Avalonia.Media.Imaging;

namespace ShintView.App.Theme;

public static class WidgetPicture
{
    public const int LargestSide = 512;
    private const long LargestFile = 20 << 20;

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];

    public static Bitmap? Read(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith(Png) && !bytes.AsSpan().StartsWith(Jpeg))
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes);
            return new Bitmap(stream);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    public static async Task<byte[]?> ImportAsync(Stream file)
    {
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        for (var read = await file.ReadAsync(buffer); read > 0; read = await file.ReadAsync(buffer))
        {
            copy.Write(buffer, 0, read);
            if (copy.Length > LargestFile)
            {
                return null;
            }
        }

        using var picture = Read(copy.ToArray());
        if (picture is null)
        {
            return null;
        }

        var scale = Math.Min(1, (double)LargestSide / Math.Max(picture.PixelSize.Width, picture.PixelSize.Height));
        var size = new Avalonia.PixelSize(
            Math.Max(1, (int)(picture.PixelSize.Width * scale)), Math.Max(1, (int)(picture.PixelSize.Height * scale)));
        using var small = picture.CreateScaledBitmap(size, BitmapInterpolationMode.HighQuality);
        using var saved = new MemoryStream();
        small.Save(saved, PngBitmapEncoderOptions.Default);
        return saved.ToArray();
    }
}
