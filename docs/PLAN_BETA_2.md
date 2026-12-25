# Plan de la bêta 2

Référence : [cahier des charges, partie 12](CAHIER_DES_CHARGES.md). Une tâche est finie quand sa preuve existe.

## Étape 1 : écrans avec de fausses données

| Tâche | Preuve |
|---|---|
| Modèle des blocs, dessin commun à l'aperçu et au bureau | `DesignTests` |
| Atelier : modèles, zone de création, calques, réglages, annuler et rétablir, clavier, travail gardé | `WorkshopTests`, captures 09 et 11 |
| 6 modèles : cadran, bandeau, courbes, grand chiffre, colonnes, en clair | Captures 09, contraste vérifié |
| Écran Composants avec 3 PC d'exemple | `HardwareTests`, captures 10 |

**Faite.** Un widget arrive sur le bureau en 4 clics : Widget, « Créer le mien », un modèle, « Mettre sur le bureau ».

**Arrêt ici, en attente de « continue ».** L'écran Composants n'affiche que « Non disponible » dans la vraie application : la lecture du matériel vient à l'étape 2.

## Étape 2 : fonctions

| N° | Tâche | Preuve attendue |
|---|---|---|
| 1 | Images : réduction, réenregistrement, informations cachées retirées | Photo avec un lieu : plus aucune trace dans le résultat |
| 2 | Export et import durcis | 20 fichiers abîmés ou piégés refusés ; aller-retour identique, image comprise |
| 3 | Widget créé affiché sur le bureau | Vraie application sous Windows, image comparée à l'aperçu à 100, 125, 150 et 200 % |
| 4 | Travail gardé après une fermeture brutale | Vraie application arrêtée puis relancée |
| 5 | Lecture du matériel : DXGI, WMI et API Windows, chaque fiche séparée | Machine Windows de GitHub, valeurs comparées à celles de Windows |
| 6 | « Copier ma fiche » sans donnée personnelle | Test avec nom d'utilisateur, nom du PC, adresses et numéros de série de la machine |
| 7 | Performance d'un widget créé | Moins de 1 % du processeur et 150 Mo pendant 30 minutes |
| 8 | Relecture par un sous-agent neuf, corrections, CI complète, captures Windows regardées | Remarques et réponses dans la PR |

## Choix faits

- Les températures auront leur place à droite de chaque fiche, à côté de « Détails ». Rien n'y est affiché aujourd'hui.
- « Mettre sur le bureau » est grisé tant que le widget est vide.
- Une forme ou une image ajoutée se place derrière les autres blocs, pour ne rien cacher.
- Un modèle exporté est un fichier `.shintwidget`, lisible comme du texte.
