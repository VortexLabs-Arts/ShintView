using Avalonia.Controls;
using Avalonia.Input;
using ShintView.App.ViewModels;

namespace ShintView.App.Views;

public sealed partial class QuestionField : UserControl
{
    public QuestionField()
    {
        InitializeComponent();
        Send.Classes.Add("primary");
        Field.KeyDown += (_, press) =>
        {
            if (press.Key == Key.Enter && DataContext is AssistantViewModel { AskCommand: { } ask } && ask.CanExecute(null))
            {
                ask.Execute(null);
                press.Handled = true;
            }
        };
    }

    public bool IsFollowUp
    {
        get => !Send.Classes.Contains("primary");
        set => Send.Classes.Set("primary", !value);
    }
}
