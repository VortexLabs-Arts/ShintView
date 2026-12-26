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

**Tâches 1 à 9 faites.** Relevé sur la machine Windows de GitHub :

| Mesure | Résultat |
|---|---|
| Aperçu comparé au bureau, 8 modèles et tous les styles | 0,000 % de points différents à 100, 125, 150 et 175 % |
| Même comparaison à 200 % | 0,000 %, mais simulée : l'écran de cette machine s'arrête à 175 % |
| Vitesse reçue pendant un téléchargement | 1,85 Mo/s dans ShintView, 1,86 Mo/s dans Windows |
| Widget créé dans l'atelier avec presque tous les styles, 30 minutes | 0,40 % du processeur en moyenne ; 69 Mo en moyenne, 74 Mo au plus, sans montée |
| Même widget, pire cas forcé (.NET nettoie rarement, comme sur un processeur à grand cache) | 0,82 % du processeur en moyenne ; 69 Mo en moyenne, 74 Mo au plus, sans montée |
| Page Programmes ouverte, bêta 1 et bêta 2 tour à tour sur la même machine | 1,65 % et 1,46 % du processeur |
| Dessin du même widget, 5 heures simulées hors de Windows | Aucune fuite : 2,2 Mo gardés après 30 minutes comme après 5 heures |
| Ouverture, bêta 1 et bêta 2 tour à tour sur la même machine | 1,26 s et 1,30 s ; 1,64 s et 1,69 s sur une machine plus lente |

Mémoire du widget créé : les deux premières mesures donnaient 118 Mo, puis 236 Mo, au-dessus de la limite. Trois corrections, chacune mesurée :

- Les textes déjà dessinés sont réutilisés : quatre fois moins de mémoire créée par seconde.
- La mémoire est nettoyée tous les 8 Mo créés, fenêtre fermée seulement.
- La réserve de dessins d'Avalonia passe de 28 à 8 Mo. Avec 28 ou 16 Mo, la mémoire montait encore à la fin des 30 minutes.

Relecture par cinq IA : 14 corrections, un commit chacune, avec un test qui échouait avant. Détail dans la PR #2.

Pas prouvé, à essayer sur de vrais PC :

- Le vrai zoom à 200 %.
- Une vraie carte graphique, intégrée ou dédiée : la machine de GitHub n'en a pas, l'écran affiche « Non disponible ».
- La mémoire du widget créé sur une journée entière : mesurée 30 minutes sous Windows.
- Une batterie, plusieurs écrans, un portable : testés seulement avec des exemples inventés.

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
- La mémoire soudée d'un portable n'affiche ni barrettes ni emplacements.
- Les disques virtuels ne sont pas affichés dans Composants.
- Les images d'un modèle importé sont réduites à 512 × 512 points au plus.
