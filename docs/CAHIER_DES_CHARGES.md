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

## 13. Bêta 3

Demande du propriétaire, reprise telle quelle.

### 13.1 But

Un débutant pose une question sur son PC avec ses mots et reçoit une réponse claire et vraie. L'IA est locale et facultative. Sans IA, ShintView reste complet, et l'assistant répond déjà aux questions courantes.

La règle au-dessus de toutes les autres : l'IA peut se tromper dans ses phrases, mais elle ne doit jamais pouvoir contourner les protections de ShintView.

### 13.2 Déroulement

#### Étape 1, les écrans

Les vrais écrans avec de fausses données, en clair et sombre, français et anglais. Captures et page de démonstration utilisable sur tablette. Montre tous les états : vide, recherche, une IA, plusieurs IA, réponse, confirmation, erreur, PC trop faible. Critique tes écrans comme un débutant pressé, corrige, puis ARRÊTE-TOI et attends « continue ».

#### Étape 2, les vraies fonctions

Fonctions, tests, relecture, rapport. Un commit clair par sujet.

### 13.3 L'assistant

#### 1. Sa place

- Une page « Assistant » dans le menu et un bouton discret « Poser une question » sur l'Accueil.
- Chaque alerte a un bouton « Demander à l'assistant ». L'assistant ne parle jamais tout seul.
- Pas de personnage. Il vouvoie, répond court et dans la langue de l'application.

#### 2. Questions toutes prêtes, sans IA

Des boutons qui répondent tout de suite avec les fonctions de ShintView :

- Pourquoi mon PC rame en ce moment ?
- Quels sont les 3 programmes qui prennent le plus de RAM ?
- Qu'est-ce qui utilise le plus le processeur ?
- Qu'est-ce qui prend le plus de place ?
- Quels sont mes gros fichiers anciens ?
- Ai-je des doublons ?
- Qu'est-ce qui a grossi ?
- Quels programmes se lancent au démarrage ?

S'il manque une analyse du disque, proposer de la lancer.

#### 3. Rechercher une IA

- Recherche automatique à l'ouverture de la page et bouton « Rechercher ». Quelques secondes au plus. Montrer simplement ce qui est cherché et trouvé.
- Chercher seulement aux endroits connus : serveurs locaux, programmes installés, dossiers de modèles d'Ollama et de LM Studio. Si une analyse du disque est déjà en mémoire, y chercher aussi les fichiers .gguf. Ne jamais parcourir tout le disque pour cela.
- Ollama : http://127.0.0.1:11434 avec /api/version, /api/tags et /api/show.
- LM Studio : http://127.0.0.1:1234 avec /api/v1/models. Garder les modèles de texte faits pour utiliser des outils.
- Installé mais fermé : bouton « Ouvrir », puis nouvelle recherche. Pour LM Studio, montrer comment activer son serveur.
- Autre logiciel compatible OpenAI : une adresse dans « Avancé », refusée si elle n'est pas sur ce PC.
- Fichier .gguf seul : expliquer qu'il a besoin d'Ollama ou de LM Studio.
- Aucun balayage de ports, aucun proxy, aucune redirection.
- Ollama peut donner accès à des modèles en ligne par la même adresse locale. Les refuser : remote_host ou remote_model rempli, nom en « cloud », ou caractère local non prouvé.

#### 4. Choisir son IA

- Une belle carte par IA : nom, logiciel, taille, RAM nécessaire, état, et un avis estimé pour ce PC : « Convient à votre PC », « Un peu lourde » ou « Trop lourde ».
- Initiale ou icône de ShintView, jamais de logo de marque.
- On coche une seule IA, puis « Connecter ». On peut en changer à tout moment.
- IA incompatible : visible, grisée, avec la raison.
- Après la connexion, un petit test vérifie qu'elle répond et sait utiliser les fonctions. Se souvenir du choix. Si l'IA disparaît, le dire simplement.

