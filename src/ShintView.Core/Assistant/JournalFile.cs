using System.Text.Json;

namespace ShintView.Core.Assistant;

public sealed class JournalFile(string path)
{
    public const int MostActions = 200;
    private const int LongestFile = 1 << 20;

    public IReadOnlyList<AcceptedAction> Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            var actions = file.Length > LongestFile ? null : JsonSerializer.Deserialize<AcceptedAction?[]>(file);
            return [.. (actions ?? []).OfType<AcceptedAction>().Where(action => action.Name is not null && Enum.IsDefined(action.Kind)).TakeLast(MostActions)];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    public void Save(IReadOnlyCollection<AcceptedAction> actions)
    {
        try
        {
            if (actions.Count == 0)
            {
                File.Delete(path);
                return;
            }

            var temporary = $"{path}.new";
            File.WriteAllText(temporary, JsonSerializer.Serialize(actions.TakeLast(MostActions)));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("The list of accepted actions was not saved: {0}", error.Message);
        }
    }
}
