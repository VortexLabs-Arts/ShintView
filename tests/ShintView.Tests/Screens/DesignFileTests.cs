using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using ShintView.App.ViewModels;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;
using SkiaSharp;

namespace ShintView.Tests.Screens;

public sealed class DesignFileTests(ITestOutputHelper output)
{
    public static TheoryData<string> Traps => [.. TrapFiles.Keys];

    private static Dictionary<string, Func<byte[], byte[]>> TrapFiles { get; } = new()
    {
        ["empty"] = _ => [],
        ["cut in the middle"] = file => file[..(file.Length / 2)],
        ["one letter missing"] = file => file[..^1],
        ["noise"] = _ => Noise(4096),
        ["a renamed program"] = _ => [0x4D, 0x5A, .. Noise(2048)],
        ["a renamed photo"] = _ => SamplePictures.Photo(40, 30, SKEncodedImageFormat.Jpeg),
        ["not a widget"] = _ => "{}"u8.ToArray(),
        ["too large"] = _ => new byte[DesignFile.LargestFile + 1],
        ["endless brackets"] = _ => Encoding.UTF8.GetBytes(new string('[', 200_000)),
        ["a million pieces"] = Text("\"pieces\": [", $"\"pieces\": [{string.Concat(Enumerable.Repeat("{},", 1_000_000))}"),
        ["a future version"] = Change(root => root["version"] = 2),
        ["a script"] = Change(root => root["widget"]!["script"] = "calc.exe"),
        ["the same setting twice"] = Text("\"version\": 1,", "\"version\": 1, \"version\": 1,"),
        ["a link as font"] = Change(root => root["widget"]!["font"] = "https://example.com/font.ttf#Font"),
        ["a path as font"] = Piece(piece => piece["font"] = @"C:\Users\someone\font.ttf#Font"),
        ["a link as color"] = Change(root => root["widget"]!["background"] = "https://example.com"),
        ["a line break in a color"] = Piece(piece => piece["letters"] = "#AABBCC\n"),
        ["a line break in the background"] = Change(root => root["widget"]!["background"] = "#AABBCC\n"),
        ["a line break in the color of a level"] = Change(root => root["widget"]!["design"]!["states"]!["high"] = "#AABBCC\n"),
        ["nothing"] = _ => "null"u8.ToArray(),
        ["a ready-made widget"] = Change(root => root["widget"]!["model"] = "mini"),
        ["a piece number at the limit"] = Piece(piece => piece["id"] = int.MaxValue),
        ["an invisible text"] = Piece(piece => piece["text"] = "\u200D\u200D"),
        ["a picture larger than ShintView makes"] = Picture(_ => SamplePictures.Photo(800, 600, SKEncodedImageFormat.Jpeg)),
        ["a link as picture"] = Picture(_ => null, "https://example.com/a.png"),
        ["a picture that is not one"] = Picture(_ => Noise(500)),
        ["a cut picture"] = Picture(picture => picture[..(picture.Length / 2)]),
        ["a huge picture in a small file"] = Picture(_ => SamplePictures.Bomb(60_000, 60_000)),
        ["a gif picture"] = Picture(_ => [.. "GIF89a"u8, 1, 0, 1, 0, 0, 0, 0, 0x3B]),
        ["an unknown value"] = Piece(piece => piece["value"] = "password"),
        ["a number in place of a name"] = Piece(piece => piece["value"] = 0),
        ["a piece outside"] = Piece(piece => piece["column"] = 100_000),
        ["two pieces in one place"] = Change(root =>
        {
            var copy = root["widget"]!["design"]!["pieces"]![0]!.DeepClone();
            copy["id"] = 999;
            root["widget"]!["design"]!["pieces"]!.AsArray().Add(copy);
        }),
        ["an endless text"] = Piece(piece => piece["text"] = new string('m', 5000)),
        ["a text written backwards"] = Piece(piece => piece["text"] = "\u202Eabc"),
        ["half a letter"] = Text("\"text\": \"\"", "\"text\": \"\\uD800\""),
        ["an impossible size"] = Change(root => root["widget"]!["rounding"] = 1e308),
        ["levels in disorder"] = Change(root =>
            root["widget"]!["design"]!["states"]!["limits"] = new JsonObject { ["watch"] = 90, ["high"] = 50, ["critical"] = 10 }),
    };

