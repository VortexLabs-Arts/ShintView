namespace ShintView.Core.Hardware;

public static class Brands
{
    private static readonly (string Word, string Maker)[] Chips =
    [
        ("Intel", "Intel"), ("AMD", "AMD"), ("NVIDIA", "NVIDIA"), ("Qualcomm", "Qualcomm"),
        ("GeForce", "NVIDIA"), ("Quadro", "NVIDIA"), ("Radeon", "AMD"), ("Ryzen", "AMD"), ("Snapdragon", "Qualcomm"), ("Adreno", "Qualcomm"),
    ];

    public static string? ChipMakerOf(string? name) =>
        Chips.FirstOrDefault(chip => WordsOf(name).Contains(chip.Word, StringComparer.OrdinalIgnoreCase)).Maker;

    public static string? WithoutMaker(string? name, string? maker) => maker is null
        ? name
        : string.Join(' ', WordsOf(name).Where(word => !word.Equals(maker, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The brand of a graphics card, from the number that the PCI organization gave to its maker. Numbers shared by several brands are left out.</summary>
    public static string? CardMakerOf(uint number) => number switch
    {
        0x1043 => "ASUS",
        0x1458 => "Gigabyte",
        0x1462 => "MSI",
        0x148C => "PowerColor",
        0x1569 => "Palit",
        0x1682 or 0x1EAE => "XFX",
        0x1849 => "ASRock",
        0x196E => "PNY",
        0x19DA => "ZOTAC",
        0x1DA2 => "Sapphire",
        0x3842 => "EVGA",
        0x7377 => "Colorful",
        _ => null,
    };

    private static string[] WordsOf(string? name) => name?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
}
