using System.Windows.Input;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Assistant;

namespace ShintView.App.ViewModels;

public enum AnswerState
{
    Thinking,
    NeedsScan,
    Scanning,
    Searching,
    Ready,
    Failed,
}

public sealed record AnswerRow(string Name, string? Detail, string Value)
{
    public string? Initial { get; init; }

    public Bitmap? Picture { get; init; }

    public string? Icon { get; init; }

    public double? Percent { get; init; }

    public ICommand? Open { get; init; }

    public object? Target { get; init; }

    public string? ForAi { get; init; }

    public bool HasMark => HasPicture || Icon is not null;

    public bool HasPicture => Initial is not null;

    public bool HasDetail => Detail is not null;

    public bool HasPercent => Percent is not null;

    public bool CanOpen => Open is not null;

    public override string ToString() => string.Join(", ", new[] { Name, Detail, Value }.Where(text => !string.IsNullOrEmpty(text)));
}

public sealed record AnswerAction(string Text, ICommand Command)
{
    public bool LeavesShintView { get; init; }
}

public sealed partial class AnswerViewModel(string? typed, AssistantTopic? topic) : ObservableObject
{
    public string? Typed { get; } = typed;

    public AssistantReply? Reply { get; set; } = topic is { } known ? new AssistantReply(known) : null;

    public string? Leader { get; set; }

    public string? Culprit { get; set; }

    public bool ExplainsCause { get; set; }

    public IReadOnlyList<AiSubject> Subjects { get; set; } = [];

    public bool IsChosen { get; set; }

    public bool AsksToChoose { get; set; }

    public bool HasScanned { get; set; }

    public bool IsDone { get; set; }

    public string Question => Typed ?? (topic is { } known ? Texts.Current[ReadyQuestion.KeyOf(known)] : "");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsThinking), nameof(NeedsScan), nameof(IsScanning), nameof(IsSearching), nameof(IsReady), nameof(IsFailed))]
    public partial AnswerState State { get; set; } = AnswerState.Thinking;

    [ObservableProperty]
    public partial string Headline { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetail))]
    public partial string? Detail { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string? Note { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSentence), nameof(Source), nameof(HasSource))]
    public partial AiSentence Sentence { get; set; } = AiSentence.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    public partial IReadOnlyList<AnswerRow> Rows { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAction))]
    public partial AnswerAction? Action { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMainAction))]
    public partial AnswerAction? MainAction { get; set; }

    public bool IsThinking => State == AnswerState.Thinking;

    public bool NeedsScan => State == AnswerState.NeedsScan;

    public bool IsScanning => State == AnswerState.Scanning;

    public bool IsSearching => State == AnswerState.Searching;

    public bool IsReady => State == AnswerState.Ready;

    public bool IsFailed => State == AnswerState.Failed;

    public bool HasDetail => Detail is not null;

    public bool HasNote => Note is not null;

    public bool HasSentence => Sentence.Text is not null;

    public string? Source => HasSentence ? Texts.Current["answer.source.ai"] : Sentence.WasRemoved ? Texts.Current["answer.source.removed"] : null;

    public bool HasSource => Source is not null;

    public bool HasRows => Rows.Count > 0;

    public bool HasAction => Action is not null;

    public bool HasMainAction => MainAction is not null;

    public void Translate()
    {
        OnPropertyChanged(nameof(Question));
        OnPropertyChanged(nameof(Source));
    }

    public override string ToString() => Question;
}

public sealed record ReadyQuestion(AssistantTopic Topic, string Icon, LiveText Text)
{
    public static IReadOnlyList<ReadyQuestion> All { get; } =
    [
        Of(AssistantTopic.Slowness, "Icon.Speed"),
        Of(AssistantTopic.Space, "Icon.Disk"),
        Of(AssistantTopic.Memory, "Icon.Memory"),
        Of(AssistantTopic.OldFiles, "Icon.Clock"),
        Of(AssistantTopic.Processor, "Icon.Processor"),
        Of(AssistantTopic.Duplicates, "Icon.Copy"),
        Of(AssistantTopic.Startup, "Icon.Start"),
        Of(AssistantTopic.Growth, "Icon.Grown"),
    ];

    public static string KeyOf(AssistantTopic topic) => topic switch
    {
        AssistantTopic.Slowness => "question.slowness",
        AssistantTopic.Memory => "question.memory",
        AssistantTopic.Processor => "question.processor",
        AssistantTopic.Space => "question.space",
        AssistantTopic.OldFiles => "question.old",
        AssistantTopic.Duplicates => "question.duplicates",
        AssistantTopic.Growth => "question.growth",
        _ => "question.startup",
    };

    public override string ToString() => Text.Value;

    private static ReadyQuestion Of(AssistantTopic topic, string icon) => new(topic, icon, new LiveText(KeyOf(topic)));
}
