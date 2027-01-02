using ShintView.App.Theme;
using ShintView.Core.Assistant;
using ShintView.Core.Disk;
using ShintView.Core.Languages;
using ShintView.Core.Programs;
using ShintView.Core.Services;

namespace ShintView.Tests.Samples;

public sealed class SampleAi : ILocalAi
{
    private const long Gigabyte = 1L << 30;

    public static LocalModel Ministral { get; } = SuggestedAi.All[0].Model;

    public static LocalModel Qwen { get; } = new(
        "qwen3.5-4b", "Qwen3.5 4B", AiSoftware.LmStudio, (long)(3.4 * Gigabyte), 6 * Gigabyte) { IsLoaded = true };

    public static LocalModel Llama { get; } = new("llama3.1:8b", "Llama 3.1 8B", AiSoftware.Ollama, (long)(4.9 * Gigabyte), 8 * Gigabyte);

    public static LocalModel Mistral { get; } = new("mistral-small:24b", "Mistral Small 24B", AiSoftware.Ollama, 14 * Gigabyte, 18 * Gigabyte);

    public static LocalModel Online { get; } = new("gpt-oss:120b-cloud", "gpt-oss 120B cloud", AiSoftware.Ollama, 0, 0) { Problem = AiProblem.Online };

    public static LocalModel WithoutTools { get; } = new("gemma3:1b", "Gemma 3 1B", AiSoftware.Ollama, Gigabyte, 2 * Gigabyte) { Problem = AiProblem.NoTools };

    public static AiSearch Nothing { get; } = Found(SoftwareState.Missing, SoftwareState.Missing);

    public static AiSearch OnlySoftware { get; } = Found(SoftwareState.Running, SoftwareState.Missing);

    public static AiSearch One { get; } = Found(SoftwareState.Running, SoftwareState.Missing, Ministral);

    public static AiSearch Loaded { get; } = Found(SoftwareState.Running, SoftwareState.Missing, Ministral with { IsLoaded = true });

    public static AiSearch Several { get; } = Found(
        SoftwareState.Running, SoftwareState.Running, Ministral, Llama, Qwen, Mistral, Online, WithoutTools);

    public static AiSearch Closed { get; } = Found(SoftwareState.Closed, SoftwareState.Closed) with { LoneFiles = ["Mistral-7B-Instruct-Q4.gguf"] };

    public static AiSearch BionicClosed { get; } = new(
        [new(AiSoftware.Ollama, SoftwareState.Missing), new(AiSoftware.LmStudio, SoftwareState.Missing), new(AiSoftware.Bionic, SoftwareState.Closed)],
        [
            new("muse", "Muse Glimmer 30B", AiSoftware.Bionic, 18 * Gigabyte, 21 * Gigabyte) { Problem = AiProblem.SoftwareClosed },
            new("qwen", "Qwen4 4B", AiSoftware.Bionic, (long)(2.7 * Gigabyte), 4 * Gigabyte) { Problem = AiProblem.SoftwareClosed },
        ],
        []);

    public static AiSearch OnlyJan { get; } = new(
        [new(AiSoftware.Ollama, SoftwareState.Missing), new(AiSoftware.LmStudio, SoftwareState.Missing), new(AiSoftware.Jan, SoftwareState.Unused)],
        [new("jan", "Jan V4 4B", AiSoftware.Jan, (long)(2.6 * Gigabyte), 4 * Gigabyte) { Problem = AiProblem.SoftwareUnused }],
        []);

    public static AiSearch BothOpen { get; } = new(
        [new(AiSoftware.Ollama, SoftwareState.Missing), new(AiSoftware.LmStudio, SoftwareState.Running), new(AiSoftware.Bionic, SoftwareState.Running)],
        [Qwen with { Problem = AiProblem.NotProvenLocal }],
        []);

    public AiSearch Search { get; set; } = Nothing;

    public AiSearch? SearchOnceOpened { get; set; }

    public TaskCompletionSource? PendingSearch { get; set; }

    public TaskCompletionSource? PendingTrial { get; set; }

    public TaskCompletionSource? PendingReply { get; set; }

