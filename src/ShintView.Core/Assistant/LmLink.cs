using System.Text.Json;
using System.Text.Json.Nodes;

namespace ShintView.Core.Assistant;

public static class LmLink
{
    private static readonly string[] Off = ["deviceDisabled", "notLoggedIn", "noAccess"];

    // LM Studio can hand a question to another PC through the same local address. Without a clear answer, that stays possible.
    public static bool IsOff(string status)
    {
        try
        {
            var read = JsonNode.Parse(status);
            return Off.Any(issue => read.Has("issues", issue)) || read.At("peers") is JsonArray { Count: 0 };
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
