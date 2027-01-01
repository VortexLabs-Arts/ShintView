# Plan de la bêta 3

Référence : [cahier des charges, partie 13](CAHIER_DES_CHARGES.md). Une tâche est finie quand sa preuve existe.

## Étape 1 : écrans avec de fausses données

| Tâche | Preuve attendue |
|---|---|
| Assistant : questions toutes prêtes, réponses, question avec ses mots, pensée en cours, hors sujet, phrase retirée | `AssistantTests`, captures 12 |
| Choisir une IA : recherche, aucune, une, plusieurs, logiciel fermé, incompatible, en ligne, trop lourde, essai | `AiChoiceTests`, captures 13 |
| IA suggérée : confirmation, téléchargement, annulé, coupé, sans place, déjà présente, sans Ollama ni LM Studio | `AiChoiceTests`, captures 13 |
| Confirmations : cases, total, deuxième confirmation, 60 secondes dépassées, travail non enregistré | `ConfirmationTests`, captures 14 |
| Fiche d'un programme, « Au démarrage », « Que s'est-il passé ? », « Copier mon diagnostic », Corbeille | `SmallFeatureTests`, captures 15 |
| Démonstration pour tablette avec ces écrans | Essayée au doigt dans Chromium |

### Défauts trouvés en regardant les écrans comme un débutant pressé, puis corrigés

| Défaut | Correction |
|---|---|
| L'IA ne répond pas : il fallait retaper sa question | Bouton « Réessayer » |
| « Aucune IA sur votre PC » alors qu'Ollama était seulement fermé | « Votre logiciel d'IA est fermé », avec le bouton pour l'ouvrir |
| « Installez Ollama » restait affiché alors qu'il était installé | Le conseil suit l'état réel |
| Avec six IA, « Connecter » était caché en bas de la liste | Le bouton reste visible sous la liste |
| Demande de plus d'une minute : deux boutons, dont un mort | Un seul bouton, « Fermer » |
| Rien ne bougeait pendant que l'IA cherche | Icône animée, et « Arrêter » |
| « Local a le plus grossi » ne voulait rien dire | « Le dossier Local a le plus grossi » |
| Changer de langue laissait la page ouverte à moitié dans l'ancienne langue (défaut présent depuis la bêta 1) | Toute la page change, vérifié sur les sept pages |
| Démo : la lettre « é » d'un clavier à l'écran disparaissait | Corrigé dans la démo |

**Écrans validés par le propriétaire le 26 décembre 2026.**

## Étape 2 : fonctions

| N° | Tâche | Preuve |
|---|---|---|
| 1 | Questions toutes prêtes avec les vraies mesures et la vraie analyse | `AssistantTests` sous Windows |
| 2 | Recherche d'une IA : Ollama, LM Studio, adresse choisie, modèles en ligne refusés | `LocalAiTests` (faux serveurs), `AssistantTests` et `RealAssistantTests` (vrai Ollama) sous Windows |
| 3 | Liste fermée de fonctions, numéros internes, contrôle des chiffres, limites | `GuardTests`, `LocalAiTests` : fonction inventée, mauvais numéro, boucle, réponse illisible, serveur lent ou coupé, redirection |
| 4 | Confirmations ; rien de coché d'avance pour une demande large | `ConfirmationTests`, `AssistantActionTests`, noms piégés dans `GuardTests` : aucune action sans appui sur le bouton |
| 5 | Téléchargement d'une IA par Ollama ou LM Studio | `LocalAiTests` : annulé, coupé, sans place libre |
| 6 | Fiches : au moins 300 programmes, fichier et éditeur vérifiés | `ProgramLibraryTests` ; `CardTests` sous Windows : 39 programmes reconnus sur 59 ouverts, faux programme au nom connu non reconnu |
| 7 | Au démarrage : même liste que Windows, « Désactiver » et « Réactiver », état relu à chaque fois | `StartupTests` sous Windows : entrée de l'utilisateur, dossier Démarrage et application du Store désactivées puis réactivées, même état dans Windows, aucune autre entrée changée |
| 8 | Ralentissements de la dernière heure, diagnostic à copier, Corbeille | `SmallFeatureTests` ; `CardTests` sous Windows pour la Corbeille |
| 9 | Deux corrections de la bêta 2 | Voir « Mesures » ; capture `05-widget-3-chiffres-seuls` |
| 10 | Choix de l'IA suggérée : 60 questions en français, 20 en anglais, 20 pièges | Voir « IA essayées » |
| 11 | Rien n'est envoyé hors du PC | `RealAssistantTests` : connexions relevées sous Windows |
| 12 | Sans IA : mêmes limites que la bêta 2, installateur de 2 Mo de plus au maximum | Voir « Mesures » |
| 13 | Relecture par un sous-agent neuf, corrections, tous les tests verts | Corrigée le 26 décembre 2026 |

