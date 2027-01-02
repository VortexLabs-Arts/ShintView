# ShintView : règles pour une IA qui travaille ici

Application Windows (C#, .NET 10, Avalonia 12) qui explique en 10 secondes pourquoi un PC rame ou est plein. Public débutant. Le propriétaire ne code pas : lui parler en français simple, avec des captures.

Une idée qui n'aide pas cette promesse n'est pas ajoutée. Dossiers, lien avec Windows, pièges et portage : [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Commandes

```bash
dotnet build
dotnet test
SHINTVIEW_CAPTURES=/tmp/captures dotnet test --filter "FullyQualifiedName~CaptureTests"
python3 tools/compress-captures.py docs/images
node tools/generate-icons.mjs <dossier lucide-static>
python3 tools/generate-sounds.py        # les 8 sons
tools/generate-ntfs-sample.sh           # petit disque NTFS des tests
python3 tools/build-demo.py <dossier>   # démo navigateur prête à héberger
tools/build.ps1                         # Windows : application finale
tools/pack.ps1                          # Windows : installateur, SHA-256, shint.json
tools/test-windows.ps1 <filtre>         # Windows : tests, échoue si un résultat manque
```

Les captures se font toujours hors du dépôt. `docs/images` garde seulement les images du README, faites avec de fausses données. Le numéro de version est dans `Directory.Build.props`, les deux `app.manifest`, les README et leur bouton : un test échoue s'ils diffèrent.

## Sécurité de l'utilisateur

- Jamais d'effacement définitif : la Corbeille, après une confirmation. Si elle est impossible, refuser.
- Les dossiers de Windows et des programmes sont verrouillés dans le code.
- Seul `ShintView.Scanner` demande les droits administrateur, après un clic. Il lit, puis se ferme.
- ShintView n'envoie rien. Sa seule connexion cherche une nouvelle version, et se refuse. winget se connecte aussi, seulement après un clic.
- winget : source `winget` seulement. Ne jamais couper sa vérification des fichiers, accepter une licence à la place de l'utilisateur ni répondre à Windows.
- Restes d'une désinstallation : un nom exact, ou rien. Au moindre doute, le dossier n'est pas montré. Jamais le registre.
- Le bilan de sécurité lit des réglages et n'en change aucun. Ce que Windows ne dit pas est « Pas vérifié », jamais une bonne nouvelle. Ne jamais écrire que le PC est sécurisé ou sans virus.
- Avant un conseil sur le chiffrement, Secure Boot ou la puce TPM : dire de sauvegarder ses fichiers et sa clé de secours.
- L'IA est locale et facultative. Elle choisit dans une liste fermée de fonctions. Les refus et les confirmations sont dans le code, jamais dans sa consigne.
- ShintView n'est pas signée : ne jamais écrire le contraire. Voir [docs/SIGNATURE.md](docs/SIGNATURE.md).

## Travail

- Fusionner, publier ou supprimer une branche : seulement si le propriétaire le demande clairement.
- Ne jamais dire qu'une chose marche sous Windows sans exécution GitHub Actions qui le prouve.
- Ne jamais affaiblir un test pour qu'il passe. Les 100 questions de `tests/ShintView.Tests/Assistant/questions.json` ne sont jamais adaptées à une IA.
- Ce qui n'est pas prouvé est dans [docs/DEVELOPPEMENT.md](docs/DEVELOPPEMENT.md) : garder cette liste vraie.
- Les dates de fin de Windows sont dans `WindowsSupport.cs`. Les relire sur le site de Microsoft à chaque nouvelle version de Windows.
- Versions figées dans `Directory.Packages.props`, licences dans `THIRD_PARTY_NOTICES.md`. xUnit reste en 3.2.x : Avalonia.Headless.XUnit 12 refuse la version 4. `Avalonia.Controls.TreeDataGrid` est sous licence commerciale : ne pas l'utiliser.
- Pas de commentaire sauf s'il évite une vraie erreur. Pas de code mort. Avertissements = erreurs.
- Fausses données seulement dans `tests/`, jamais un vrai nom, chemin ou numéro de PC.

## Design

- Couleurs seulement dans `src/ShintView.App/Theme/Palette.axaml`. Un test échoue si une couleur est écrite ailleurs.
- Bleu : sélection, focus clavier, liens et animations d'attente uniquement.
- Couleurs d'état : icônes, barres, points et courbes, toujours avec une icône et un texte. Jamais sur du texte, sauf les chiffres de « Chiffres seuls » et des widgets sans fond. Sans alerte, gris neutre.
- Tailles 12, 14, 16, 20, 28. Graisses normale et semi-grasse. Espacements multiples de 4. Arrondi 8 (cartes), 6 (boutons).
- Un seul bouton principal par écran. Pas de carte dans une carte. Ni dégradé, ni lueur, ni emoji, sauf les trois animations d'attente.
- Attente : `SmallWait` (courte), `ThinkingWait` (l'IA réfléchit), `LongWork` (avancement connu), dans un `Waiting`. Leur mouvement a été validé par le propriétaire : ne pas le changer. Jamais de faux pourcentage, de fausse étape ni d'attente ajoutée.
- Icônes Lucide au trait, générées dans `Theme/Icons.axaml`.
- Contraste d'au moins 4,5. Fenêtre de 1024 x 640 au minimum, au clavier et au lecteur d'écran.

## Textes

- `src/ShintView.Core/Languages/en.json` et `fr.json`, mêmes clés et mêmes trous.
- Phrases courtes, mots de tous les jours : « mémoire » plutôt que « allocation ». « Modèle », « serveur », « port » : seulement dans « Avancé ».
- Un texte peut être raccourci par « … » seulement s'il porte la classe `trim` (noms de fichiers et de programmes).
