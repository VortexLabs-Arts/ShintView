using ShintView.Core.Disk;

namespace ShintView.Tests.Samples;

public static class SampleMillion
{
    public const int Files = 1_000_000;

    private static readonly string[] Words = ["photo", "Été", "report", "cache", "Mariage", "driver", "video", "setup", "notes", "Ökologie"];

    public static DiskTree Tree { get; } = Build();

    // One folder holds a tenth of the files, like a huge cache.
    private static DiskTree Build()
    {
        var random = new Random(5);
        var disk = new DiskTreeBuilder(@"C:\");
        var users = disk.AddFolder(DiskTree.Root, "Users", SamplePc.Now);
        var huge = disk.AddFolder(users, "Huge", SamplePc.Now);
        var folder = huge;
        for (var index = 0; index < Files; index++)
        {
            if (index >= Files / 10 && index % 40 == 0)
            {
                folder = disk.AddFolder(users, $"Folder {index}", SamplePc.Now.AddMinutes(-index));
            }

            disk.AddFile(
                folder,
                $"{Words[random.Next(Words.Length)]} {random.Next(Files)}.dat",
                random.NextInt64(1, 5_000_000),
                SamplePc.Now.AddMinutes(-random.Next(2_000_000)),
                FileCategory.Other);
        }

        return disk.Build();
    }
}
