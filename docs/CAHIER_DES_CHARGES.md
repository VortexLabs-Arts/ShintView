# ShintView bêta 1 : cahier des charges

## 1. Promesse

Comprendre en 10 secondes pourquoi son PC rame ou est plein.

- Public : débutants.
- Application Windows 11 (Windows 10 accepté), gratuite, licence MIT.
- Sans publicité, sans compte, sans envoi de données.
- Tout se fait avec des boutons.
- Une idée qui n'aide pas la promesse n'est pas ajoutée.

## 2. Déroulement

| Étape | Contenu | Fin |
|---|---|---|
| 0 | Ce document, `docs/PLAN.md`, `CLAUDE.md` (moins de 100 lignes). Branche `beta-1`, une seule Pull Request en brouillon. | Documents écrits |
| 1 | Vrais écrans Avalonia avec de fausses données : premier lancement, accueil (vert, jaune, orange, rouge), programmes, disque (carte et arborescence), personnalisation du widget, réglages, 3 widgets. Captures sombre et clair, anglais et français, dans `docs/captures/` et dans la PR. Critique et corrections. | Arrêt : attendre « continue » |
| 2 | Tout le reste, en autonomie, un commit par fonction testée. Une question seulement si un choix est irréversible. Les autres choix sont notés dans la PR. | Bêta 1 prête, jamais fusionnée par Claude |

## 3. Environnement

- La machine de développement est sous Ubuntu : elle ne lance pas l'application Windows. .NET 10 s'installe avec apt.
- `gh pr` et `gh issue` sont refusés : utiliser `gh api`.
- Tout ce qui touche à Windows se vérifie sur GitHub Actions, sur une machine Windows. Aucune affirmation « ça marche sous Windows » sans exécution qui le prouve.

## 4. Technique

- C#, .NET 10 (LTS), Avalonia 12, CommunityToolkit.Mvvm, xUnit v3, Avalonia.Headless. Lire la documentation actuelle avant d'utiliser une API. Dernières versions stables, figées.
- Projets séparés :
  - **Core** : modèles et règles, aucune API Windows.
  - **Windows** : mesures, disque, corbeille.
  - **Scanner** : petit programme administrateur.
  - **App** : interface.
  - **Tests**.
- Core et App compilent sous Linux.
- Installateur et mises à jour : Velopack, par utilisateur, sans droits administrateur.
- Licence de chaque dépendance vérifiée et listée dans `THIRD_PARTY_NOTICES.md`.
- Code propre : pas de commentaire sauf s'il évite une vraie erreur, pas de code mort, avertissements traités comme des erreurs.

## 5. Design

Sobre, minimaliste, précis, jamais cheap.

### Couleurs neutres (définies à un seul endroit)

| Rôle | Sombre | Clair |
|---|---|---|
| Fond | `#121416` | `#F6F7F8` |
| Carte | `#1A1D20` | `#FDFDFC` |
| Survol | `#24282C` | `#EEF0F2` |
| Séparateur | `#2F3439` | `#DFE2E6` |
| Contour de champ | `#6E767F` | `#858C95` |
| Texte | `#ECEDEE` | `#1B1E22` |
| Texte secondaire | `#A3A9B0` | `#565D66` |

### Couleurs d'état et bleu

| Rôle | Sombre | Clair |
|---|---|---|
| Vert | `#6CC08B` | `#16A34A` |
| Jaune | `#DDBB55` | `#CA8A04` |
| Orange | `#E5935A` | `#EA580C` |
| Rouge | `#EC7F7B` | `#DC2626` |
| Bleu (rare) | `#5BB8E0` | `#0B6E9E` |

### Carte du disque

| Catégorie | Sombre | Clair |
|---|---|---|
| Jeux | `#56659A` | `#B8C2E4` |
| Vidéos | `#75598F` | `#CFBFE0` |
| Images | `#3F7478` | `#ABD0D2` |
| Applications | `#4B6E8F` | `#B4CDE3` |
| Documents | `#6F6A60` | `#D2CCC0` |
| Archives | `#85596F` | `#E0BFCE` |
| Système | `#4B5158` | `#C3C8CE` |
| Autre | `#5D636A` | `#D9DCE0` |

### Règles

