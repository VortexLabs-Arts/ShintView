namespace ShintView.Core.Hardware;

/// <summary>A phone or a headset can carry the name of its owner: such a name never leaves the reading.</summary>
public static class PrivateName
{
    private const int Shortest = 3;

    public static string? Without(string? name) => name is null || IsIn(name) ? null : name;

    public static bool IsIn(string text) => IsIn(text, Environment.UserName, Environment.MachineName);

    public static bool IsIn(string text, params ReadOnlySpan<string> names)
    {
        foreach (var name in names)
        {
            if (name.Length >= Shortest && text.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