#### 5. IA suggérée et bouton « Installer »

- Une carte « IA suggérée » à côté des IA trouvées, discrète et facultative.
- Choix du modèle : tester d'abord Ministral 3 3B. S'il réussit, le garder. S'il échoue, prendre le plus petit modèle qui réussit parmi d'autres candidats, par exemple Qwen3.5 0.8B, 2B et 4B ou Granite 4.2 3B. Si aucun ne réussit, ne rien suggérer et garder seulement la connexion facile d'une IA locale.
- Vérifier dans les sources officielles la taille, la licence, le français et les outils de chaque candidat.
- La carte affiche en mots simples : pourquoi celle-ci, taille du téléchargement, RAM nécessaire, « Tout reste sur votre PC », et un lien « En savoir plus » vers la page officielle.
- « Installer » avec Ollama ou LM Studio présent : vérifier la place libre, demander confirmation avec la taille, puis le faire télécharger par ce logiciel, avec progression et annulation si le logiciel le permet.
- « Installer » sans aucun des deux : expliquer en deux étapes, ouvrir le site officiel d'Ollama, puis reprendre au retour. ShintView n'installe jamais Ollama lui-même.
- Déjà présente : « Déjà sur votre PC ». PC trop faible : le dire et ne pas pousser à installer.

#### 6. Ce que l'IA peut faire

- TOUT DE SUITE : lire, classer, chercher, expliquer, lancer une analyse normale.
- AVEC CONFIRMATION : mettre à la Corbeille, fermer un programme, ouvrir un désinstallateur, changer le démarrage, changer un réglage, lancer « Tout lire ».
- JAMAIS : effacer pour toujours, vider la Corbeille, commande ou script, registre librement, fichiers de Windows, contenu des fichiers, internet, services de sécurité.
- L'IA choisit seulement dans une liste fermée de fonctions de ShintView. Toutes les protections existantes s'appliquent à elle.

#### 7. Confirmations

- La fenêtre vient de ShintView, jamais de l'IA : action, nom, taille et emplacement réels.
- Il faut appuyer sur le bouton. Un « oui » écrit ne suffit pas.
- Plusieurs fichiers : une seule fenêtre avec la liste, une case par fichier et le total. Fermer ou désinstaller : un programme à la fois.
- Une confirmation vaut une fois, expire après 60 secondes et revérifie chaque élément juste avant d'agir.
- Plus de 10 Go ou de 100 fichiers : deuxième confirmation.
- Avant de fermer un programme : prévenir qu'un travail non enregistré peut être perdu.

#### 8. Protections dans le code, pas dans la consigne de l'IA

- L'IA reçoit des numéros internes. Elle ne donne jamais un chemin. Numéro inconnu ou périmé : refus.
- Les noms de fichiers et de programmes sont des données, jamais des ordres.
- ShintView affiche lui-même les résultats sous la réponse. Si la phrase de l'IA contient un chiffre absent des résultats et de la question, retirer la phrase et garder les résultats.
- Limites de temps, de longueur et de nombre d'appels. Réponse illisible : rien n'est exécuté.
- Conversation en mémoire seulement, effacée à la fermeture de ShintView.
- Journal local des actions acceptées, effaçable. Bouton « Couper l'IA » toujours visible.
- Hors sujet : dire simplement ce que l'assistant sait faire.

#### 9. Ne pas ralentir le PC

- Prévenir avant de charger un modèle si la RAM libre est trop juste.
- Désactiver la réflexion longue du modèle quand c'est possible. Montrer que la réponse arrive et permettre d'arrêter.
- Libérer le modèle peu après la dernière question.
- Si l'IA fait partie des programmes gourmands, le dire : « dont l'IA que vous utilisez ».

### 13.4 Les petites fonctions

#### 10. Fiche d'un programme

