using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

/// <summary>Checks that the function chosen by the AI speaks about the same thing as the question. A doubt never acts: it only asks again.</summary>
public static class QuestionWords
{
    private const int MostClose = 3;

    private static readonly PlainSearch Slow = new(
        """
        lent* ralenti* rame rames rament ramer ramait ramaient bloqu* fige* freez* frozen stuck plant* bug* lag* slow* crash* accelere* rapide*
        probleme* problem* souci* wrong healthy sante health performance* satur*
        """, "va bien", "va mal", "se passe", "going on", "speed up");

    private static readonly PlainSearch Past = new("earlier hier yesterday avant ago heure heures hour hours tantot", "tout a l heure", "plus tot");

    private static readonly PlainSearch Memory = new("ram memoire* memory gourmand* greed* hog hogs");

    private static readonly PlainSearch Processor = new("processeur* processor* cpu cpus proc ventil* fan fans chauff* souffl* hot heat* gourmand* greed*");

    private static readonly PlainSearch Place = new("place espace space room disque* disk* drive* stockage storage go gigas giga gigs gb");

    private static readonly PlainSearch Filling = new("rempli* fill* plein* full lourd* heavy", "prend tout", "takes up");

    private static readonly PlainSearch Left = new("reste* libre* left free remaining assez enough dispo* available");

    private static readonly PlainSearch Freeing = new("", "free up", "make room");

    private static readonly PlainSearch FileKinds = new(
        """
        fichier* file* video* film* movie* photo* image* picture* archive* zip document* pdf jeu jeux game* dossier* folder* musique* music
        gros grosse* big biggest large* setup
        """);

    private static readonly PlainSearch Twins = new("doubl* dupli* copie* copy copies exemplaire* twice meme* same identi*", "plusieurs fois", "several times");

    private static readonly PlainSearch Growing = new("gross* grandi* augment* grow* grew bigger increas* depuis since lately recemment semaine week", "pris de la place");

    private static readonly PlainSearch Starting = new(
        "demarr* startup start starts boot* allum* launch* lancent autostart",
        "se lance", "se lancer", "se lancent", "s ouvre", "s ouvrir", "s ouvrent", "turn on my", "turns on");

    private static readonly PlainSearch Bin = new("corbeille bin recycle trash poubelle");

    private static readonly PlainSearch Scanning = new("analys* scan* relance* refai* refresh");

    private static readonly PlainSearch Protected = new("protege* protected");

    private static readonly PlainSearch Folders = new("dossier* folder* fichier* file* disque* disk* drive*");

    private static readonly PlainSearch Explaining = new(
        "risque* danger* safe important* utile* useful sert explique* explain", "c est quoi", "what is", "what s", "do i need", "should i", "dois je", "faut il");

    private static readonly PlainSearch Measuring = new("combien pourcentage prend prends prennent utilise utilisent consomme* take takes taking use uses using percent*", "how much");

    private static readonly PlainSearch Deleting = new("supprim* effac* jete* jette* debarrass* vire* enlev* retir* delete* remove* throw erase* nettoy* clean* liber*", "get rid", "free up");

    // Showing the files is not what was asked: the button to recycle them would be missing.
    private static readonly PlainSearch Discarding = new("jete* jette* supprim* efface* debarrass* delete throw", "get rid");

    private static readonly PlainSearch Moving = new("mets mettre met envoie* deplace* move* put send*");

    private static readonly PlainSearch Closing = new("ferm* close* quit* arret* stop* kill* tue tuer eteins eteindre coupe* exit termine*");

    private static readonly PlainSearch Uninstalling = new("desinstall* uninstall* supprim* effac* debarrass* vire* enlev* retir* delete* remove*", "get rid");

    private static readonly PlainSearch Preventing = new(
        "empech* stop* desactiv* disabl* enlev* retir* vire* arret* prevent* remove* coupe* supprim* ote* bloqu* block*",
        "don t", "dont", "ne veux", "veux plus", "veux pas", "turn off", "no longer", "ne doit", "ne plus");

