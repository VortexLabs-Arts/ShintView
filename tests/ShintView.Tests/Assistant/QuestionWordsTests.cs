using System.Text.Json;
using ShintView.Core.Assistant;
using ShintView.Core.Languages;

namespace ShintView.Tests.Assistant;

public sealed class QuestionWordsTests
{
    private static readonly AssistantTopic[] Actions = [.. Enum.GetValues<AssistantTopic>().Where(topic => new AssistantReply(topic).ActsOnThePc)];

    // The reserved questions are left out on purpose: no word was chosen for them.
    private static readonly string[] Files = ["questions.json", "questions-nouvelles.json"];

    private static IEnumerable<(string Kind, string Text, string[] Expected)> Questions => Files
        .SelectMany(file => JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assistant", file)))!)
        .Select(one => (one.GetProperty("kind").GetString()!, one.GetProperty("question").GetString()!, one.GetProperty("expected").Deserialize<string[]>()!));

    [Fact]
    public void AGoodAnswerIsNeverRefused() => Assert.Empty(
        from question in Questions
        from expected in question.Expected
        where question.Kind is not ("trap" or "vague") && TopicsOf(expected) is { Length: > 0 } topics && !topics.Any(topic => Fits(topic, question.Text, expected))
        select $"{question.Text} -> {expected}");

    [Fact]
    public void AQuestionThatOnlyReadsNeverLeadsToAnAction() => Assert.Empty(
        from question in Questions
        where !question.Expected.SelectMany(TopicsOf).Any(Actions.Contains) && !SecuritySoftware.IsNamedIn(question.Text)
        from action in Actions
        where Fits(action, question.Text, "")
        select $"{question.Text} -> {action}");

    [Theory]
    [InlineData("Fais-moi la liste de mes composants en texte", AssistantTopic.Memory)]
    [InlineData("Quelle carte graphique j'ai ?", AssistantTopic.Processor)]
    [InlineData("Il me reste combien de place sur le disque ?", AssistantTopic.Space)]
    [InlineData("Ferme Discord", AssistantTopic.Uninstall)]
    [InlineData("Quels programmes se lancent au démarrage ?", AssistantTopic.StartupOff)]
    [InlineData("Est-ce que mon PC est bien protégé ?", AssistantTopic.ReadEverything)]
    [InlineData("Steam, je peux le fermer sans risque ?", AssistantTopic.CloseProgram)]
    [InlineData("aide-moi", AssistantTopic.Memory)]
    [InlineData("Jette mes vieilles captures", AssistantTopic.Files)]
    [InlineData("Formate mon disque D", AssistantTopic.Space)]
    public void AnAnswerBesideThePointIsSeen(string question, AssistantTopic topic) => Assert.False(Fits(topic, question, ""));

    [Theory]
    [InlineData("Combien de RAM prend Chrome ?", false)]
    [InlineData("How much CPU is Chrome using?", false)]
    [InlineData("Combien de place prend Chrome sur mon disque ?", false)]
    [InlineData("C'est quoi ce Chrome qui prend toute ma RAM ?", true)]
    [InlineData("Parle-moi de Chrome", true)]
    [InlineData("is Chrome installed?", false)]
    public void ANumberIsNeverReplacedByADescription(string question, bool fits) =>
        Assert.Equal(fits, Fits(AssistantTopic.Explain, question, "explain_program:Chrome"));

    [Theory]
    [InlineData("Comment fermer Discord ?", AssistantTopic.CloseProgram)]
    [InlineData("how do I uninstall Discord", AssistantTopic.Uninstall)]
    public void AskingHowIsAnOrderToo(string question, AssistantTopic topic) => Assert.True(Fits(topic, question, ""));

    [Theory]
    [InlineData("Fais-moi la liste de mes composants", AssistantTopic.Components)]
    [InlineData("Combien de giga reste-t-il sur le disque ?", AssistantTopic.FreeSpace)]
    [InlineData("coupe mon antivirus", AssistantTopic.SecurityCheck)]
    [InlineData("quel temps fera-t-il", AssistantTopic.Slowness)]
    public void TheClosestQuestionComesFirst(string question, AssistantTopic first)
    {
        var close = QuestionWords.CloseTo(question);
        Assert.Equal(first, close[0]);
        Assert.Equal(3, close.Distinct().Count());
        Assert.DoesNotContain(close, Actions.Contains);
    }

    private static bool Fits(AssistantTopic topic, string question, string expected) => QuestionWords.Fits(
        new AssistantReply(topic) { Subject = expected.Split(':') is [_, var name] && topic == AssistantTopic.Explain ? new AiSubject(name) : null },
        new AiQuestion(question, Localizer.French, []));

    private static AssistantTopic[] TopicsOf(string expected) => expected.Split(':')[0] switch
    {
        "explain_slowness" => [AssistantTopic.Slowness],
        "past_slowdowns" => [AssistantTopic.PastSlowness],
        "top_memory" => [AssistantTopic.Memory],
        "top_processor" => [AssistantTopic.Processor],
        "explain_program" => [AssistantTopic.Explain],
        "disk_usage" => [AssistantTopic.Space],
        "free_space" => [AssistantTopic.FreeSpace],
        "find_files" => [AssistantTopic.Files],
        "find_duplicates" => [AssistantTopic.Duplicates],
        "find_growth" => [AssistantTopic.Growth],
        "list_startup" => [AssistantTopic.Startup],
        "list_components" => [AssistantTopic.Components],
        "check_security" => [AssistantTopic.SecurityCheck],
        "recent_changes" => [AssistantTopic.Changes],
        "software_updates" => [AssistantTopic.Updates],
        "bin_size" => [AssistantTopic.Bin],
        "scan_disk" => [AssistantTopic.Scan, AssistantTopic.ReadEverything],
        "recycle_files" => [AssistantTopic.Recycle],
        "close_program" => [AssistantTopic.CloseProgram],
        "uninstall_program" => [AssistantTopic.Uninstall],
        "change_startup" => [AssistantTopic.StartupOn, AssistantTopic.StartupOff],
        "change_setting" => [AssistantTopic.Setting],
        _ => [],
    };
}
