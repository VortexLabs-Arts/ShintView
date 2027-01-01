**Première bêta de ShintView, non signée.** Elle peut avoir des défauts. [English below](#english)

ShintView explique en 10 secondes pourquoi un PC Windows rame ou est plein.

## Ce qu'elle fait

- **Accueil** : une phrase, une cause, un conseil.
- **Programmes** : ce qui utilise le PC, ce qui se lance avec Windows, les applications installées.
- **Disque** : carte, doublons, gros fichiers anciens, ce qui a grossi. Un fichier va seulement à la Corbeille, après une confirmation.
- **Composants** : ce qu'il y a dans le PC, et un bilan en deux parties, « Sécurité » et « Matériel et vitesse ».
- **Assistant** : questions toutes prêtes, et dialogue facultatif avec une IA déjà installée sur le PC.
- **Widget** : affichage sur le bureau, à construire pièce par pièce.

Le bilan de sécurité regarde l'antivirus, le pare-feu, les mises à jour et la version de Windows, le contrôle de compte, le Bureau à distance, le chiffrement du disque, Secure Boot, la puce TPM et l'intégrité de la mémoire. C'est un contrôle des réglages, pas une recherche de virus. Il ne change rien.

## Installer

1. Téléchargez `ShintView-Setup.exe` et `ShintView-Setup.exe.sha256`, ici et nulle part ailleurs.
2. Dans PowerShell, dans le dossier du téléchargement : `Get-FileHash ShintView-Setup.exe`. Comparez avec le fichier `.sha256`. Si un caractère change, supprimez l'installateur.
3. Ouvrez l'installateur. Windows peut afficher « Windows a protégé votre ordinateur », car il ne connaît pas encore ce fichier et il n'est pas signé. Si l'empreinte est la bonne, le choix vous revient : « Informations complémentaires » montre le bouton qui l'ouvre.

Windows 10 (1809 ou plus récent) ou Windows 11, 64 bits. Aucun droit administrateur.

## Limites

- Testée sur les machines Windows de GitHub, pas encore sur tous les PC de maison. La liste est dans le [README](https://github.com/VortexLabs-Arts/ShintView/blob/master/README.fr.md#pas-encore-testé).
- Certaines protections d'entreprise (EDR) ne peuvent pas être vues.
- Les mises à jour des autres programmes ne sont pas vérifiées.

---

<a id="english"></a>

**First beta of ShintView, not signed.** It may have bugs.

ShintView explains in 10 seconds why a Windows PC is slow or full.

## What it does

- **Home**: one sentence, one cause, one piece of advice.
- **Programs**: what uses the PC, what starts with Windows, the installed apps.
- **Disk**: map, duplicates, big old files, what grew. A file only goes to the Recycle Bin, after a confirmation.
- **Components**: what the PC is made of, and a check in two parts, "Security" and "Hardware and speed".
- **Assistant**: ready-made questions, and an optional talk with an AI already installed on the PC.
- **Widget**: a display on the desktop, built piece by piece.

The security check looks at the antivirus, the firewall, the updates and the version of Windows, User Account Control, Remote Desktop, disk encryption, Secure Boot, the TPM chip and memory integrity. It looks at settings and does not search for viruses. It changes nothing.

## Install

1. Download `ShintView-Setup.exe` and `ShintView-Setup.exe.sha256`, here and nowhere else.
2. In PowerShell, in the download folder: `Get-FileHash ShintView-Setup.exe`. Compare with the `.sha256` file. If one character differs, delete the installer.
3. Open the installer. Windows may show "Windows protected your PC", because it does not know this file yet and it is not signed. If the fingerprint is right, the choice is yours: "More info" shows the button that opens it.

Windows 10 (1809 or later) or Windows 11, 64-bit. No administrator rights.

## Limits

- Tested on the Windows machines of GitHub, not on all home PCs yet. The list is in the [README](https://github.com/VortexLabs-Arts/ShintView/blob/master/README.md#not-tested-yet).
- Some company protections (EDR) cannot be seen.
- Updates of other programs are not checked.
