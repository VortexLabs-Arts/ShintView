using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace ShintView.App.Theme;

public static class Converters
{
    public static FuncValueConverter<string?, Geometry?> Icon { get; } =
        new(key => key is null ? null : Application.Current?.FindResource(key) as Geometry);

    public static FuncValueConverter<bool, double> QuarterTurn { get; } = new(isOpen => isOpen ? 90 : 0);

    public static FuncValueConverter<double, string> Percent { get; } = new(percent => Texts.Format.Percent(percent));

    public static FuncValueConverter<int, string, bool> Is { get; } =
        new((index, wanted) => index.ToString(CultureInfo.InvariantCulture) == wanted);
}
