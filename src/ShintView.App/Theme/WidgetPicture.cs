using Avalonia.Media.Imaging;
using ShintView.Core.Widgets;
using SkiaSharp;

namespace ShintView.App.Theme;

public static class WidgetPicture
{
    public const int LargestSide = 512;
    public const int LargestFile = 40 << 20;
    private const long LargestPixels = 64_000_000;
    private const float DecoderStep = 1 / 8f;

    public static Bitmap? Read(byte[] bytes)
    {
        using var codec = Open(bytes, LargestSide * LargestSide);
        if (codec is null)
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

    public static async Task<byte[]?> ImportAsync(Stream file) =>
        await SmallFile.ReadAsync(file, LargestFile) is { } bytes ? await Task.Run(() => Redraw(bytes, LargestPixels)) : null;

    public static WidgetStyle? Redraw(WidgetStyle style)
    {
        if (style.Design is not { } design)
        {
            return style;
        }

        var pieces = design.Pieces.Select(piece => piece.Picture is { } picture ? piece with { Picture = Redraw(picture, LargestSide * LargestSide) } : piece).ToArray();
        return pieces.Zip(design.Pieces).All(pair => pair.First.Picture is null == pair.Second.Picture is null)
            ? style with { Design = design with { Pieces = pieces } }
            : null;
    }

    private static byte[]? Redraw(byte[] bytes, long largestPixels)
    {
        using var codec = Open(bytes, largestPixels);
        if (codec is null)
        {
            return null;
        }

        var scale = Math.Min(1, (float)LargestSide / Math.Max(codec.Info.Width, codec.Info.Height));
        using var picture = Decode(codec, scale);
        if (picture is null)
        {
            return null;
        }

        if (scale == 1 && codec.EncodedOrigin == SKEncodedOrigin.TopLeft && Save(picture) is { Length: <= WidgetPiece.LargestPicture } same)
        {
            return same;
        }

        var longest = Math.Max(picture.Width, picture.Height);
        for (double side = Math.Min(LargestSide, longest); side >= 1; side *= 0.8)
        {
            using var small = Draw(picture, codec.EncodedOrigin, side / longest);
            if (Save(small) is { Length: <= WidgetPiece.LargestPicture } saved)
            {
                return saved;
            }
        }

        return null;
    }

    private static SKCodec? Open(byte[] bytes, long largestPixels)
    {
        var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec is { EncodedFormat: SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg, Info: { Width: > 0, Height: > 0 } }
            && (long)codec.Info.Width * codec.Info.Height <= largestPixels)
        {
            return codec;
        }

        codec?.Dispose();
        return null;
    }

    private static SKBitmap? Decode(SKCodec codec, float scale)
    {
        var size = codec.GetScaledDimensions(Math.Min(1, scale + DecoderStep));
        var picture = new SKBitmap();
        if (picture.TryAllocPixels(new SKImageInfo(
                size.Width,
                size.Height,
                SKColorType.Rgba8888,
                codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Unpremul,
                SKColorSpace.CreateSrgb()))
            && codec.GetPixels(picture.Info, picture.GetPixels()) == SKCodecResult.Success)
        {
            return picture;
        }

        picture.Dispose();
        return null;
    }

    private static SKBitmap Draw(SKBitmap picture, SKEncodedOrigin origin, double scale)
    {
        var width = Math.Max(1, (int)Math.Round(picture.Width * scale));
        var height = Math.Max(1, (int)Math.Round(picture.Height * scale));
        var isTurned = origin >= SKEncodedOrigin.LeftTop;
        var small = new SKBitmap(new SKImageInfo(
            isTurned ? height : width,
            isTurned ? width : height,
            SKColorType.Rgba8888,
            picture.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul,
            picture.ColorSpace));
        using var canvas = new SKCanvas(small);
        using var image = SKImage.FromBitmap(picture);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(Upright(origin, width, height));
        canvas.DrawImage(image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        canvas.Flush();
        return small;
    }

    private static SKMatrix Upright(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new(0, -1, height, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new(0, -1, height, -1, 0, width, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, width, 0, 0, 1),
        _ => SKMatrix.Identity,
    };

    private static byte[] Save(SKBitmap picture)
    {
        using var saved = picture.Encode(SKEncodedImageFormat.Png, 100);
        return saved.ToArray();
    }
}
