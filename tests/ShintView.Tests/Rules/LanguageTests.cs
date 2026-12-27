using System.Text.RegularExpressions;
using ShintView.Core.Alerts;
using ShintView.Core.Disk;
using ShintView.Core.Languages;
using ShintView.Tests.Samples;

namespace ShintView.Tests.Rules;

public sealed partial class LanguageTests
{
    private static readonly string[] Endings = [".any", ".short", ".note", ".title", ".cause", ".advice"];
    private static readonly string[] CheckEndings = [".name", ".good", ".watch", ".why", ".todo"];

    private static readonly Dictionary<string, string> English = Localizer.Load(Localizer.English);
    private static readonly Dictionary<string, string> French = Localizer.Load(Localizer.French);

    [Fact]
    public void BothLanguagesHaveTheSameTexts() => Assert.Equal(English.Keys.Order(), French.Keys.Order());

    [Fact]
    public void BothLanguagesHaveTheSameBlanks() => Assert.All(English, text =>
        Assert.Equal(Blanks(text.Value), Blanks(French[text.Key])));

    [Fact]
    public void NoTextIsEmpty() => Assert.All(English.Values.Concat(French.Values), text =>
        Assert.False(string.IsNullOrWhiteSpace(text)));

    [Fact]
    public void EveryTextAskedByTheScreensExists()
    {
        var asked = Repository.SourceFiles
            .SelectMany(file => AskedKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
        Assert.True(asked.Count > 100);
        Assert.All(asked, key => Assert.Contains(key, English.Keys));
        Assert.All(KnownFolders.TextKeys, key => Assert.Contains(key, English.Keys));
    }

    [Fact]
    public void EveryTextIsUsed()
    {
        var code = string.Concat(Repository.SourceFiles.Select(File.ReadAllText));
        var unused = English.Keys.Where(key =>
            !key.StartsWith("diagnosis.", StringComparison.Ordinal)
            && !code.Contains($"\"{WithoutEnding(key)}\"", StringComparison.Ordinal)
            && !code.Contains($"{{t:Tr {key}}}", StringComparison.Ordinal));
        Assert.Empty(unused);
    }

    [Fact]
    public void EveryDiagnosisHasItsFourSentences()
    {
        Assert.Equal(25, RuleEngine.Messages.Count);
        Assert.All(RuleEngine.Messages, message => Assert.All(
            (string[])["title", "cause", "advice", "short"],
            part => Assert.Contains($"diagnosis.{message}.{part}", English.Keys)));
    }

    [Theory]
    [InlineData(0, "0 bytes", "0 octets")]
    [InlineData(1L << 20, "1 MB", "1 Mo")]
    [InlineData(1536L << 20, "1.5 GB", "1,5 Go")]
    [InlineData(395L << 30, "395 GB", "395 Go")]
    [InlineData(2L << 40, "2 TB", "2 To")]
    public void SizesFollowTheLanguage(long bytes, string english, string french)
    {
        Assert.Equal(english, Readable(new Formatter(new Localizer(Localizer.English)).Size(bytes)));
        Assert.Equal(french, Readable(new Formatter(new Localizer(Localizer.French)).Size(bytes)));
    }

    [Fact]
    public void SmallSharesAreNeverShownAsZero()
    {
        var format = new Formatter(new Localizer());
        Assert.Equal("< 1%", format.SmallPercent(0.2));
        Assert.Equal("0%", format.SmallPercent(0));
    }

    [Fact]
    public void AnUnknownLanguageBecomesEnglish() => Assert.Equal(Localizer.English, new Localizer("xx").Language);

    private static string Readable(string text) => text.Replace('\u00A0', ' ');

    private static string WithoutEnding(string key) =>
        (key.StartsWith("check.", StringComparison.Ordinal) ? CheckEndings : Endings).FirstOrDefault(ending => key.EndsWith(ending, StringComparison.Ordinal)) is { } found
        && !English.Keys.Any(other => other == key && IsWritten(other))
            ? key[..^found.Length]
            : key;

    private static bool IsWritten(string key) => Repository.SourceFiles.Any(file =>
        File.ReadAllText(file) is var code
        && (code.Contains($"\"{key}\"", StringComparison.Ordinal) || code.Contains($"{{t:Tr {key}}}", StringComparison.Ordinal)));

    private static IEnumerable<string> Blanks(string text) => Blank().Matches(text).Select(match => match.Value).Order();

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex Blank();

    [GeneratedRegex(@"(?:\{t:Tr |Text\[""|LiveText\(""|Text\.Format\(\s*"")([\w.]+)(?:\}|"")")]
    private static partial Regex AskedKey();
}
