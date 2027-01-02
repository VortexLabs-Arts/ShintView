using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShintView.App.Theme;
using ShintView.Core.Settings;

namespace ShintView.App.ViewModels;

public sealed partial class PowerSupplyViewModel(Preferences preferences) : ObservableObject
{
    public static string Name => Texts.Current["supply.name"];

    public bool HasNote => preferences.PowerSupply is not null;

    public string Sentence => Note ?? Texts.Current["supply.none"];

    public string EditText => Texts.Current[HasNote ? "supply.change" : "supply.add"];

    /// <summary>The note as it is shown and copied, always marked as written by the user.</summary>
    public string? Note => preferences.PowerSupply switch
    {
        { Maker: { } maker, Watts: { } watts } => Marked($"{maker}, {Power(watts)}"),
        { Maker: { } maker } => Marked(maker),
        { Watts: { } watts } => Marked(Power(watts)),
        _ => null,
    };

    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    [ObservableProperty]
    public partial bool IsRefused { get; private set; }

    [ObservableProperty]
    public partial string Maker { get; set; } = "";

    [ObservableProperty]
    public partial string Watts { get; set; } = "";

    public void Translate() => OnPropertyChanged("");

    [RelayCommand]
    private void Edit()
    {
        Maker = preferences.PowerSupply?.Maker ?? "";
        Watts = preferences.PowerSupply?.Watts?.ToString(Texts.Current.Culture) ?? "";
        IsRefused = false;
        IsEditing = true;
    }

    [RelayCommand]
    private void Save()
    {
        if (PowerSupplyNote.From(Maker, Watts) is { } note)
        {
            Keep(note);
        }
        else
        {
            IsRefused = true;
        }
    }

    [RelayCommand]
    private void Erase() => Keep(null);

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    private void Keep(PowerSupplyNote? note)
    {
        preferences.PowerSupply = note;
        IsEditing = false;
        Translate();
    }

    private static string Power(int watts) => $"{watts}\u00A0W";

    private static string Marked(string note) => Texts.Current.Format("supply.note", ("note", note));
}
