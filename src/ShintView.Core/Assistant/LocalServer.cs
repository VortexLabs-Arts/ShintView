using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ShintView.Core.Assistant;

internal sealed record LocalAnswer(HttpStatusCode Status, JsonNode? Body);

internal sealed class LocalServer : IDisposable
{
    private const int LongestAnswer = 8 << 20;
    private const int LongestLine = 1 << 16;
    private static readonly TimeSpan ConnectTime = TimeSpan.FromSeconds(2);

    private readonly HttpClient _http;

    public LocalServer(Uri address)
    {
        if (!LocalAddress.TryRead(address.OriginalString, out var local))
        {
            throw new ArgumentException("This address is not on this PC.", nameof(address));
        }

        Address = local;
        _http = new HttpClient(new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = ConnectTime,
            ConnectCallback = ConnectAsync,
        })
        {
            BaseAddress = local,
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = LongestAnswer,
        };
    }

    public Uri Address { get; }

    public void Dispose() => _http.Dispose();

    public async Task<LocalAnswer?> SendAsync(string path, JsonNode? body, TimeSpan patience, CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(patience);
        try
        {
            using var request = Request(path, body);
            using var response = await _http.SendAsync(request, limit.Token).ConfigureAwait(false);
            return new LocalAnswer(response.StatusCode, Parse(await response.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false)));
        }
        catch (Exception error) when (IsSilence(error, cancellation))
        {
            return null;
        }
    }

    public async Task<JsonNode?> ReadAsync(string path, JsonNode? body, TimeSpan patience, CancellationToken cancellation) =>
        await SendAsync(path, body, patience, cancellation).ConfigureAwait(false) is { Status: HttpStatusCode.OK, Body: { } answer } ? answer : null;

    public async IAsyncEnumerable<JsonNode?> FollowAsync(
        string path, JsonNode body, TimeSpan silence, [EnumeratorCancellation] CancellationToken cancellation)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(silence);
        using var request = Request(path, body);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false));
        var line = new StringBuilder();
        var letters = new char[4096];
        while (await reader.ReadAsync(letters, limit.Token).ConfigureAwait(false) is > 0 and var count)
        {
            limit.CancelAfter(silence);
            for (var index = 0; index < count; index++)
            {
                if (letters[index] != '\n')
                {
                    line.Append(letters[index]);
                    continue;
                }

                yield return Parse(line.ToString());
                line.Clear();
            }

            if (line.Length > LongestLine)
            {
                yield break;
            }
        }

        if (line.Length > 0)
        {
            yield return Parse(line.ToString());
        }
    }

    public static bool IsSilence(Exception error, CancellationToken cancellation) =>
        error is HttpRequestException or IOException || (error is OperationCanceledException && !cancellation.IsCancellationRequested);

    private static HttpRequestMessage Request(string path, JsonNode? body)
    {
        var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path);
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        }

        return request;
    }

    private static JsonNode? Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellation)
    {
        var place = new IPEndPoint(IPAddress.Parse(context.DnsEndPoint.Host), context.DnsEndPoint.Port);
        if (!IPAddress.IsLoopback(place.Address))
        {
            throw new IOException($"{place} is not on this PC.");
        }

        var socket = new Socket(place.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(place, cancellation).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
