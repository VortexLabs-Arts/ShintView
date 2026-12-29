# ShintView

Application Windows (C#, .NET 10, Avalonia 12) qui explique en 10 secondes pourquoi un PC rame ou est plein. Public débutant. Le propriétaire ne code pas : lui parler en français simple, avec des captures.

Référence : `docs/CAHIER_DES_CHARGES.md`. Suivi : `docs/PLAN.md` (bêta 1), `docs/PLAN_BETA_2.md` (bêta 2), `docs/PLAN_BETA_3.md` (bêta 3).

## Commandes

```bash
dotnet build
dotnet test
SHINTVIEW_CAPTURES=docs/captures dotnet test --filter "FullyQualifiedName~CaptureTests"
python3 tools/compress-captures.py docs/captures
node tools/generate-icons.mjs <dossier lucide-static>
python3 tools/generate-sounds.py        # les 8 sons
tools/generate-ntfs-sample.sh           # petit disque NTFS des tests
python3 tools/build-demo.py <dossier>   # démo navigateur prête à héberger
tools/build.ps1                         # Windows : application finale
tools/pack.ps1                          # Windows : installateur, SHA-256, shint.json
tools/test-windows.ps1 <filtre>         # Windows : tests, échoue si un résultat manque
```

## Organisation

- `src/ShintView.Core` : modèles, règles, langues, arbre du disque, calcul de la carte. Aucune API Windows.
- `src/ShintView.App` : interface Avalonia. Compile sous Linux.
- `tests/ShintView.Tests` : tests et fausses données (`Samples/`). Les fausses données ne vont jamais dans `src/`.
- `src/ShintView.Windows` : mesures, programmes, disque, Corbeille, widget natif. Compile sous Linux, tourne sous Windows seulement.
- `src/ShintView.Scanner` : lecture administrateur de la `$MFT`, lecture seule.
- `tests/ShintView.Windows.Tests` : vraie application sur la machine Windows de GitHub, captures dans les artefacts `bureau-*`.
- `.github/workflows` : `ci.yml` (chaque envoi), `mesures.yml` (30 minutes, si le message du commit contient `[mesures]`), `ia.yml` (vraie IA et 100 questions, si le message contient `[ia]` ; toutes les candidates avec `[ia toutes]`), `publication.yml` (à la main, jamais par Claude), `signature.yml` (éteint tant que SignPath n'a pas accepté, voir `docs/SIGNATURE.md`). ShintView n'est pas signée : ne jamais écrire le contraire.

## Règles de travail

- Bêta 1 : branche `beta-1`, terminée. Bêta 2 : branche `beta-2`, terminée. Bêta 3 : branche `beta-3`, partie de `beta-2`, une seule PR en brouillon vers `beta-2`. Ne jamais fusionner ni lancer la publication.
- `gh pr` et `gh issue` sont refusés dans le cloud : utiliser `gh api`.
- Ne jamais dire qu'une chose marche sous Windows sans exécution GitHub Actions qui le prouve.
- Ne jamais affaiblir un test pour qu'il passe.
- Les 100 questions de `tests/ShintView.Tests/Assistant/questions.json` ne sont jamais adaptées à une IA.
- L'IA est locale et facultative. Elle choisit dans une liste fermée de fonctions et ne contourne jamais une protection : les refus et les confirmations sont dans le code, jamais dans sa consigne.
- « modèle », « serveur », « port » : seulement dans « Avancé ».
- Versions figées dans `Directory.Packages.props`. xUnit reste en 3.2.x : Avalonia.Headless.XUnit 12 refuse la version 4.
- `Avalonia.Controls.TreeDataGrid` est sous licence commerciale : ne pas l'utiliser.
- Pas de commentaire dans le code sauf s'il évite une vraie erreur. Pas de code mort. Avertissements = erreurs.

## Design

- Couleurs seulement dans `src/ShintView.App/Theme/Palette.axaml`. Un test échoue si une couleur est écrite ailleurs.
- Bleu : sélection, focus clavier et liens uniquement.
- Couleurs d'état : icônes, barres, points et courbes uniquement, toujours avec une icône et un texte. Jamais sur du texte, sauf les chiffres de « Chiffres seuls » et des widgets sans fond.
- Sans alerte, barres et courbes en gris neutre.
- Tailles 12, 14, 16, 20, 28. Graisses normale et semi-grasse. Espacements multiples de 4. Arrondi 8 (cartes), 6 (boutons).
- Un seul bouton principal par écran. Pas de carte dans une carte.
- Icônes Lucide au trait, générées dans `Theme/Icons.axaml`.

## Textes

- `src/ShintView.Core/Languages/en.json` et `fr.json`, mêmes clés et mêmes trous.
- Phrases courtes, mots de tous les jours : « mémoire » plutôt que « allocation ».
- Un texte peut être raccourci par « … » seulement s'il porte la classe `trim` (noms de fichiers et de programmes).