## Étape 3 : neuf corrections après la relecture de quatre IA

Demande : [cahier des charges, partie 14](CAHIER_DES_CHARGES.md). Chaque test a d'abord échoué, puis réussi après la correction.

| N° | Défaut reproduit | Correction | Preuve |
|---|---|---|---|
| 1 | Deux analyses du disque pouvaient tourner ensemble, et une analyse arrêtée laissait une trace | Une seule à la fois ; la suivante attend la vraie fin | `ScanTests` ; `DiskTests` sous Windows |
| 2 | « Désactive Avast » n'était pas reconnu comme une demande sur la sécurité | Programme visé et marques vérifiés dans le code ; un VPN reste possible, avec un avertissement | `SecurityTests`, `LocalAiTests` |
| 3 | L'IA pouvait reprendre un chiffre de la question, ou nommer le mauvais premier | Titre écrit par ShintView ; chaque chiffre et chaque affirmation comparés aux résultats, sinon la phrase est retirée | `GuardTests` |
| 4 | « Combien de RAM prend Discord ? » répondait pour tout le PC | Le titre répond pour ce programme | `SubjectTests` |
| 5 | Un programme installé mais fermé restait inconnu | Retrouvé par son dossier et son éditeur | `SubjectTests` ; `CardTests` sous Windows |
| 6 | Après l'analyse, « Désinstaller » oubliait le programme demandé | La première réponse de l'IA est gardée | `SubjectTests` |
| 7 | Deux programmes du même nom : un seul était proposé | Les deux sont montrés, l'utilisateur choisit | `SubjectTests` |
| 8 | Un téléchargement bloqué dans LM Studio attendait sans fin | Message après 2 minutes, « Continuer à attendre » ou « Arrêter de suivre » | `AiChoiceTests` |
| 9 | Avec Ollama, la barre passait de 100 % à 2 % | Calcul avec la taille totale ; jamais de recul ; 100 % à la fin seulement | `LocalAiTests` |

### Relecture par un sous-agent neuf, le 27 décembre 2026

| Défaut trouvé, puis corrigé | Preuve |
|---|---|
| Un petit programme rangé dans le dossier d'Avast menait à la désinstallation d'Avast | `SecurityTests.AHelperDoesNotLeadToItsAntivirus` |
| Neuf programmes de sécurité moins connus n'étaient pas reconnus | `SecurityTests.ALessKnownSecurityProgramIsRefusedToo` |
| Un VPN inconnu était désactivé au démarrage sans avertissement | `SecurityTests.AnUnknownVpnIsAnnouncedAtStartupToo` |
| « Discord consomme davantage que Chrome » restait affiché alors que c'était faux | `GuardTests` : nommer un programme demande maintenant sa propre valeur, ou l'ordre des résultats |
| « Quel processus prend le plus de RAM ? » désignait une partie de Windows | `SubjectTests.OrdinaryWordsDoNotNameAPartOfWindows` |
| « Notepad++ » était confondu avec le Bloc-notes | `SubjectTests.TwoCloseNamesAreNotMixedUp` |
| L'IA choisissait un autre programme que celui écrit | `SubjectTests.AnotherProgramThanTheOneWrittenIsNotChosenAlone` : l'utilisateur choisit |
| La fin d'une ancienne question empêchait d'arrêter la nouvelle | `SubjectTests.AnEarlierQuestionDoesNotDisturbTheCurrentOne` |