    private static readonly PlainSearch Allowing = new("reactiv* activ* enabl* remet* ajout* add autoris* allow* laiss* let", "turn on", "turn back on");

    private static readonly PlainSearch SettingsOfShintView = new("mode sombre clair* dark light theme son sons sound* alert* bip* widget*");

    private static readonly PlainSearch Parts = new(
        """
        composant* component* materiel hardware piece* part parts spec* config* caracteristique* gpu motherboard processeur* processor* cpu ram memoire
        memory ecran* screen* monitor* batterie* battery fiche machine
        """, "carte graphique", "carte mere", "graphics card", "version de windows", "windows version", "which windows", "quel windows");

    private static readonly PlainSearch Guarding = new("secur* proteg* protec* antivirus virus parefeu firewall defender bitlocker safe hack* pirat*", "pare feu", "anti virus");

    private static readonly PlainSearch Current = new("update* ajour maj", "a jour", "up to date");

    private static readonly PlainSearch Changing = new("chang* nouveau* nouvel* new recent* lately derni* install* different* depuis since hier yesterday modifi* ajout* added histor* happened");

    private static readonly PlainSearch Updating = new("update* upgrade* outdated version* obsolete* perime* maj", "a jour", "mise a jour", "mises a jour", "up to date");

    private static readonly PlainSearch Software = new(
        "programme* program programs logiciel* software appli applis application* app apps jeu jeux game games");

    private static readonly PlainSearch Installed = new("install* possede* own");

    private static readonly PlainSearch Lately = new("chang* nouveau* nouvel* new recent* lately derni* last depuis since hier yesterday semaine week mois month");

    private static readonly PlainSearch Ai = new(
        "ia mistral ministral gemma qwen ollama llm chatbot", "intelligence artificielle", "artificial intelligence", "qui es tu", "who are you", "lm studio",
        "which ai", "what ai", "the ai", "my ai", "this ai", "an ai");

    private static readonly PlainSearch UsingIt = new(
        "gourmand* greed* hog hogs prend* prenne* utilise* consomme* bouffe* mange* use uses using used eat* take takes taking ventil* fan fans chauff*", "fait tourner", "fait travailler");

    private static readonly PlainSearch Health = new("sante health healthy");

    private static readonly PlainSearch Identity = new(
        "marque* brand* maker modele* model models reference* barrette* dimm slot slots emplacement* coeur* core cores thread threads ghz mhz frequence* fabricant* manufacturer");

    private static readonly PlainSearch Owning = new("mon ma mes my", "j ai", "i have");

    // What ShintView never knows, even about a subject that it knows.
    private static readonly PlainSearch Beyond = new(
        """
        prix price* cout* cost* achet* buy internet web google script code poeme poem blague joke mail email serie serial password* meilleur* best better
        conseil* conseille* recommand* recommend* compar* augment* baisse* lower raise overclock* repar* repair* fix temperature* demain tomorrow meteo weather virus
        """, "mot de passe", "mots de passe", "numero de serie");

    // ShintView does none of this.
    private static readonly PlainSearch Foreign = new("imprim* print printing formate* formatte* format formatting reformat* traduis traduire translate envoie* telephon*");

    private static readonly PlainSearch[] Doing = [Deleting, Moving, Closing, Uninstalling, Preventing, Allowing, Scanning];

    private static readonly AssistantTopic[] ReadingTopics =
    [
        AssistantTopic.Slowness, AssistantTopic.PastSlowness, AssistantTopic.Memory, AssistantTopic.Processor, AssistantTopic.Components,
        AssistantTopic.Space, AssistantTopic.FreeSpace, AssistantTopic.SecurityCheck, AssistantTopic.Changes, AssistantTopic.Updates,
        AssistantTopic.Startup, AssistantTopic.Duplicates, AssistantTopic.Growth, AssistantTopic.Bin, AssistantTopic.Applications, AssistantTopic.AiInUse,
    ];