    public TaskCompletionSource<AiInstall>? PendingInstall { get; set; }

    public IProgress<double>? Progress { get; private set; }

    public AiTrial Trial { get; set; }

    public AssistantReply? Reply { get; set; }

    public Func<AiQuestion, AssistantReply>? Decide { get; set; }

    public AiSentence? Sentence { get; set; }

    public TaskCompletionSource? PendingSentence { get; set; }

    public IReadOnlyList<AiSubject> Subjects { get; private set; } = [];

    public List<LocalModel> Released { get; } = [];

    public AiFacts? Facts { get; private set; }

    public bool AnswersNothing { get; set; }

    public long FreeSpace { get; set; } = 81 * Gigabyte;

    public TimeSpan Pace { get; set; }

    public List<string> Asked { get; } = [];

    public List<string?> Addresses { get; } = [];

    public List<AiSoftware> Installed { get; } = [];

    public List<SuggestedAi> Suggested { get; } = [];

    public IReadOnlyList<SuggestedAi> Suggestions { get; set; } = SuggestedAi.All;

    public async Task<AiSearch> FindAsync(string? address, CancellationToken cancellation)
    {
        Addresses.Add(address);
        await WaitAsync(PendingSearch, cancellation);
        return Search;
    }

    public Task<bool> OpenAsync(AiSoftware software)
    {
        Search = SearchOnceOpened ?? Search;
        return Task.FromResult(SearchOnceOpened is not null);
    }

    public long FreeSpaceFor(AiSoftware software) => FreeSpace;

    public async Task<AiTrial> TryAsync(LocalModel model, CancellationToken cancellation)
    {
        await WaitAsync(PendingTrial, cancellation);
        return Trial;
    }

    public async Task<AssistantReply?> AskAsync(LocalModel model, AiQuestion question, CancellationToken cancellation)
    {
        Asked.Add(question.Text);
        Facts = null;
        Subjects = question.Subjects;
        await WaitAsync(PendingReply, cancellation);
        return AnswersNothing ? null : Decide?.Invoke(question) ?? Reply ?? Guess(question);
    }

    public async Task<AiSentence> SayAsync(LocalModel model, AssistantReply reply, AiFacts facts, CancellationToken cancellation)
    {
        Facts = facts;
        await WaitAsync(PendingSentence, cancellation);
        return Sentence ?? (reply.Topic != AssistantTopic.Memory || facts.Rows.Count < 2 ? AiSentence.None : new AiSentence(
            Texts.Current.Language == Localizer.French ? "Voici les programmes qui prennent le plus de mémoire." : "Here are the programs that use the most memory.",
            WasRemoved: false));
    }

    public Task ReleaseAsync(LocalModel model)
    {
        Released.Add(model);
        return Task.CompletedTask;
    }

    public async Task<AiInstall> InstallAsync(
        SuggestedAi suggestion, AiSoftware software, IProgress<double> progress, CancellationToken cancellation)
    {
        Installed.Add(software);
        Suggested.Add(suggestion);
        Progress = progress;
        if (PendingInstall is { } pending)
        {
            var result = await pending.Task.WaitAsync(cancellation);
            Search = result == AiInstall.Done ? One : Search;
            return result;
        }

        for (var percent = 0; percent < 100 && Pace > TimeSpan.Zero; percent += 4)
        {
            progress.Report(percent);
            await Task.Delay(Pace / 5, cancellation);
        }

        Search = One;
        return AiInstall.Done;
    }

    private static AiSearch Found(SoftwareState ollama, SoftwareState studio, params LocalModel[] models) =>
        new([new(AiSoftware.Ollama, ollama), new(AiSoftware.LmStudio, studio)], models, []);

