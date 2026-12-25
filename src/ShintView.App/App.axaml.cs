using Avalonia;
using Avalonia.Markup.Xaml;

namespace ShintView.App;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
}
