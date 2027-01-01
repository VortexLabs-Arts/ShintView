namespace ShintView.Core.Programs;

public enum StartupCaution
{
    None,
    Security,
    Vpn,
    Sound,
    Device,
    Sync,
}

public sealed record StartupEntry(string Id, string Name, string? Publisher, bool IsEnabled)
{
    public string Name { get; init; } = PlainName.Of(Name);

    public string? ProgramId { get; init; }

    public bool IsManagedByWindows { get; init; }

    public bool IsAddedByShintView { get; init; }

    public StartupCaution Caution { get; init; }
}
