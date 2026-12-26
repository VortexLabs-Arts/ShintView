using System.IO.Compression;
using ShintView.Core.Disk;
using ShintView.Core.Disk.Ntfs;
using ShintView.Core.Services;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed class NtfsTests
{
    private const int Cluster = 4096;

    private static readonly byte[] Image = Unpack();

    [Fact]
    public void EveryFileIsFoundWithThePlaceItReallyTakes()
    {
        var tree = Read(Image);
        Assert.Equal(3_002_368, SizeOf(tree, "Photos\\a.jpg") + SizeOf(tree, "Photos\\b.jpg") + SizeOf(tree, "Été 日本\\c.jpg"));
        Assert.Equal(3_002_368, SizeOf(tree, "Photos\\a.jpg"));
        Assert.Equal(16, SizeOf(tree, "Photos\\tiny.txt"));
        Assert.Equal(new DateTime(2020, 5, 6, 7, 8, 9, DateTimeKind.Utc), tree.Modified(tree.Find(@"E:\Photos\tiny.txt")!.Value));
        Assert.Equal(Cluster, SizeOf(tree, "Work\\sparse.bin"));
        Assert.Equal(600 * Cluster, SizeOf(tree, "Work\\pieces.bin"));
        Assert.Equal(253_952, SizeOf(tree, "Work\\packed\\words.txt"));
        Assert.Equal(1000, tree.Children(tree.Find(@"E:\Many")!.Value).Length);
        Assert.Null(tree.Find(@"E:\Many\file-1.txt"));
        Assert.Equal(FileCategory.System, tree.Category(tree.Find(@"E:\$MFT")!.Value));
        Assert.InRange(tree.Size(DiskTree.Root), 1, Image.Length);
    }

    [Fact]
    public void ADamagedDriveNeverCrashesNorHangs()
    {
        var random = new Random(3);
        for (var turn = 0; turn < 120; turn++)
        {
            var damaged = (byte[])Image.Clone();
            for (var hit = 0; hit < 4000; hit++)
            {
                damaged[random.Next(turn % 2 == 0 ? damaged.Length : 3 << 20)] = (byte)random.Next(256);
            }

            try
            {
                Read(damaged);
            }
            catch (IOException)
            {
            }
            catch (InvalidDataException)
            {
            }
        }
    }

    [Fact]
    public void AnInterruptedOrInventedStreamIsRefused()
    {
        var whole = Copy(Image);
        Assert.ThrowsAny<IOException>(() => Receive(whole[..(whole.Length / 2)]));
        Assert.ThrowsAny<IOException>(() => Receive([]));
        Assert.Throws<InvalidDataException>(() => Receive([9]));
        Assert.Throws<InvalidDataException>(() => Receive([2, 255, 255, 255, 127, 0, .. new byte[8], .. new byte[8], .. new byte[8], 1, 0, 65, 0]));
        Assert.Throws<InvalidDataException>(() => Copy(new byte[1 << 20]));
    }

    private static long SizeOf(DiskTree tree, string name) => tree.Size(tree.Find(@"E:\" + name)!.Value);

    private static DiskTree Read(byte[] image) => Receive(Copy(image));

    private static DiskTree Receive(byte[] stream) =>
        ScanStreamReader.Read(new MemoryStream(stream), @"E:\", new Progress<ScanProgress>(), TestContext.Current.CancellationToken);

    private static byte[] Copy(byte[] image)
    {
        var stream = new MemoryStream();
        MasterFileTable.Copy(new MemoryStream(image, writable: false), new ScanStreamWriter(stream), TestContext.Current.CancellationToken);
        return stream.ToArray();
    }

    private static byte[] Unpack()
    {
        using var packed = new GZipStream(
            File.OpenRead(Path.Combine(Repository.Root, "tests", "ShintView.Tests", "Samples", "ntfs.img.gz")), CompressionMode.Decompress);
        var image = new MemoryStream();
        packed.CopyTo(image);
        return image.ToArray();
    }
}
