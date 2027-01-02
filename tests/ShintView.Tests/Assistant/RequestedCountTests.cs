using ShintView.Core.Assistant;

namespace ShintView.Tests.Assistant;

public sealed class RequestedCountTests
{
    [Theory]
    [InlineData("Les 2 programmes les plus gourmands en RAM", 2)]
    [InlineData("Donne-moi les cinq logiciels qui prennent le plus de mémoire", 5)]
    [InlineData("top 4 des programmes qui utilisent le processeur", 4)]
    [InlineData("TOP5 ram", 5)]
    [InlineData("les dix-sept plus gros fichiers", 17)]
    [InlineData("une dizaine de programmes", 10)]
    [InlineData("Montre-moi mes 3 plus grosses vidéos", 3)]
    [InlineData("les deux plus gourmands", 2)]
    [InlineData("montre-m'en 7", 7)]
    [InlineData("montre-moi 7", 7)]
    [InlineData("Quel est le seul programme à fermer ?", 1)]
    [InlineData("the two apps that use the most memory", 2)]
    [InlineData("show me a dozen old files", 12)]
    [InlineData("give me the 100 biggest files", 100)]
    [InlineData("the 3 biggest", 3)]
    [InlineData("Quel programme prend le plus de RAM ?", null)]
    [InlineData("un programme prend trop de RAM", null)]
    [InlineData("mon pc est super lent depuis 5 minutes aide moi", null)]
    [InlineData("des fichiers de plus de 80 Go", null)]
    [InlineData("mon processeur est à 90 % à cause de quel programme", null)]
    [InlineData("Windows 11 plus lent que Windows 10 ?", null)]
    [InlineData("Je ne joue plus à Baldur's Gate 3, enlève-le de mon PC", null)]
    [InlineData("Où est mon fichier budget-2024 ?", null)]
    [InlineData("0 programme", null)]
    [InlineData("mon pc neuf rame", null)]
    [InlineData("il prend 2 fois plus de place", null)]
    [InlineData("1 204 512 fichiers", null)]
    [InlineData("", null)]
    public void TheNumberIsReadFromTheQuestion(string question, int? count) => Assert.Equal(count, RequestedCount.In(question));
}