    private static AssistantReply Guess(AiQuestion asked)
    {
        var question = asked.Text;
        (string Word, AssistantTopic Topic)[] words =
        [
            ("corbeille", AssistantTopic.Recycle), ("supprime", AssistantTopic.Recycle), ("efface", AssistantTopic.Recycle),
            ("delete", AssistantTopic.Recycle), ("recycle", AssistantTopic.Recycle),
            ("ferme", AssistantTopic.CloseProgram), ("close", AssistantTopic.CloseProgram),
            ("double", AssistantTopic.Duplicates), ("doublon", AssistantTopic.Duplicates), ("duplicate", AssistantTopic.Duplicates),
            ("grossi", AssistantTopic.Growth), ("grown", AssistantTopic.Growth),
            ("ancien", AssistantTopic.OldFiles), ("vieux", AssistantTopic.OldFiles), ("old", AssistantTopic.OldFiles),
            ("place", AssistantTopic.Space), ("disque", AssistantTopic.Space), ("space", AssistantTopic.Space), ("disk", AssistantTopic.Space),
            ("démarr", AssistantTopic.Startup), ("start", AssistantTopic.Startup),
            ("processeur", AssistantTopic.Processor), ("processor", AssistantTopic.Processor),
            ("ram", AssistantTopic.Memory), ("mémoire", AssistantTopic.Memory), ("memory", AssistantTopic.Memory),
            ("lent", AssistantTopic.Slowness), ("slow", AssistantTopic.Slowness), ("bloqu", AssistantTopic.Slowness),
        ];
        var topic = question.Contains("rame", StringComparison.OrdinalIgnoreCase)
            ? AssistantTopic.Slowness
            : words.FirstOrDefault(word => question.Contains(word.Word, StringComparison.OrdinalIgnoreCase)) is { Word: not null } found
                ? found.Topic
                : AssistantTopic.OffTopic;
        return new AssistantReply(SecuritySoftware.IsNamedIn(question) && topic is (AssistantTopic.OffTopic or AssistantTopic.CloseProgram) ? AssistantTopic.Security : topic)
        {
            Subject = asked.Subjects.FirstOrDefault(subject => subject.Name.Split(' ').Any(word => question.Contains(word, StringComparison.OrdinalIgnoreCase))),
            Files = topic != AssistantTopic.Recycle ? null : new FileSearch(
                question.Contains("vid", StringComparison.OrdinalIgnoreCase) ? FileCategory.Videos : null,
                IsOld: true,
                question.Split(' ').FirstOrDefault(word => word.Contains('.', StringComparison.Ordinal))),
        };
    }

    private async Task WaitAsync(TaskCompletionSource? pending, CancellationToken cancellation)
    {
        if (pending is not null)
        {
            await pending.Task.WaitAsync(cancellation);
        }
        else if (Pace > TimeSpan.Zero)
        {
            await Task.Delay(Pace, cancellation);
        }
    }
}

public sealed class SampleStartup : IStartupPrograms
{
    public List<StartupEntry> Entries { get; } =
    [
        new("steam", "Steam", "Valve Corporation", true) { ProgramId = "steam" },
        new("discord", "Discord", "Discord Inc.", true) { ProgramId = "discord" },
        new("onedrive", "Microsoft OneDrive", "Microsoft Corporation", true) { ProgramId = "onedrive", Caution = StartupCaution.Sync },
        new("logitech", "Logitech G HUB", "Logitech", true) { Caution = StartupCaution.Device },
        new("security", "Windows Security notification icon", "Microsoft Corporation", true)
        {
            IsManagedByWindows = true, Caution = StartupCaution.Security,
        },
        new("spotify", "Spotify", "Spotify AB", false) { ProgramId = "spotify" },
        new("astrohelper", "AstroHelper", null, true) { ProgramId = "astrohelper" },
    ];

