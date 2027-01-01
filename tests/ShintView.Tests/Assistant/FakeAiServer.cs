using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ShintView.Tests.Assistant;

internal sealed class FakeAiServer : IAsyncDisposable
{

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _end = new();
    private readonly Task _work;

    public FakeAiServer(int port = 0)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        Address = new Uri($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}");
        Answers["/api/version"] = """{"version":"0.40.26"}""";
        Answers["/api/tags"] = """{"models":[{"name":"small:3b","size":2000000000}]}""";
        Answers["/api/ps"] = """{"models":[]}""";
        Answers["/api/show"] = Card("completion", "tools");
        _work = ListenAsync();
    }

    public Uri Address { get; }

    public Dictionary<string, string> Answers { get; } = [];

    public Queue<string> Chats { get; } = [];

    public HashSet<string> Silent { get; } = [];

    public HashSet<string> Cut { get; } = [];

    public Func<string, string>? Decide { get; set; }

    public Uri? Redirect { get; set; }

    public int Status { get; set; } = 200;

    public string ContentType { get; set; } = "application/json";

    public List<(string Path, string Body)> Asked { get; } = [];

    public static string Card(params string[] capabilities) =>
        $$"""{"details":{"format":"gguf"},"capabilities":[{{string.Join(',', capabilities.Select(one => $"\"{one}\""))}}]}""";

    public static string Call(string name, string arguments = "{}") =>
        $$$"""{"message":{"role":"assistant","content":"","tool_calls":[{"function":{"name":"{{{name}}}","arguments":{{{arguments}}}}}]}}""";

    public static string Say(string text) =>
        $$"""{"message":{"content":{{System.Text.Json.JsonSerializer.Serialize(text)}},"role":"assistant"} }""";

    public async ValueTask DisposeAsync()
    {
        await _end.CancelAsync();
        _listener.Stop();
        await _work;
        _listener.Dispose();
        _end.Dispose();
    }

    private async Task ListenAsync()
    {
        var talks = new List<Task>();
        try
        {
            while (true)
            {
                talks.Add(TalkAsync(await _listener.AcceptTcpClientAsync(_end.Token)));
            }
        }
        catch (Exception error) when (error is OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }

        await Task.WhenAll(talks);
    }

    private async Task TalkAsync(TcpClient client)
    {
        using var opened = client;
        try
        {
            await using var stream = client.GetStream();
            var (path, body) = await ReadAsync(stream);
            string? answer;
            lock (Asked)
            {
                Asked.Add((path, body));
                answer = path != "/api/chat" ? Answers.GetValueOrDefault(path)
                    : Chats.TryDequeue(out var chat) ? chat
                    : Decide?.Invoke((string)System.Text.Json.Nodes.JsonNode.Parse(body)!["messages"]!.AsArray()[^1]!["content"]!);
            }

            if (Silent.Contains(path))
            {
                await Task.Delay(Timeout.Infinite, _end.Token);
            }

            var bytes = Encoding.UTF8.GetBytes(answer ?? "{}");
            var header = Redirect is { } elsewhere
                ? $"HTTP/1.1 302 Found\r\nLocation: {elsewhere}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                : $"HTTP/1.1 {(answer is null ? 404 : Status)} OK\r\nContent-Type: {ContentType}\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header), _end.Token);
            if (Redirect is null)
            {
                await stream.WriteAsync(Cut.Contains(path) ? bytes.AsMemory(0, bytes.Length / 2) : bytes, _end.Token);
            }
        }
        catch (Exception error) when (error is IOException or OperationCanceledException)
        {
        }
    }

    private async Task<(string Path, string Body)> ReadAsync(NetworkStream stream)
    {
        var received = new List<byte>();
        var buffer = new byte[65536];
        var headerEnd = -1;
        var length = 0;
        while (headerEnd < 0 || received.Count < headerEnd + length)
        {
            var count = await stream.ReadAsync(buffer, _end.Token);
            if (count == 0)
            {
                throw new IOException("The question was cut.");
            }

            received.AddRange(buffer.AsSpan(0, count));
            if (headerEnd < 0 && Encoding.Latin1.GetString([.. received]) is var text && text.IndexOf("\r\n\r\n", StringComparison.Ordinal) is >= 0 and var end)
            {
                headerEnd = end + 4;
                length = text[..end].Split("\r\n").Where(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    .Select(line => int.Parse(line["Content-Length:".Length..], System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault();
            }
        }

        var bytes = received.ToArray();
        return (Encoding.ASCII.GetString(bytes, 0, headerEnd).Split(' ')[1], Encoding.UTF8.GetString(bytes, headerEnd, length));
    }
}