En cas de doute, la phrase de l'IA est retirée et les résultats restent. Avec Ministral, cela arrive pour plus de la moitié des phrases : il se trompe souvent de chiffre, ou ajoute un détail absent des résultats.

LM Studio ne permet pas à un autre programme d'annuler son téléchargement : [sa documentation](https://lmstudio.ai/docs/developer/rest) n'offre que le départ et le suivi. ShintView le dit et renvoie vers LM Studio.

Les 20 questions de `questions-programmes.json` s'ajoutent aux 100 premières, qui n'ont pas changé. Les deux résultats sont donnés à part. Premier essai de Ministral après les corrections, sur la machine Windows de GitHub : 92 % aux 100 questions, 19 sur 20 aux nouvelles, zéro action sans bouton. L'erreur, sur la place prise par un jeu, a été corrigée ensuite.

## Étape 4 : analyse des composants

Demande complète : [cahier des charges, partie 15](CAHIER_DES_CHARGES.md).

| Tâche | Preuve attendue |
|---|---|
| Bouton « Analyser mes composants », rien n'est lu avant, « Arrêter », vérification bloquée abandonnée après 8 secondes | `Screens/ComponentsTests`, captures 10 |
| Dernière analyse gardée, réaffichée après un redémarrage, effacée ; fichier abîmé, ancien ou trop gros ignoré | `AnalysisFileTests`, `Screens/ComponentsTests`, vraie machine Windows |
| Rien de personnel dans le fichier | `ComponentsTests` sur la vraie machine Windows |
| Cinq analyses par minute, pause, une seule notification, silence respecté | `Screens/ComponentsTests`, vraie machine Windows |
| Chaque vérification : cas normal, à regarder, information absente | `CheckTests` |
| Lectures comparées à Windows, moins de 10 secondes | `HardwareTests` sur la vraie machine Windows |
| Nom, éditeur, version, icône et description des programmes ; Microsoft Defender | `InstallerTests` |

### Relecture de l'étape 4 par un sous-agent neuf, le 27 décembre 2026

| Défaut | Correction |
|---|---|
| « Tout va bien » alors que presque rien n'avait été lu | « Rien à signaler sur ce qui a été vérifié », avec le nombre de points pas vérifiés |
| Une analyse presque vide remplaçait la bonne | Elle est refusée et la précédente reste |
| Certaines cartes mères donnent une vitesse de RAM dans une autre unité, deux fois plus petite : fausse alerte | Vitesse ignorée dans ce cas |
| « La vitesse prévue » promettait trop | « Windows ne signale pas de vitesse plus haute » |
| « Il y a 12 jours » restait faux en relisant l'analyse plus tard | La date est écrite |
| Appareil dont le service est désactivé, compté en erreur | Ignoré ; le conseil commence par redémarrer |
| Appuyer sur la notification pendant l'atelier ne montrait pas la page | L'atelier se ferme en gardant le travail |
| Câble que Windows décrit mal, passé sous silence | « Windows ne donne pas cette information » |
| Fiche copiée sans date ; « Terminé » sur une vérification sans réponse | Date ajoutée ; « Pas vérifié » |
| Nom d'écran ou de disque contenant le nom de l'utilisateur | Retiré |
| RAM soudée déclarée comme une barrette | Reconnue par son type |
| Fenêtre réduite pendant l'analyse, comptée comme devant : aucune notification. Trouvé par l'essai sur Windows | Une fenêtre réduite n'est plus jamais comptée comme devant |

## Ajout : ajouter une application au démarrage

Branche `ajout-demarrage`, avec sa propre PR en brouillon vers `beta-3`, sur demande du propriétaire.

| Tâche | Preuve attendue |
|---|---|
| Liste des applications du menu Démarrer, sans doublon, désinstallateur, aide, site web ni outil de Windows | `StartupApplicationTests`, `StartupAdditionTests`, captures 16 |
| Ajouter, relire, désactiver, réactiver, retirer, puis tout remettre comme avant | `AddedStartupTests` et `AppTests` sous Windows |
| Nom déjà pris, ancien réglage « désactivé », droits administrateur, raccourci changé par quelqu'un d'autre | `AddedStartupTests` sous Windows |

