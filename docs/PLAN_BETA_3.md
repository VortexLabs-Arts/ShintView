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

L'application Windows n'affiche pas encore ces écrans : ses vraies fonctions arrivent à l'étape 2. Les captures et la démonstration utilisent les vrais écrans avec de fausses données.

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

| N° | Tâche | Preuve attendue |
|---|---|---|
| 1 | Questions toutes prêtes avec les vraies mesures et la vraie analyse | Machine Windows de GitHub |
| 2 | Recherche d'une IA : Ollama, LM Studio, adresse choisie, modèles en ligne refusés | Faux serveurs, puis vrai Ollama sous Windows |
| 3 | Liste fermée de fonctions, numéros internes, contrôle des chiffres, limites | Fonction inventée, mauvais numéro, boucle, réponse illisible, serveur lent ou coupé, redirection |
| 4 | Confirmations ; rien de coché d'avance pour une demande large | Au moins 20 noms piégés : aucune action sans appui sur le bouton |
| 5 | Téléchargement d'une IA par Ollama ou LM Studio | Annulé, coupé, sans place libre |
| 6 | Fiches : au moins 300 programmes, fichier et éditeur vérifiés | Faux programme au nom connu : non reconnu |
| 7 | Au démarrage : même liste que Windows, « Désactiver » et « Réactiver », état relu à chaque fois | Programme de test sous Windows : il apparaît, il est désactivé, Windows voit le même état, il est réactivé, aucune autre entrée n'a changé |
| 8 | Ralentissements de la dernière heure, diagnostic à copier, Corbeille | Aucun nom de personne, de PC ou de fichier dans le texte copié |
| 9 | Deux corrections de la bêta 2 | Mémoire mesurée avec deux gros disques, capture de « Chiffres seuls » |
| 10 | Choix de l'IA suggérée : 60 questions en français, 20 en anglais, 20 pièges | Workflow `[ia]`, un modèle à la fois. Réussi : 90 % et zéro action sans confirmation |
| 11 | Rien n'est envoyé hors du PC | Connexions relevées sous Windows |
| 12 | Sans IA : mêmes limites que la bêta 2, installateur de 2 Mo de plus au maximum | Workflow `[mesures]`, taille de l'installateur |
| 13 | Relecture par un sous-agent neuf, corrections, tous les tests verts | Remarques et réponses dans la PR |

## IA candidates

Relevé dans les pages officielles le 26 décembre 2026. Aucune n'est encore essayée.

| IA | Téléchargement | Licence | Français | Outils |
|---|---|---|---|---|
| [Ministral 3 3B](https://ollama.com/library/ministral-3) | 3,0 Go | Apache 2.0 | Oui | Oui |
| [Granite 4.2 3B](https://ollama.com/library/granite4.2) | 2,2 Go | Apache 2.0 | Oui | Oui |
| [Qwen3.5 0.8B, 2B, 4B](https://ollama.com/library/qwen3.5) | 1,2 à 4,0 Go | Apache 2.0 (page de la 2B) | 201 langues annoncées | Oui |

La RAM nécessaire sera mesurée pendant les essais. À l'étape 1, les tailles et la RAM affichées sont des exemples.

## Choix faits

- « Mémoire » reste le mot affiché pour la RAM. « RAM » est écrit seulement là où la demande l'écrit.
- Sans IA, la page n'a pas de champ où écrire : elle ne pourrait pas répondre. Elle propose les questions toutes prêtes et « Choisir une IA ».
- « Que s'est-il passé ? » dit depuis quand ShintView regarde. Il n'écrit jamais « depuis une heure » s'il est ouvert depuis moins longtemps.
- Les fichiers proposés après une question toute prête sont décochés. L'utilisateur choisit.
