# Plan de la bêta 2

Référence : [cahier des charges, partie 12](CAHIER_DES_CHARGES.md). Une tâche est finie quand sa preuve existe.

## Étape 1 : écrans avec de fausses données

| Tâche | Preuve |
|---|---|
| Catalogue des pièces, règles de placement, dessin commun à l'aperçu et au bureau | `DesignTests`, `PieceTests` |
| Chaque pièce dans tous ses états et toutes ses tailles, 500 widgets au hasard, aucun réglage inutile | `PieceTests` |
| Atelier : catalogue, modifier, placer, ranger, mêmes couleurs, états, annuler et rétablir, clavier, travail gardé | `WorkshopTests`, captures 09 et 11 |
| 8 modèles faits avec les pièces du catalogue | `WorkshopTests`, captures `09-modele-*` |
| Écran Composants avec 3 PC d'exemple | `HardwareTests`, captures 10 |
| Démo navigateur pour tablette (`tests/ShintView.Demo`), hors de l'application Windows | Essayée au doigt dans Chromium |

**Faite.** Un modèle arrive sur le bureau en 4 clics : Widget, « Créer le mien », un modèle, « Mettre sur le bureau ». Un widget fait avec le catalogue demande 4 clics dans l'atelier : « Partir de rien », une valeur, une pièce, « Mettre sur le bureau ».

**Validée, avec 4 corrections faites avant l'étape 2 :** barre épaisse lisible, courbes plus hautes, « Sans fond », aperçus de style sans texte (`PieceTests`, `WorkshopTests`, captures `07-barre-epaisse-*`, `07-sans-fond-*`, `09-modele-*`, `09-modifier-*`).

À la fin de l'étape 1, l'écran Composants n'affiche que « Non disponible » dans la vraie application : la lecture du matériel vient à l'étape 2. Les pièces « Réseau » aussi : la mesure de la vitesse n'est pas encore branchée.

## Étape 2 : fonctions

| N° | Tâche | Preuve attendue |
|---|---|---|
| 1 | Images : réduction, réenregistrement, informations cachées retirées | Photo avec un lieu : plus aucune trace dans le résultat |
| 2 | Export et import durcis | 20 fichiers abîmés ou piégés refusés ; aller-retour identique, image comprise |
| 3 | Widget créé affiché sur le bureau | Vraie application sous Windows, image comparée à l'aperçu à 100, 125, 150 et 200 % |
| 4 | Travail gardé après une fermeture brutale | Vraie application arrêtée puis relancée |
| 5 | Lecture du matériel : DXGI, WMI et API Windows, chaque fiche séparée | Machine Windows de GitHub, valeurs comparées à celles de Windows |
| 6 | Mesure de la vitesse du réseau, reçue et envoyée | Machine Windows de GitHub, pendant un téléchargement |
| 7 | « Copier ma fiche » sans donnée personnelle | Test avec nom d'utilisateur, nom du PC, adresses et numéros de série de la machine |
| 8 | Performance d'un widget créé | Moins de 1 % du processeur et 150 Mo pendant 30 minutes |
| 9 | Relecture par un sous-agent neuf, corrections, CI complète, captures Windows regardées | Remarques et réponses dans la PR |

## Choix faits

- Les températures auront leur place à droite de chaque fiche, à côté de « Détails ». Rien n'y est affiché aujourd'hui.
- « Mettre sur le bureau » est grisé tant que le widget est vide.
- 9 styles au lieu de 8 pour les pourcentages : tous les exemples de la demande y sont.
- Une pièce déplacée échange sa place avec une autre si c'est possible, sinon elle pousse les autres.
- « Mêmes couleurs partout » reprend les couleurs de la pièce choisie. Sans pièce choisie, tout redevient automatique.
- Sans seuils choisis, le widget change de couleur en même temps que le reste de ShintView.
- Une couleur d'état est toujours accompagnée de son icône, même sur une barre seule.
- Style choisi dans « Modifier » : son nom est aussi écrit à côté de « Style », car une tablette n'a pas de survol.
- Un modèle exporté est un fichier `.shintwidget`, lisible comme du texte.
