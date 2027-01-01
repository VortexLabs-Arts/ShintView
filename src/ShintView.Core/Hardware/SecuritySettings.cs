namespace ShintView.Core.Hardware;

public enum SecurityChip
{
    Missing,
    Old,
    Current,
}

/// <summary>Gives a meaning to the numbers of Windows. A number that is not expected means nothing: it is never good news.</summary>
public static class SecuritySettings
{
    private const int MemoryIntegrityService = 2;

    public static bool? IsOn(int? value) => value switch
    {
        0 => false,
        1 => true,
        _ => null,
    };

    /// <summary>Without rights, Windows answers 0. Other numbers are steps in between, such as "being encrypted".</summary>
    public static bool? IsEncrypted(int? protection) => protection switch
    {
        1 => true,
        2 => false,
        _ => null,
    };

    /// <summary>With 0, an administrator is never asked, even when the control is on.</summary>
    public static bool? AsksBeforeChanges(int? isOn, int? wayOfAsking) => (isOn, wayOfAsking) switch
    {
        (0, _) or (1, 0) => false,
        (1, >= 1 and <= 5) => true,
        _ => null,
    };

    /// <summary>The rule of a company wins over the setting of the PC.</summary>
    public static bool? AcceptsRemoteDesktop(int? refusedByRule, int? refusedBySetting) => !IsOn(refusedByRule ?? refusedBySetting);

    public static bool? ProtectsMemory(IReadOnlyCollection<int>? runningServices) => runningServices?.Contains(MemoryIntegrityService);

    public static SecurityChip? ChipOf(uint version) => version switch
    {
        1 => SecurityChip.Old,
        2 => SecurityChip.Current,
        _ => null,
    };
}
