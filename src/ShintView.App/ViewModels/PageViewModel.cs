using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Languages;

namespace ShintView.App.ViewModels;

public enum PageState
{
    Loading,
    Ready,
    Empty,
    Failed,
}

public abstract partial class PageViewModel : ObservableObject
{
    protected PageViewModel() => Texts.Current.PropertyChanged += (_, _) => OnLanguageChanged();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoading), nameof(IsReady), nameof(IsEmpty), nameof(IsFailed))]
    public partial PageState State { get; set; }

    public bool IsLoading => State == PageState.Loading;

    public bool IsReady => State == PageState.Ready;

    public bool IsEmpty => State == PageState.Empty;

    public bool IsFailed => State == PageState.Failed;

    protected static Localizer Text => Texts.Current;

    protected static Formatter Format => Texts.Format;

    protected virtual void OnLanguageChanged() => OnPropertyChanged(new PropertyChangedEventArgs(null));
}

public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
