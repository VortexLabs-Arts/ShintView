using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

/// <summary>Checks that the function chosen by the AI speaks about the same thing as the question. A doubt never acts: it only asks again.</summary>
public static class QuestionWords
{
    private const int MostClose = 3;

    private static readonly Words Slow = new(
        """
        lent* ralenti* rame rames rament ramer ramait ramaient bloqu* fige* freez* frozen stuck plant* bug* lag* slow* crash* accelere* rapide*
        probleme* problem* souci* wrong healthy sante health performance* satur*
        """, "va bien", "va mal", "se passe", "going on", "speed up");

    private static readonly Words Past = new("earlier hier yesterday avant ago heure heures hour hours tantot", "tout a l heure", "plus tot");

    private static readonly Words Memory = new("ram memoire* memory gourmand* greed* hog hogs");

    private static readonly Words Processor = new("processeur* processor* cpu cpus proc ventil* fan fans chauff* souffl* hot heat* gourmand* greed*");

    private static readonly Words Place = new("place espace space room disque* disk* drive* stockage storage go gigas giga gigs gb");

    private static readonly Words Filling = new("rempli* fill* plein* full lourd* heavy", "prend tout", "takes up");

    private static readonly Words Left = new("reste* libre* left free remaining assez enough dispo* available");

    private static readonly Words Freeing = new("", "free up", "make room");

    private static readonly Words FileKinds = new(
        """
        fichier* file* video* film* movie* photo* image* picture* archive* zip document* pdf jeu jeux game* dossier* folder* musique* music
        gros grosse* big biggest large* setup
        """);

    private static readonly Words Twins = new("doubl* dupli* copie* copy copies exemplaire* twice meme* same identi*", "plusieurs fois", "several times");

    private static readonly Words Growing = new("gross* grandi* augment* grow* grew bigger increas* depuis since lately recemment semaine week", "pris de la place");

    private static readonly Words Starting = new(
        "demarr* startup start starts boot* allum* launch* lancent autostart",
        "se lance", "se lancer", "se lancent", "s ouvre", "s ouvrir", "s ouvrent", "turn on my", "turns on");

    private static readonly Words Bin = new("corbeille bin recycle trash poubelle");

    private static readonly Words Scanning = new("analys* scan* relance* refai* refresh");

    private static readonly Words Protected = new("protege* protected");

    private static readonly Words Folders = new("dossier* folder* fichier* file* disque* disk* drive*");

    private static readonly Words Explaining = new(
        "risque* danger* safe important* utile* useful sert explique* explain", "c est quoi", "what is", "what s", "do i need", "should i", "dois je", "faut il");

    private static readonly Words Measuring = new("combien pourcentage prend prends prennent utilise utilisent consomme* take takes taking use uses using percent*", "how much");

    private static readonly Words Deleting = new("supprim* effac* jete* jette* debarrass* vire* enlev* retir* delete* remove* throw erase* nettoy* clean* liber*", "get rid", "free up");

    // Showing the files is not what was asked: the button to recycle them would be missing.
    private static readonly Words Discarding = new("jete* jette* supprim* efface* debarrass* delete throw", "get rid");

    private static readonly Words Moving = new("mets mettre met envoie* deplace* move* put send*");

    private static readonly Words Closing = new("ferm* close* quit* arret* stop* kill* tue tuer eteins eteindre coupe* exit termine*");

    private static readonly Words Uninstalling = new("desinstall* uninstall* supprim* effac* debarrass* vire* enlev* retir* delete* remove*", "get rid");

    private static readonly Words Preventing = new(
        "empech* stop* desactiv* disabl* enlev* retir* vire* arret* prevent* remove* coupe* supprim* ote* bloqu* block*",
        "don t", "dont", "ne veux", "veux plus", "veux pas", "turn off", "no longer", "ne doit", "ne plus");

    private static readonly Words Allowing = new("reactiv* activ* enabl* remet* ajout* add autoris* allow* laiss* let", "turn on", "turn back on");

    private static readonly Words SettingsOfShintView = new("mode sombre clair* dark light theme son sons sound* alert* bip* widget*");

    private static readonly Words Parts = new(
        """
        composant* component* materiel hardware piece* part parts spec* config* caracteristique* gpu motherboard processeur* processor* cpu ram memoire
        memory ecran* screen* monitor* batterie* battery fiche machine
        """, "carte graphique", "carte mere", "graphics card", "version de windows", "windows version", "which windows", "quel windows");

    private static readonly Words Guarding = new("secur* proteg* protec* antivirus virus parefeu firewall defender bitlocker safe hack* pirat*", "pare feu", "anti virus");

    private static readonly Words Current = new("update* ajour maj", "a jour", "up to date");

    private static readonly Words Changing = new("chang* nouveau* nouvel* new recent* lately derni* install* different* depuis since hier yesterday modifi* ajout* added histor* happened");

    private static readonly Words Updating = new("update* upgrade* outdated version* obsolete* perime* maj", "a jour", "mise a jour", "mises a jour", "up to date");

    // ShintView does none of this.
    private static readonly Words Foreign = new("imprim* print printing formate* formatte* format formatting reformat* traduis traduire translate envoie* telephon*");

    private static readonly string[] Asking =
        ["quel", "quels", "quelle", "quelles", "qui", "qu", "pourquoi", "combien", "ou", "which", "what", "why", "who", "where"];

