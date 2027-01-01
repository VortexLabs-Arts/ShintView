using System.Windows.Input;
using ShintView.App.Theme;
using ShintView.Core.Disk;

namespace ShintView.App.ViewModels;

public sealed record SortHeader(DiskSort Sort, string Text, string Order, bool IsActive, bool IsDescending, ICommand Press)
{
    public bool IsName => Sort == DiskSort.Name;

    public static SortHeader Of(DiskOrder current, DiskSort sort, string key, ICommand press)
    {
        var order = current.Sort == sort ? current : current.Press(sort);
        return new(sort, Texts.Current[key], Texts.Current[order switch
        {
            { Sort: DiskSort.Size, IsDescending: true } => "sort.size.down",
            { Sort: DiskSort.Size } => "sort.size.up",
            { Sort: DiskSort.Date, IsDescending: true } => "sort.date.down",
            { Sort: DiskSort.Date } => "sort.date.up",
            { IsDescending: true } => "sort.name.down",
            _ => "sort.name.up",
        }], IsActive: current.Sort == sort, order.IsDescending, press);
    }
}