- Aucun noir pur ni blanc pur.
- Bouton principal, un seul par écran : en clair fond `#1B1E22` et texte `#FDFDFC` ; en sombre fond `#ECEDEE` et texte `#121416`.
- Le bleu sert uniquement à l'élément sélectionné, au focus clavier et aux liens. Jamais sur un bouton, un graphique, un titre ou un décor.
- Les couleurs d'état servent uniquement aux icônes, barres, points et courbes. Le texte à côté garde la couleur de texte normale. Une couleur d'état est toujours accompagnée d'une icône et d'un texte.
- Barres et courbes sans alerte : gris neutre.
- Police Inter embarquée (licence OFL), chiffres à largeur fixe. Tailles 12, 14, 16, 20, 28. Deux graisses. Espacements multiples de 4. Arrondi 8 pour les cartes, 6 pour les boutons.
- Une seule famille d'icônes au trait, libre de droits. Logo : un miroir rond très simple, dessiné pour le projet.
- Interdit : dégradés, néon, lueurs, effet verre, ombres lourdes, violet décoratif, emojis, tout en majuscules, cartes dans des cartes, texte de remplissage.
- Animations de 120 à 200 ms, coupées si Windows demande de les réduire.
- Fenêtre minimum 1024 x 640. Lisible à 100, 125, 150 et 200 %, sur 768 px de haut, au clavier et au lecteur d'écran.
- Chaque écran a ses états vide, chargement et erreur.
- Navigation à gauche : Accueil, Programmes, Disque, Widget, Réglages.

## 6. Fonctions

### 6.1 Premier lancement

Trois écrans avec « Passer » :

1. Langue : anglais par défaut, français.
2. Modèle de widget et « Lancer avec Windows », non coché.
3. « Chercher les nouvelles versions » : seule connexion à internet, refusable.

La langue se change aussi en un clic depuis l'accueil, sans redémarrer.

### 6.2 Accueil, de haut en bas

1. Une phrase d'état avec la cause et quoi faire.
2. Processeur, RAM, carte graphique, disque.
3. Les 5 programmes les plus gourmands.
4. « Voir les détails » : graphique de la dernière heure, zoom par minute et par seconde.

Une mesure par seconde, en mémoire seulement, effacée à la fermeture.

### 6.3 Moteur de règles, sans IA

« Si {valeur} dépasse {seuil} pendant {durée}, afficher {message} ». Phrases à trous, environ 20 modèles en 2 langues, qui nomment le programme responsable. Marge de 5 points avant de redescendre d'un niveau.

### 6.4 Alertes modifiables

| Mesure | Jaune | Orange | Rouge |
|---|---|---|---|
| RAM, pendant 30 s | 70 % | 80 % | 90 % |
| Disque | 80 % | 90 % | 95 % |
| Processeur | aucun | 90 % pendant 5 min | 98 % pendant 10 min |

- Jaune : dans l'application. Orange : l'icône et la barre du widget changent de couleur. Rouge : notification Windows.
- 8 sons courts créés par un script du projet. Départ : petite cloche (jaune), carillon (orange), son grave deux fois (rouge). Choix par niveau, écoute, volume, « Aucun son ».
- Même alerte : pas avant 1 heure.
- « Ne pas me déranger » : 1 heure, jusqu'à demain, toujours.

### 6.5 Widget

- En haut à droite. Trois modèles : mini, normal, complet.
- Personnalisation avec aperçu en direct : valeurs, ordre (glisser), taille, position, transparence, couleurs, police, arrondi, seuils. « Annuler » et « Remettre à zéro ». Avertissement si le texte devient illisible.
- Déplaçable, plusieurs écrans, ne vole jamais le focus, se cache en plein écran, un clic ouvre l'application.
- L'atelier avec formes libres est pour la bêta 2 : le format de modèle doit le permettre, sans que l'atelier soit construit.

### 6.6 Programmes

- Processeur, RAM, disque, triable, recherche, regroupés par application.
- « Fermer » demande une fermeture normale ; après 10 s, proposer de forcer avec « Le travail non enregistré sera perdu ».
- Les programmes vitaux de Windows et ShintView sont verrouillés, avec une explication.
- Pas de réseau par programme : cela demande les droits administrateur.

### 6.7 Disque

