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

**Arrêt ici jusqu'à « continue ».**

## Étape 2 : fonctions

L'ordre va du plus utile à la promesse au plus secondaire, avec les risques traités tôt.

| N° | Tâche | Critère de réussite |
|---|---|---|
| 1 | Réglages enregistrés, fichier abîmé réparé | Tests avec fichiers vides, tronqués et valeurs absurdes |
| 2 | Moteur de règles et environ 20 phrases | Tests des seuils, durées, marge de 5 points, 2 langues |
| 3 | Mesures Windows | Machine Windows : écart faible avec une charge connue ; carte absente = « Non disponible » |
| 4 | Historique d'une heure en mémoire | Test : 3 600 points au maximum, rien sur le disque |
| 5 | Programmes et fermeture | Machine Windows : programme de test fermé, puis forcé ; programmes vitaux refusés |
| 6 | Alertes, 8 sons, ne pas déranger | Tests de délai et d'heure ; script qui recrée les mêmes sons |
| 7 | Widget sur le bureau | Machine Windows : ne prend pas le focus, se cache en plein écran |
| 8 | Analyse normale du disque | Disque virtuel NTFS : tailles exactes |
| 9 | Scanner administrateur et `$MFT` | Mêmes tailles que l'analyse normale ; empreinte vérifiée |
| 10 | Filtres du disque et « C'est quoi ? » | Tests sur arborescences connues ; liens physiques exclus des doublons |
| 11 | Corbeille | Machine Windows : fichier retrouvé dans la Corbeille ; chemins interdits refusés |
| 12 | Installateur, mises à jour, désinstallation | Machine Windows : rien ne reste ; Defender actif |
| 13 | Mesures de performance | Vrais chiffres dans la PR |
| 14 | Workflow de publication, README, notices | Workflow prêt, non lancé |
| 15 | Relecture par un sous-agent neuf, corrections, CI complète | Liste des remarques et réponses dans la PR |