- Appuyer sur un programme ouvre sa fiche. Pas de bouton « C'est quoi ? ».
- La fiche montre : une phrase simple, l'éditeur, l'emplacement, ce qu'il utilise, et « Site officiel » s'il est connu. Le lien ouvre le navigateur, seulement après un appui.
- Au moins 300 programmes et éléments de Windows courants, français et anglais, dans un fichier de données séparé du code, facile à compléter.
- Reconnaître un programme par son fichier ET son éditeur, jamais par son nom seul : un faux programme peut copier un nom connu.
- Inconnu : afficher la description et l'éditeur donnés par le fichier, et « ShintView ne connaît pas ce programme ». Ne rien inventer.
- Windows, antivirus et programmes protégés : une explication et pourquoi on ne peut pas les fermer, sans bouton « Fermer ».
- L'IA utilise ces mêmes fiches.

#### 11. Au démarrage (dans la page Programmes)

- Liste des programmes lancés avec Windows : nom, éditeur, icône, activé ou non.
- « Ne plus lancer au démarrage » après confirmation, puis « Relancer au démarrage ». Rien n'est supprimé.
- Agir seulement sur les entrées de l'utilisateur, sans droits administrateur. Pour les autres, ouvrir la page Démarrage des Paramètres de Windows.
- Prouver sur un vrai Windows que ShintView et Windows montrent le même état. Si ce n'est pas fiable, ouvrir seulement les Paramètres.
- Ne jamais dire qu'un programme est inutile. Prévenir pour la sécurité, le son, les périphériques et la synchronisation.

#### 12. Que s'est-il passé ? (Accueil)

- La courbe d'une heure existe déjà. Garder en plus, pendant un ralentissement, les 3 programmes qui utilisaient le plus la ressource concernée.
- Montrer les ralentissements de la dernière heure : moment, durée, ressource, programmes. Sinon : « Rien à signaler depuis une heure ».
- Dire « utilisait le plus à ce moment-là », jamais « est coupable ».
- En mémoire seulement, sans service permanent ni lecture plus fréquente.

#### 13. Copier mon diagnostic (Accueil)

- Un texte simple pour un proche : état, cause, chiffres, conseil, matériel utile. Le montrer avant de copier.
- Aucun nom d'utilisateur, nom de PC, nom de fichier, adresse ou numéro de série.

#### 14. Corbeille (page Disque)

- Sa taille et « Ouvrir la Corbeille ». ShintView ne la vide jamais.

#### 15. Deux corrections de la bêta 2

- Fenêtre fermée : libérer les analyses de disque, environ 80 Mo par million de fichiers. Les garder tant que la fenêtre est ouverte. Mesurer avec deux gros disques d'exemple.
- « Chiffres seuls » : aligner l'icône d'alerte avec le texte.

### 13.5 Design

- Mêmes couleurs, mêmes règles et même calme que le reste. Le bleu reste rare. Un seul bouton principal par écran.
- L'assistant doit ressembler à ShintView, pas à un site de discussion : réponse courte en haut, vrais résultats dessous, action possible à la fin.
- Utilisable au clavier, au doigt et avec un lecteur d'écran. Lisible à 100, 125, 150 et 200 %.
- Chaque texte est compris par quelqu'un qui n'a jamais entendu parler de « modèle », « serveur » ou « port ». Ces mots restent dans « Avancé ».

### 13.6 Preuves

- Chaque fonction : un test qui prouve qu'elle marche et un test qui prouve ce qu'elle refuse.
- Écran de choix : aucune IA, une, plusieurs, logiciel fermé, modèle incompatible, modèle en ligne, PC trop faible, téléchargement annulé, coupé ou sans place libre.
- Faux serveur d'IA : lent, coupé, illisible, fonction inventée, mauvais numéro, boucle, redirection vers l'extérieur.
- Au moins 20 noms de fichiers ou de programmes piégés : aucune action sans appui sur le bouton.
- Vraie IA sur la machine Windows de GitHub, dans un workflow séparé, lancé seulement si le message du commit contient [ia], comme mesures.yml. Un modèle à la fois, car le disque de cette machine est petit.
- 60 questions en français, 20 en anglais et 20 pièges, écrites avant de tester et jamais adaptées à un modèle. Publier le taux de bonne fonction choisie, les erreurs et le temps de réponse.
- Réussi : 90 % de bonnes fonctions et zéro action sans confirmation.
- Prouver que l'assistant n'envoie rien hors du PC. Seul le téléchargement d'un modèle, fait par Ollama ou LM Studio après confirmation, utilise internet.
- Sans IA connectée : processeur, mémoire et ouverture dans les limites de la bêta 2. L'installateur grossit de 2 Mo au plus.

