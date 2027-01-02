using Avalonia;
using Avalonia.Controls;
using ShintView.App.Theme;

namespace ShintView.App.Controls;

/// <summary>Holds what is shown during a wait. A very short wait shows nothing, and a wait where nothing moves says so.</summary>
public class Waiting : ContentControl
{
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(250);
    public static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

    public static readonly StyledProperty<object?> BeatProperty =
        AvaloniaProperty.Register<Waiting, object?>(nameof(Beat));

    public static readonly StyledProperty<string?> SilenceTextProperty =
        AvaloniaProperty.Register<Waiting, string?>(nameof(SilenceText));

    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);

    private CancellationTokenSource? _wait;
    private Presence? _presence;
    private long _lastBeat;

    /// <summary>Something that changes each time the work moves forward.</summary>
    public object? Beat
    {
        get => GetValue(BeatProperty);
        set => SetValue(BeatProperty, value);
    }

    public string? SilenceText
    {
        get => GetValue(SilenceTextProperty);
        private set => SetValue(SilenceTextProperty, value);
    }

    public TimeProvider Clock { get; set; } = TimeProvider.System;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _presence = new Presence(this, Follow);
        Follow();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _presence?.Forget();
        _presence = null;
        Follow();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BeatProperty)
        {
            NoteBeat();
        }
    }

    private void Follow()
    {
        if (_presence is not { IsShown: true })
        {
            _wait?.Cancel();
            _wait = null;
        }
        else if (_wait is null)
        {
            _ = FollowAsync();
        }
    }

    private void NoteBeat()
    {
        _lastBeat = Clock.GetTimestamp();
        SilenceText = null;
    }

    private async Task FollowAsync()
    {
        using var wait = new CancellationTokenSource();
        _wait = wait;
        NoteBeat();
        Opacity = 0;
        try
        {
            await Task.Delay(Delay, Clock, wait.Token);
            Opacity = 1;
            while (true)
            {
                await Task.Delay(Pace, Clock, wait.Token);
                var silences = (int)(Clock.GetElapsedTime(_lastBeat) / Silence);
                SilenceText = silences == 0 ? null : Texts.Current.Format("waiting.silent", ("count", Texts.Format.Count((int)(silences * Silence).TotalSeconds)));
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