    [AvaloniaTheory]
    [MemberData(nameof(Traps))]
    public async Task ADamagedOrTrappedFileIsRefusedAndChangesNothing(string trap)
    {
        using var scene = new Scene();
        var workshop = await StartWithPictureAsync(scene);
        var before = workshop.Style;
        var good = DesignFile.Write(before);
        Assert.NotNull(DesignFile.Read(good));
        var bad = TrapFiles[trap](good);
        Assert.NotEqual(good, bad);
        output.WriteLine($"{bad.Length:N0} bytes");

        var import = workshop.ImportAsync(() => Task.FromResult<Stream>(new MemoryStream(bad)));
        while (!import.IsCompleted && scene.Shell.Dialog is null)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        Assert.True(import.IsCompleted, "the file is accepted");
        Assert.Same(before, workshop.Style);
        Assert.Same(before, scene.Shell.Preferences.WorkInProgress);
        Assert.Null(scene.Shell.Dialog);
        Assert.Equal("This file is damaged, or it is not a ShintView widget.", workshop.Message);
    }

    [Fact]
    public void AtLeastTwentyTrapsAreTried() => Assert.InRange(TrapFiles.Count, 20, 100);

    [AvaloniaFact]
    public async Task AnExportedWidgetIsImportedIdenticalWithItsPicture()
    {
        using var scene = new Scene();
        var workshop = await StartWithPictureAsync(scene);
        using var file = new MemoryStream();
        await workshop.ExportAsync(() => Task.FromResult<Stream>(new Kept(file)));
        var style = workshop.Style;
        scene.Shell.Preferences.WorkInProgress = null;
        workshop.LeaveCommand.Execute(null);

        var other = scene.OpenWorkshop();
        await other.ImportAsync(() => Task.FromResult<Stream>(new MemoryStream(file.ToArray())));

        Assert.True(other.IsEditing);
        Assert.Empty(other.Message);
        Assert.True(style.LooksLike(other.Style));
        Assert.Equal(file.ToArray(), DesignFile.Write(other.Style));
        Assert.NotNull(other.Design.Pieces.Single(piece => piece.Look == PieceLook.Picture).Picture);
    }

    [AvaloniaFact]
    public async Task AFileThatCannotBeOpenedOrWrittenIsSaid()
    {
        using var scene = new Scene();
        var workshop = await StartWithPictureAsync(scene);
        await workshop.ImportAsync(() => throw new IOException());
        Assert.NotEmpty(workshop.Message);
        await workshop.UsePictureAsync(() => throw new UnauthorizedAccessException());
        Assert.Equal("This picture cannot be used. Choose a PNG or JPEG.", workshop.Message);
        await workshop.ExportAsync(() => throw new IOException());
        Assert.Equal("The file could not be saved. Try another folder.", workshop.Message);
    }

    private static async Task<WorkshopViewModel> StartWithPictureAsync(Scene scene)
    {
        var workshop = scene.OpenWorkshop();
        workshop.ChooseCommand.Execute(workshop.Templates[0]);
        Assert.True(workshop.Add(Catalogue.Create(PieceValue.Decoration, PieceLook.Picture)));
        await workshop.UsePictureAsync(() => Task.FromResult<Stream>(new MemoryStream(SamplePictures.Photo(300, 200, SKEncodedImageFormat.Png))));
        Assert.Empty(workshop.Message);
        Assert.NotNull(workshop.Selected!.Picture);
        return workshop;
    }

    private static byte[] Noise(int length)
    {
        var bytes = new byte[length];
        new Random(7).NextBytes(bytes);
        return bytes;
    }

    private static Func<byte[], byte[]> Text(string from, string to) => file =>
    {
        var text = Encoding.UTF8.GetString(file);
        var start = text.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{from} is not in the file");
        return Encoding.UTF8.GetBytes(string.Concat(text.AsSpan(0, start), to, text.AsSpan(start + from.Length)));
    };

    private static Func<byte[], byte[]> Change(Action<JsonNode> change) => file =>
    {
        var root = JsonNode.Parse(file)!;
        change(root);
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    };

    private static Func<byte[], byte[]> Piece(Action<JsonNode> change) =>
        Change(root => change(root["widget"]!["design"]!["pieces"]![0]!));

    private static Func<byte[], byte[]> Picture(Func<byte[], byte[]?> change, string? text = null) => Change(root =>
    {
        var piece = root["widget"]!["design"]!["pieces"]!.AsArray().Single(one => one!["look"]!.GetValue<string>() == "picture")!;
        piece["picture"] = text ?? Convert.ToBase64String(change(Convert.FromBase64String(piece["picture"]!.GetValue<string>()))!);
    });

    private sealed class Kept(MemoryStream file) : MemoryStream
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                file.Write(ToArray());
            }

            base.Dispose(disposing);
        }
    }
}
