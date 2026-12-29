using System.Diagnostics;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.App.ViewModels;

public sealed record ApplicationRow(StartupApplication Application, Bitmap? Picture)
{
    public string Initial => Application.Name[..1];

    public override string ToString() => Application.Name;
}

public sealed partial class ApplicationPicker(IStartupPrograms programs, ProgramPictures pictures) : ObservableObject
{
    private IReadOnlyList<ApplicationRow>? _all;

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<ApplicationRow> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial ApplicationRow? Selected { get; set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = Texts.Current["startup.add.loading"];

    public async Task LoadAsync()
    {
        try
        {
            _all = await ReadAsync();
            Refresh(_all);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Trace.TraceError("The applications were not read: {0}", error);
            Message = Texts.Current["startup.add.failed"];
        }
    }

    partial void OnSearchChanged(string value)
    {
        if (_all is { } all)
        {
            Refresh(all);
        }
    }

    private async Task<IReadOnlyList<ApplicationRow>> ReadAsync()
    {
        var applications = await programs.FindApplicationsAsync().ConfigureAwait(false);
        pictures.Prepare(applications.Select(application => application.ProgramId));
        return [.. applications.Select(application => new ApplicationRow(application, pictures[application.ProgramId]))];
    }

    private void Refresh(IReadOnlyList<ApplicationRow> all)
    {
        var chosen = Selected;
        Rows = [.. all.Where(row => row.Application.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))];
        Selected = Rows is [var only] ? only : Rows.FirstOrDefault(row => row == chosen);
        Message = Rows.Count > 0 ? ""
            : all.Count == 0 ? Texts.Current["startup.add.none"]
            : Texts.Current.Format("startup.add.nothing", ("search", Search));
    }
}
