using ShintView.Core.Languages;

namespace ShintView.Core.Programs;

public sealed record LocalText(string English, string French)
{
    public string In(string language) => language == Localizer.French ? French : English;
}

public sealed record ProgramCard(string? Publisher, string? Location)
{
    public LocalText? About { get; init; }

    public bool IsPublisherSure { get; init; } = true;

    public string? Description { get; init; }

    public Uri? Site { get; init; }

    public StartupCaution Caution { get; init; }
}
