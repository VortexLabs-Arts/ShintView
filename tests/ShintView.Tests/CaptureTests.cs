using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Disk;
using ShintView.Core.Hardware;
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
    public void Workshop(string theme, string language)
    {
        using var scene = Open(theme, language);
        scene.GoTo(scene.Shell.Widget);
        Save(scene, "09-atelier-01-bouton-creer", theme, language);
        var workshop = scene.OpenWorkshop();
        Save(scene, "09-atelier-02-modeles", theme, language);
        for (var index = 0; index < workshop.Templates.Count; index++)
        {
            using var other = Open(theme, language);
            var atelier = other.OpenWorkshop();
            atelier.ChooseCommand.Execute(atelier.Templates[index]);
            Save(other, $"09-atelier-{index + 3:00}-modele-{index + 1}", theme, language);
        }

        workshop.ChooseCommand.Execute(workshop.Templates[0]);
        workshop.Select(1);
        Save(scene, "09-atelier-09-cercle-choisi", theme, language);
        workshop.ExampleIndex = 3;
        workshop.BackdropIndex = 2;
        Save(scene, "09-atelier-10-etat-critique", theme, language);
        workshop.Select(2);
        workshop.Block.ShowsMore = true;
        Save(scene, "09-atelier-11-plus-d-options", theme, language);
        workshop.Edit(workshop.Selected! with { Color = App.Theme.WidgetColors.Named("Widget.Coal"), FollowsState = false });
        workshop.Change(workshop.Style with { Background = App.Theme.WidgetColors.Named("Widget.Navy") });
        Save(scene, "09-atelier-12-illisible", theme, language);
        while (workshop.Add(BlockKind.Shape) is not null)
        {
        }

        Save(scene, "09-atelier-13-trente-blocs", theme, language);

        using var empty = Open(theme, language);
        var blank = empty.OpenWorkshop();
        blank.StartEmptyCommand.Execute(null);
        Save(empty, "09-atelier-14-page-vide", theme, language);
        blank.Add(BlockKind.Words);
        Save(empty, "09-atelier-15-texte", theme, language);
        blank.Add(BlockKind.Icon);
        Save(empty, "09-atelier-16-icone", theme, language);
        blank.LeaveCommand.Execute(null);
        empty.OpenWorkshop();
        Save(empty, "09-atelier-17-travail-garde", theme, language);
        empty.Shell.Workshop!.ChooseCommand.Execute(empty.Shell.Workshop.Templates[1]);
        Save(empty, "09-atelier-18-recommencer", theme, language);
        empty.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        empty.Shell.Workshop.UseCommand.Execute(null);
        Save(empty, "09-atelier-19-widget-pose", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void SmallestWorkshop(string theme, string language)
    {
        using var scene = new Scene(ThemeOf(theme), language, 1024, 640);
        var workshop = scene.OpenWorkshop();
        Save(scene, "11-atelier-petite-fenetre-1-modeles", theme, language);
        workshop.ChooseCommand.Execute(workshop.Templates[0]);
        workshop.Select(2);
        workshop.Block.ShowsMore = true;
        Save(scene, "11-atelier-petite-fenetre-2-reglages", theme, language);
        workshop.LeaveCommand.Execute(null);
        scene.GoTo(scene.Shell.Components);
        Save(scene, "11-composants-petite-fenetre-exemple", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Components(string theme, string language)
    {
        using var scene = Open(theme, language);
        scene.GoTo(scene.Shell.Components);
        Save(scene, "10-composants-1-tour-exemple", theme, language);
        scene.Shell.Components.Rows[3].IsOpen = true;
        Save(scene, "10-composants-2-details-exemple", theme, language);

        foreach (var (pc, number) in new[] { (ExamplePc.Laptop, 3), (ExamplePc.OldTower, 4) })
        {
            using var other = Open(theme, language);
            other.Hardware.Pc = pc;
            other.GoTo(other.Shell.Components);
            Save(other, $"10-composants-{number}-{pc.Name}-exemple", theme, language);
        }

        using var waiting = Open(theme, language);
        waiting.Hardware.Slow.UnionWith([PartKind.Graphics, PartKind.Drives]);
        waiting.Hardware.Broken.Add(PartKind.Board);
        waiting.GoTo(waiting.Shell.Components);
        Save(waiting, "10-composants-5-lecture-en-cours", theme, language);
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

        using var newer = new Scene(ThemeOf(theme), language, state: SamplePc.States[0]);
        newer.Updates.Newer = "0.2.0";
        newer.Shell.Preferences.LooksForUpdates = true;
        Save(newer, "02-accueil-8-nouvelle-version", theme, language);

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

        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "Videos", "Vacances Bretagne 2024.mp4");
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
        disk.FilterIndex = (int)DiskFilter.Duplicates;
        Save(scene, "04-disque-9-doublons", theme, language);
        disk.FilterIndex = (int)DiskFilter.Applications;
        Save(scene, "04-disque-10-applications", theme, language);
        disk.UninstallCommand.Execute(disk.Found[0]);
        Save(scene, "04-disque-11-desinstaller", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        disk.FilterIndex = (int)DiskFilter.Grown;
        Save(scene, "04-disque-12-ce-qui-a-grossi", theme, language);

        scene.Disk.RecycleResult = RecycleResult.TooBigForTheBin;
        disk.RecycleFoundCommand.Execute(disk.Found[1]);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Save(scene, "04-disque-13-corbeille-refusee", theme, language);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);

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
        editor.Background.Selected = WidgetEditorViewModel.Backgrounds[3];
        editor.TextColor.Selected = WidgetEditorViewModel.TextColors[3];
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
            foreach (var model in (WidgetModel[])[WidgetModel.Mini, WidgetModel.Normal, WidgetModel.Complete])
            {
                var view = WidgetOf(WidgetStyle.Default with { Model = model }, state);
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
    public void WidgetNovelties(string theme, string language)
    {
        using var scene = Open(theme, language);
        var editor = scene.Shell.Widget;
        scene.GoTo(editor);
        var page = scene.Window.GetVisualDescendants().OfType<WidgetEditorView>().Single();
        editor.ExampleIndex = 1;
        editor.ModelIndex = (int)WidgetModel.Numbers;
        page.ShowBackdrop(2);
        Save(scene, "05-widget-3-chiffres-seuls", theme, language);

        editor.ModelIndex = (int)WidgetModel.Normal;
        editor.Background.Color = "#2B3A4A";
        editor.Bars.Color = "#C9A66B";
        editor.PatternIndex = (int)WidgetPattern.Dots;
        editor.CornerIndex = (int)WidgetCorner.Free;
        editor.StaysOnTop = true;
        editor.StyleName = language == "fr" ? "Bleu nuit" : "Night blue";
        editor.KeepStyleCommand.Execute(null);
        var scroll = page.GetVisualDescendants().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, 480);
        Save(scene, "05-widget-4-couleurs-et-motif", theme, language);
        scroll.Offset = new Vector(0, 960);
        Save(scene, "05-widget-5-ecran-et-styles", theme, language);

        editor.Background.Color = "#5A3F6B";
        scroll.Offset = new Vector(0, 360);
        Scene.Settle();
        var free = page.GetVisualDescendants().OfType<ColorSettingView>().First()
            .GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Free");
        free.Flyout!.ShowAt(free);
        Save(scene, "05-widget-6-palette", theme, language);
        free.Flyout.Hide();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void NumbersOnEveryBackground(string theme, string language)
    {
        using var scene = Open(theme, language);
        var numbers = WidgetStyle.Default with { Model = WidgetModel.Numbers };
        var board = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto") };
        IBrush[] walls =
        [
            new SolidColorBrush(Color.Parse("#FFFFFF")),
            new SolidColorBrush(Color.Parse("#000000")),
            new SolidColorBrush(Color.Parse("#808080")),
            new ImageBrush(new Bitmap(AssetLoader.Open(new Uri("avares://ShintView/Assets/Backdrop.jpg")))) { Stretch = Stretch.UniformToFill },
        ];
        for (var row = 0; row < walls.Length; row++)
        {
            var line = new WrapPanel { Margin = new Thickness(24), ItemSpacing = 32, LineSpacing = 16 };
            foreach (var style in (WidgetStyle[])[numbers, numbers with { ColorsOnlyAlerts = true }, numbers with { ColorsOnlyAlerts = true, Text = "#1B1E22" }, numbers with { IsColumn = true }])
            {
                foreach (var state in (SampleState[])[SamplePc.Calm, SamplePc.High, SamplePc.Critical])
                {
                    line.Children.Add(WidgetOf(style, state));
                }
            }

            var wall = new Border { Background = walls[row], Child = line };
            Grid.SetRow(wall, row);
            board.Children.Add(wall);
        }

        SaveBoard(board, 1000, "07-chiffres-seuls-sur-4-fonds", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void RingsNumbersAndPatterns(string theme, string language)
    {
        using var scene = Open(theme, language);
        var board = new WrapPanel { Margin = new Thickness(24), ItemSpacing = 24, LineSpacing = 24 };
        foreach (var display in Enum.GetValues<WidgetDisplay>())
        {
            foreach (var model in (WidgetModel[])[WidgetModel.Normal, WidgetModel.Complete])
            {
                board.Children.Add(WidgetOf(WidgetStyle.Default with { Model = model, Display = display }, SamplePc.High));
            }
        }

        foreach (var pattern in Enum.GetValues<WidgetPattern>())
        {
            board.Children.Add(WidgetOf(
                WidgetStyle.Default with { Pattern = pattern, Background = "#2F4038", Bars = "#C9A66B" }, SamplePc.Calm));
        }

        SaveBoard(board, 980, "07-cercles-chiffres-et-motifs", theme, language);
    }

    private static WidgetView WidgetOf(WidgetStyle style, SampleState state)
    {
        var widget = new WidgetViewModel(style, MeasureThresholds.Defaults);
        var greediest = ProgramRanking.Greediest(state.Programs, state.Snapshot.MemoryTotal, 1)[0];
        widget.Show(state.Snapshot, state.Verdict, greediest, SamplePc.LastHour(state));
        return new WidgetView
        {
            DataContext = widget,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
    }

    private static void SaveBoard(Control content, double width, string name, string theme, string language)
    {
        var board = new Window { Content = content, Width = width, SizeToContent = SizeToContent.Height };
        board.Show();
        Save(board, name, theme, language);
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
