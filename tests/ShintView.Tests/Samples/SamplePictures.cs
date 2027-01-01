using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using SkiaSharp;

namespace ShintView.Tests.Samples;

/// <summary>Invented pictures, drawn here. No place, name or camera in them is real.</summary>
public static class SamplePictures
{
    public const string Camera = "SampleCam 9000";
    public const string Place = "48.8584N 2.2945E, Sample Street";
    public const string Person = "Sample Person";

    public static byte[] Photo(int width, int height, SKEncodedImageFormat format)
    {
        using var picture = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(picture))
        {
            canvas.Clear(SKColors.White);
            Fill(0, 0, SKColors.Red);
            Fill(width / 2, 0, SKColors.Blue);

            void Fill(int x, int y, SKColor color)
            {
                using var paint = new SKPaint { Color = color };
                canvas.DrawRect(x, y, width / 2, height / 2, paint);
            }
        }

        using var data = picture.Encode(format, 95);
        return data.ToArray();
    }

    public static byte[] Jpeg(int width, int height, ushort orientation)
    {
        var photo = Photo(width, height, SKEncodedImageFormat.Jpeg);
        return
        [
            .. photo.AsSpan(0, 2),
            .. Segment(0xE1, [.. "Exif\0\0"u8, .. Exif(orientation)]),
            .. Segment(0xE1, [.. "http://ns.adobe.com/xap/1.0/\0"u8, .. Encoding.UTF8.GetBytes($"<x:xmpmeta><dc:creator>{Person}</dc:creator><place>{Place}</place></x:xmpmeta>")]),
            .. Segment(0xED, [.. "Photoshop 3.0\0"u8, .. Encoding.UTF8.GetBytes(Place)]),
            .. Segment(0xFE, Encoding.UTF8.GetBytes(Person)),
            .. photo.AsSpan(2),
            .. Encoding.UTF8.GetBytes($"after the end: {Place}"),
        ];

        static byte[] Segment(byte kind, byte[] content)
        {
            var length = new byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)(content.Length + 2));
            return [0xFF, kind, .. length, .. content];
        }
    }

    public static byte[] Png(int width, int height)
    {
        var photo = Photo(width, height, SKEncodedImageFormat.Png);
        const int AfterHeader = 33;
        return
        [
            .. photo.AsSpan(0, AfterHeader),
            .. Chunk("tEXt", Encoding.Latin1.GetBytes($"Author\0{Person}")),
            .. Chunk("iTXt", [.. "Location"u8, 0, 0, 0, 0, 0, .. Encoding.UTF8.GetBytes(Place)]),
            .. Chunk("eXIf", Exif(1)),
            .. photo.AsSpan(AfterHeader),
            .. Encoding.UTF8.GetBytes($"after the end: {Place}"),
        ];
    }

    public static byte[] Bomb(int width, int height)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        using var rows = new MemoryStream();
        using (var packed = new ZLibStream(rows, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            packed.Write(new byte[1 << 20]);
        }

        return [0x89, .. "PNG\r\n"u8, 0x1A, 0x0A, .. Chunk("IHDR", header), .. Chunk("IDAT", rows.ToArray()), .. Chunk("IEND", [])];
    }

    private static byte[] Chunk(string kind, byte[] content)
    {
        byte[] body = [.. Encoding.ASCII.GetBytes(kind), .. content];
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, content.Length);
        var check = uint.MaxValue;
        foreach (var value in body)
        {
            check ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                check = (check >> 1) ^ (0xEDB88320 & (uint)-(int)(check & 1));
            }
        }

        var sum = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(sum, ~check);
        return [.. length, .. body, .. sum];
    }

    private static byte[] Exif(ushort orientation)
    {
        var camera = Encoding.ASCII.GetBytes(Camera + "\0");
        var place = Encoding.ASCII.GetBytes(Place + "\0");
        const int Texts = 8 + 2 + (3 * 12) + 4;
        using var exif = new MemoryStream();
        using var writer = new BinaryWriter(exif);
        writer.Write("II*\0"u8);
        writer.Write(8);
        writer.Write((ushort)3);
        Entry(0x010E, 2, place.Length, Texts);
        Entry(0x0110, 2, camera.Length, Texts + place.Length);
        Entry(0x0112, 3, 1, orientation);
        writer.Write(0);
        writer.Write(place);
        writer.Write(camera);
        return exif.ToArray();

        void Entry(ushort tag, ushort kind, int count, int value)
        {
            writer.Write(tag);
            writer.Write(kind);
            writer.Write(count);
            writer.Write(value);
        }
    }
}
