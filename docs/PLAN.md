# Plan de la bêta 1

Chaque tâche est finie seulement quand sa preuve existe.

## Étape 0 : cadrage

- [x] Cahier des charges, plan, `CLAUDE.md` de moins de 100 lignes.
- [x] Branche `beta-1` et une seule PR en brouillon.

## Étape 1 : écrans avec de fausses données

| Tâche | Critère de réussite |
|---|---|
| Couleurs, tailles et police à un seul endroit | Test : aucune couleur écrite ailleurs que dans `Palette.axaml` |
| Contraste | Test : 4,5 au minimum pour chaque texte et lien, sombre et clair |
| Couleurs d'état jamais sur du texte | Test sur tous les écrans affichés |
| Langues | Test : mêmes clés et mêmes trous en anglais et en français ; aucun texte coupé à 1024 x 640 |
| Écrans demandés | Captures sombre et clair, anglais et français, dans `docs/captures/` |
| États vide, chargement, erreur | Une capture par état |
| Critique et corrections | Liste dans la PR |

**Terminée et validée.**

## Étape 2 : fonctions

Un commit par fonction testée.

| N° | Tâche | Critère de réussite |
|---|---|---|
| 1 | Cases cochées en neutre | Test : le bleu ne remplit plus aucune case ; captures |
| 2 | Réglages enregistrés, fichier abîmé réparé | Tests avec fichiers vides, tronqués et valeurs absurdes |
| 3 | Moteur de règles et environ 20 phrases | Tests des seuils, durées, marge de 5 points, 2 langues |
| 4 | Mesures Windows et historique d'une heure | Machine Windows : écart faible avec une charge connue ; carte absente = « Non disponible » ; 3 600 points au maximum, rien sur le disque |
| 5 | Vraie application : accueil branché, icône près de l'horloge, une seule fenêtre | Machine Windows : lancée, pilotée, capturée |
| 6 | Programmes et fermeture | Machine Windows : programme de test fermé, puis forcé ; programmes vitaux refusés |
| 7 | Alertes, 8 sons, ne pas déranger | Tests de délai et d'heure ; script qui recrée les mêmes sons |
| 8 | Widget : « Chiffres seuls », cercles, motifs, couleurs libres, styles nommés | Captures sur fond blanc, noir, gris et image ; test de lisibilité avec motif et transparence |
| 9 | Widget sur le bureau, premier plan, clics traversants | Machine Windows : au-dessus d'un plein écran sans bordure, sans focus, clics reçus dessous, retour après redémarrage de l'Explorateur |
| 10 | Analyse normale du disque | Disque virtuel NTFS : tailles exactes |
| 11 | Scanner administrateur et `$MFT` | Mêmes tailles que l'analyse normale ; empreinte vérifiée |
| 12 | Doublons, Jeux et applications, Ce qui a grossi, autres filtres | Tests sur arborescences connues ; liens physiques exclus des doublons ; captures |
| 13 | Corbeille | Machine Windows : fichier retrouvé dans la Corbeille ; chemins interdits refusés |
| 14 | Installateur, mises à jour, désinstallation | Machine Windows : rien ne reste ; Defender actif |
| 15 | Mesures de performance | Vrais chiffres dans la PR : ouverture, 30 minutes de widget, 1 million de fichiers |
| 16 | Workflow de publication, README, notices | Workflow prêt, non lancé |
| 17 | Relecture par un sous-agent neuf, corrections, CI complète, captures regardées | Remarques et réponses dans la PR |

**Tâches 1 à 17 faites.** Chiffres relevés sur la machine Windows de GitHub, 4 cœurs :

| Mesure | Objectif | Résultat |
|---|---|---|
| Widget seul, 30 minutes, processeur | moins de 1 % | 0,07 et 0,11 % en moyenne (deux mesures) |
| Widget seul, 30 minutes, mémoire | moins de 150 Mo, sans monter | 67 Mo en moyenne, 73 Mo au plus, stable (deux mesures) |
| Fenêtre ouverte sur l'accueil, 5 minutes, processeur | moins de 3 % | 0,68 % en moyenne, 1,29 % au plus sur 10 s |
| Ouverture | moins de 2 s | 1,4 et 2,2 s la première fois, 0,9 à 2,0 s ensuite (deux mesures) |
| 1 million de petits fichiers | moins de 15 s | 0,4 et 0,7 s sans droits, 4,4 et 6,7 s avec (deux mesures) |
| Disque C: réel, 1,45 million d'éléments | | 11 s avec droits ; sans droits, 382 s la première fois, 8 s ensuite |
