using System.Text.Json;
using System.Text.Json.Serialization;

namespace ShintView.Core.Hardware;

/// <summary>Keeps the last analysis of the components, and only that one.</summary>
public sealed class AnalysisFile(string path)
{
    public const int CurrentFormat = 1;
    private const int LongestFile = 1 << 18;

    public ComponentsAnalysis? Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            return file.Length <= LongestFile
                && JsonSerializer.Deserialize(file, AnalysisJson.Default.SavedAnalysis) is { Format: CurrentFormat, Analysis: var analysis }
                && IsComplete(analysis)
                && HasPossibleTimes(analysis)
                    ? analysis
                    : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    public void Save(ComponentsAnalysis analysis)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = $"{path}.new";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new SavedAnalysis(CurrentFormat, analysis), AnalysisJson.Default.SavedAnalysis));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("The analysis was not saved: {0}", error.Message);
        }
    }

    public bool Erase()
    {
        try
        {
            File.Delete($"{path}.new");
            File.Delete(path);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("The analysis was not erased: {0}", error.Message);
            return false;
        }
    }

    private static bool IsComplete(ComponentsAnalysis analysis) => analysis.Parts.Count > 0 && analysis.Parts.All(part => part switch
    {
        null => false,
        MemoryPart { Sticks: { } sticks } => sticks.All(stick => stick is not null),
        GraphicsPart graphics => graphics.Cards.All(card => card is not null),
        DrivesPart drives => drives.Drives.All(drive => drive is not null),
        ScreensPart screens => screens.Screens.All(screen => screen is not null),
        DevicesPart devices => devices.Faulty.All(device => device is not null),
        _ => true,
    });

    private static bool HasPossibleTimes(ComponentsAnalysis analysis)
    {
        var margin = TimeSpan.FromDays(1);
        var longest = analysis.Time - DateTimeOffset.MinValue - margin;
        return longest >= TimeSpan.Zero
            && DateTimeOffset.MaxValue - analysis.Time >= margin
            && analysis.Parts.OfType<RestartPart>().All(restart => restart.Since >= TimeSpan.Zero && restart.Since <= longest);
    }
}

internal sealed record SavedAnalysis(int Format, ComponentsAnalysis Analysis);

[JsonSourceGenerationOptions(
    WriteIndented = true, IgnoreReadOnlyProperties = true, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SavedAnalysis))]
internal sealed partial class AnalysisJson : JsonSerializerContext;