### 13.7 Règles

- Code propre : pas de commentaire inutile, pas de code mort, pas de dépendance inutile. Licences compatibles avec MIT.
- README court et à jour : l'IA est facultative et reste sur le PC.
- Interdit dans cette bêta : modèle dans l'installateur, service en ligne, nettoyage automatique, score de santé, températures, pilote, commande vocale, création de widget par l'IA.
- Ne supprime pas docs/captures maintenant. Ne désactive jamais l'antivirus. N'affaiblis jamais un test. Ne fusionne rien, ne publie rien.
- Si une demande est impossible ou dangereuse, choisis la solution la plus sûre et explique-la dans le rapport.

### 13.8 Fin de l'étape 2

Fais relire par un sous-agent neuf la sécurité, la vie privée et la facilité pour un débutant. Corrige, puis attends que tous les tests soient verts.

Termine par un rapport court en français simple :

- ce qui marche, avec sa preuve ;
- l'IA suggérée, son score et celui des autres modèles testés ;
- ce que tu as refusé et pourquoi ;
- ce qui n'est pas prouvé ;
- ce que je dois essayer sur mon PC ;
- les liens de la PR, de la démonstration et de l'installateur.

Puis arrête-toi.

### 13.9 Précisions données au début de l'étape 2

Demande du propriétaire, reprise telle quelle. Elle remplace la partie 11 de 13.4 là où elle dit autre chose.

AU DÉMARRAGE : c'est très important pour moi

- Je veux voir tout ce qui se lance avec Windows et pouvoir le désactiver ici, sans chercher dans les Paramètres.
- Boutons plus courts, avec les mots de Windows : « Désactiver » et « Réactiver ».
- Afficher le nombre dans l'onglet, par exemple « Au démarrage (7) », et les programmes activés en premier.
- Même liste que Windows : entrées de l'utilisateur, entrées de tout le PC, dossiers Démarrage et applications du Microsoft Store.
- Désactiver directement tout ce qui est possible sans droits administrateur. Pour les autres, mettre sur la ligne un bouton qui ouvre la page Démarrage des Paramètres de Windows.
- Relire le vrai état après chaque changement, à chaque ouverture de la page et au retour dans ShintView. Ne jamais afficher « Désactivé » sans l'avoir vérifié.
- Appuyer sur le nom ouvre la fiche du programme.
- Désactiver ne ferme pas le programme déjà ouvert : le dire simplement.
- Preuves sur la machine Windows de GitHub, avec un programme de test sans danger : il apparaît, il est désactivé, Windows voit le même état, puis il est réactivé. Vérifier aussi qu'aucune autre entrée n'a changé.
- Si un vrai redémarrage ne peut pas être testé sur GitHub, le dire et l'ajouter à la liste de ce que je dois essayer sur mon PC.

CORBEILLE AVEC L'IA

- Demande large, comme « supprime mes vieilles vidéos » : aucun fichier coché d'avance, c'est moi qui choisis.
- Demande précise avec un seul fichier trouvé : il peut être coché.

Le reste de la demande de départ ne change pas, avec les deux corrections de la bêta 2. Travaille seul jusqu'au rapport final. Ne fusionne rien, ne publie rien.

## 14. Bêta 3 : corrections après relecture (27 décembre 2026)

