using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Disk;
using ShintView.Core.Measures;
using ShintView.Core.Services;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;

namespace ShintView.Tests;

public sealed class CaptureTests
{
    private static readonly string? Folder = Environment.GetEnvironmentVariable("SHINTVIEW_CAPTURES") is { Length: > 0 } folder
        ? Path.GetFullPath(folder, Repository.Root)
        : null;

    public static TheoryData<string, string> Looks => new()
    {
        { "sombre", "en" },
        { "sombre", "fr" },
        { "clair", "en" },
        { "clair", "fr" },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Welcome(string theme, string language)
    {
        using var scene = Open(theme, language, isFirstLaunch: true);
        Save(scene, "01-premier-lancement-1-langue", theme, language);
        scene.Shell.Welcome!.NextCommand.Execute(null);
        Save(scene, "01-premier-lancement-2-widget", theme, language);
        scene.Shell.Welcome.NextCommand.Execute(null);
        Save(scene, "01-premier-lancement-3-versions", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Home(string theme, string language)
    {
        for (var index = 0; index < SamplePc.States.Count; index++)
        {
            var state = SamplePc.States[index];
            using var scene = new Scene(ThemeOf(theme), language, state: state);
            Save(scene, $"02-accueil-{index + 1}-{state.Name}", theme, language);
            if (state == SamplePc.Critical)
            {
                scene.Shell.Home.ToggleDetailsCommand.Execute(null);
                Save(scene, "02-accueil-5-details", theme, language);
            }
        }

        using var waiting = new Scene(ThemeOf(theme), language, isMeasured: false);
        Save(waiting, "02-accueil-6-chargement", theme, language);
        waiting.Shell.Home.State = PageState.Failed;
        Save(waiting, "02-accueil-7-erreur", theme, language);
        waiting.GoTo(waiting.Shell.Programs);
        Save(waiting, "03-programmes-4-chargement", theme, language);
        waiting.Shell.Programs.State = PageState.Failed;
        Save(waiting, "03-programmes-5-erreur", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Programs(string theme, string language)
    {
        using var scene = Open(theme, language);
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.ToggleCommand.Execute(scene.Shell.Programs.Rows[0]);
        Save(scene, "03-programmes-1-liste", theme, language);

        scene.Programs.ClosesNicely = false;
        scene.Shell.Programs.CloseCommand.Execute(scene.Shell.Programs.Rows.First(row => row.Id == "steam"));
        Save(scene, "03-programmes-2-forcer", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        Scene.Settle();

        scene.Shell.Programs.Search = "photoshop";
        Save(scene, "03-programmes-3-rien-trouve", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Disk(string theme, string language)
    {
        using var scene = Open(theme, language);
        var disk = scene.Shell.Disk;
        scene.GoTo(disk);
        Save(scene, "04-disque-1-depart", theme, language);

        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Disk.Progress = new ScanProgress(418_260, 64);
        disk.AnalyzeCommand.Execute(null);
        Save(scene, "04-disque-2-analyse", theme, language);
        scene.Disk.PendingScan.SetResult(SampleDisk.Tree);
        Scene.Settle();

        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos");
        disk.ToggleCommand.Execute(disk.Rows.Single(row => row.Node == disk.Selected));
        Save(scene, "04-disque-3-carte", theme, language);

        disk.RecycleCommand.Execute(null);
        Save(scene, "04-disque-4-corbeille", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);

        disk.ReadProtectedCommand.Execute(null);
        Save(scene, "04-disque-8-tout-lire", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);

        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Windows");
        Save(scene, "04-disque-5-dossier-protege", theme, language);

        disk.FilterIndex = (int)DiskFilter.LargeAndOld;
        Save(scene, "04-disque-6-gros-et-anciens", theme, language);

        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Disk.PendingScan.SetException(new IOException());
        disk.AnalyzeCommand.Execute(null);
        Save(scene, "04-disque-7-erreur", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void WidgetEditor(string theme, string language)
    {
        using var scene = Open(theme, language);
        var editor = scene.Shell.Widget;
        scene.GoTo(editor);
        editor.ExampleIndex = 1;
        Save(scene, "05-widget-1-personnalisation", theme, language);

        editor.ModelIndex = (int)WidgetModel.Complete;
        editor.Background = WidgetEditorViewModel.Backgrounds[3];
        editor.TextColor = WidgetEditorViewModel.TextColors[3];
        Save(scene, "05-widget-2-illisible", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Settings(string theme, string language)
    {
        using var scene = Open(theme, language);
        var settings = scene.Shell.Settings;
        scene.GoTo(settings);
        Save(scene, "06-reglages-1-general", theme, language);
        settings.SectionIndex = 1;
        Save(scene, "06-reglages-2-alertes", theme, language);
        settings.SectionIndex = 2;
        settings.WasRepaired = true;
        Save(scene, "06-reglages-3-a-propos", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Widgets(string theme, string language)
    {
        using var scene = Open(theme, language);
        var rows = new StackPanel { Margin = new Thickness(32), Spacing = 32 };
        foreach (var state in (SampleState[])[SamplePc.Calm, SamplePc.High, SamplePc.Critical])
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("440,276,Auto") };
            foreach (var model in Enum.GetValues<WidgetModel>())
            {
                var widget = new WidgetViewModel(WidgetStyle.Default with { Model = model }, scene.Shell.Preferences.Thresholds);
                var greediest = ProgramRanking.Greediest(state.Programs, state.Snapshot.MemoryTotal, 1)[0];
                widget.Show(state.Snapshot, state.Verdict, greediest, SamplePc.LastHour(state));
                var view = new WidgetView
                {
                    DataContext = widget,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                };
                Grid.SetColumn(view, (int)model);
                row.Children.Add(view);
            }

            rows.Children.Add(row);
        }

        var board = new Window { Content = rows, SizeToContent = SizeToContent.WidthAndHeight };
        board[!TopLevel.BackgroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("Hover");
        board.Show();
        Save(board, "07-les-3-widgets", theme, language);
        board.Close();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void SmallestWindow(string theme, string language)
    {
        using var scene = new Scene(ThemeOf(theme), language, width: 1024, height: 640);
        Save(scene, "08-petite-fenetre-1-accueil", theme, language);
        scene.GoTo(scene.Shell.Programs);
        Save(scene, "08-petite-fenetre-2-programmes", theme, language);
        for (var step = 0; step < 6; step++)
        {
            scene.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        }

        Save(scene, "08-petite-fenetre-6-clavier", theme, language);
        scene.ScanDisk();
        scene.Shell.Disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users");
        Save(scene, "08-petite-fenetre-3-disque", theme, language);
        scene.GoTo(scene.Shell.Widget);
        Save(scene, "08-petite-fenetre-4-widget", theme, language);
        scene.GoTo(scene.Shell.Settings);
        scene.Shell.Settings.SectionIndex = 1;
        Save(scene, "08-petite-fenetre-5-reglages", theme, language);
    }

    private static Scene Open(string theme, string language, bool isFirstLaunch = false) =>
        new(ThemeOf(theme), language, isFirstLaunch: isFirstLaunch);

    private static ThemeVariant ThemeOf(string theme) => theme == "clair" ? ThemeVariant.Light : ThemeVariant.Dark;

    private static void Save(Scene scene, string name, string theme, string language) =>
        Save(scene.Window, name, theme, language);

    private static void Save(Window window, string name, string theme, string language)
    {
        Scene.Settle();
        ScreenAudit.Check(window, name);
        if (Folder is null)
        {
            return;
        }

        window.SetRenderScaling(2);
        Scene.Settle();
        using var frame = window.CaptureRenderedFrame();
        var target = Directory.CreateDirectory(Path.Combine(Folder, $"{theme}-{language}"));
        frame!.Save(Path.Combine(target.FullName, $"{name}.png"), PngBitmapEncoderOptions.Default);
        window.SetRenderScaling(1);
    }
}