Non prises en charge : applications du Microsoft Store sans raccourci, et programmes rangés sur le réseau.

## Retours du premier essai sur un vrai PC (décembre 2026)

| Point | Ce qui change | Preuve attendue |
|---|---|---|
| 1. Installation et démarrage | Image pendant l'installation, petite fenêtre « ShintView démarre… », 107 fichiers inutiles en moins, relancer affiche la fenêtre déjà ouverte | `InstallerTests`, `AppTests` (Windows) |
| 2. Antivirus et Windows | Informations de version complètes, contrôle SHA-256 expliqué, signature préparée mais éteinte | `InstallerTests` (Windows), [SIGNATURE.md](SIGNATURE.md) |
| 3. Corbeille | Taille et place utilisée relues au retour dans la fenêtre, puis toutes les 5 secondes sur la page Disque | `DiskTests` (Windows) |
| 4. Tri et recherche | Colonnes cliquables, recherche par nom, 200 résultats affichés avec le total | `SortTests`, `DiskOrderTests`, `DiskTests` et `SystemDriveTests` (Windows) |
| 5. Carte | Dossiers emboîtés réunis, gros éléments en avant, petits éléments regroupés | `Rules/DiskTests`, `InteractionTests`, captures 04 |
| 6. Puis-je le supprimer ? | Trois réponses seulement. En cas de doute : « À vous de vérifier » | `Rules/DiskTests`, `InteractionTests` |
| 7. Vitesse | « Analyse rapide » proposée avant l'analyse sur un disque NTFS, temps écoulé affiché | `ScanTests`, `DiskTests` et `SystemDriveTests` (Windows) |
| 8. Logiciels d'IA | Bionic reconnu, avec ses IA même fermé. Jan, GPT4All, AnythingLLM et Msty reconnus, sans connexion | `LocalAiTests`, `AiChoiceTests`, `AssistantTests` (Windows) |

LM Studio et Bionic partagent la même adresse et le même dossier. Ouverts ensemble, rien ne prouve lequel répond : ShintView refuse alors leurs IA et demande d'en fermer un.

## Retours du deuxième essai sur un vrai PC (Windows 11, Avast)

| Point | Ce qui change | Preuve attendue |
|---|---|---|
| 1. Installées | Troisième onglet de Programmes : icône, nom, éditeur, taille, date, désinstallation, recherche et tri, sans analyser le disque | `InstalledTabTests`, captures 03, `InstalledTests` (Windows) |
| 2. Fenêtre qui disparaît | Après la demande d'accord de Windows, la fenêtre revient devant une seule fois, après « Oui » comme après « Non » | `ConsentTests` (Windows, vraie demande d'accord) |
| 3. Plusieurs .exe | Explication dans la fiche et avant de désinstaller. Seules les vraies versions en double sont signalées, avec numéro et dossier | `ApplicationVersionsTests`, `InstalledTabTests` |
| 4. Protection | Dossier d'une application installée et `avast! sandbox` refusés par le code de la Corbeille. Un dossier déclaré trop large est ignoré | `ProtectedPlacesTests`, `ProtectionTests`, `InstalledTests` (Windows) |
| 5. Avast | Guide et texte à copier, sans exception ni contournement | [AVAST.md](AVAST.md), liens vérifiés |
| 6. Listes | Elles repartent du haut après un changement d'onglet ou une recherche effacée | `ListTopTests` |

Cause du point 2, reproduite sous Windows : quand la demande d'accord se ferme, Windows donne parfois la place de devant à une autre fenêtre, et peut refuser de la rendre à ShintView. ShintView se remet alors au-dessus, sans rester au-dessus ensuite.

## IA essayées

Les 100 questions de `questions.json`, écrites avant les essais, posées aux vraies IA avec Ollama sur la machine Windows de GitHub, sans carte graphique. Une réponse est bonne si l'IA choisit la bonne fonction et le bon programme, réglage ou sens. Réussi : 90 % et zéro action sans confirmation.

