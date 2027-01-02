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

## Comment l'assistant répond

1. `QuestionParts` coupe la question en demandes, trois au plus. Dans le doute, elle reste entière. Chaque demande suit seule les étapes suivantes.
2. L'IA choisit une fonction dans la liste fermée de `AiFunctions`. Elle n'écrit aucun chiffre ni aucune liste.
3. `RequestedCount` lit le nombre demandé dans la question, en chiffres ou en mots. Il passe avant celui de l'IA.
4. `QuestionWords` vérifie que la fonction parle de la même chose que la question. Sinon, ou si l'IA ne répond rien, elle est interrogée une seconde fois, puis ShintView propose trois questions proches. Une action demande un vrai ordre : « quel programme fermer ? » n'en est pas un. Si l'IA dit ne pas savoir alors qu'un seul sujet connu est nommé, elle est aussi interrogée une seconde fois, puis ce sujet est utilisé. Jamais pour une action.
5. ShintView remplit la réponse. Pour les composants, `AskedParts` lit dans la question ceux qui sont demandés. `SentenceGuard` refuse une phrase de l'IA dont un chiffre ne vient pas de là.

### Ce que l'assistant sait donner

| Affiché dans ShintView | Fonction | Détail |
|---|---|---|
| Processeur, RAM, lenteur en cours | `top_processor`, `top_memory`, `explain_slowness` | Programmes et total |
| Carte graphique en ce moment | `list_components` | Avec la carte demandée |
| Composants, BIOS, pilotes, barrettes, batterie, écrans, câble, alimentation notée, dernier redémarrage | `list_components` | `AskedParts` choisit la partie, et ses points à surveiller |
| Protections et Windows | `check_security` | |
| Place, fichiers, doublons, dossiers qui grossissent, Corbeille | `disk_usage`, `free_space`, `find_*`, `bin_size` | |
| Démarrage, actif et désactivé | `list_startup` | |
| Applications installées | `installed_programs` | Liste, ou une seule |
| Mises à jour, changements, lenteurs passées | `software_updates`, `recent_changes`, `past_slowdowns` | |
| IA utilisée | `ai_in_use` | |

Il ne donne pas : le débit du réseau, les restes d'une application désinstallée, ce que le disque lit en ce moment sauf pour un programme nommé, les réglages du widget. Il ne lit jamais le contenu d'un fichier, un mot de passe ou un numéro de série.

`AiAdvice` décide quelle IA convient à quel PC. Seule une IA notée `IsTested` peut être conseillée.

## Ce qui est gardé sur le PC

Dans `%APPDATA%\ShintView` : les réglages, `changes.json` (ce qui a changé) et `slowdowns.json` (les lenteurs). Les deux historiques gardent 90 jours et s'effacent d'un bouton.

- Ce qui a changé : `WindowsInventory` lit ce qui est installé, `ChangeFinder` compare avec la dernière fois. Avant la première fois, seules les dates données par Windows comptent.
- Lenteurs : `SlowdownRecorder` reçoit les mesures déjà faites. Le fichier est écrit au début et à la fin d'une lenteur, et toutes les 5 minutes entre les deux. Une journée coûte environ 70 ms de calcul.

## Devant ou derrière

Quand Windows ferme sa demande d'accord, il met parfois une autre fenêtre devant. `FrontKeeper` ramène ShintView jusqu'à la fin de l'analyse, sauf si l'utilisateur a choisi lui-même une autre application.

## Vérification sur GitHub

| Fichier | Quand | Rôle |
|---|---|---|
| `ci.yml` | Chaque Pull Request, `master`, les branches `beta-*` et avant une publication | Tous les tests, sous Linux et sous Windows |
| `mesures.yml` | À la main, ou `[mesures]` dans le message du commit sur une branche `beta-*` | Mesures de 30 minutes |
| `ia.yml` | À la main, ou `[ia]` ; toutes les candidates avec `[ia toutes]` | Vraie IA et 172 questions, avec un tableau |
| `publication.yml` | À la main, avec l'accord du propriétaire | Tests, installateur et pré-version |
| `signature.yml` | Éteint | Attend l'accord de SignPath |

## Pièges connus

- Les compteurs de Windows changent de nom avec la langue : `PdhAddEnglishCounter`. Une mesure absente est « Non disponible », jamais 0.
- Liste NTFS (`$MFT`) : attributs répartis, liens physiques comptés une fois, fichiers compressés ou à trous, taille réelle sur le disque. Ailleurs, parcours normal sans suivre les jonctions.
- Fichiers OneDrive non téléchargés : ne jamais les ouvrir.
- Doublons : taille, un morceau, puis SHA-256 complet.
- Corbeille : vérifier le vrai chemin (jonctions, noms courts, casse) juste avant.
- winget : ses mots changent avec la langue, pas l'ordre de ses colonnes ni ses codes. `WingetAnswer` ne lit que cela, et laisse de côté une ligne douteuse.
- Temps de démarrage du PC : Windows le garde dans un journal réservé aux administrateurs. Il n'est donc pas affiché.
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
| `IPcInventory`, `ISoftwareUpdates` | Registre, historique de Windows Update, winget | Le gestionnaire de paquets |
| `IStartupPrograms`, `IWindowsPages`, `IBrowser`, `ISoundPlayer` | Démarrage, Paramètres et sons de Windows | Équivalents du bureau |
| `IAiPlaces` | Dossiers d'Ollama et de LM Studio sous Windows | Leurs dossiers sous Linux. Le dialogue avec l'IA est déjà dans Core |
| `IUpdates`, installateur | Velopack, `tools/*.ps1` | Le paquet du système visé |
| `ShintView.Scanner` | Lecture rapide de NTFS | Rien au début : le parcours normal suffit |

Ordre conseillé : un nouveau projet à côté de `ShintView.Windows`, `IPcMeter` d'abord, puis un petit démarrage, puis le disque en lecture seule. La Corbeille en dernier, avec ses tests.

## Idées futures

Pas dans cette version : réparation des fichiers de Windows.