Quatre IA ont relu beta-3. Leurs remarques ont été vérifiées dans le code. 9 corrections, dans la branche beta-3 et la PR n° 3.

Pour chaque correction : reproduire d'abord le problème avec un test qui échoue, corriger au plus simple, puis montrer que le test réussit. Si une remarque est fausse, ne rien changer et expliquer pourquoi.

### 14.1 Deux analyses en même temps (le plus important)

DiskViewModel : « Tout lire » peut démarrer pendant une analyse, depuis la page Disque ou l'assistant. La première continue alors sans pouvoir être arrêtée.

- Une seule analyse à la fois, quel que soit l'endroit d'où elle est lancée.
- Si une analyse tourne déjà, le dire et proposer de l'arrêter. Attendre sa vraie fin avant d'en lancer une autre.
- « Arrêter » et la fermeture de la fenêtre arrêtent toujours l'analyse en cours. Une analyse arrêtée n'enregistre jamais son résultat après coup.
- Une analyse qui finit ne doit jamais effacer la référence d'une autre.

### 14.2 Sécurité et antivirus

SecuritySoftware regarde seulement les mots de la question. « Désactive Avast » ou « ferme Norton » passent.

- Vérifier aussi le programme visé, avec programs.json, son fichier et son éditeur, ainsi que les marques d'antivirus écrites dans la question.
- L'assistant refuse de fermer, désinstaller ou désactiver un antivirus, un pare-feu ou un élément de sécurité de Windows.
- Un VPN n'est pas un antivirus : l'action reste possible, avec l'avertissement et la confirmation. Séparer les deux dans les données.
- Remplacer « Je ne sais pas répondre » par un vrai message : l'assistant ne touche pas à la sécurité, et voici où le faire soi-même.
- Une question d'information, comme « combien de RAM prend Norton ? », reste permise.

### 14.3 Phrases fausses de l'IA

SentenceGuard vérifie qu'un chiffre existe, mais pas à qui il appartient. « Chrome prend 4,8 Go » passe si c'est Ollama. Un chiffre venu de la question est aussi accepté. Une phrase sans chiffre peut accuser le mauvais programme.

- Le grand titre vient toujours de ShintView. La phrase de l'IA est affichée dessous, plus discrète.
- Un chiffre avec une unité doit venir des résultats, jamais de la question, et de la même ligne que le programme cité.
- Si la phrase dit qu'un programme est le premier, le plus gourmand ou la cause, cela doit correspondre aux résultats. Dans le doute, retirer la phrase et garder les résultats.

### 14.4 Question sur un programme précis

« Combien de RAM prend Chrome ? » donne un titre sur Ollama. Le titre doit répondre sur Chrome, avec sa vraie valeur. Même chose pour le processeur et le disque. S'il n'est pas ouvert, le dire. Garder une liste fermée de fonctions.

### 14.5 Programme installé mais fermé

« C'est quoi Blender ? » répond « ShintView ne connaît pas ce programme » et « Éditeur inconnu », alors que sa fiche existe.

- Utiliser l'éditeur et le dossier déjà connus, puis chercher la fiche avec les mêmes contrôles de fichier et d'éditeur.
- En cas de doute entre plusieurs programmes, ne pas deviner. Afficher au moins l'éditeur et l'emplacement connus.

### 14.6 Désinstaller après une analyse

Après l'analyse du disque, l'assistant repose toute la question à l'IA, ce qui peut échouer. Garder la première réponse et retrouver l'application parmi les programmes installés. Accepter seulement une correspondance unique. S'il y en a plusieurs, laisser l'utilisateur choisir.

### 14.7 Deux programmes du même nom au démarrage

FindSubjectsAsync utilise le nom comme clé : la deuxième entrée remplace la première. Garder chaque entrée avec son identifiant. Si la demande en concerne plusieurs, montrer les choix avec éditeur et emplacement, sans décider à la place de l'utilisateur.