    public List<StartupApplication> Installed { get; } =
    [
        App("Mozilla Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", "Mozilla Corporation"),
        App("VLC media player", @"C:\Program Files\VideoLAN\VLC\vlc.exe", "VideoLAN"),
        App("VLC media player skinned", @"C:\Program Files\VideoLAN\VLC\vlc.exe", "VideoLAN") with { Arguments = "-Iskins" },
        App("Uninstall VLC", @"C:\Program Files\VideoLAN\VLC\uninstall.exe", "VideoLAN"),
        App("Audacity", @"C:\Program Files\Audacity\Audacity.exe", "Audacity Team"),
        App("GIMP", @"C:\Program Files\GIMP 3\bin\gimp-3.exe", "Spencer Kimball, Peter Mattis and the GIMP Development Team"),
        App("GIMP Help", @"C:\Program Files\GIMP 3\bin\gimp-help.exe", null),
        App("Thunderbird", @"C:\Program Files\Mozilla Thunderbird\thunderbird.exe", "Mozilla Corporation"),
        App("Notepad++", @"C:\Program Files\Notepad++\notepad++.exe", "Notepad++ Team"),
        App("CPU-Z", @"C:\Program Files\CPUID\CPU-Z\cpuz.exe", "CPUID") with { NeedsAdministrator = true },
        App("Steam", @"C:\Program Files (x86)\Steam\steam.exe", "Valve Corporation"),
        App("Spotify", @"C:\Users\Camille\AppData\Roaming\Spotify\Spotify.exe", "Spotify AB"),
        App("Snipping Tool", @"C:\Windows\System32\SnippingTool.exe", "Microsoft Corporation"),
        App("ShintView", @"C:\Users\Camille\AppData\Local\ShintView\current\ShintView.exe", "VortexLabs-Arts"),
        App("Zoom", @"C:\Users\Camille\AppData\Roaming\Zoom\bin\Zoom.exe", "Zoom Communications, Inc."),
    ];

    public bool Accepts { get; set; } = true;

    public bool IsMenuUnreadable { get; set; }

    public RecycleResult RemoveResult { get; set; }

    public int SettingsOpened { get; private set; }

    public Action? WhenOpened { get; init; }

    public bool IsUnreadable { get; set; }

    public Task<IReadOnlyList<StartupEntry>> FindAsync() => IsUnreadable
        ? Task.FromException<IReadOnlyList<StartupEntry>>(new IOException())
        : Task.FromResult<IReadOnlyList<StartupEntry>>([.. Entries]);

