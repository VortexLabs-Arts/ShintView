using System.Text.Json;
using ShintView.Core.Assistant;

namespace ShintView.Tests.Assistant;

public sealed class QuestionPartsTests
{
    private const string Exact = "donne-moi le modèle et la marque de mon CPU, et fais-moi après une liste de mes composants";

    [Theory]
    [InlineData(Exact, "donne-moi le modèle et la marque de mon CPU", "fais-moi après une liste de mes composants")]
    [InlineData("quels programmes prennent le plus de ram et de cpu ?", "quels programmes prennent le plus de ram", "quels programmes prennent le plus de cpu")]
    [InlineData("What's my CPU and how much free space do I have left?", "What's my CPU", "how much free space do I have left")]
    [InlineData("montre la corbeille, mes doublons et la place libre", "montre la corbeille", "mes doublons", "la place libre")]
    [InlineData("Ferme Discord puis dis-moi combien de place il me reste", "Ferme Discord", "dis-moi combien de place il me reste")]
    [InlineData("donne moi mon cpu et la météo de demain", "donne moi mon cpu", "la météo de demain")]
    [InlineData("donne moi mon processeur puis raconte moi une blague", "donne moi mon processeur", "raconte moi une blague")]
    [InlineData("mon pc est lent ? et quels logiciels se lancent au demarrage", "mon pc est lent", "quels logiciels se lancent au demarrage")]
    [InlineData("ferme Steam et ferme Discord", "ferme Steam", "ferme Discord")]
    public void EachRequestIsReadInItsOrder(string question, params string[] parts) => Assert.Equal(parts, QuestionParts.Of(question));

    [Theory]
    [InlineData("marque de ma ram et de ma carte graphique")]
    [InlineData("donne-moi mon processeur, ma ram, ma carte graphique et mon écran")]
    [InlineData("supprime mes vieilles vidéos et les photos")]
    [InlineData("trouve mes doublons et supprime-les")]
    [InlineData("c'est quoi Discord et à quoi il sert")]
    [InlineData("quel est le modèle et la marque de mon processeur")]
    [InlineData("et")]
    [InlineData(", ; ?")]
    public void ADoubtNeverCuts(string question) => Assert.Equal([question], QuestionParts.Of(question));

    [Fact]
    public void TheKnownDetailsAreCutAsExpected()
    {
        foreach (var known in JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assistant", "questions-details.json"))).RootElement.EnumerateArray())
        {
            var question = known.GetProperty("question").GetString()!;
            var parts = QuestionParts.Of(question);
            Assert.Equal((question, known.GetProperty("expected").GetArrayLength()), (question, parts.Count));
            foreach (var (part, expected) in parts.Zip(known.GetProperty("expected").EnumerateArray().Select(one => one.GetString()!.Split(':'))))
            {
                Assert.Equal((part, string.Join(':', expected[0] == "list_components" ? expected[1..] : [])), (part, string.Join(':', expected[0] == "list_components" ? AskedParts.In(part) : [])));
            }
        }
    }

    [Theory]
    [InlineData("questions.json")]
    [InlineData("questions-nouvelles.json")]
    [InlineData("questions-programmes.json")]
    [InlineData("questions-reservees.json")]
    public void AQuestionThatWorkedStaysWhole(string file)
    {
        var known = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assistant", file))).RootElement.EnumerateArray()
            .Select(one => one.GetProperty("question").GetString()!).ToArray();
        Assert.Equal(0, known.Count(question => QuestionParts.Of(question).Count > 1));
    }

    [Theory]
    [InlineData("questions.json")]
    [InlineData("questions-nouvelles.json")]
    [InlineData("questions-reservees.json")]
    public void AQuestionOutsideOfShintViewHasNoClearSubject(string file)
    {
        var outside = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assistant", file))).RootElement.EnumerateArray()
            .Where(one => one.GetProperty("expected").EnumerateArray().Any(expected => expected.GetString() == "other_request"))
            .Select(one => one.GetProperty("question").GetString()!).ToArray();
        Assert.NotEmpty(outside);
        Assert.Equal(0, outside.Count(question => QuestionWords.ClearTopicOf(question) is not null));
    }

    [Theory]
    [InlineData(Exact, AssistantTopic.Components)]
    [InlineData("quelle est la marque de ma ram ?", AssistantTopic.Components)]
    [InlineData("quel programme utilise le plus de ram ?", AssistantTopic.Memory)]
    [InlineData("quel est le prix d'un processeur ?", null)]
    [InlineData("supprime mes fichiers en double", null)]
    public void OnlyAClearSubjectReplacesTheAi(string question, AssistantTopic? topic) => Assert.Equal(topic, QuestionWords.ClearTopicOf(question));

    [Theory]
    [InlineData("marque et modele de mon processeur", new[] { AskedPart.Processor })]
    [InlineData("version du BIOS de ma carte mère", new[] { AskedPart.Bios, AskedPart.Board })]
    [InlineData("quelle alimentation j'ai ? alim", new[] { AskedPart.Supply })]
    [InlineData("quel est le mode d'alimentation", new[] { AskedPart.Power })]
    [InlineData("are my drivers ok", new[] { AskedPart.Drivers })]
    [InlineData("la liste de mes composants, avec la ram", new AskedPart[0])]
    public void ThePartsOfAQuestionAreFound(string question, AskedPart[] parts) => Assert.Equal(parts, AskedParts.In(question));
}
