namespace ShintView.Core.Past;

public enum ChangeKind
{
    Application,
    WindowsUpdate,
    Driver,
    Startup,
}

public enum ChangeAction
{
    Added,
    Updated,
    AddedOrUpdated,
    Removed,
}

public sealed record PcChange(DateTime Time, ChangeKind Kind, ChangeAction Action, string Name)
{
    public string? OldVersion { get; init; }

    public string? NewVersion { get; init; }

    /// <summary>The look before this one, when it took place on another day: the change may date from any day in between.</summary>
    public DateTime? NotBefore { get; init; }

    /// <summary>Windows gave the day, not the hour.</summary>
    public bool IsDayOnly { get; init; }
}

public sealed record InstalledItem(string Name, string Version = "", DateOnly? Installed = null);

/// <summary>What is on the PC now. A list that could not be read entirely is missing, never empty.</summary>
public sealed record PcInventory(
    IReadOnlyList<InstalledItem>? Applications, IReadOnlyList<InstalledItem>? Drivers, IReadOnlyList<InstalledItem>? Startup);

public sealed record ChangeMemory(PcInventory Seen, DateTime SeenAt, IReadOnlyList<PcChange> Changes)
{
    public DateTime? ErasedAt { get; init; }
}