    private static readonly string[] Asking =
        ["quel", "quels", "quelle", "quelles", "qui", "qu", "pourquoi", "combien", "ou", "which", "what", "why", "who", "where"];

    private static readonly PlainSearch Ordering = new(
        "desactiv* disabl* etein* coupe* arret* stop* supprim* desinstall* uninstall* remove* enlev* retir* vire* kill* telecharg* download* installe install", "turn off", "get rid", "shut down");

    // In this order when nothing in the question helps.
    private static readonly (AssistantTopic Topic, PlainSearch[] Words)[] Questions =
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
        if (reply.ActsOnThePc && (Explaining.IsIn(text) || Asking.Contains(text.Split(' ')[0])))
        {
            return false;
        }

        if (Foreign.IsIn(text) && !reply.ActsOnThePc && reply.Topic is not (AssistantTopic.OffTopic or AssistantTopic.Explain))
        {
            return false;
        }

        return reply.Topic switch
        {
            AssistantTopic.Slowness => Slow.IsIn(text) || (Memory.IsIn(text) && Filling.IsIn(text)),
            AssistantTopic.PastSlowness => Slow.IsIn(text) || Past.IsIn(text),
            AssistantTopic.Memory => !IsAboutAPart(text) && Memory.IsIn(text),
            AssistantTopic.Processor => !IsAboutAPart(text) && Processor.IsIn(text),
            AssistantTopic.Explain => Explaining.IsIn(text) ? reply.Subject is null || IsNamed(reply.Subject, question) : IsNamed(reply.Subject, question) && !AsksForANumber(text) && !Installed.IsIn(text),
            AssistantTopic.Space => (Place.IsIn(text) || Filling.IsIn(text)) && !AsksWhatIsLeft(text),
            AssistantTopic.FreeSpace => AsksWhatIsLeft(text),
            AssistantTopic.Files => FileKinds.IsIn(text) && !Discarding.IsIn(text),
            AssistantTopic.Duplicates => Twins.IsIn(text),
            AssistantTopic.Growth => Growing.IsIn(text),
            AssistantTopic.Startup => Starting.IsIn(text),
            AssistantTopic.Bin => Bin.IsIn(text),
            AssistantTopic.Scan => Scanning.IsIn(text),
            AssistantTopic.ReadEverything => Protected.IsIn(text) && Folders.IsIn(text),
            AssistantTopic.Recycle => Deleting.IsIn(text) || (Moving.IsIn(text) && Bin.IsIn(text)),
            AssistantTopic.CloseProgram => Closing.IsIn(text) && !Starting.IsIn(text),
            AssistantTopic.Uninstall => Uninstalling.IsIn(text) && !Starting.IsIn(text),
            AssistantTopic.StartupOff => Starting.IsIn(text) && Preventing.IsIn(text),
            AssistantTopic.StartupOn => Starting.IsIn(text) && Allowing.IsIn(text) && !Preventing.IsIn(text),
            AssistantTopic.Setting => SettingsOfShintView.IsIn(text),
            AssistantTopic.Components => Parts.IsIn(text) || AskedParts.In(question.Text).Count > 0,
            AssistantTopic.Applications => Installed.IsIn(text) || (Software.IsIn(text) && !UsingIt.IsIn(text) && !Starting.IsIn(text) && !Explaining.IsIn(text)),
            AssistantTopic.AiInUse => Ai.IsIn(text),
            AssistantTopic.SecurityCheck => Guarding.IsIn(text) || (Current.IsIn(text) && PlainWords.Contains(text, "windows")),
            AssistantTopic.Changes => Changing.IsIn(text),
            AssistantTopic.Updates => Updating.IsIn(text),
            _ => true,
        };
    }

    // "What brand is my RAM" is about the part, not about what programs use.
    private static bool IsAboutAPart(string text) =>
        !UsingIt.IsIn(text) && !Software.IsIn(text) && (Identity.IsIn(text) || (Owning.IsIn(text) && !Measuring.IsIn(text) && !Left.IsIn(text) && !Filling.IsIn(text) && !Slow.IsIn(text)));

    /// <summary>The known subjects of a question, for the functions that only read.</summary>
    public static IReadOnlyList<AssistantTopic> TopicsOf(string question)
    {
        var text = PlainWords.Of(question);
        var asked = new AiQuestion(question, "", []);
        var found = ReadingTopics.Where(topic => Fits(new AssistantReply(topic), asked)).ToHashSet();
        var parts = AskedParts.In(question);
        if (found.Contains(AssistantTopic.Components))
        {
            // "Memory" is a part of the PC, and also what programs use.
            found.ExceptWith(UsingIt.IsIn(text) || Software.IsIn(text)
                ? found.Overlaps([AssistantTopic.Memory, AssistantTopic.Processor]) ? [AssistantTopic.Components] : []
                : [AssistantTopic.Memory, AssistantTopic.Processor]);
            found.ExceptWith(parts.Contains(AskedPart.Drives) ? [AssistantTopic.Space] : []);
            found.ExceptWith(parts.Count > 0 && Health.IsIn(text) ? [AssistantTopic.Slowness] : []);
            found.ExceptWith(parts.Count > 0 ? [AssistantTopic.Updates] : []);
            found.ExceptWith(parts.Contains(AskedPart.Restart) ? [AssistantTopic.Startup, AssistantTopic.Changes, AssistantTopic.Growth] : []);
        }

        found.ExceptWith(found.Contains(AssistantTopic.Bin) ? [AssistantTopic.Space] : []);
        found.ExceptWith(Slow.IsIn(text) && Past.IsIn(text) ? [AssistantTopic.Slowness] : [AssistantTopic.PastSlowness]);
        found.ExceptWith(Installed.IsIn(text) && !Lately.IsIn(text) ? [AssistantTopic.Changes] : []);
        found.ExceptWith(found.Count > 1 ? [AssistantTopic.Applications] : []);
        return [.. ReadingTopics.Where(found.Contains)];
    }

    /// <summary>The subject of a question when there is no doubt at all, for the day when the AI does not know. Never an action.</summary>
    public static AssistantTopic? ClearTopicOf(string question)
    {
        var text = PlainWords.Of(question);
        return !Beyond.IsIn(text) && !Foreign.IsIn(text) && !Doing.Any(words => words.IsIn(text)) && QuestionParts.IsARequestToRead(question)
            && TopicsOf(question) is [var only] && (!FileKinds.IsIn(text) || only is AssistantTopic.Duplicates or AssistantTopic.Applications)
                ? only
                : null;
    }

    /// <summary>Whether a question names what ShintView never knows, as the weather or a price.</summary>
    public static bool IsBeyond(string question) => Beyond.IsIn(PlainWords.Of(question));

    public static bool IsAnOrder(string question) => Ordering.IsIn(PlainWords.Of(question));

    public static IReadOnlyList<AssistantTopic> CloseTo(string question)
    {
        var text = PlainWords.Of(question);
        return [.. Questions.OrderByDescending(one => one.Words.Sum(words => words.CountIn(text))).Take(MostClose).Select(one => one.Topic)];
    }

    private static bool AsksWhatIsLeft(string text) => Place.IsIn(text) && Left.IsIn(text) && !Freeing.IsIn(text);

    private static bool AsksForANumber(string text) => Measuring.IsIn(text) && (Memory.IsIn(text) || Processor.IsIn(text) || Place.IsIn(text));

    private static bool IsNamed(AiSubject? subject, AiQuestion question)
    {
        var asked = ProgramNames.WordsOf(question.Text);
        return subject is not null && ProgramNames.WordsOf(subject.Name).Any(word => asked.Any(other => ProgramNames.IsSame(word, other)));
    }
}
