# ShintView

[English](README.md)

Comprendre en 10 secondes pourquoi votre PC rame ou est plein. Gratuit, sans publicité et sans compte.

**C'est une bêta, et elle n'est pas signée.** Elle peut avoir des défauts. Windows peut vous prévenir à l'ouverture : [voir plus bas](#si-windows-ou-votre-antivirus-vous-prévient).

![Accueil : ce qui ralentit le PC et quoi faire](docs/images/home-fr.png)

- **Accueil** : une phrase simple, une cause, un conseil.
- **Assistant** : des questions toutes prêtes, avec les vrais chiffres de votre PC. Avec une IA installée sur votre PC, vous écrivez avec vos mots.
- **Programmes** : ce qui utilise votre PC, à quoi ça sert, et un bouton pour le fermer. Les programmes qui se lancent avec Windows se désactivent ici.
- **Disque** : une carte de ce qui prend de la place, les doublons, les gros fichiers anciens, les jeux et applications, ce qui a grossi.
- **Composants** : ce qu'il y a dans votre PC, expliqué simplement, avec deux contrôles : la sécurité, puis le matériel et la vitesse.
- **Widget** : un petit affichage sur le bureau, à vos couleurs. Dans l'atelier, vous le construisez pièce par pièce.

![Carte du disque](docs/images/disk-fr.png)

![Réglages de sécurité : quoi regarder, pourquoi et quoi faire](docs/images/security-fr.png)

Ces images montrent des données d'exemple, pas un vrai PC.

## Installer

1. Télécharger `ShintView-Setup.exe` sur la [page des versions](https://github.com/VortexLabs-Arts/ShintView/releases).
2. L'ouvrir. Aucun droit administrateur n'est demandé.

### Si Windows ou votre antivirus vous prévient

ShintView est nouvelle et **n'est pas signée**. Windows peut alors afficher « Windows a protégé votre ordinateur », car il ne connaît pas encore le fichier. Cette alerte ne dit ni que le fichier est dangereux, ni qu'il est sûr. Vérifiez-le d'abord :

1. Téléchargez `ShintView-Setup.exe` et `ShintView-Setup.exe.sha256` sur la page des versions ci-dessus, nulle part ailleurs.
2. Ouvrez PowerShell dans le dossier du téléchargement et tapez `Get-FileHash ShintView-Setup.exe`.
3. Comparez le résultat avec le contenu du fichier `.sha256`. Les majuscules ne comptent pas.

Si un seul caractère change, supprimez le fichier. Si tout est identique, c'est bien le fichier publié ici, et le choix vous revient : **Informations complémentaires** montre le bouton qui l'ouvre. Si votre antivirus bloque ShintView, laissez-le activé et [prévenez-nous](https://github.com/VortexLabs-Arts/ShintView/issues) avec son nom et son message.

Windows 10 (1809 ou plus récent) ou Windows 11, 64 bits. Pour retirer ShintView : Paramètres de Windows, Applications. Il ne reste rien.

## Le bilan de sécurité

ShintView lit ce que Windows dit de l'antivirus, du pare-feu, des mises à jour, de la version de Windows, du contrôle de compte, du Bureau à distance, du chiffrement du disque, de Secure Boot, de la puce TPM et de l'intégrité de la mémoire. Pour chaque point : son état, pourquoi c'est important, quoi faire, et un bouton qui ouvre une page de Windows.

- C'est un contrôle des réglages, pas une recherche de virus. Il ne dit pas qu'un PC est sûr.
- Il ne change rien et ne demande aucun droit administrateur.
- Ce que Windows ne dit pas est affiché « Pas vérifié ». C'est parfois le cas du chiffrement du disque, pour un compte sans droits administrateur.
- Certaines protections d'entreprise, appelées EDR, ne peuvent pas être vues.
- Les mises à jour de vos autres programmes ne sont pas vérifiées.

## Vos fichiers et votre vie privée

- Rien sur vous ni sur votre PC n'est jamais envoyé. La seule connexion à internet cherche les nouvelles versions sur GitHub, et vous pouvez la refuser.
- L'IA est facultative. ShintView n'en contient pas : il se connecte à Ollama, LM Studio ou Bionic, sur votre PC seulement, et refuse les IA qui répondent par internet ou depuis un autre PC. Il reconnaît aussi Jan, GPT4All, AnythingLLM et Msty, sans s'y connecter. Si vous demandez à en installer une, c'est ce logiciel qui la télécharge.
- L'IA choisit dans une liste fermée de fonctions. Elle ne peut rien effacer, fermer ou changer sans votre appui sur un bouton de ShintView.
- ShintView n'efface jamais un fichier pour toujours. Il le met à la Corbeille, après avoir demandé. Si c'est impossible, il refuse.
- Les dossiers de Windows et des programmes sont verrouillés.
- Seuls « Analyse rapide » et « Tout lire » demandent les droits administrateur, quand vous cliquez. Ils lisent seulement les noms et les tailles, puis s'arrêtent.

## Pas encore testé

Chaque changement est testé sur de vraies machines Windows chez GitHub : Windows Server 2025 pour toute l'application, et Windows 11 pour les lectures du bilan de sécurité. Ceci n'a pas été testé :

- Windows 10 et Windows 11 sur un PC de maison ;
- une vraie puce TPM, Secure Boot et l'intégrité de la mémoire quand ils sont activés, et un autre antivirus que Microsoft Defender ;
- le widget au-dessus d'un vrai jeu ;
- un PC qui se met vraiment en veille, plusieurs écrans, un vrai dossier OneDrive ;
- un vrai redémarrage après avoir désactivé un programme au démarrage ;
- l'assistant avec LM Studio ou Bionic, et une IA sur une carte graphique.

## Construire

```bash
dotnet build
dotnet test
```

Sous Windows, `tools/pack.ps1` fabrique l'installateur.

Licence [MIT](LICENSE). Éléments utilisés : [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
