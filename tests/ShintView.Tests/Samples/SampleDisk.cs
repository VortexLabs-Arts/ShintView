using ShintView.Core.Disk;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public static class SampleDisk
{
    private const long Megabyte = 1L << 20;
    private const long Gigabyte = 1L << 30;

    public static DiskDrive Main { get; } = new(@"C:\", "Windows", 395 * Gigabyte, 476 * Gigabyte);

    public static DiskTree Tree { get; } = Build();

    public static int Find(DiskTree tree, params string[] names)
    {
        var node = DiskTree.Root;
        foreach (var name in names)
        {
            node = tree.Children(node).ToArray().Single(child => tree.Name(child) == name);
        }

        return node;
    }

    public static DiskTree Build()
    {
        var random = new Random(11);
        var disk = new DiskTreeBuilder(Main.Root);

        int Folder(int parent, string name, int daysAgo = 12) => disk.AddFolder(parent, name, SamplePc.Now.AddDays(-daysAgo));

        void File(int parent, string name, double gigabytes, FileCategory category, int daysAgo) =>
            disk.AddFile(parent, name, (long)(gigabytes * Gigabyte), SamplePc.Now.AddDays(-daysAgo), category);

        void Many(int parent, string name, string extension, int count, double totalGigabytes, FileCategory category)
        {
            var weights = Enumerable.Range(0, count).Select(_ => 0.2 + Math.Pow(random.NextDouble(), 3)).ToArray();
            var sum = weights.Sum();
            for (var index = 0; index < count; index++)
            {
                File(parent, $"{name}{index + 1:000}{extension}", totalGigabytes * weights[index] / sum, category, random.Next(3, 900));
            }
        }

        var games = Folder(Folder(DiskTree.Root, "Program Files (x86)"), "Steam");
        var common = Folder(Folder(games, "steamapps"), "common");
        Many(Folder(common, "Baldurs Gate 3"), "Textures_", ".pak", 26, 84, FileCategory.Games);
        Many(Folder(common, "Hogwarts Legacy"), "pakchunk", ".pak", 18, 58, FileCategory.Games);
        Many(Folder(common, "Stardew Valley"), "Content_", ".xnb", 30, 0.6, FileCategory.Games);

        var home = Folder(Folder(DiskTree.Root, "Users"), "Camille");
        var videos = Folder(home, "Videos");
        File(videos, "Vacances Bretagne 2024.mp4", 18.4, FileCategory.Videos, 560);
        File(videos, "Mariage Léa et Tom.mov", 14.2, FileCategory.Videos, 700);
        Many(Folder(videos, "Captures"), "Clip ", ".mp4", 24, 21, FileCategory.Videos);
        var pictures = Folder(home, "Pictures");
        Many(Folder(pictures, "Camera"), "IMG_", ".jpg", 160, 19, FileCategory.Images);
        Many(Folder(pictures, "Screenshots"), "Screenshot ", ".png", 40, 2.2, FileCategory.Images);
        var downloads = Folder(home, "Downloads");
        File(downloads, "ubuntu-24.04-desktop-amd64.iso", 5.8, FileCategory.Archives, 610);
        File(downloads, "Sauvegarde telephone.zip", 9.6, FileCategory.Archives, 420);
        Many(downloads, "setup_", ".exe", 14, 4.1, FileCategory.Applications);
        File(downloads, "Mariage Léa et Tom (1).mov", 14.2, FileCategory.Videos, 420);
        File(downloads, "IMG_001 (1).jpg", 0.1, FileCategory.Images, 90);
        var documents = Folder(home, "Documents");
        Many(documents, "Rapport ", ".pdf", 45, 3.6, FileCategory.Documents);
        var local = Folder(Folder(home, "AppData"), "Local");
        Many(local, "cache_", ".dat", 60, 24, FileCategory.Other);
        var discord = Folder(local, "Discord");
        File(discord, "Discord.exe", 0.2, FileCategory.Applications, 31);
        File(Folder(discord, "app-1.0.9184", 31), "Discord.dll", 0.2, FileCategory.Applications, 31);

        var windows = Folder(DiskTree.Root, "Windows");
        Many(Folder(windows, "WinSxS"), "component_", ".dll", 70, 11, FileCategory.System);
        Many(Folder(windows, "System32"), "driver_", ".dll", 70, 9.4, FileCategory.System);
        Many(Folder(windows, "SoftwareDistribution"), "update_", ".cab", 12, 4.7, FileCategory.System);

        var programs = Folder(DiskTree.Root, "Program Files");
        Many(Folder(programs, "Adobe"), "library_", ".dll", 28, 12, FileCategory.Applications);
        Many(Folder(programs, "Microsoft Office"), "office_", ".dll", 28, 5.2, FileCategory.Applications);
        Many(Folder(programs, "Blender"), "blender_", ".dll", 16, 1.3, FileCategory.Applications);

        File(DiskTree.Root, "hiberfil.sys", 12.7, FileCategory.System, 0);
        File(DiskTree.Root, "pagefile.sys", 9.5, FileCategory.System, 0);
        disk.AddFile(DiskTree.Root, "swapfile.sys", 256 * Megabyte, SamplePc.Now, FileCategory.System);
        return disk.Build();
    }
}
