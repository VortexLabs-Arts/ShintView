# Architecture de ShintView

## Dossiers

| Dossier | Rôle | Dépend de |
|---|---|---|
| `src/ShintView.Core` | Règles, textes, langues, arbre et carte du disque, bilan de sécurité, fonctions de l'assistant. N'appelle jamais Windows. | .NET seulement |
| `src/ShintView.App` | Interface Avalonia : vues, couleurs, icônes, widget. | Core, Avalonia |
| `src/ShintView.Windows` | Tout ce qui demande ou commande quelque chose à Windows. | Core, Windows |
| `src/ShintView.Scanner` | Petit programme administrateur : lit la liste des fichiers d'un disque NTFS, puis se ferme. | Core, Windows |
| `tests/ShintView.Tests` | Règles, clics et captures, avec de fausses données. Tourne aussi sous Linux. | Core, App |
| `tests/ShintView.Windows.Tests` | La vraie application sur la machine Windows de GitHub. | Windows |
| `tests/ShintView.TestProgram` | Petits programmes que les tests Windows ouvrent, ferment ou lancent avec un autre compte. | App, Windows |
| `tools` | Fabrication, icônes, sons, démonstration. | |
| `docs/images` | Images du README, avec de fausses données. | |

`ArchitectureTests` échoue si Core appelle Windows ou ajoute un paquet, ou si un autre fichier que les trois du démarrage (`Program.cs`, `Desktop/DesktopHost.cs`, `Desktop/WidgetHost.cs`) connaît `ShintView.Windows`.

## Comment une information arrive à l'écran

1. `ShintView.Windows` lit une valeur brute, derrière une interface de Core (`Services/Services.cs`).
2. Core lui donne un sens : bon, à regarder ou inconnu. Une valeur inattendue est toujours inconnue.
3. App choisit la phrase dans `Languages/en.json` ou `fr.json` et l'affiche.

Exemple du bilan de sécurité : `SecurityReader` lit, `SecuritySettings`, `WindowsSupport` et `PcChecks` décident, `CheckText` écrit.

## Vérification sur GitHub

| Fichier | Quand | Rôle |
|---|---|---|
| `ci.yml` | Chaque Pull Request, `master` et avant une publication | Tous les tests, sous Linux et sous Windows |
| `mesures.yml` | À la main, ou `[mesures]` dans le message du commit sur une branche `beta-*` | Mesures de 30 minutes |
| `ia.yml` | À la main, ou `[ia]` ; toutes les candidates avec `[ia toutes]` | Vraie IA et 100 questions |
| `publication.yml` | À la main, avec l'accord du propriétaire | Tests, installateur et pré-version |
| `signature.yml` | Éteint | Attend l'accord de SignPath |

## Pièges connus

- Les compteurs de Windows changent de nom avec la langue : `PdhAddEnglishCounter`. Une mesure absente est « Non disponible », jamais 0.
- Liste NTFS (`$MFT`) : attributs répartis, liens physiques comptés une fois, fichiers compressés ou à trous, taille réelle sur le disque. Ailleurs, parcours normal sans suivre les jonctions.
- Fichiers OneDrive non téléchargés : ne jamais les ouvrir.
- Doublons : taille, un morceau, puis SHA-256 complet.
- Corbeille : vérifier le vrai chemin (jonctions, noms courts, casse) juste avant.
- Chiffrement du disque : Windows répond 0 à certains comptes simples. C'est « inconnu », pas « désactivé ».
- Date des mises à jour : Windows l'écrit à l'américaine dans toutes les langues. La date d'une recherche qui n'a jamais eu lieu est en 1601.
- Mises à jour en attente : recherche avec `Online = false`, sinon Windows interroge Microsoft. Les définitions de Microsoft Defender sont laissées de côté, elles changent plusieurs fois par jour.

## Ce qu'il faudrait refaire pour Linux

Rien n'est commencé. Ce tableau est une piste, pas un essai.

| Partie | Aujourd'hui | À refaire |
|---|---|---|
| Règles, arbre et carte du disque, langues | Core | Rien : déjà testé sous Linux |
| Connaissances de Core sur Windows | `programs.json`, dossiers protégés, `WindowsSupport`, phrases qui disent « Windows » | Leur équivalent pour le système visé |
| Écrans | Avalonia, lancé avec `Avalonia.Win32` | Le démarrage (`Program.cs`, `Desktop/`), avec la partie Linux d'Avalonia |
| `IPcMeter`, `IProgramActions`, `IProgramIcons`, `IProgramCards` | Compteurs et programmes de Windows | `/proc`, `/sys`, icônes du bureau |
| `IDiskActions`, `IRecycleBin` | NTFS, Corbeille de Windows | Parcours des dossiers, corbeille du bureau. Mêmes refus, mêmes tests |
| `IHardware` | Registre, WMI, Centre de sécurité | Une lecture par `PartKind`. Certains points n'existent que sous Windows |
| `IStartupPrograms`, `IWindowsPages`, `IBrowser`, `ISoundPlayer` | Démarrage, Paramètres et sons de Windows | Équivalents du bureau |
| `IAiPlaces` | Dossiers d'Ollama et de LM Studio sous Windows | Leurs dossiers sous Linux. Le dialogue avec l'IA est déjà dans Core |
| `IUpdates`, installateur | Velopack, `tools/*.ps1` | Le paquet du système visé |
| `ShintView.Scanner` | Lecture rapide de NTFS | Rien au début : le parcours normal suffit |

Ordre conseillé : un nouveau projet à côté de `ShintView.Windows`, `IPcMeter` d'abord, puis un petit démarrage, puis le disque en lecture seule. La Corbeille en dernier, avec ses tests.

## Idées futures

Pas dans cette version :

- mises à jour des autres logiciels ;
- réparation des fichiers de Windows.
