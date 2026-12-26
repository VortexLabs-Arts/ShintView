using System.Diagnostics;
using System.Net.NetworkInformation;
using ShintView.Windows.Measures;

namespace ShintView.Windows.Tests;

public sealed class NetworkTests(ITestOutputHelper output)
{
    private const string LargeFile = "https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.100/dotnet-sdk-10.0.100-win-x64.zip";

    [Fact]
    public async Task ADownloadIsMeasuredAtItsRealSpeed()
    {
        var stop = TestContext.Current.CancellationToken;
        using var meter = new SystemMeter();
        using var client = new HttpClient();
        using var file = await client.GetStreamAsync(LargeFile, stop);
        long received = 0;
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var download = Task.Run(
            async () =>
            {
                var buffer = new byte[1 << 16];
                while (!ending.IsCancellationRequested && await file.ReadAsync(buffer) is > 0 and var read)
                {
                    Interlocked.Add(ref received, read);
                    await Task.Delay(1);
                }
            },
            stop);

        await Task.Delay(1000, stop);
        meter.ReadSystem(DateTime.Now);
        var (windows, own, watch) = (Totals(), Interlocked.Read(ref received), Stopwatch.StartNew());
        await Task.Delay(5000, stop);
        var snapshot = meter.ReadSystem(DateTime.Now)!;
        var seconds = watch.Elapsed.TotalSeconds;
        var after = Totals();
        var fromWindows = (after.Received - windows.Received) / seconds;
        var sentByWindows = (after.Sent - windows.Sent) / seconds;
        var fromFile = (Interlocked.Read(ref received) - own) / seconds;
        await ending.CancelAsync();
        await download;

        output.WriteLine($"File: {fromFile / 1048576:0.00} MB/s. Windows: {fromWindows / 1048576:0.00} MB/s received, {sentByWindows / 1024:0} KB/s sent");
        output.WriteLine($"ShintView: {snapshot.ReceivedPerSecond / 1048576:0.00} MB/s received, {snapshot.SentPerSecond / 1024:0} KB/s sent");
        Assert.True(fromFile > 1 << 20, "the download is too slow to compare");
        Assert.InRange(snapshot.ReceivedPerSecond!.Value, fromFile * 0.9, fromFile * 1.2);
        Assert.InRange(snapshot.ReceivedPerSecond.Value, fromWindows * 0.9, fromWindows * 1.1);
        Assert.InRange(snapshot.SentPerSecond!.Value, sentByWindows * 0.8, sentByWindows * 1.2);
    }

    private static (long Received, long Sent) Totals()
    {
        var cards = NetworkInterface.GetAllNetworkInterfaces()
            .Where(card => card.OperationalStatus == OperationalStatus.Up && card.GetIPProperties().GatewayAddresses.Count > 0)
            .Select(card => card.GetIPStatistics()).ToArray();
        return (cards.Sum(card => card.BytesReceived), cards.Sum(card => card.BytesSent));
    }
}
