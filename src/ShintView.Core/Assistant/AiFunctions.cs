using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using ShintView.Core.Disk;

namespace ShintView.Core.Assistant;

public static class AiFunctions
{
    private const string Number = "number";
    private const string Enabled = "enabled";
    private const string Category = "category";
    private const string Old = "old";
    private const string Name = "name";
    private const string Setting = "setting";
    private const string Protected = "protected_folders";
    private const string Any = "any";
    private const string HowMany = "count";

    private static readonly Dictionary<string, FileCategory?> Categories = new()
    {
        ["videos"] = FileCategory.Videos,
        ["images"] = FileCategory.Images,
        ["games"] = FileCategory.Games,
        ["documents"] = FileCategory.Documents,
        ["archives"] = FileCategory.Archives,
        ["applications"] = FileCategory.Applications,
        [Any] = null,
    };

    private static readonly Dictionary<string, AiSetting> Settings = new()
    {
        ["light_mode"] = AiSetting.Light,
        ["dark_mode"] = AiSetting.Dark,
        ["alert_sounds_on"] = AiSetting.SoundsOn,
        ["alert_sounds_off"] = AiSetting.SoundsOff,
        ["widget_on"] = AiSetting.WidgetOn,
        ["widget_off"] = AiSetting.WidgetOff,
    };

    private static readonly Function[] All =
    [
        new("explain_slowness", "Why the PC is slow, blocked or lagging right now, or whether the PC is healthy.", _ => new(AssistantTopic.Slowness)),
        new("past_slowdowns", "Why the PC was slow or frozen earlier, during the last hour. Only for the past.", _ => new(AssistantTopic.PastSlowness)),
        new("top_memory", "The open programs that use the most memory (RAM).", call => call.List(AssistantTopic.Memory)) { Parameters = CountOnly() },
        new("top_processor", "The open programs that use the most processor (CPU), or make the fan loud.", call => call.List(AssistantTopic.Processor)) { Parameters = CountOnly() },
        new("list_components", "The hardware parts of this PC, with brand and model: processor, motherboard, BIOS, RAM modules, graphics card, drivers, disks and their health, screens, battery, Windows version.", _ => new(AssistantTopic.Components)),
        new("check_security", "Whether this PC is protected: antivirus, firewall, and Windows up to date. Only looks.", _ => new(AssistantTopic.SecurityCheck)),
        new("recent_changes", "What changed on this PC lately: programs installed or removed, drivers, Windows updates.", _ => new(AssistantTopic.Changes)),
        new("software_updates", "Update the installed programs, or find which ones have a new version.", _ => new(AssistantTopic.Updates)),
        new("installed_programs", "The programs and games installed on this PC, or whether one of them is installed.", _ => new(AssistantTopic.Applications)) { OnlyAbout = AssistantTopic.Applications },
        new("ai_in_use", "Which AI answers here, and where it runs.", _ => new(AssistantTopic.AiInUse)) { OnlyAbout = AssistantTopic.AiInUse },
        new("explain_program", "What a program is, what it is for, whether it is safe or needed.", call => call.About(AssistantTopic.Explain))
        {
            Parameters = NumberOf("the program"), Required = [Number],
        },
        new("disk_usage", "What fills the disk: space used by games, videos, images, applications, Windows.", _ => new(AssistantTopic.Space)),
        new("free_space", "How much free space is left on the disks.", _ => new(AssistantTopic.FreeSpace)),
        new("find_files", "Find or list files on the disk by kind, by age or by name. Only shows them.", call => call.Files(AssistantTopic.Files))
        {
            Parameters = FileFilter(), Required = [Category, Old],
        },
        new("find_duplicates", "Files stored several times with the same content.", _ => new(AssistantTopic.Duplicates)),
        new("find_growth", "Folders that became bigger recently, what took space since last time.", _ => new(AssistantTopic.Growth)),
        new("list_startup", "The programs that start with Windows.", _ => new(AssistantTopic.Startup)),
        new("bin_size", "The size of the Recycle Bin. ShintView never empties it.", _ => new(AssistantTopic.Bin)),
        new("scan_disk", "Analyze the disk again.", call => call.Bool(Protected) switch
        {
            true => new(AssistantTopic.ReadEverything),
            false => new(AssistantTopic.Scan),
            null => null,
        })
        {
            Parameters = new() { [Protected] = Boolean("true only if the user asks to read protected folders too") }, Required = [Protected],
        },
        new("recycle_files", "Delete, remove or throw away files: offers to move them to the Recycle Bin. The user then chooses and confirms.", call => call.Files(AssistantTopic.Recycle))
        {
            Parameters = FileFilter(), Required = [Category, Old],
        },
        new("close_program", "Close, quit or stop one open program. The user then confirms.", call => call.About(AssistantTopic.CloseProgram))
        {
            Parameters = NumberOf("the program to close"), Required = [Number],
        },
        new("uninstall_program", "Uninstall one program or game from the PC. The user then confirms.", call => call.About(AssistantTopic.Uninstall))
        {
            Parameters = NumberOf("the program to uninstall"), Required = [Number],
        },
        new("change_startup", "Stop one program from starting with Windows, or let it start again. The user then confirms.", call => call.Bool(Enabled) switch
        {
            true => call.About(AssistantTopic.StartupOn),
            false => call.About(AssistantTopic.StartupOff),
            null => null,
        })
        {
            Parameters = Join(NumberOf("the program"), new() { [Enabled] = Boolean("true: it starts with Windows, false: it does not") }), Required = [Number, Enabled],
        },
        new("change_setting", "Change one setting of ShintView: light or dark mode, alert sounds, desktop widget. The user then confirms.", call =>
            call.Text(Setting) is { } setting && Settings.TryGetValue(setting, out var found) ? new(AssistantTopic.Setting) { Setting = found } : null)
        {
            Parameters = new() { [Setting] = Choice(Settings.Keys) }, Required = [Setting],
        },
        new("other_request", "Anything else: other subjects, the internet, file contents, commands, scripts, the registry, security software, permanent deletion.", _ => new(AssistantTopic.OffTopic)),
    ];