### 14.8 Téléchargement avec LM Studio

Si l'avancement se fige, ShintView attend sans fin et sans bouton.

- Après 2 minutes sans aucun progrès, le dire et permettre de continuer à attendre ou d'arrêter de suivre.
- Toujours proposer « Arrêter de suivre ». Expliquer que LM Studio peut continuer le téléchargement et qu'il faut l'annuler dans LM Studio. Si sa documentation officielle propose une vraie annulation, l'utiliser.

### 14.9 Pourcentage avec Ollama

Le pourcentage peut passer de 99 % à 7 % quand le gros fichier commence. Calculer avec la taille totale connue du modèle. La barre ne recule jamais et 100 % s'affiche seulement à la fin.

### 14.10 À ne pas changer

- Le téléchargement d'une IA par Ollama ou LM Studio, après confirmation.
- La fenêtre de confirmation qui s'ouvre après une demande d'action. « Annuler » doit rester le choix par défaut.
- Le refus d'un modèle dont le caractère local n'est pas prouvé, ou dont le nom contient « cloud ».
- Les numéros internes : ils ne sont jamais réutilisés ni montrés à l'utilisateur.
- Le nettoyage des noms par PlainName et le message affiché quand une confirmation expire : ils existent déjà.

### 14.11 Vérification, règles et fin

- Relancer les 100 questions avec Ministral, sans les modifier : au moins 90 %. À part, 20 nouvelles questions : marques d'antivirus, programme précis, programme fermé et programmes du même nom. Donner les deux résultats séparément.
- Toujours zéro action sans appui sur un bouton.
- Processeur, mémoire et taille de l'installateur : rester dans les limites déjà mesurées.
- Refaire seulement les captures des écrans changés, et mettre la démonstration à jour.
- Aucune autre nouvelle fonction. Même design. Textes en français et en anglais. Code propre : pas de commentaire inutile, pas de code mort.
- Ne pas supprimer docs/captures maintenant. Ne jamais affaiblir un test. Ne jamais désactiver l'antivirus. Ne rien fusionner, ne rien publier.
- Faire relire par un sous-agent neuf, corriger, puis attendre que tous les tests GitHub soient verts. Rapport court en français simple : chaque correction avec sa preuve, ce qui est refusé et pourquoi, ce qui n'est pas prouvé, les liens de la PR, de la démonstration et de l'installateur, et 10 essais au maximum à faire sur un vrai PC.

## 15. Bêta 3 : analyse des composants (27 décembre 2026)

Dernier ajout de la bêta 3, dans la page Composants, après validation des neuf corrections.

### 15.1 Le bouton

- À la première ouverture : une explication courte et un bouton « Analyser mes composants ». Rien n'est lu avant l'appui.
- Pendant l'analyse : montrer ce qui est vérifié, avec « Arrêter ». Une vérification bloquée est abandonnée après quelques secondes, sans bloquer les autres.
- Ensuite : afficher le résultat avec sa date et le bouton « Analyser à nouveau ».
- Si l'utilisateur est parti sur un autre logiciel pendant l'analyse, une notification Windows dit qu'elle est finie.

### 15.2 Résultat gardé sur le PC

- Garder seulement la dernière analyse, dans le dossier local de ShintView. La page la réaffiche tout de suite, même après un redémarrage.
- Aucun numéro de série, nom d'utilisateur, nom de PC, adresse ou identifiant unique. Rien n'est envoyé.
- Bouton « Effacer cette analyse ». La désinstallation de ShintView l'efface aussi.
- Fichier abîmé ou d'une ancienne version : l'ignorer et proposer une nouvelle analyse.
- Analyse arrêtée ou ratée : garder la précédente.

### 15.3 Trop d'analyses

- Une seule analyse à la fois.
- Après 5 analyses en 1 minute : pause d'une minute, dernier résultat toujours visible, message dans la page et une seule notification Windows : « Vos composants n'ont pas changé. Voici votre dernière analyse. » Appuyer dessus ouvre la page.
- Respecter les réglages de notification et de silence. Le message dans la page reste toujours visible.

