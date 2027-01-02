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
using ShintView.App.Controls;
using ShintView.App.ViewModels;
using ShintView.App.Views;
using ShintView.Core.Alerts;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Hardware;
using ShintView.Core.Measures;
using ShintView.Core.Programs;
using ShintView.Core.Services;
using ShintView.Core.Widgets;
using ShintView.Tests.Samples;
using ShintView.Tests.Screens;

namespace ShintView.Tests;

public sealed class CaptureTests
{
    private static readonly string? Folder = Environment.GetEnvironmentVariable("SHINTVIEW_CAPTURES") is { Length: > 0 } folder
        ? Path.GetFullPath(folder, Path.GetTempPath())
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
        Save(scene, "09-atelier-02-depart", theme, language);
        workshop.StartEmptyCommand.Execute(null);
        Save(scene, "09-atelier-03-page-vide", theme, language);
        workshop.AddPieceCommand.Execute(workshop.Catalogue.Pieces[4]);
        Save(scene, "09-atelier-04-piece-ajoutee", theme, language);
        workshop.LeaveCommand.Execute(null);
        scene.OpenWorkshop();
        Save(scene, "09-atelier-05-travail-garde", theme, language);
        scene.Shell.Workshop!.ChooseCommand.Execute(scene.Shell.Workshop.Templates[1]);
        Save(scene, "09-atelier-06-recommencer", theme, language);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        scene.Shell.Workshop.UseCommand.Execute(null);
        Save(scene, "09-atelier-07-widget-pose", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void WorkshopCatalogue(string theme, string language)
    {
        using var scene = Open(theme, language);
        var workshop = StartFrom(scene, 0);
        workshop.PanelIndex = (int)WorkshopPanel.Catalogue;
        for (var index = 0; index < ValueChoice.All.Count; index++)
        {
            workshop.Catalogue.ValueIndex = index;
            Save(scene, $"09-catalogue-{index + 1}-{Slug(ValueChoice.All[index].Value)}", theme, language, height: 1080);
        }

        static string Slug(PieceValue value) => value switch
        {
            PieceValue.Processor => "processeur",
            PieceValue.Memory => "ram",
            PieceValue.Graphics => "graphique",
            PieceValue.Disk => "disque",
            PieceValue.Network => "reseau",
            PieceValue.Clock => "heure",
            PieceValue.Program => "programme",
            _ => "decoration",
        };
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void WorkshopTemplates(string theme, string language)
    {
        string[] names = ["minimal", "chiffres-seuls", "jeu", "travail", "graphiques", "cercles", "tout-voir", "disque"];
        for (var index = 0; index < names.Length; index++)
        {
            using var scene = Open(theme, language);
            StartFrom(scene, index);
            Save(scene, $"09-modele-{index + 1}-{names[index]}", theme, language);
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void WorkshopPiece(string theme, string language)
    {
        using var scene = Open(theme, language);
        var workshop = StartFrom(scene, 6);
        workshop.Select(2);
        Save(scene, "09-modifier-1-piece-choisie", theme, language);
        workshop.Piece.Look = workshop.Piece.Looks.Single(look => look.Piece.Look == PieceLook.ThickBar);
        workshop.Piece.Text = language == "fr" ? "Ma mémoire" : "My memory";
        workshop.Piece.Drawing.Color = App.Theme.WidgetColors.Named("Widget.Sea");
        Save(scene, "09-modifier-2-style-nom-couleur", theme, language);
        workshop.Piece.ShowsMore = true;
        Save(scene, "09-modifier-3-plus-d-options", theme, language, height: 1400);
        workshop.UseSameColorsCommand.Execute(null);
        Save(scene, "09-modifier-4-memes-couleurs", theme, language);
        workshop.TidyCommand.Execute(null);
        Save(scene, "09-modifier-5-ranger", theme, language);
        workshop.Piece.Letters.Color = App.Theme.WidgetColors.Named("Widget.Coal");
        workshop.Change(workshop.Style with { Background = App.Theme.WidgetColors.Named("Widget.Navy") });
        Save(scene, "09-modifier-6-illisible", theme, language);

        using var other = Open(theme, language);
        var blank = StartFrom(other, 0);
        foreach (var look in Catalogue.LooksOf(PieceValue.Decoration))
        {
            blank.Add(Catalogue.Create(PieceValue.Decoration, look));
            blank.PanelIndex = (int)WorkshopPanel.Piece;
            Save(other, $"09-modifier-7-decoration-{(int)look - (int)PieceLook.Title + 1}", theme, language);
        }

        while (blank.Add(Catalogue.Create(PieceValue.Decoration, PieceLook.Icon)))
        {
        }

        Save(other, "09-modifier-8-trente-pieces", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void WorkshopStates(string theme, string language)
    {
        using var scene = Open(theme, language);
        var workshop = StartFrom(scene, 6);
        workshop.PanelIndex = (int)WorkshopPanel.Widget;
        Save(scene, "09-etats-0-tout-le-widget", theme, language);
        workshop.Frame.HasNoBackground = true;
        Save(scene, "09-etats-6-sans-fond", theme, language);
        workshop.Frame.HasNoBackground = false;
        workshop.States.IsOpen = true;
        string[] names = ["vert", "jaune", "orange", "rouge"];
        for (var level = 0; level < names.Length; level++)
        {
            workshop.States.LevelIndex = level;
            Save(scene, $"09-etats-{level + 1}-{names[level]}", theme, language, height: 1240);
        }

        workshop.States.HasOwnLimits = true;
        workshop.States.Rows[1].Color.Color = App.Theme.WidgetColors.Named("Widget.Plum");
        workshop.States.Rows[2].Color.Color = App.Theme.WidgetColors.Named("Widget.Plum");
        workshop.States.Percent = 74;
        Save(scene, "09-etats-5-couleurs-a-moi", theme, language, height: 1240);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void SmallestWorkshop(string theme, string language)
    {
        using var scene = new Scene(ThemeOf(theme), language, 1024, 640);
        scene.OpenWorkshop();
        Save(scene, "11-atelier-petite-fenetre-1-modeles", theme, language);
        var workshop = StartFrom(scene, 6);
        workshop.PanelIndex = (int)WorkshopPanel.Catalogue;
        Save(scene, "11-atelier-petite-fenetre-2-catalogue", theme, language);
        workshop.Select(2);
        workshop.PanelIndex = (int)WorkshopPanel.Piece;
        Save(scene, "11-atelier-petite-fenetre-3-modifier", theme, language);
        workshop.LeaveCommand.Execute(null);
        scene.AnalyzeComponents();
        Save(scene, "11-composants-petite-fenetre-exemple", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Components(string theme, string language)
    {
        using var scene = Open(theme, language, clock: new SampleWatch());
        scene.GoTo(scene.Shell.Components);
        Save(scene, "10-composants-0-premiere-fois", theme, language);
        var components = scene.AnalyzeComponents();
        Save(scene, "10-composants-1-tour-exemple", theme, language);
        components.Rows[3].IsOpen = true;
        components.Sections[0].Groups[0].Rows[0].IsOpen = true;
        components.Rows[(int)PartKind.Memory].IsOpen = true;
        components.PowerSupply.EditCommand.Execute(null);
        components.PowerSupply.Watts = "?";
        components.PowerSupply.SaveCommand.Execute(null);
        Save(scene, "10-composants-2-details-exemple", theme, language, height: 3900);
        (components.PowerSupply.Maker, components.PowerSupply.Watts) = ("Corsair RM750x", "750");
        components.PowerSupply.SaveCommand.Execute(null);
        Save(scene, "10-composants-2-note-exemple", theme, language, height: 3900);
        for (var turn = 1; turn <= AnalysisLimit.MostPerPeriod; turn++)
        {
            scene.AnalyzeComponents();
        }

        Save(scene, "10-composants-6-pause", theme, language);

        foreach (var (pc, number) in new[] { (ExamplePc.Laptop, 3), (ExamplePc.OldTower, 4) })
        {
            using var other = Open(theme, language, clock: new SampleWatch());
            other.Hardware.Pc = pc;
            other.AnalyzeComponents();
            Save(other, $"10-composants-{number}-{pc.Name}-exemple", theme, language, height: 1400);
        }

        using var waiting = Open(theme, language, clock: new SampleWatch());
        waiting.Hardware.Slow.UnionWith([PartKind.Graphics, PartKind.Drives]);
        waiting.Hardware.Broken.Add(PartKind.Board);
        waiting.AnalyzeComponents();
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

        scene.Shell.Programs.TabIndex = 2;
        Save(scene, "03-programmes-6-installees", theme, language);
        _ = scene.Shell.Programs.OpenSheetAsync(SampleDiskActions.Installed.First(application => application.Name == "Google Chrome"));
        Save(scene, "03-programmes-7-fiche", theme, language);
        scene.Shell.Programs.Show([.. scene.State.Programs, new ProgramUsage(@"C:\Program Files\Blender\blender.exe", "Blender", ProgramLock.None, [])]);
        _ = scene.Shell.Programs.OpenSheetAsync(SampleDiskActions.Installed.First(application => application.Name == "Blender 4.5"));
        Save(scene, "03-programmes-8-deux-versions", theme, language);
        scene.Shell.Programs.Sheet!.CloseCommand.Execute(null);

        LeftoverTests.Search(scene);
        Save(scene, "03-programmes-12-restes", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);

        scene.Shell.Programs.TabIndex = 3;
        Save(scene, "03-programmes-9-mises-a-jour-depart", theme, language);
        var updates = scene.Shell.Programs.Software!;
        updates.SearchCommand.Execute(null);
        Scene.Settle();
        updates.UpdateAllCommand.Execute(null);
        Save(scene, "03-programmes-10-mises-a-jour-choix", theme, language);
        scene.Software.Outcomes["Notepad++.Notepad++"] = SoftwareOutcome.InUse;
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Save(scene, "03-programmes-11-mises-a-jour-fin", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Past(string theme, string language)
    {
        using var scene = new Scene(ThemeOf(theme), language, clock: new SampleClock(SamplePast.Now));
        scene.ChangeFile.Save(SamplePast.Memory);
        scene.SlowdownFile.Save(SamplePast.Slowdowns);
        scene.Inventory.Now = SamplePast.Memory.Seen;
        scene.OpenPast();
        Save(scene, "10-historique-1-changements", theme, language);
        scene.Shell.Past!.TabIndex = 1;
        Save(scene, "10-historique-2-lenteurs", theme, language);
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
        disk.EnlargeMapCommand.Execute(null);
        Save(scene, "04-disque-20-carte-agrandie", theme, language);
        disk.EnlargeFoldersCommand.Execute(null);
        Save(scene, "04-disque-21-dossiers-agrandis", theme, language);
        disk.EnlargeFoldersCommand.Execute(null);

        disk.RecycleCommand.Execute(null);
        Save(scene, "04-disque-4-corbeille", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);

        disk.ReadProtectedCommand.Execute(null);
        Save(scene, "04-disque-8-tout-lire", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);

        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Windows");
        Save(scene, "04-disque-5-dossier-protege", theme, language);
        disk.Selected = SampleDisk.Find(SampleDisk.Tree, "Users", "Camille", "AppData", "Local", "Discord");
        Save(scene, "04-disque-19-application-protegee-carte", theme, language);

        disk.Search = "mariage";
        SortTests.WaitForSearch(scene);
        Save(scene, "04-disque-16-recherche", theme, language);
        disk.Search = "discord";
        SortTests.WaitForSearch(scene);
        ProtectionTests.OpenLock(scene, disk.Found[0]);
        Save(scene, "04-disque-18-application-protegee", theme, language);
        disk.Search = "";
        disk.SortByCommand.Execute(DiskSort.Date);
        Save(scene, "04-disque-17-tri-par-date", theme, language);
        disk.SortByCommand.Execute(DiskSort.Size);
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
        scene.Shell.Preferences.WidgetPlace = scene.Shell.Preferences.WidgetPlace with { Corner = WidgetCorner.Free };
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
        editor.HasNoBackground = true;
        Save(scene, "05-widget-7-sans-fond", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void HidingAndPlacingTheWidget(string theme, string language)
    {
        using var scene = Open(theme, language);
        scene.Window.Width = 1024;
        scene.Window.Height = 640;
        scene.GoTo(scene.Shell.Widget);
        var page = scene.Window.GetVisualDescendants().OfType<WidgetEditorView>().Single();
        var hiding = page.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Hiding");
        hiding.Flyout!.ShowAt(hiding);
        Save(scene, "05-widget-8-masquer", theme, language);
        hiding.Flyout.Hide();
        scene.Shell.Widget.HideForAnHourCommand.Execute(null);
        Save(scene, "05-widget-9-masque-une-heure", theme, language);
        scene.Shell.Widget.HideCommand.Execute(null);
        page.GetVisualDescendants().OfType<ScrollViewer>().First().Offset = new Vector(0, 860);
        Save(scene, "05-widget-10-position", theme, language);

        var screen = new DeskScreen(new(0, 0, 1920, 1080), new(0, 0, 1920, 1032), 1);
        var widget = new WidgetViewModel(WidgetStyle.Default, MeasureThresholds.Defaults);
        WidgetExample.Calm.ShowIn(widget);
        var placing = new PlacingViewModel(widget, WidgetPlace.Default, [screen], _ => { });
        using var frame = scene.Window.CaptureRenderedFrame();
        var window = new Window { Width = 1920, Height = 1080, Content = new PlacingView { Screen = screen, Frozen = frame, DataContext = placing } };
        window.Show();
        Scene.Settle();
        placing.MoveTo(600, 300);
        Save(window, "05-widget-11-placer-a-la-souris", theme, language);
        window.Close();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void NumbersOnEveryBackground(string theme, string language)
    {
        using var scene = Open(theme, language);
        var numbers = WidgetStyle.Default with { Model = WidgetModel.Numbers };
        var board = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto") };
        var walls = Walls();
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
    public void AnyWidgetWithoutBackground(string theme, string language)
    {
        using var scene = Open(theme, language);
        WidgetStyle[] styles =
        [
            WidgetStyle.Default with { Model = WidgetModel.Mini },
            WidgetStyle.Default,
            WidgetStyle.Default with { Display = WidgetDisplay.Ring },
            WidgetStyle.Default with { Model = WidgetModel.Complete },
            .. WidgetTemplates.All().Skip(1).Select(template => template.Style),
        ];
        var board = new StackPanel();
        foreach (var wall in Walls())
        {
            var line = new WrapPanel { Margin = new Thickness(24), ItemSpacing = 32, LineSpacing = 24 };
            line.Children.AddRange(styles.Select(style => WidgetOf(style with { HasNoBackground = true }, SamplePc.High)));
            board.Children.Add(new Border { Background = wall, Child = line });
        }

        SaveBoard(board, 1400, "07-sans-fond-sur-4-fonds", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void ThickBarsInEveryColor(string theme, string language)
    {
        using var scene = Open(theme, language);
        var board = new WrapPanel { Margin = new Thickness(24), ItemSpacing = 24, LineSpacing = 12 };
        board.Children.Add(new TextBlock { Width = 760, Text = App.Theme.Texts.Current[CataloguePiece.NameKey(PieceLook.ThickBar)] });
        foreach (var color in PieceViewModel.Drawings.Select(choice => choice.Color))
        {
            foreach (var percent in new[] { 0, 50, 100 })
            {
                var bar = Catalogue.Create(PieceValue.Memory, PieceLook.ThickBar) with { Id = 1, Drawing = color, FollowsState = false };
                var widget = new WidgetViewModel(
                    WidgetTemplates.Blank with { Design = new WidgetDesign { Pieces = [bar] } }, MeasureThresholds.Defaults);
                WidgetExample.Simulated(percent, MeasureThresholds.Defaults).ShowIn(widget);
                board.Children.Add(new WidgetView { DataContext = widget });
            }
        }

        SaveBoard(board, 824, "07-barre-epaisse-0-50-100", theme, language);
    }

    private static IBrush[] Walls() =>
    [
        new SolidColorBrush(Color.Parse("#FFFFFF")),
        new SolidColorBrush(Color.Parse("#000000")),
        new SolidColorBrush(Color.Parse("#808080")),
        new ImageBrush(new Bitmap(AssetLoader.Open(new Uri("avares://ShintView/Assets/Backdrop.jpg")))) { Stretch = Stretch.UniformToFill },
    ];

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
    public void AssistantWithoutAi(string theme, string language)
    {
        using var scene = Open(theme, language);
        var assistant = scene.OpenAssistant();
        Save(scene, "12-assistant-01-sans-ia", theme, language);
        Ask(scene, AssistantTopic.Slowness);
        Save(scene, "12-assistant-02-pourquoi-ca-rame", theme, language);
        Ask(scene, AssistantTopic.Memory);
        Save(scene, "12-assistant-03-memoire", theme, language);
        Ask(scene, AssistantTopic.Startup);
        Save(scene, "12-assistant-04-demarrage", theme, language);

        Ask(scene, AssistantTopic.Space);
        Save(scene, "12-assistant-05-analyse-a-lancer", theme, language);
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Disk.Progress = new ScanProgress(418_260, 64);
        assistant.ScanCommand.Execute(null);
        Save(scene, "12-assistant-06-analyse-en-cours", theme, language);
        scene.Disk.PendingScan.SetResult(SampleDisk.Tree);
        Save(scene, "12-assistant-07-place", theme, language);
        Ask(scene, AssistantTopic.OldFiles);
        Save(scene, "12-assistant-08-gros-fichiers-anciens", theme, language);
        Ask(scene, AssistantTopic.Duplicates);
        Save(scene, "12-assistant-09-doublons", theme, language);
        Ask(scene, AssistantTopic.Growth);
        Save(scene, "12-assistant-10-grossi", theme, language);
        assistant.ShowQuestionsCommand.Execute(null);
        Save(scene, "12-assistant-11-questions-precedentes", theme, language);

        scene.Hardware.Pc = ExamplePc.OldTower;
        scene.AnalyzeComponents();
        scene.OpenAssistant();
        Ask(scene, AssistantTopic.Slowness);
        Save(scene, "12-assistant-02b-avec-l-analyse-des-composants", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void AssistantWithAi(string theme, string language)
    {
        using var scene = Open(theme, language, SamplePc.WithAi);
        var assistant = scene.Connect();
        Save(scene, "12-assistant-20-ia-connectee", theme, language);

        scene.Ai.PendingReply = new TaskCompletionSource();
        scene.Ask(language == "fr" ? "mon pc bloque c koi le probleme" : "my pc keeps freezing whats wrong");
        Save(scene, "12-assistant-21-ia-reflechit", theme, language);
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Memory);
        scene.Ai.Sentence = new AiSentence(
            language == "fr" ? "Ollama et Chrome prennent le plus de mémoire en ce moment." : "Ollama and Chrome are using the most memory right now.",
            WasRemoved: false);
        scene.Ai.PendingReply.SetResult();
        Save(scene, "12-assistant-22-reponse-de-l-ia", theme, language);

        scene.Ai.PendingReply = null;
        scene.Ai.Sentence = new AiSentence(null, WasRemoved: true);
        scene.Ask(language == "fr" ? "combien de ram prend chrome" : "how much ram does chrome use");
        Save(scene, "12-assistant-23-chiffre-invente", theme, language);

        scene.Ai.Reply = null;
        scene.Ask(language == "fr" ? "quelle est la météo demain" : "what is the weather tomorrow");
        Save(scene, "12-assistant-24-hors-sujet", theme, language);

        scene.Ai.AnswersNothing = true;
        scene.Ask(language == "fr" ? "pourquoi c'est lent" : "why is it slow");
        Save(scene, "12-assistant-25-ia-sans-reponse", theme, language);

        scene.GoTo(scene.Shell.Home);
        scene.OpenAssistant(SampleAi.Closed).ShowQuestionsCommand.Execute(null);
        Save(scene, "12-assistant-26-ia-disparue", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void AssistantWithSeveralRequests(string theme, string language)
    {
        var isFrench = language == "fr";
        using var scene = Open(theme, language, SamplePc.WithAi);
        scene.ScanDisk();
        scene.Connect();
        scene.Ai.Decide = asked => new AssistantReply(QuestionWords.ClearTopicOf(asked.Text) ?? AssistantTopic.OffTopic);
        scene.Ask(isFrench
            ? "donne-moi le modèle et la marque de mon CPU, et fais-moi après une liste de mes composants"
            : "give me the brand and model of my CPU, and then make a list of my components");
        Save(scene, "12-assistant-40-deux-demandes", theme, language, height: 1900);
        scene.Ask(isFrench
            ? "quelle est la marque de ma ram, raconte moi une blague, montre la corbeille, et montre mes doublons"
            : "what brand is my ram, tell me a joke, show the recycle bin, and show my duplicates");
        Save(scene, "12-assistant-41-une-partie-impossible", theme, language, height: 1900);
        scene.Ask(isFrench ? "quels logiciels sont installés, et quelle ia me répond ?" : "which apps are installed, and which AI answers me?");
        Save(scene, "12-assistant-42-applications-et-ia", theme, language, height: 1500);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void AssistantAboutOneProgram(string theme, string language)
    {
        var isFrench = language == "fr";
        using var scene = Open(theme, language, SamplePc.WithAi);
        scene.ScanDisk();
        scene.Startup.Entries.Add(new StartupEntry("first", "Updater", "Contoso", true) { ProgramId = @"C:\Program Files\Contoso\update.exe" });
        scene.Startup.Entries.Add(new StartupEntry("second", "Updater", "Fabrikam", true) { ProgramId = @"D:\Fabrikam\update.exe" });
        scene.Connect();

        scene.Ai.Reply = new AssistantReply(AssistantTopic.Memory);
        scene.Ai.Sentence = new AiSentence(isFrench ? "Google Chrome utilise 1,4 Go de RAM." : "Google Chrome uses 1.4 GB of RAM.", WasRemoved: false);
        scene.Ask(isFrench ? "combien de ram prend chrome" : "how much ram does chrome use");
        Save(scene, "12-assistant-30-un-programme", theme, language);

        scene.Ai.Decide = question => new AssistantReply(AssistantTopic.Explain) { Subject = question.Subjects.Single(subject => subject.Name == "Blender 4.5") };
        scene.Ai.Sentence = AiSentence.None;
        scene.Ask(isFrench ? "c'est quoi blender" : "what is blender");
        Save(scene, "12-assistant-31-programme-ferme", theme, language);

        scene.Ai.Decide = question => new AssistantReply(AssistantTopic.StartupOff) { Subject = question.Subjects.First(subject => subject.Name == "Updater") };
        scene.Ask(isFrench ? "empêche updater de se lancer au démarrage" : "stop updater from starting with windows");
        Save(scene, "12-assistant-32-choisir-le-bon", theme, language);

        scene.Ai.Decide = null;
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Security);
        scene.Ask(isFrench ? "désactive avast" : "turn off avast");
        Save(scene, "12-assistant-33-securite", theme, language);

        scene.Ai.Reply = new AssistantReply(AssistantTopic.Components);
        scene.Ask(isFrench ? "fais-moi la liste de mes composants en texte" : "list my components as text");
        Save(scene, "12-assistant-34-composants", theme, language, height: 1040);
        scene.Ai.Reply = new AssistantReply(AssistantTopic.SecurityCheck);
        scene.Ask(isFrench ? "mon antivirus est-il activé ?" : "is my antivirus on?");
        Save(scene, "12-assistant-35-protections", theme, language, height: 1040);
        scene.Ai.Reply = new AssistantReply(AssistantTopic.FreeSpace);
        scene.Ask(isFrench ? "il me reste combien de place ?" : "how much space is left?");
        Save(scene, "12-assistant-36-place-libre", theme, language);
        scene.Ai.Reply = new AssistantReply(AssistantTopic.Unsure);
        scene.Ask(isFrench ? "montre-moi le truc" : "show me the thing");
        Save(scene, "12-assistant-37-questions-proches", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void DownloadByLmStudio(string theme, string language)
    {
        var clock = new SampleTimer();
        using var scene = new Scene(ThemeOf(theme), language, clock: clock);
        scene.OpenAssistant(SampleAi.Nothing with { Software = [new(AiSoftware.LmStudio, SoftwareState.Running)] }).ChooseAiCommand.Execute(null);
        Scene.Settle();
        scene.Ai.PendingInstall = new TaskCompletionSource<AiInstall>();
        var suggestion = scene.Assistant.Choice.Suggestion!;
        suggestion.InstallCommand.Execute(null);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        scene.Ai.Progress!.Report(42);
        Scene.Settle();
        clock.Now += TimeSpan.FromMinutes(2);
        clock.Fire();
        Save(scene, "13-ia-15-telechargement-bloque", theme, language);
        suggestion.CancelCommand.Execute(null);
        Save(scene, "13-ia-16-plus-suivi", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void AiChoice(string theme, string language)
    {
        using var scene = Open(theme, language, SamplePc.Calm);
        scene.Ai.PendingSearch = new TaskCompletionSource();
        scene.OpenAssistant().ChooseAiCommand.Execute(null);
        var choice = scene.Assistant.Choice;
        var suggestion = choice.Suggestion!;
        Save(scene, "13-ia-01-recherche", theme, language);
        scene.Ai.PendingSearch.SetResult();
        scene.Ai.PendingSearch = null;
        Save(scene, "13-ia-02-aucune", theme, language);
        suggestion.InstallCommand.Execute(null);
        Save(scene, "13-ia-03-deux-etapes", theme, language);

        scene.Ai.Search = SampleAi.Closed;
        choice.SearchAgainCommand.Execute(null);
        Save(scene, "13-ia-04-logiciel-ferme", theme, language, height: 860);
        choice.ShowsAdvanced = true;
        choice.Address = "192.168.1.20:11434";
        choice.UseAddressCommand.Execute(null);
        Save(scene, "13-ia-05-adresse-refusee", theme, language, height: 1040);
        choice.ShowsAdvanced = false;
        choice.Address = "";

        scene.Ai.Search = SampleAi.BionicClosed;
        choice.SearchAgainCommand.Execute(null);
        Save(scene, "13-ia-17-bionic-ferme", theme, language, height: 900);
        scene.Ai.Search = SampleAi.OnlyJan;
        choice.SearchAgainCommand.Execute(null);
        Save(scene, "13-ia-18-autre-logiciel", theme, language, height: 860);
        scene.Ai.Search = SampleAi.BothOpen;
        choice.SearchAgainCommand.Execute(null);
        Save(scene, "13-ia-19-deux-ouverts", theme, language);

        scene.Ai.Search = SampleAi.OnlySoftware;
        choice.SearchAgainCommand.Execute(null);
        Scene.Settle();
        suggestion.InstallCommand.Execute(null);
        Save(scene, "13-ia-06-installer", theme, language);
        scene.Ai.PendingInstall = new TaskCompletionSource<AiInstall>();
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        scene.Ai.Progress!.Report(42);
        Save(scene, "13-ia-07-telechargement", theme, language);
        scene.Ai.PendingInstall.SetResult(AiInstall.Cut);
        Save(scene, "13-ia-08-telechargement-coupe", theme, language);

        scene.Ai.Search = SampleAi.One;
        choice.SearchAgainCommand.Execute(null);
        Save(scene, "13-ia-09-une-ia", theme, language);
        scene.Ai.PendingTrial = new TaskCompletionSource();
        choice.ConnectCommand.Execute(null);
        Save(scene, "13-ia-10-petit-test", theme, language);
        scene.Ai.Trial = AiTrial.CannotUseTools;
        scene.Ai.PendingTrial.SetResult();
        Save(scene, "13-ia-11-test-rate", theme, language);

        scene.Ai.Search = SampleAi.Several;
        choice.SearchAgainCommand.Execute(null);
        Save(scene, "13-ia-12-plusieurs", theme, language, height: 1120);
        choice.Cards.Single(card => card.Model == SampleAi.Mistral).IsSelected = true;
        choice.ConnectCommand.Execute(null);
        Save(scene, "13-ia-13-trop-lourde", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void AiChoiceOnWeakPc(string theme, string language)
    {
        using var scene = Open(theme, language, SamplePc.Weak);
        scene.OpenAssistant().ChooseAiCommand.Execute(null);
        Save(scene, "13-ia-14-pc-trop-faible", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Confirmations(string theme, string language)
    {
        using var scene = Open(theme, language, SamplePc.WithAi);
        scene.ScanDisk();
        scene.Connect();
        scene.Ask(language == "fr" ? "supprime mes vieilles vidéos" : "delete my old videos");
        Save(scene, "14-confirmation-1-corbeille", theme, language);
        foreach (var choice in scene.Shell.Dialog!.Choices)
        {
            choice.IsChecked = true;
        }

        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Save(scene, "14-confirmation-2-beaucoup", theme, language);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Save(scene, "14-confirmation-3-fait", theme, language);

        scene.Ask(language == "fr" ? "ferme chrome" : "close chrome");
        Save(scene, "14-confirmation-4-fermer", theme, language);
        scene.Shell.Dialog!.Expire();
        Save(scene, "14-confirmation-5-expiree", theme, language);
        scene.Shell.Dialog.CancelCommand.Execute(null);
        scene.Assistant.ShowQuestionsCommand.Execute(null);
        scene.Assistant.ShowJournalCommand.Execute(null);
        Save(scene, "14-confirmation-6-actions-acceptees", theme, language);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void ScanAlreadyRunning(string theme, string language)
    {
        using var scene = Open(theme, language);
        scene.GoTo(scene.Shell.Disk);
        scene.Disk.PendingScan = new TaskCompletionSource<DiskTree>();
        scene.Disk.Progress = new ScanProgress(418_260, 64);
        scene.ScanDisk();
        scene.Shell.Disk.ReadProtectedCommand.Execute(null);
        Scene.Settle();
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Save(scene, "04-disque-14-analyse-deja-en-cours", theme, language);
        scene.Shell.Disk.StopCommand.Execute(null);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void SmallFeatures(string theme, string language)
    {
        using var scene = Open(theme, language);
        scene.GoTo(scene.Shell.Programs);
        foreach (var (program, name) in new[] { ("chrome", "1-fiche"), ("astrohelper", "2-fiche-inconnue"), ("defender", "3-fiche-protegee") })
        {
            _ = scene.Shell.Programs.OpenSheetAsync(program);
            Save(scene, $"15-petites-fonctions-{name}", theme, language);
            scene.Shell.Programs.Sheet!.CloseCommand.Execute(null);
        }

        scene.Shell.Programs.TabIndex = 1;
        Save(scene, "15-petites-fonctions-4-au-demarrage", theme, language);
        scene.Shell.Programs.Startup!.ChangeCommand.Execute(scene.Shell.Programs.Startup.Rows[2]);
        Save(scene, "15-petites-fonctions-5-arreter-au-demarrage", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        AddToStartup(scene, theme, language);

        scene.GoTo(scene.Shell.Home);
        Save(scene, "15-petites-fonctions-6-que-s-est-il-passe", theme, language, height: 1000);
        scene.Shell.Home.Extras!.CopyDiagnosis.Execute(null);
        Save(scene, "15-petites-fonctions-7-diagnostic", theme, language);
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

    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void SmallestAssistant(string theme, string language)
    {
        using var scene = new Scene(ThemeOf(theme), language, width: 1024, height: 640, state: SamplePc.WithAi);
        scene.ScanDisk();
        scene.OpenAssistant(SampleAi.Several);
        Save(scene, "08-petite-fenetre-7-assistant", theme, language);
        scene.Assistant.ChooseAiCommand.Execute(null);
        Save(scene, "08-petite-fenetre-8-choisir-une-ia", theme, language);
        Ask(scene, AssistantTopic.OldFiles);
        scene.Assistant.Answer!.MainAction!.Command.Execute(null);
        Save(scene, "08-petite-fenetre-9-corbeille", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        scene.GoTo(scene.Shell.Programs);
        scene.Shell.Programs.TabIndex = 1;
        Save(scene, "08-petite-fenetre-10-au-demarrage", theme, language);
        scene.Shell.Programs.TabIndex = 2;
        Save(scene, "08-petite-fenetre-13-installees", theme, language);
        scene.Shell.Programs.TabIndex = 1;
        scene.Shell.Programs.Startup!.AddCommand.Execute(null);
        Save(scene, "08-petite-fenetre-12-ajouter-au-demarrage", theme, language);
        scene.Shell.Dialog!.CancelCommand.Execute(null);
        scene.Shell.Programs.TabIndex = 0;
        _ = scene.Shell.Programs.OpenSheetAsync("chrome");
        Save(scene, "08-petite-fenetre-11-fiche", theme, language);
    }

    private static void AddToStartup(Scene scene, string theme, string language)
    {
        var startup = scene.Shell.Programs.Startup!;
        startup.AddCommand.Execute(null);
        Scene.Settle();
        var picker = scene.Shell.Dialog!.Picker!;
        picker.Selected = picker.Rows.Single(row => row.Application.Name == "Mozilla Firefox");
        Save(scene, "16-ajouter-au-demarrage-1-liste", theme, language);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Save(scene, "16-ajouter-au-demarrage-2-confirmation", theme, language);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Save(scene, "16-ajouter-au-demarrage-3-ajoutee", theme, language);
        startup.RemoveCommand.Execute(startup.Rows.Single(row => row.CanRemove));
        Save(scene, "16-ajouter-au-demarrage-4-retirer", theme, language);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        startup.AddCommand.Execute(null);
        Scene.Settle();
        picker = scene.Shell.Dialog!.Picker!;
        picker.Selected = picker.Rows.Single(row => row.Application.NeedsAdministrator);
        scene.Shell.Dialog.ConfirmCommand.Execute(null);
        Save(scene, "16-ajouter-au-demarrage-5-droits-administrateur", theme, language);
        scene.Shell.Dialog!.ConfirmCommand.Execute(null);
        Scene.Settle();
        scene.Startup.Entries.Clear();
        _ = startup.LoadAsync();
        Save(scene, "16-ajouter-au-demarrage-6-liste-vide", theme, language);
    }

    private static void Ask(Scene scene, AssistantTopic topic)
    {
        _ = scene.Assistant.AskReadyAsync(topic);
        Scene.Settle();
    }

    private static Scene Open(string theme, string language, SampleState? state = null, bool isFirstLaunch = false, TimeProvider? clock = null) =>
        new(ThemeOf(theme), language, state: state, isFirstLaunch: isFirstLaunch, clock: clock);

    private static ThemeVariant ThemeOf(string theme) => theme == "clair" ? ThemeVariant.Light : ThemeVariant.Dark;

    private static WorkshopViewModel StartFrom(Scene scene, int template)
    {
        var workshop = scene.OpenWorkshop();
        scene.Window.GetVisualDescendants().OfType<WorkshopView>().Single().MovesPreviews = false;
        workshop.ChooseCommand.Execute(workshop.Templates[template]);
        Scene.Settle();
        return workshop;
    }

    private static void Save(Scene scene, string name, string theme, string language, double height = 0)
    {
        var usual = scene.Window.Height;
        scene.Window.Height = Math.Max(usual, height);
        Save(scene.Window, name, theme, language);
        scene.Window.Height = usual;
    }

    private static void Save(Window window, string name, string theme, string language)
    {
        Scene.Settle();
        while (window.GetVisualDescendants().OfType<Waiting>().Any(waiting => waiting is { IsEffectivelyVisible: true, Opacity: 0 }))
        {
            Thread.Sleep(10);
            Scene.Settle();
        }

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
