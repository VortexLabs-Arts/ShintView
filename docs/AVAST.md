# Signaler une fausse alerte à Avast

Ce guide sert à envoyer ShintView à Avast, avec ses formulaires officiels. Liens vérifiés le 1er janvier 2027.

**Ce qu'il faut savoir avant**

- ShintView n'est **pas signée**. Avast peut donc se méfier de chaque nouvelle version, même après une bonne réponse.
- Laissez Avast allumé. N'ajoutez pas d'exception : ce guide n'en a pas besoin.
- Avast décide seul. Rien ne garantit sa réponse.
- Le formulaire accepte seulement un fichier **détecté**. Si Avast a seulement ouvert ShintView dans sa sandbox, sans nom de détection, attendez la fin de son analyse.

## 1. Noter ce qu'Avast a dit

Dans la fenêtre d'alerte, ou dans Avast, à la page « Zone de quarantaine », notez :

- le **nom de la détection**, par exemple un nom avec des deux-points et des crochets ;
- l'**identifiant de l'alerte** (« ID d'alerte ») ;
- le nom du fichier et la date.

Faites aussi une capture de l'alerte.

## 2. Préparer le fichier

1. Prenez `ShintView-Setup.exe`, exactement celui qu'Avast a signalé.
2. Si Avast a signalé un autre fichier, comme `ShintView.exe`, c'est lui qu'il faut envoyer. S'il est en quarantaine, ne le restaurez pas : voyez la partie « Depuis Avast » plus bas.
3. Clic droit sur le fichier, puis « Compresser dans un fichier ZIP ». Un seul fichier, sans mot de passe, 500 Mo au plus.
4. Ouvrez PowerShell dans ce dossier et tapez `Get-FileHash ShintView-Setup.exe`. Gardez le résultat pour le texte à copier.

## 3. Remplir le formulaire

1. Ouvrez [Envoyer un fichier à Avast](https://www.avast.com/fr-fr/submit-a-sample).
2. Sous **Faux positif**, choisissez « Ouvrir le formulaire de soumission ». C'est la page [Signaler un faux positif](https://www.avast.com/fr-fr/report-false-positive).
3. En haut, choisissez **Fichier**.
4. Remplissez votre adresse e-mail, le nom de la détection, l'ID d'alerte, le fichier ZIP et la description.
5. Cochez la vérification, puis **Envoyer**.

Avast écrit qu'il examine l'envoi sous 48 heures ouvrables.

## 4. Texte à copier dans la description

Remplacez ce qui est entre crochets. L'anglais est plus sûr pour une équipe internationale.

```text
Hello,

I am the publisher of ShintView, a free and open source Windows application.
Avast [ran it in its sandbox / flagged it] and I believe this is a false positive.

Application: ShintView [version], for Windows 10 and 11 (64-bit)
File: [ShintView-Setup.exe]
SHA-256: [result of Get-FileHash]
Detection name: [name shown by Avast]
Alert ID: [ID shown by Avast]
Date: [date]
Source code: https://github.com/VortexLabs-Arts/ShintView

What it does: it shows why a PC is slow or full (processor, memory, disk).
It reads the list of running programs and the sizes of the files on the disk.
It can close a program, turn a startup program off, start an uninstaller or move
a file to the Recycle Bin, only after the user presses a button and confirms.
For the fast disk analysis, it asks for administrator rights with the normal
Windows prompt. That part only reads the disk.
It collects nothing. It looks for its new versions on GitHub, if the user agreed.
It starts winget, the official tool of Microsoft, only when the user asks for the
updates of other software. The AI is optional and runs on the same PC.

The application is not code-signed yet. It is built with .NET and packaged with Velopack.

Could you please review this file and correct the detection if it is clean?
Thank you.
```

Le même texte en français :

```text
Bonjour,

Je publie ShintView, une application Windows gratuite dont le code est public.
Avast [l'a ouverte dans sa sandbox / l'a signalée] et je pense que c'est une fausse alerte.

Application : ShintView [version], pour Windows 10 et 11 (64 bits)
Fichier : [ShintView-Setup.exe]
SHA-256 : [résultat de Get-FileHash]
Nom de la détection : [nom donné par Avast]
ID d'alerte : [ID donné par Avast]
Date : [date]
Code source : https://github.com/VortexLabs-Arts/ShintView

Ce qu'elle fait : elle montre pourquoi un PC est lent ou plein (processeur, mémoire, disque).
Elle lit la liste des programmes ouverts et la taille des fichiers du disque.
Elle peut fermer un programme, désactiver un démarrage, lancer un désinstallateur ou mettre
un fichier à la Corbeille, seulement après un appui sur un bouton et une confirmation.
Pour l'analyse rapide du disque, elle demande les droits administrateur avec la fenêtre
normale de Windows. Cette partie lit seulement le disque.
Elle ne collecte rien. Elle va sur internet seulement pour chercher une nouvelle version
sur GitHub, si la personne a accepté. L'IA est facultative et reste sur le même PC.

L'application n'est pas encore signée. Elle est faite avec .NET et emballée avec Velopack.

Pouvez-vous vérifier ce fichier et corriger la détection s'il est sain ?
Merci.
```

## Depuis Avast

Si le fichier est en quarantaine, envoyez-le sans le sortir : « Zone de quarantaine », menu du fichier, « Envoyer pour analyse », puis « Faux positif ». Les noms peuvent changer un peu selon la version d'Avast.

## Plus tard

Avast a aussi un [programme pour les développeurs](https://support.avast.com/article/229), qui réduit le risque de fausse alerte. Avast le réserve surtout à des applications signées et peut refuser. Le bon moment pour le demander : quand ShintView sera signée, voir [SIGNATURE.md](SIGNATURE.md).

## Sources

- [Envoyer un fichier ou une URL à Avast pour révision](https://support.avast.com/avast/fr/fr/home/current/solutions/submit-file-url), aide officielle
- [Signaler un faux positif](https://www.avast.com/fr-fr/report-false-positive), formulaire officiel
- [Mettre des fichiers sur la liste verte d'Avast](https://support.avast.com/article/229), aide officielle
