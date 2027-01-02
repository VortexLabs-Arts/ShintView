using ShintView.Core.Programs;

namespace ShintView.Core.Assistant;

public enum AskedPart
{
    Processor,
    Board,
    Bios,
    Memory,
    Graphics,
    Drives,
    Screens,
    Battery,
    Windows,
    Drivers,
    Cable,
    Restart,
    Power,
    Supply,
}

/// <summary>The parts of the PC named in a question, in the order of the question. None when it asks for all of them.</summary>
public static class AskedParts
{
    private static readonly PlainSearch Everything = new(
        "composant* component* config* spec* caracteristique* materiel hardware parts pieces fiche fiches", "tout ce que", "everything inside");

    private static readonly (AskedPart Part, PlainSearch Words)[] Parts =
    [
        (AskedPart.Supply, new("alim psu", "power supply", "bloc d alimentation", "mon alimentation", "l alimentation", "une alimentation", "alimentation fait")),
        (AskedPart.Power, new("", "mode d alimentation", "power mode", "mode economie", "economie d energie", "energy saver", "power saving")),
        (AskedPart.Processor, new("processeur* processor* proc cpu cpus")),
        (AskedPart.Bios, new("bios uefi")),
        (AskedPart.Board, new("motherboard mainboard", "carte mere", "cartes meres", "carte mer")),
        (AskedPart.Memory, new("ram memoire* memory barrette* dimm", "emplacements libres", "free slots")),
        (AskedPart.Graphics, new("gpu", "carte graphique", "cartes graphiques", "carte grafique", "graphics card", "video card", "carte video")),
        (AskedPart.Drives, new("ssd nvme hdd", "disque dur", "disques durs", "hard drive", "hard disk", "modele de disque", "marque du disque", "marque de mon disque")),
        (AskedPart.Screens, new("ecran* screen* monitor monitors moniteur*")),
        (AskedPart.Battery, new("batterie* battery batteries baterie")),
        (AskedPart.Windows, new("", "version de windows", "windows version", "version of windows", "which windows", "quel windows", "edition de windows")),
        (AskedPart.Drivers, new("pilote* driver drivers", "appareil en erreur", "appareils en erreur", "faulty device", "faulty devices", "gestionnaire de peripheriques")),
        (AskedPart.Cable, new("ethernet", "cable reseau", "network cable", "vitesse du reseau", "reseau filaire")),
        (AskedPart.Restart, new("", "dernier redemarrage", "derniere fois redemarre", "last restart", "last reboot", "last restarted", "redemarre pour la derniere", "pas redemarre", "allume depuis")),
    ];

    // A disk alone is a question about its space.
    private static readonly PlainSearch Disk = new("disque disques disk disks drive drives");

    private static readonly PlainSearch Health = new("sante health healthy etat");

    public static IReadOnlyList<AskedPart> In(string question)
    {
        var text = PlainWords.Of(question);
        return Everything.IsIn(text)
            ? []
            : [.. Parts.Select(one => (one.Part, Place: PlaceOf(one.Part, one.Words, text))).Where(one => one.Place >= 0).OrderBy(one => one.Place).Select(one => one.Part)];
    }

    private static int PlaceOf(AskedPart part, PlainSearch words, string text) =>
        words.PlaceIn(text) is >= 0 and var place ? place
            : part == AskedPart.Drives && Health.IsIn(text) ? Disk.PlaceIn(text)
            : -1;
}
