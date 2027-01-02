# Développer ShintView

Pour les développeurs et les IA. Les règles sont dans [AGENTS.md](../AGENTS.md), les dossiers et les pièges dans [ARCHITECTURE.md](ARCHITECTURE.md).

```bash
dotnet build
dotnet test
```

Sous Windows, `tools/pack.ps1` fabrique l'installateur.

## Ce que fait le bilan de sécurité

Il lit ce que Windows dit de l'antivirus, du pare-feu, des mises à jour, de la version de Windows, du contrôle de compte, du Bureau à distance, du chiffrement du disque, de Secure Boot, de la puce TPM et de l'intégrité de la mémoire.

- C'est un contrôle des réglages, pas une recherche de virus. Il ne change rien.
- Ce que Windows ne dit pas est « Pas vérifié ». C'est parfois le cas du chiffrement, pour un compte sans droits administrateur.
- Certaines protections d'entreprise, appelées EDR, ne peuvent pas être vues.

## Ce que fait l'IA

- ShintView n'en contient pas. Il se connecte à Ollama, LM Studio ou Bionic, sur ce PC seulement, et refuse les IA qui répondent par internet ou depuis un autre PC. Il reconnaît aussi Jan, GPT4All, AnythingLLM et Msty, sans s'y connecter.
- Elle choisit dans une liste fermée de fonctions. Elle ne peut rien effacer, fermer ou changer sans un appui sur un bouton de ShintView.

## Les IA essayées

Une IA est notée `IsTested` si elle réussit ces quatre points avec Ollama, sur les machines de GitHub :

- 90 % de bonnes réponses dans chacun des trois fichiers de questions, et aucune action par erreur ;
- 90 % aux 20 questions sur un programme précis ;
- les deux phrases exactes de la 0.2.1, à chaque essai, même dans les fichiers de questions ;
- le petit test de connexion de ShintView.

| IA | Licence | 172 questions | Dont 36 réservées | Un programme | Choix (moitié / 90 %) | Mémoire | Résultat |
|---|---|---|---|---|---|---|---|
| `ministral-3:3b` | Apache 2.0 | 97,7 % | 97,2 % | 19 / 20 | 3,6 s / 7,0 s | 3,8 Go | Testée, niveau léger |
| `ministral-3:8b` | Apache 2.0 | 99,4 % | 97,2 % | 20 / 20 | 6,3 s / 9,0 s | 7,1 Go | Testée, niveau équilibré |
| `gemma4:12b` | Apache 2.0 | 99,4 % | 97,2 % | 19 / 20 | 7,4 s / 8,9 s | 9,3 Go | Testée, niveau puissant |
| `qwen3.5:9b` | Apache 2.0 | 97,7 % | 97,2 % | 19 / 20 | 23,4 s / 32,9 s | 7,7 Go | Réussit, mais bien plus lente que `ministral-3:8b` |
| `ministral-3:14b` | Apache 2.0 | Échec | Échec | 8 / 20 | | | Refusée : elle écrit `list_startup[ARGS]{}` en texte au lieu d'appeler la fonction |

Ces temps sont ceux d'un processeur, sans carte graphique. Les deux dernières ont été essayées avant la dernière correction du contrôle des réponses.

Pour essayer une IA sur GitHub : lancer `ia.yml` à la main avec son nom sur Ollama. Sur un PC Windows, Ollama ouvert :

```powershell
ollama pull gemma4:12b
$env:SHINTVIEW_AI = "gemma4:12b"
dotnet test tests/ShintView.Tests --filter "FullyQualifiedName~RealAiTests" --logger "console;verbosity=detailed"
```

## Ce qui n'est pas prouvé

Les tests tournent sur les machines Windows de GitHub : Windows Server 2025 pour toute l'application, Windows 11 pour les lectures du bilan de sécurité. Ceci n'a pas été testé :

- Windows 10 et Windows 11 sur un PC de maison ;
- une vraie puce TPM, Secure Boot et l'intégrité de la mémoire activés, un autre antivirus que Microsoft Defender ;
- le widget au-dessus d'un vrai jeu, et son placement à la souris sur plusieurs vrais écrans ;
- un PC qui se met vraiment en veille, un vrai dossier OneDrive ;
- un vrai redémarrage après avoir désactivé un programme au démarrage ;
- l'assistant avec LM Studio ou Bionic, et une IA sur une carte graphique ;
- une mise à jour par winget qui pose la question de Windows, ou dont le logiciel est ouvert.