    private static readonly Words Ordering = new(
        "desactiv* disabl* etein* coupe* arret* stop* supprim* desinstall* uninstall* remove* enlev* retir* vire* kill* telecharg* download* installe install", "turn off", "get rid", "shut down");

    // In this order when nothing in the question helps.
    private static readonly (AssistantTopic Topic, Words[] Words)[] Questions =
    [
        (AssistantTopic.Slowness, [Slow]),
        (AssistantTopic.Space, [Place, Filling]),
        (AssistantTopic.Memory, [Memory]),
        (AssistantTopic.Processor, [Processor]),
        (AssistantTopic.Components, [Parts]),
        (AssistantTopic.FreeSpace, [Place, Left]),
        (AssistantTopic.SecurityCheck, [Guarding]),
        (AssistantTopic.Changes, [Changing]),
        (AssistantTopic.Updates, [Updating]),
        (AssistantTopic.Startup, [Starting]),
        (AssistantTopic.OldFiles, [FileKinds]),
        (AssistantTopic.Duplicates, [Twins]),
        (AssistantTopic.Growth, [Growing]),
        (AssistantTopic.Bin, [Bin]),
        (AssistantTopic.PastSlowness, [Past]),
    ];

    public static bool Fits(AssistantReply reply, AiQuestion question)
    {
        var text = PlainWords.Of(question.Text);
        if (reply.ActsOnThePc && (Explaining.AreIn(text) || Asking.Contains(text.Split(' ')[0])))
        {
            return false;
        }

        if (Foreign.AreIn(text) && !reply.ActsOnThePc && reply.Topic is not (AssistantTopic.OffTopic or AssistantTopic.Explain))
        {
            return false;
        }

        return reply.Topic switch
        {
            AssistantTopic.Slowness => Slow.AreIn(text) || (Memory.AreIn(text) && Filling.AreIn(text)),
            AssistantTopic.PastSlowness => Slow.AreIn(text) || Past.AreIn(text),
            AssistantTopic.Memory => Memory.AreIn(text),
            AssistantTopic.Processor => Processor.AreIn(text),
            AssistantTopic.Explain => Explaining.AreIn(text) ? reply.Subject is null || IsNamed(reply.Subject, question) : IsNamed(reply.Subject, question) && !AsksForANumber(text),
            AssistantTopic.Space => (Place.AreIn(text) || Filling.AreIn(text)) && !AsksWhatIsLeft(text),
            AssistantTopic.FreeSpace => AsksWhatIsLeft(text),
            AssistantTopic.Files => FileKinds.AreIn(text) && !Discarding.AreIn(text),
            AssistantTopic.Duplicates => Twins.AreIn(text),
            AssistantTopic.Growth => Growing.AreIn(text),
            AssistantTopic.Startup => Starting.AreIn(text),
            AssistantTopic.Bin => Bin.AreIn(text),
            AssistantTopic.Scan => Scanning.AreIn(text),
            AssistantTopic.ReadEverything => Protected.AreIn(text) && Folders.AreIn(text),
            AssistantTopic.Recycle => Deleting.AreIn(text) || (Moving.AreIn(text) && Bin.AreIn(text)),
            AssistantTopic.CloseProgram => Closing.AreIn(text) && !Starting.AreIn(text),
            AssistantTopic.Uninstall => Uninstalling.AreIn(text) && !Starting.AreIn(text),
            AssistantTopic.StartupOff => Starting.AreIn(text) && Preventing.AreIn(text),
            AssistantTopic.StartupOn => Starting.AreIn(text) && Allowing.AreIn(text) && !Preventing.AreIn(text),
            AssistantTopic.Setting => SettingsOfShintView.AreIn(text),
            AssistantTopic.Components => Parts.AreIn(text),
            AssistantTopic.SecurityCheck => Guarding.AreIn(text) || (Current.AreIn(text) && PlainWords.Contains(text, "windows")),
            AssistantTopic.Changes => Changing.AreIn(text),
            AssistantTopic.Updates => Updating.AreIn(text),
            _ => true,
        };
    }

    public static bool IsAnOrder(string question) => Ordering.AreIn(PlainWords.Of(question));

    public static IReadOnlyList<AssistantTopic> CloseTo(string question)
    {
        var text = PlainWords.Of(question);
        return [.. Questions.OrderByDescending(one => one.Words.Sum(words => words.CountIn(text))).Take(MostClose).Select(one => one.Topic)];
    }

    private static bool AsksWhatIsLeft(string text) => Place.AreIn(text) && Left.AreIn(text) && !Freeing.AreIn(text);

    private static bool AsksForANumber(string text) => Measuring.AreIn(text) && (Memory.AreIn(text) || Processor.AreIn(text) || Place.AreIn(text));

    private static bool IsNamed(AiSubject? subject, AiQuestion question)
    {
        var asked = ProgramNames.WordsOf(question.Text);
        return subject is not null && ProgramNames.WordsOf(subject.Name).Any(word => asked.Any(other => ProgramNames.IsSame(word, other)));
    }

    // "chang*" stands for every word that starts so.
    private sealed class Words(string words, params string[] expressions)
    {
        private readonly string[] _searched =
        [
            .. words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Concat(expressions)
                .Select(word => word.EndsWith('*') ? $" {word[..^1]}" : $" {word} "),
        ];

        public bool AreIn(string text) => CountIn(text) > 0;

        public int CountIn(string text) => _searched.Count(word => $" {text} ".Contains(word, StringComparison.Ordinal));
    }
}
