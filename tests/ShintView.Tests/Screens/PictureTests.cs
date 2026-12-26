using System.Text;
using Avalonia.Headless.XUnit;
using ShintView.App.Theme;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;
using SkiaSharp;

namespace ShintView.Tests.Screens;

public sealed class PictureTests
{
    private static readonly string[] AllowedChunks = ["IHDR", "PLTE", "tRNS", "sRGB", "gAMA", "cHRM", "sBIT", "IDAT", "IEND"];

    [AvaloniaTheory]
    [InlineData("jpeg")]
    [InlineData("png")]
    public async Task ThePlaceOfAPhotoIsGone(string format)
    {
        var photo = format == "png" ? SamplePictures.Png(800, 600) : SamplePictures.Jpeg(800, 600, 1);
        string[] secrets = [SamplePictures.Place, SamplePictures.Person, SamplePictures.Camera];
        Assert.All(secrets, secret => Assert.True(Holds(photo, secret), $"the sample has no {secret}"));

        var picture = await ImportAsync(photo);

        Assert.NotNull(picture);
        Assert.All(secrets, secret => Assert.False(Holds(picture, secret), $"{secret} is still there"));
        Assert.All(ChunksOf(picture), chunk => Assert.Contains(chunk, AllowedChunks));
        var file = DesignFile.Write(new WidgetStyle
        {
            Model = WidgetModel.Created,
            Design = new WidgetDesign { Pieces = [Catalogue.Create(PieceValue.Decoration, PieceLook.Picture) with { Id = 1, Picture = picture }] },
        });
        Assert.NotNull(DesignFile.Read(file));
        Assert.All(secrets, secret => Assert.False(Holds(file, secret)));
    }

    [AvaloniaTheory]
    [InlineData(1, "top left", "top right")]
    [InlineData(2, "top right", "top left")]
    [InlineData(3, "bottom right", "bottom left")]
    [InlineData(4, "bottom left", "bottom right")]
    [InlineData(5, "top left", "bottom left")]
    [InlineData(6, "top right", "bottom right")]
    [InlineData(7, "bottom right", "top right")]
    [InlineData(8, "bottom left", "top left")]
    public async Task APhotoTakenWithTheCameraTurnedStaysUpright(int orientation, string red, string blue)
    {
        var picture = await ImportAsync(SamplePictures.Jpeg(1200, 800, (ushort)orientation));
        using var shown = SKBitmap.Decode(picture);
        Assert.Equal(orientation >= 5, shown.Height > shown.Width);
        Assert.Equal(WidgetPicture.LargestSide, Math.Max(shown.Width, shown.Height));
        Assert.Equal(SKColors.Red, Near(red));
        Assert.Equal(SKColors.Blue, Near(blue));

        SKColor Near(string corner)
        {
            var color = shown.GetPixel(
                corner.EndsWith("left", StringComparison.Ordinal) ? shown.Width / 8 : shown.Width * 7 / 8,
                corner.StartsWith("top", StringComparison.Ordinal) ? shown.Height / 8 : shown.Height * 7 / 8);
            return color.Red > 230 && color.Blue < 30 ? SKColors.Red : color.Blue > 230 && color.Red < 30 ? SKColors.Blue : color;
        }
    }

    [AvaloniaFact]
    public async Task ADetailedPictureStaysSmallAndImportingItAgainChangesNothing()
    {
        using var noise = new SKBitmap(900, 900, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var random = new Random(3);
        for (var y = 0; y < noise.Height; y++)
        {
            for (var x = 0; x < noise.Width; x++)
            {
                noise.SetPixel(x, y, new SKColor((uint)random.Next(int.MinValue, int.MaxValue)));
            }
        }

        using var data = noise.Encode(SKEncodedImageFormat.Png, 100);
        var picture = await ImportAsync(data.ToArray());
        Assert.InRange(picture!.Length, 1, WidgetPiece.LargestPicture);
        Assert.Equal(picture, await ImportAsync(picture));
        Assert.NotNull(WidgetPicture.Read(picture));
    }

    [AvaloniaFact]
    public async Task APictureThatWouldFillTheMemoryIsRefused()
    {
        Assert.Null(await ImportAsync(SamplePictures.Bomb(60_000, 60_000)));
        Assert.Null(WidgetPicture.Read(SamplePictures.Bomb(2000, 2000)));
        Assert.Null(await ImportAsync(new byte[WidgetPicture.LargestFile + 1]));
    }

    private static Task<byte[]?> ImportAsync(byte[] file) => WidgetPicture.ImportAsync(new MemoryStream(file));

    private static bool Holds(byte[] file, string text) => file.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)) >= 0;

    private static IEnumerable<string> ChunksOf(byte[] png)
    {
        for (var at = 8; at < png.Length; at += 12 + System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at)))
        {
            yield return Encoding.ASCII.GetString(png, at + 4, 4);
        }
    }
}