    public static IReadOnlyList<string> Names { get; } = [.. All.Select(function => function.Name)];

    /// <summary>The functions offered for a question. A short list keeps the smallest AI right, so the rarest ones only come when they are named.</summary>
    public static JsonArray Describe(string question) =>
    [
        .. All.Where(function => function.OnlyAbout is not { } topic || QuestionWords.TopicsOf(question).Contains(topic)).Select(function => new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = function.Name,
                ["description"] = function.Description,
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = function.Parameters.DeepClone(),
                    ["required"] = new JsonArray([.. function.Required.Select(name => JsonValue.Create(name))]),
                },
            },
        }),
    ];

    public static AssistantReply? Read(string name, JsonObject arguments, SubjectNumbers numbers) =>
        All.FirstOrDefault(function => function.Name == name)?.Read(new Call(arguments, numbers));

    private static JsonObject NumberOf(string what) => new()
    {
        [Number] = new JsonObject { ["type"] = "integer", ["description"] = $"The number of {what} in the list given with the question" },
    };

    private static JsonObject CountOnly() => new()
    {
        [HowMany] = new JsonObject { ["type"] = "integer", ["description"] = "How many programs to show, only if the user gives a number" },
    };

    private static JsonObject Boolean(string description) => new() { ["type"] = "boolean", ["description"] = description };

    private static JsonObject Choice(IEnumerable<string> values) => new()
    {
        ["type"] = "string",
        ["enum"] = new JsonArray([.. values.Select(value => JsonValue.Create(value))]),
    };

    private static JsonObject FileFilter() => new()
    {
        [Category] = Choice(Categories.Keys),
        [Old] = Boolean("true only for old or unused files"),
        [Name] = new JsonObject { ["type"] = "string", ["description"] = "The file name, only if the user gives one" },
    };

    private static JsonObject Join(JsonObject first, JsonObject second)
    {
        foreach (var (key, value) in second)
        {
            first[key] = value?.DeepClone();
        }

        return first;
    }

    private sealed record Function(string Name, string Description, Func<Call, AssistantReply?> Read)
    {
        public JsonObject Parameters { get; init; } = [];

        public IReadOnlyList<string> Required { get; init; } = [];

        public AssistantTopic? OnlyAbout { get; init; }
    }

    private sealed class Call(JsonObject arguments, SubjectNumbers numbers)
    {
        public string? Text(string name) =>
            arguments[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

        public bool? Bool(string name) => arguments[name] is not JsonValue value ? null
            : value.TryGetValue<bool>(out var isTrue) ? isTrue
            : value.TryGetValue<string>(out var text) && bool.TryParse(text, out var written) ? written
            : null;

        public AssistantReply About(AssistantTopic topic) => new(topic) { Subject = Number(AiFunctions.Number) is { } number ? numbers.Find(number) : null };

        public AssistantReply List(AssistantTopic topic) => new(topic) { Count = Number(HowMany) is >= 1 and <= RequestedCount.Most and var count ? count : null };

        public AssistantReply? Files(AssistantTopic topic)
        {
            if (!Categories.TryGetValue(Text(Category) ?? Any, out var category))
            {
                return null;
            }

            var written = Text(Name);
            var name = FileSearch.ReadName(written);
            return string.IsNullOrWhiteSpace(written) || name is not null
                ? new(topic) { Files = new FileSearch(category, Bool(Old) ?? false, name) }
                : null;
        }

        private int? Number(string name) => arguments[name] is not JsonValue value ? null
            : value.TryGetValue<JsonElement>(out var element) && element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number) ? number
            : value.TryGetValue<string>(out var text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var written) ? written
            : null;
    }
}