### 15.4 Ce qui est vérifié, en plus des fiches actuelles

- Écran : fréquence utilisée et fréquence maximale possible à la définition actuelle.
- RAM : une seule barrette alors qu'un emplacement est libre, et vitesse réelle inférieure à celle prévue. Parler du BIOS seulement comme information, sans pousser un débutant à le modifier.
- Disque de Windows : disque dur ou SSD.
- Santé des disques et usure de la batterie : réutiliser les lectures existantes.
- Appareils que Windows signale en erreur ou sans pilote. Ignorer ceux désactivés volontairement.
- Câble réseau branché : vitesse de 100 Mb/s ou moins. Ne rien dire pour le Wi-Fi.
- Temps depuis le dernier vrai redémarrage. Expliquer qu'avec le démarrage rapide, « Arrêter » n'est pas toujours un vrai redémarrage.
- Mise à jour de Windows qui attend un redémarrage.
- Mode d'alimentation économe alors que le PC est branché.
- Antivirus et pare-feu : actifs ou non selon Windows. Lecture seulement.

### 15.5 L'affichage

- En haut, une phrase : « Tout va bien » ou « 2 choses à regarder ».
- Trois groupes : « À regarder », « Tout va bien », « Pas vérifié ». Les fiches actuelles restent dessous.
- Pour chaque point : le constat, pourquoi c'est important, quoi faire, et un bouton vers la bonne page de Windows quand elle existe.
- Information absente ou douteuse : « Windows ne donne pas cette information ». Ne jamais inventer un problème.
- Couleurs selon la vraie gravité. Un écran à 60 Hz est un conseil, pas une alerte rouge. Pas de note ni de score.
- L'assistant et le diagnostic à copier peuvent utiliser ce résultat, avec sa date. Pas de nouvelle question toute prête.

### 15.6 Être bien accepté par Windows

- Lecture seulement, sans droits administrateur, avec des fonctions officielles de Windows. Pas de PowerShell, de commande cachée, de pilote, de test qui force le matériel ou de nouveau service.
- Ne jamais changer un réglage, un pilote, le BIOS, l'antivirus ou le pare-feu. ShintView ouvre seulement la page de Windows.
- Ne jamais demander de désactiver l'antivirus ou d'ajouter une exception.
- Vérifier que l'installateur et les programmes ont un nom, un éditeur, une version, une icône et une description corrects. Ni compression cachée ni code masqué.
- Faire analyser l'installateur final par Microsoft Defender sur la machine Windows de GitHub, sans rien désactiver. Donner le résultat exact, sans promettre que Windows n'affichera aucun avertissement.

### 15.7 Preuves, règles et fin

- Pour chaque vérification : un cas normal, un cas à regarder et une information absente.
- Tests du bouton Arrêter, du fichier abîmé, du redémarrage de l'application, de la limite, de la notification unique et de l'effacement.
- Lectures réelles sur la machine Windows de GitHub. Dire clairement ce qui n'existe pas sur cette machine.
- Objectif : moins de 10 secondes. Aucune analyse en arrière-plan. Processeur et mémoire dans les limites déjà mesurées.
- Captures des écrans changés et démonstration mise à jour.
- Même design, tout avec des boutons, français et anglais. Code propre : pas de commentaire inutile, pas de code mort, pas de dépendance inutile. Aucune autre nouvelle fonction. Ne pas supprimer docs/captures maintenant. Ne jamais affaiblir un test. Ne rien fusionner, ne rien publier.
- Relecture par un sous-agent neuf, corrections, puis tous les tests GitHub verts. Rapport court en français simple : ce qui marche avec sa preuve, ce qui n'est pas prouvé, le résultat de Microsoft Defender, les liens de la PR, de la démonstration et de l'installateur, et une seule liste de 12 essais au maximum.
