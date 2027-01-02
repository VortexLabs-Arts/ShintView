using ShintView.Core.Alerts;
using ShintView.Core.Languages;
using ShintView.Core.Settings;
using ShintView.Core.Widgets;

namespace ShintView.Tests.Rules;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ShintView").FullName;

    private string FilePath => Path.Combine(_folder, "reglages", "settings.json");

    [Fact]
    public void AFirstLaunchIsNotARepair()
    {
        var loaded = new SettingsFile(FilePath).Load();
        Assert.False(loaded.WasRepaired);
        Assert.False(loaded.Settings.HasFinishedWelcome);
        Assert.Equal(Localizer.English, loaded.Settings.Language);
        Assert.False(loaded.Settings.StartsWithWindows);
        Assert.False(loaded.Settings.LooksForUpdates);
        Assert.False(loaded.Settings.WidgetPlace.StaysOnTop);
    }

    [Fact]
    public void EverySettingComesBack()
    {
        var custom = WidgetStyle.Default with { Model = WidgetModel.Numbers, Background = "#12abEF", Pattern = WidgetPattern.Dots };
        var settings = new AppSettings
        {
            Language = Localizer.French,
            HasFinishedWelcome = true,
            Appearance = Appearance.Dark,
            StartsWithWindows = true,
            ShowsWidget = false,
            WidgetHiddenUntil = new DateTimeOffset(2026, 3, 15, 9, 0, 0, TimeSpan.FromHours(1)),
            LooksForUpdates = true,
            Widget = custom,
            WidgetPlace = new WidgetPlace { Corner = WidgetCorner.Free, X = -1200, Y = 40, StaysOnTop = true, PassesClicks = true, AlignsToCorners = false },
            SavedStyles = [new SavedStyle("Été", custom)],
            WatchSound = AlertSound.None,
            HighSound = AlertSound.Glass,
            CriticalSound = AlertSound.Drop,
            Volume = 12,
            PowerSupply = new PowerSupplyNote("Corsair", 750),
            DiskMapShare = 0.35,
            EnlargedDiskPane = DiskPane.Folders,
            Quiet = Quiet.UntilTomorrow,
            QuietUntil = new DateTimeOffset(2026, 3, 15, 8, 0, 0, TimeSpan.FromHours(1)),
        };
        var file = new SettingsFile(FilePath);
        Assert.True(file.Save(settings));
        var loaded = file.Load();
        Assert.False(loaded.WasRepaired);
        Assert.True(loaded.Settings.Widget.LooksLike(custom));
        Assert.Equal("Été", Assert.Single(loaded.Settings.SavedStyles).Name);
        Assert.Equal(settings.Thresholds, loaded.Settings.Thresholds);
        Assert.Equal(
            settings with { Widget = WidgetStyle.Default, SavedStyles = [], Thresholds = [] },
            loaded.Settings with { Widget = WidgetStyle.Default, SavedStyles = [], Thresholds = [] });
        Assert.Equal(["settings.json"], Directory.EnumerateFiles(Path.GetDirectoryName(FilePath)!).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[1, 2]")]
    [InlineData("\0\0\0\0\0\0\0\0")]
    [InlineData("{\"language\": \"fr\", \"volume\": ")]
    public void AnUnreadableFileGivesTheOriginalSettings(string text)
    {
        var loaded = Read(text);
        Assert.True(loaded.WasRepaired);
        Assert.Equal(new AppSettings().Volume, loaded.Settings.Volume);
    }

    [Theory]
    [InlineData("\"volume\": 4000")]
    [InlineData("\"volume\": \"fort\"")]
    [InlineData("\"language\": \"klingon\"")]
    [InlineData("\"appearance\": \"Rose\"")]
    [InlineData("\"appearance\": 12")]
    [InlineData("\"quiet\": {}")]
    [InlineData("\"widget\": { \"scale\": 900 }")]
    [InlineData("\"widget\": { \"background\": \"rouge\" }")]
    [InlineData("\"widget\": { \"values\": [] }")]
    [InlineData("\"widget\": { \"values\": null }")]
    [InlineData("\"widget\": { \"font\": null }")]
    [InlineData("\"widgetPlace\": { \"x\": 2000000000 }")]
    [InlineData("\"savedStyles\": [ null ]")]
    [InlineData("\"savedStyles\": [ { \"name\": \"\" } ]")]
    [InlineData("\"thresholds\": []")]
    [InlineData("\"thresholds\": [ null, null, null ]")]
    public void OneAbsurdValueDoesNotLoseTheOthers(string absurd)
    {
        var loaded = Read($$"""{ "startsWithWindows": true, {{absurd}}, "hasFinishedWelcome": true }""");
        Assert.True(loaded.WasRepaired);
        Assert.True(loaded.Settings.StartsWithWindows);
        Assert.True(loaded.Settings.HasFinishedWelcome);
        Assert.Equal(60, loaded.Settings.Volume);
        Assert.Equal(Localizer.English, loaded.Settings.Language);
        Assert.True(loaded.Settings.Widget.LooksLike(WidgetStyle.Default));
        Assert.Empty(loaded.Settings.SavedStyles);
        Assert.Equal(MeasureThresholds.Defaults, loaded.Settings.Thresholds);
    }

    [Fact]
    public void AnOlderFileWithoutTheNewestSettingsIsNotDamaged()
    {
        var loaded = Read("""{ "hasFinishedWelcome": true, "widget": { "model": "Mini" } }""");
        Assert.False(loaded.WasRepaired);
        Assert.Equal(WidgetModel.Mini, loaded.Settings.Widget.Model);
        Assert.Equal(1, loaded.Settings.Widget.Scale);
    }

    [Fact]
    public void AFolderThatCannotBeWrittenIsNotACrash()
    {
        File.WriteAllText(Path.Combine(_folder, "reglages"), "");
        Assert.False(new SettingsFile(FilePath).Save(new AppSettings()));
    }

    [Theory]
    [InlineData(WidgetCorner.TopLeft, 116, 66)]
    [InlineData(WidgetCorner.TopRight, 1684, 66)]
    [InlineData(WidgetCorner.BottomLeft, 116, 834)]
    [InlineData(WidgetCorner.BottomRight, 1684, 834)]
    public void TheWidgetGoesToItsCorner(WidgetCorner corner, int x, int y)
    {
        var main = new ScreenArea(100, 50, 1784, 900);
        Assert.Equal((x, y), WidgetPlacement.Locate(new WidgetPlace { Corner = corner }, 184, 100, 16, main, [main]));
    }

    [Fact]
    public void AWidgetLeftOnAnUnpluggedScreenComesBack()
    {
        var main = new ScreenArea(0, 0, 1920, 1040);
        var second = new ScreenArea(1920, 0, 2560, 1400);
        var place = new WidgetPlace { Corner = WidgetCorner.Free, X = 4000, Y = 1300 };
        Assert.Equal((4000, 1300), WidgetPlacement.Locate(place, 200, 100, 16, main, [main, second]));
        Assert.Equal((1720, 940), WidgetPlacement.Locate(place, 200, 100, 16, main, [main]));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private LoadedSettings Read(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, text);
        return new SettingsFile(FilePath).Load();
    }
}
