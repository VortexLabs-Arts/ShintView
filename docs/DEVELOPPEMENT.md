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

## Ce qui n'est pas prouvé

Les tests tournent sur les machines Windows de GitHub : Windows Server 2025 pour toute l'application, Windows 11 pour les lectures du bilan de sécurité. Ceci n'a pas été testé :

- Windows 10 et Windows 11 sur un PC de maison ;
- une vraie puce TPM, Secure Boot et l'intégrité de la mémoire activés, un autre antivirus que Microsoft Defender ;
- le widget au-dessus d'un vrai jeu, et son placement à la souris sur plusieurs vrais écrans ;
- un PC qui se met vraiment en veille, un vrai dossier OneDrive ;
- un vrai redémarrage après avoir désactivé un programme au démarrage ;
- l'assistant avec LM Studio ou Bionic, et une IA sur une carte graphique ;
- une mise à jour par winget qui pose la question de Windows, ou dont le logiciel est ouvert.