- Choisir le disque (déjà choisi s'il n'y en a qu'un), « Analyser », progression, « Arrêter ». Jamais d'analyse automatique.
- Résultat : carte en rectangles et arborescence côte à côte, sélection liée dans les deux sens, double-clic pour entrer, fil pour revenir.
- Au survol : nom, taille, pourcentage, type, date, emplacement.
- Après 10 analyses en 1 minute : petite notification qui propose de réutiliser le dernier résultat, sans bloquer.
- Filtres : les 20 plus gros ; gros et anciens (plus de 1 Go, non modifiés depuis 1 an, avec rappel que cela ne veut pas dire inutile) ; doublons ; jeux et applications avec leur désinstallateur officiel ; téléchargements ; ce qui a grossi depuis la dernière analyse ; « C'est quoi ? » pour les dossiers connus de Windows.

### 6.8 Suppression

- Corbeille seulement, après une confirmation avec nom, taille et emplacement.
- Si la Corbeille est impossible (fichier trop gros, clé USB, réseau), refuser.
- Dossiers de Windows et des programmes verrouillés.

## 7. Pièges connus

- Compteurs Windows : leurs noms changent avec la langue, utiliser `PdhAddEnglishCounter`. Le processeur doit correspondre au Gestionnaire des tâches. Carte graphique : compteurs « GPU Engine » ; absente = « Non disponible », jamais 0 ni une fausse valeur.
- Analyse rapide : lire la `$MFT`. `FSCTL_ENUM_USN_DATA` seul ne donne pas les tailles. Gérer les listes d'attributs, les liens physiques comptés une fois, les fichiers compressés ou à trous, la taille réelle sur le disque. Sans droits ou hors NTFS : parcours normal, sans suivre les jonctions en boucle.
- Seul Scanner demande les droits administrateur, au clic, avec une explication. Il lit seulement, répond par un canal réservé à l'utilisateur, puis se ferme. Son empreinte est vérifiée avant lancement. Sans droits, le mode normal marche.
- Fichiers OneDrive non téléchargés : ne jamais les ouvrir.
- Doublons : taille, puis un morceau, puis SHA-256 complet. Deux liens physiques ne sont pas des doublons.
- Corbeille : `IFileOperation` configuré pour ne jamais effacer définitivement. Vérifier le vrai chemin (jonctions, noms courts, casse) avant d'autoriser.
- 1 million de fichiers : structures compactes, listes virtualisées, carte dessinée dans un seul contrôle, petits fichiers regroupés, interface jamais bloquée.
- Aucun pilote et aucune température dans la bêta 1.

## 8. Tests

- Règles, durées, sons, langues (mêmes clés, textes longs), réglages abîmés.
- Contraste d'au moins 4,5 pour tous les textes et les liens. Les couleurs d'état n'y sont pas soumises car elles ne colorent jamais de texte : cette règle est testée aussi.
- Interface sans écran avec Avalonia.Headless et le rendu Skia : clics, clavier, captures.
- Sur Windows : disque virtuel NTFS avec des fichiers de taille connue (liens physiques, compressés, à trous, noms longs, accents, jonction en boucle, dossier interdit). Les deux analyses donnent le bon résultat.
- Suppression : seulement sur des fichiers créés par le test. Prouver qu'ils sont dans la Corbeille et que les chemins interdits sont refusés.
- Installer la vraie application, la lancer, la piloter, la capturer, la désinstaller, vérifier qu'il ne reste rien. Analyse Microsoft Defender sans rien désactiver.
- Mesures : widget seul moins de 1 % du processeur et de 150 Mo, ouverture en moins de 2 s, 1 million de fichiers en moins de 15 s. Donner les vrais chiffres, même mauvais. Ne jamais affaiblir un test pour qu'il passe.

## 9. Publication

- Workflow lancé à la main qui teste, construit et publie une pre-release avec l'installateur, son SHA-256 et `shint.json` (nom, version, lien, empreinte). Claude ne le lance pas.
- README anglais et français, courts : captures, installation, avertissement Windows expliqué, vie privée, ce qui n'a pas été testé.

## 10. Avant de dire que c'est fini

- Relecture par un sous-agent neuf à partir de ce document : exigences manquantes, bugs, sécurité de la suppression, design cheap. Corriger, puis relancer toute la CI. Regarder chaque capture finale.
- Dans la PR : chaque exigence avec sa preuve (test, capture ou mesure), les choix, ce qui ne marche pas, ce qui n'a pas pu être testé. Terminer par ce que l'utilisateur doit essayer lui-même, en 10 points maximum.

## 11. Nouveautés demandées au début de l'étape 2

Le style de l'étape 1 est validé et ne change pas. Les règles précédentes restent valables, sauf les exceptions écrites ici.

### 11.1 Quatrième modèle de widget : « Chiffres seuls »

- Aucun fond, aucun cadre, aucune barre : les noms courts et les chiffres (CPU 23 %, RAM 84 %). Le plus petit possible, en ligne ou en colonne.
- Les chiffres prennent la couleur de leur état : vert, jaune, orange, rouge. **Seule exception** à la règle « jamais de couleur d'état sur du texte », qui reste testée partout ailleurs. Une alerte affiche aussi son icône.
- Option « Couleur seulement en cas d'alerte » : sinon les chiffres gardent la couleur de texte choisie.
- Fin contour contrasté autour des lettres, sans lueur, car le fond est inconnu. Preuve : captures sur fond blanc, noir, gris moyen et image chargée.
- Présent au premier lancement et à l'écran Widget.

### 11.2 Option « Toujours au premier plan, même en jeu »

- Non cochée au départ. Sans elle, le widget se cache en plein écran.
- Avec elle, il reste visible au-dessus de toutes les applications et des jeux en fenêtre ou en plein écran sans bordure. Il revient seul après la veille, un changement d'écran ou un redémarrage de l'Explorateur Windows.
- Ne prend jamais le focus, ne fait jamais sortir d'un jeu. Option « Laisser passer les clics », cochée automatiquement avec celle-ci.
- Une icône près de l'horloge permet toujours de le déverrouiller, le déplacer, le cacher ou le fermer.
- Interdit : injecter du code dans un jeu, s'accrocher à DirectX, lire la mémoire d'un jeu, contourner un anti-triche. Seulement une fenêtre Windows normale.
- Phrase dans l'interface : « Si le widget disparaît, choisis Plein écran sans bordure dans le jeu. »

### 11.3 Couleurs et motifs

- Couleurs proposées conservées, plus un choix libre (palette et code couleur) pour le fond, le texte et les barres.
- Motif de fond discret : uni, points, lignes fines, grille, avec sa couleur et son intensité.
- Affichage des valeurs : barre, cercle ou chiffre seul.
- L'avertissement « difficile à lire » tient compte du motif et de la transparence.
- Position : les 4 coins ou déplacement libre à la souris.
- Fond de l'aperçu : clair, sombre, image.
- Plusieurs styles personnels enregistrés avec un nom.
- Pas d'atelier avec formes libres.

### 11.4 Correction

Cases cochées en neutre, comme le bouton principal. Le bleu reste réservé à la sélection, au focus et aux liens.

### 11.5 Preuves en plus

- Machine Windows de GitHub, vraie application : le widget reste au-dessus d'une fenêtre de test en plein écran sans bordure, ne prend pas le focus et laisse passer les clics.
- Processeur et mémoire du widget affiché pendant au moins 30 minutes ; la mémoire ne monte pas sans arrêt.
- Écrire dans la PR qu'aucun vrai jeu n'a été testé, si c'est le cas.
- Voir les captures Windows avant de dire que c'est fini.
- Doublons, Jeux et applications, Ce qui a grossi : vraiment fonctionnels, avec captures.
- Les fausses données disparaissent de l'application finale.

### 11.6 Surveillance de la PR

Seulement pour réparer les tests qui échouent sur cette branche. Aucun commentaire appliqué sans accord. Ne pas fusionner, ne pas lancer la publication.

## 12. Bêta 2 : atelier du widget et fiches des composants

Demandes validées par le propriétaire. Toutes les règles de la bêta 1 restent valables : design, code propre, preuves, sécurité, anglais et français.

### 12.1 L'atelier du widget

**Règle principale : l'utilisateur ne construit rien lui-même.** Il choisit des pièces dans un catalogue, puis il les modifie. Seules les pièces du catalogue existent : un widget cassé est impossible. Cette version remplace la première demande (blocs libres).

**Catalogue**

- Valeurs : processeur, RAM, carte graphique, disque, réseau, heure, programme le plus gourmand.
- Pour chaque valeur, toutes les pièces prêtes avec un aperçu animé. Un clic ajoute la pièce, déjà branchée et déjà jolie.
- Au moins 8 styles pour chaque valeur en pourcentage, 3 ou 4 pour le réseau, l'heure et le programme. Vraiment différents.
- « Décoration » : titre, petit texte, icône, séparateur, image.

**Modifier une pièce**

- Texte, police, couleurs, taille, épaisseur, icône, avec ou sans pourcentage, avec ou sans nom.
- Le style ou la valeur change sans supprimer la pièce.
- Limites sûres : pas de texte coupé, pas de pièce trop petite, pas de réglage inutile pour la pièce.
- Réglages utiles visibles, les autres derrière « Plus d'options ».

**Placer**

- Les pièces se glissent et s'alignent seules sur une grille. Elles ne se chevauchent pas et ne sortent pas du widget, qui s'adapte à leur taille. 30 pièces au plus, avec un message clair.
- « Ranger » et « Mêmes couleurs partout ». Dupliquer, supprimer, annuler, rétablir. Tout marche aussi au clavier.

**Modèles**

- 8 modèles faits seulement avec les pièces du catalogue : minimal, chiffres seuls, jeu, travail, graphiques, cercles, tout voir, disque.
- Modifier un modèle crée une copie. L'original reste disponible.

**Lisible partout**

- Le nom et le chiffre d'une barre sont au-dessus, jamais dessus. Un dessin de la couleur du fond reçoit un fin contour.
- Courbes : le nom à gauche, le chiffre à droite. L'échelle part toujours de 0 et monte par quarts (25, 50, 75 ou 100 %), avec une ligne par quart. Une valeur stable reste une ligne droite.
- « Sans fond », pour tout widget : ni fond ni cadre, un fin contour autour des chiffres et des dessins. Le modèle « Chiffres seuls » l'utilise, avec des chiffres dans la couleur de leur état.
- Les petits aperçus de style montrent la forme sans texte. Leur nom s'affiche au survol et il est lu par le lecteur d'écran.

**Couleurs d'état, derrière « Avancé »**

- 4 boutons, Vert, Jaune, Orange et Rouge, montrent tout de suite le widget dans cet état. Un curseur simule une valeur de 0 à 100 %.
- Couleur et seuil réglables pour chaque niveau. Ces couleurs ne changent que le widget.
- Avertissement si deux niveaux se ressemblent trop ou si c'est illisible. « Remettre les couleurs de départ ».

**Toujours valable**

- L'écran Widget reste ; l'atelier s'ouvre avec un bouton. Aperçu sur fond clair, sombre et image.
- Travail en cours sauvegardé tout seul.
- Résultat identique dans l'aperçu et sur le bureau, à 100, 125, 150 et 200 %.
- Images : PNG et JPEG seulement, réduites et réenregistrées par l'application, sans leurs informations cachées.
- Exporter et importer un modèle. Le fichier contient seulement des réglages et des images : ni code, ni lien internet, ni chemin du PC. Taille limitée, tout vérifié, fichier abîmé ou piégé refusé proprement.
- Les styles de la bêta 1 continuent de marcher.

### 12.2 Les fiches des composants

- Écran « Composants » : processeur, carte mère, RAM, carte graphique, disques, écran, batterie, Windows.
- Une phrase simple par composant, puis les détails techniques derrière un bouton.
- Carte graphique : DXGI, jamais AdapterRAM de WMI. Carte intégrée et carte dédiée distinguées.
- RAM : quantité, type, vitesse réelle, barrettes, emplacements libres. La mémoire soudée d'un portable n'est pas comptée comme des barrettes.
- Écran : définition réelle et fréquence, sans l'effet du zoom Windows.
- Batterie : usure seulement si Windows donne la capacité actuelle et celle d'origine.
- Santé des disques seulement si Windows la donne sans droits administrateur.
- Information absente ou nom vide du fabricant (« To be filled by O.E.M. », « Default string ») : « Non disponible », jamais une valeur inventée.
- Relues à chaque ouverture de l'écran. Lecture en arrière-plan ; une information qui échoue ne bloque ni la fenêtre ni les autres.
- « Copier ma fiche », sans numéro de série, nom d'utilisateur ni adresse réseau.
- Tests avec des exemples variés, présentés comme des exemples et pas comme de vrais PC.

### 12.3 Interdit

Températures, ventilateurs, pilote, IA, réseau par programme. La place des températures est prévue dans les fiches, sans rien afficher de faux.

### 12.4 Réussi quand

- Un débutant crée un widget simple en quelques étapes évidentes ; les clics sont comptés et réduits.
- Chaque pièce est testée avec chaque valeur, en tailles minimum et maximum, à 0, 50, 100 % et « Non disponible », en anglais et en français, sur fond clair et sombre. Une pièce qui échoue est corrigée ou retirée.
- 500 widgets créés au hasard : aucun ne plante, ne coupe un texte ni ne se chevauche.
- Un modèle exporté puis importé donne exactement le même widget.
- 20 fichiers abîmés ou piégés sont refusés sans planter.
- Un test prouve que « Copier ma fiche » ne contient aucune donnée personnelle.
- Un widget de l'atelier reste sous 1 % du processeur et 150 Mo.