    public Task ChangeAsync(StartupEntry entry, bool isEnabled)
    {
        if (Accepts)
        {
            Entries[Entries.FindIndex(other => other.Id == entry.Id)] = entry with { IsEnabled = isEnabled };
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StartupApplication>> FindApplicationsAsync() => IsMenuUnreadable
        ? Task.FromException<IReadOnlyList<StartupApplication>>(new IOException())
        : Task.FromResult(StartupApplications.Offer(Installed, Entries, @"C:\Windows"));

    public Task AddAsync(StartupApplication application)
    {
        if (!Accepts)
        {
            return Task.FromException(new UnauthorizedAccessException());
        }

        Entries.Add(new($"added {application.Name}", application.Name, application.Publisher, true)
        {
            ProgramId = application.ProgramId, IsAddedByShintView = true,
        });
        return Task.CompletedTask;
    }

    public Task<RecycleResult> RemoveAsync(StartupEntry entry)
    {
        if (RemoveResult == RecycleResult.Done)
        {
            Entries.RemoveAll(other => other.Id == entry.Id);
        }

        return Task.FromResult(RemoveResult);
    }

    private static StartupApplication App(string name, string program, string? publisher) =>
        new($@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\{name}.lnk", name, program, publisher);

    public void OpenWindowsSettings()
    {
        SettingsOpened++;
        WhenOpened?.Invoke();
    }
}

public sealed class SampleCards : IProgramCards
{
    private static readonly Dictionary<string, ProgramCard> Known = new()
    {
        ["chrome"] = Card("Google LLC", @"C:\Program Files\Google\Chrome\Application", "A web browser. Each tab uses some memory.",
            "Un navigateur, pour aller sur internet. Chaque onglet ouvert prend de la mémoire.", "https://www.google.com/chrome/"),
        ["discord"] = Card("Discord Inc.", @"C:\Users\Camille\AppData\Local\Discord", "An app to talk and write with friends, often used by players.",
            "Une application pour discuter et s'appeler entre amis, souvent utilisée par les joueurs.", "https://discord.com/"),
        ["steam"] = Card("Valve Corporation", @"C:\Program Files (x86)\Steam", "A store and library of games.",
            "Une boutique et une bibliothèque de jeux.", "https://store.steampowered.com/"),
        ["spotify"] = Card("Spotify AB", @"C:\Users\Camille\AppData\Roaming\Spotify", "An app to listen to music.",
            "Une application pour écouter de la musique.", "https://www.spotify.com/"),
        ["word"] = Card("Microsoft Corporation", @"C:\Program Files\Microsoft Office", "An app to write documents.",
            "Une application pour écrire des documents.", "https://www.microsoft.com/microsoft-365/word"),
        ["onedrive"] = Card("Microsoft Corporation", @"C:\Program Files\Microsoft OneDrive", "Copies your files online and across your devices.",
            "Copie vos fichiers en ligne et entre vos appareils.", "https://www.microsoft.com/microsoft-365/onedrive"),
        ["photos"] = Card("Microsoft Corporation", @"C:\Program Files\WindowsApps", "The Windows app to look at photos.",
            "L'application de Windows pour regarder vos photos.", null),
        ["notepad"] = Card("Microsoft Corporation", @"C:\Program Files\WindowsApps", "The Windows app for simple notes.",
            "L'application de Windows pour écrire des notes simples.", null),
        ["handbrake"] = Card("The HandBrake Team", @"C:\Program Files\HandBrake", "Converts videos. It uses the processor heavily while it works.",
            "Convertit des vidéos. Il utilise beaucoup le processeur pendant qu'il travaille.", "https://handbrake.fr/"),
        ["ollama.exe"] = Card("Ollama", @"C:\Users\Camille\AppData\Local\Programs\Ollama", "Runs AIs on your PC. ShintView's assistant can use it.",
            "Fait marcher des IA sur votre PC. L'assistant de ShintView peut l'utiliser.", "https://ollama.com/"),
        ["defender"] = Card("Microsoft Corporation", @"C:\ProgramData\Microsoft\Windows Defender", "The Windows antivirus. It checks your files for viruses.",
            "L'antivirus de Windows. Il vérifie que vos fichiers ne contiennent pas de virus.", null)
            with { Caution = StartupCaution.Security },
        ["dwm"] = Card("Microsoft Corporation", @"C:\Windows\System32", "The part of Windows that draws the windows on your screen.",
            "La partie de Windows qui dessine les fenêtres sur votre écran.", null),
        ["explorer"] = Card("Microsoft Corporation", @"C:\Windows", "The part of Windows that shows the desktop, the taskbar and your folders.",
            "La partie de Windows qui affiche le bureau, la barre des tâches et vos dossiers.", null),
        ["shintview"] = Card("Vortex Labs", @"C:\Users\Camille\AppData\Local\Programs\ShintView", "The app you are using now.",
            "L'application que vous utilisez en ce moment.", null),
    };

    public Task<ProgramCard> ReadAsync(string programId) => Task.FromResult(Known.GetValueOrDefault(programId)
        ?? new ProgramCard(null, @"C:\Users\Camille\AppData\Local\AstroHelper") { Description = "AstroHelper background task" });

    public Task<ProgramCard> FindAsync(string? folder, string? publisher) => Task.FromResult(folder?.EndsWith("Blender", StringComparison.Ordinal) == true
        ? Card("Blender Foundation", folder, "A 3D creation program.", "Un programme de création en 3D.", "https://www.blender.org/")
        : new ProgramCard(publisher, folder) { IsPublisherSure = false });

    private static ProgramCard Card(string publisher, string location, string english, string french, string? site) =>
        new(publisher, location) { About = new LocalText(english, french), Site = site is null ? null : new Uri(site) };
}

public sealed class SampleBin : IRecycleBin
{
    public long? Size { get; set; } = (long)(2.4 * (1L << 30));

    public int Opened { get; private set; }

    public Action? WhenOpened { get; init; }

    public Task<long?> MeasureAsync() => Task.FromResult(Size);

    public void Open()
    {
        Opened++;
        WhenOpened?.Invoke();
    }
}

public sealed class SampleBrowser : IBrowser
{
    public List<Uri> Opened { get; } = [];

    public void Open(Uri page) => Opened.Add(page);
}
