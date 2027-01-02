using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using ShintView.App.Theme;
using ShintView.Core.Assistant;

namespace ShintView.App.ViewModels;

public enum AnswerState
{
    Thinking,
    Writing,
    NeedsScan,
    Scanning,
    Searching,
    Moving,
    Ready,
    Failed,
}

public sealed record AnswerRow(string Name, string? Detail, string Value)
{
    public string? Text { get; init; }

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

    public bool HasText => Text is not null;

    public bool HasPercent => Percent is not null;

    public bool CanOpen => Open is not null;

    public override string ToString() => string.Join(", ", new[] { Name, Text, Detail, Value }.Where(text => !string.IsNullOrEmpty(text)));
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

    /// <summary>The whole question, when this answer is only the first of several.</summary>
    public string? Whole { get; init; }

    public string Title => Whole ?? Question;

    public bool IsAPart { get; init; }

    public string Question => Typed ?? (topic is { } known ? Texts.Current[ReadyQuestion.KeyOf(known)] : "");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsThinking), nameof(IsWorking), nameof(StageText), nameof(StageDetail), nameof(NeedsScan), nameof(IsScanning), nameof(IsSearching), nameof(IsReady), nameof(IsFailed))]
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
    [NotifyPropertyChangedFor(nameof(HasClose))]
    public partial IReadOnlyList<ReadyQuestion> Close { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSheet))]
    public partial ComponentsViewModel? Sheet { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StageDetail))]
    public partial string Searching { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAction))]
    public partial AnswerAction? Action { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMainAction))]
    public partial AnswerAction? MainAction { get; set; }

    /// <summary>The answers to the next requests of the same question.</summary>
    public ObservableCollection<AnswerViewModel> Next { get; } = [];

    public IEnumerable<AnswerViewModel> Parts => Next.Prepend(this);

    /// <summary>The next requests, not read yet.</summary>
    public Queue<AnswerViewModel> Waiting { get; init; } = [];

    /// <summary>The requests over the limit, which the user has to ask again.</summary>
    public IReadOnlyList<string> Left { get; init; } = [];

    public bool HasLeft => Left.Count > 0;

    public string LeftText => Texts.Current.Format("assistant.parts.left", ("left", string.Join(" ; ", Left)));

    public bool WasProposed { get; set; }

    public string PartTitle => Question.Length > 0 ? $"{char.ToUpper(Question[0], Texts.Current.Culture)}{Question[1..]}" : "";

    public bool IsThinking => State is AnswerState.Thinking or AnswerState.Writing;

    public bool IsWorking => Typed is not null && (IsThinking || State == AnswerState.Searching);

    public string StageText => Texts.Current[State switch
    {
        AnswerState.Searching => "assistant.stage.pc",
        AnswerState.Writing => "assistant.stage.writing",
        _ => "assistant.stage.question",
    }];

    public string StageDetail => State == AnswerState.Searching ? Searching : Texts.Current["assistant.thinking.text"];

    public bool NeedsScan => State == AnswerState.NeedsScan;

    public bool IsScanning => State == AnswerState.Scanning;

    public bool IsSearching => State == AnswerState.Moving || (Typed is null && State == AnswerState.Searching);

    public bool IsReady => State == AnswerState.Ready;

    public bool IsFailed => State == AnswerState.Failed;

    public bool HasDetail => Detail is not null;

    public bool HasNote => Note is not null;

    public bool HasSentence => Sentence.Text is not null;

    public string? Source => HasSentence ? Texts.Current["answer.source.ai"] : Sentence.WasRemoved ? Texts.Current["answer.source.removed"] : null;

    public bool HasSource => Source is not null;

    public bool HasRows => Rows.Count > 0;

    public bool HasClose => Close.Count > 0;

    public bool HasSheet => Sheet is not null;

    public bool HasAction => Action is not null;

    public bool HasMainAction => MainAction is not null;

    public AnswerViewModel? PartAt(int place)
    {
        if (place > Next.Count && Waiting.TryDequeue(out var part))
        {
            Next.Add(part);
        }

        return Parts.ElementAtOrDefault(place);
    }

    public void Translate()
    {
        OnPropertyChanged(nameof(LeftText));
        OnPropertyChanged(nameof(Question));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(StageText));
        OnPropertyChanged(nameof(StageDetail));
        OnPropertyChanged(nameof(Source));
    }

    public override string ToString() => Title;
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
        Of(AssistantTopic.Components, "Icon.Board"),
        Of(AssistantTopic.SecurityCheck, "Icon.Shield"),
    ];

    private static readonly ReadyQuestion[] Others =
    [
        Of(AssistantTopic.FreeSpace, "Icon.Disk"),
        Of(AssistantTopic.Changes, "Icon.Clock"),
        Of(AssistantTopic.Updates, "Icon.Refresh"),
        Of(AssistantTopic.Bin, "Icon.Trash"),
        Of(AssistantTopic.PastSlowness, "Icon.Speed"),
    ];

    public static IReadOnlyList<ReadyQuestion> CloseTo(string question) =>
        [.. QuestionWords.CloseTo(question).Select(topic => All.Concat(Others).First(ready => ready.Topic == topic))];

    public static string KeyOf(AssistantTopic topic) => topic switch
    {
        AssistantTopic.Slowness => "question.slowness",
        AssistantTopic.Memory => "question.memory",
        AssistantTopic.Processor => "question.processor",
        AssistantTopic.Space => "question.space",
        AssistantTopic.OldFiles => "question.old",
        AssistantTopic.Duplicates => "question.duplicates",
        AssistantTopic.Growth => "question.growth",
        AssistantTopic.Components => "question.components",
        AssistantTopic.SecurityCheck => "question.security",
        AssistantTopic.FreeSpace => "question.free",
        AssistantTopic.Changes => "question.changes",
        AssistantTopic.Updates => "question.updates",
        AssistantTopic.Bin => "question.bin",
        AssistantTopic.PastSlowness => "question.past",
        _ => "question.startup",
    };

    public override string ToString() => Text.Value;

    private static ReadyQuestion Of(AssistantTopic topic, string icon) => new(topic, icon, new LiveText(KeyOf(topic)));
}
