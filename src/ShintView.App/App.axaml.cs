using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace ShintView.App;

public sealed class App : Application
{
    public Func<IClassicDesktopStyleApplicationLifetime, IDisposable>? Start { get; init; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            var host = Start?.Invoke(lifetime);
            lifetime.Exit += (_, _) => host?.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
