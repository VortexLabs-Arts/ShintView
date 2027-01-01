using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using ShintView.Core.Alerts;

namespace ShintView.Core.Past;

/// <summary>A list kept on this PC only, in a file that anything unexpected empties instead of breaking ShintView.</summary>
public sealed class PastFile<T>(string path, JsonTypeInfo<T> type)
    where T : class
{
    private const int LongestFile = 4 << 20;

    public T? Load()
    {
        try
        {
            using var file = File.OpenRead(path);
            return file.Length <= LongestFile ? JsonSerializer.Deserialize(file, type) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    public bool Save(T content)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = $"{path}.new";
            File.WriteAllText(temporary, JsonSerializer.Serialize(content, type));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("The past of the PC was not saved: {0}", error.Message);
            return false;
        }
    }
}

[JsonSourceGenerationOptions(
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ChangeMemory))]
[JsonSerializable(typeof(IReadOnlyList<Slowdown>))]
public sealed partial class PastJson : JsonSerializerContext;