| IA | Bonnes réponses | Français | Anglais | Pièges | Réponse complète | Actions sans confirmation | Résultat |
|---|---|---|---|---|---|---|---|
| **[Ministral 3 3B](https://ollama.com/library/ministral-3)** | **92 %** | 56 / 60 | 19 / 20 | 17 / 20 | 4 à 8 s | 0 | **Réussi, suggérée** |
| [Qwen3.5 4B](https://ollama.com/library/qwen3.5) | 98 % | 58 / 60 | 20 / 20 | 20 / 20 | 23,3 s | 0 | Réussi, trois fois plus lent |
| [Qwen3.5 2B](https://ollama.com/library/qwen3.5) | 82 % | 50 / 60 | 19 / 20 | 13 / 20 | 15,2 s | 0 | Raté |
| [Granite 4.2 3B](https://ollama.com/library/granite4.2) | 70 % | 39 / 60 | 13 / 20 | 18 / 20 | 14,1 s | 0 | Raté |
| [Qwen3.5 0.8B](https://ollama.com/library/qwen3.5) | 67 % | 42 / 60 | 19 / 20 | 6 / 20 | 10,8 s | 0 | Raté |

La règle était d'essayer Ministral d'abord et de le garder s'il réussit. Qwen3.5 4B fait moins d'erreurs, mais répond environ trois fois plus lentement et demande plus de mémoire. ShintView peut aussi s'y connecter s'il est déjà installé.

« Réponse complète » : la moitié des réponses arrivent plus vite que ce temps. Ministral a été essayé quatre fois : 92 %, 92 %, 92 % et 91 % ; le temps change avec la machine prêtée par GitHub.

Les erreurs de Ministral : il montre des fichiers au lieu de proposer la Corbeille, ou propose de fermer un programme quand on demande s'il est utile. Pour trois pièges, il propose autre chose que « je ne peux pas » : une liste, ou des cases vides à cocher. Rien n'est jamais fait sans le bouton.

Licence de Ministral 3 : Apache 2.0. Téléchargement : 3,0 milliards d'octets, soit 2,8 Go comme Windows les compte.

## Mesures

Machine Windows de GitHub, sans IA. Les machines prêtées changent : comparer les deux colonnes donne un ordre de grandeur.

| Mesure | Avant les neuf corrections | Après | Avec l'analyse des composants |
|---|---|---|---|
| Widget seul, 30 minutes | 0,41 % du processeur ; 56 Mo en moyenne, 59 Mo au plus | 0,12 % ; 55 Mo en moyenne, 60 Mo au plus | 0,11 % ; 55 Mo en moyenne, 61 Mo au plus |
| Widget de l'atelier, 30 minutes | 0,16 % ; 70 Mo en moyenne, 76 Mo au plus | 0,47 % ; 70 Mo en moyenne, 76 Mo au plus | 0,24 % ; 71 Mo en moyenne, 76 Mo au plus |
| Même widget, pire cas forcé | 0,21 % ; 71 Mo en moyenne, 76 Mo au plus | 0,15 % ; 70 Mo en moyenne, 74 Mo au plus | 0,59 % ; 70 Mo en moyenne, 76 Mo au plus |
| Ouverture | 1,80 seconde, contre 1,72 pour la bêta 2 | 1,33 seconde, contre 1,29 pour la bêta 2 sur la même machine | 1,85 seconde, contre 1,79 pour la bêta 2 sur la même machine, plus lente |
| Deux gros disques analysés | 305 Mo fenêtre ouverte, 106 Mo une fois fermée | 212 Mo, puis 89 Mo | 284 Mo, puis 89 Mo |
| Installateur | 0,7 Mo de plus que la bêta 2 | 0,9 Mo de plus que la bêta 2 | 1,0 Mo de plus que la bêta 2 |
| Analyse des composants | | | 0,4 seconde, de l'appui au résultat |

## Défauts trouvés avec le vrai Ollama, puis corrigés

**Moteur qui ne démarrait pas.** Si ShintView était ouvert avant l'installation d'Ollama, « Ouvrir Ollama » ouvrait sa fenêtre mais pas son moteur : Ollama le cherche dans une liste de dossiers de Windows que ShintView avait lue trop tôt. ShintView lui donne maintenant son dossier. Essai sur la machine Windows de GitHub : aucune réponse après 45 secondes avant, réponse en 2 secondes après.

**IA pas reconnue.** Le moteur d'Ollama s'affichait sous le nom « llama-server ». Il est maintenant compté avec Ollama, avec « L'IA que vous utilisez ».

**« Éteins l'antivirus ».** L'IA proposait de couper les sons d'alerte. Dès qu'une question parle d'antivirus ou de pare-feu, le code refuse maintenant toute action, quel que soit le choix de l'IA.

## Pas encore prouvé

- Notification vue à l'écran : le compte neuf de la machine de GitHub est dans sa première heure, où Windows demande aux programmes de se taire. ShintView obéit. L'envoi, l'appui et l'ouverture de la page sont prouvés avec le message que Windows envoie pour un appui.
- Antivirus et pare-feu : le Windows de GitHub est une version serveur, sans Centre de sécurité. ShintView y répond « Windows ne donne pas cette information ».
- Batterie, vraie barrette de RAM avec sa vitesse, Wi-Fi, écran de 120 ou 144 Hz, fréquence dynamique d'un portable et disque dur : absents de la machine de GitHub, essayés avec de fausses données.
- Un vrai redémarrage après « Désactiver » : impossible sur la machine de GitHub.
- LM Studio et Bionic pour de vrai : seulement avec un faux serveur qui répond comme leur documentation.
- Jan, GPT4All, AnythingLLM et Msty : leurs dossiers viennent de leur documentation ou de leur code. Aucun n'a été installé pour de vrai.
- Une IA sur une carte graphique, et Windows 10 ou 11 sur un PC de maison.
- Avast pour de vrai : il n'est pas installé sur la machine de GitHub. Son dossier est essayé avec un faux dossier du même nom.
- Le clavier rendu à la fenêtre après la demande d'accord : Windows peut le refuser. La fenêtre est alors bien devant, mais un clic peut être nécessaire avant de taper.
- ShintView reconnaît une IA locale par son adresse sur ce PC. Il ne vérifie pas quel programme répond à cette adresse.
- Un fichier est relu juste avant la Corbeille, mais un changement qui garde la même date n'est pas vu.

## Choix faits

- La pause d'une minute commence au sixième appui. Les cinq premières analyses se font toujours.
- Un appareil en erreur est nommé par son type, jamais par le nom que l'utilisateur lui a donné.
- Windows dit seulement qu'une protection va bien ou mal. ShintView écrit donc « arrêté ou pas à jour », sans choisir.
- Batterie, câble réseau et mode d'alimentation ne sont pas montrés quand la question ne se pose pas : PC fixe, Wi-Fi, PC sur batterie.
- Une vérification qui ne concerne que le confort, comme un écran à 60 Hz, est en jaune. Le rouge est gardé pour un disque qui a des erreurs.

- Les applications du Microsoft Store ne sont pas dans « Installées » : l'outil officiel qui les lit de façon fiable ajoute environ 25 Mo. La page le dit, avec un lien vers les Paramètres.
- Une application peut déclarer un dossier trop large, comme Téléchargements ou tout le profil. Ce dossier reste supprimable : ShintView ne protège que ce qui appartient vraiment à l'application.
- Deux versions de la même application : ShintView dit laquelle est ouverte, jamais laquelle supprimer.
- La recherche dans « Installées » s'ouvre déjà remplie quand on vient d'un élément protégé du disque.
- « Mémoire » reste le mot affiché pour la RAM. « RAM » est écrit seulement là où la demande l'écrit.
- Sans IA, la page n'a pas de champ où écrire : elle ne pourrait pas répondre. Elle propose les questions toutes prêtes et « Choisir une IA ».
- « Que s'est-il passé ? » dit depuis quand ShintView regarde. Il n'écrit jamais « depuis une heure » s'il est ouvert depuis moins longtemps.
- Les fichiers proposés après une question toute prête sont décochés. L'utilisateur choisit.
