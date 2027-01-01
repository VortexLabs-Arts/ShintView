# Vérifier ShintView avant de l'ouvrir

[English](VERIFY.md)

ShintView est nouvelle et **n'est pas signée**. Windows peut alors afficher « Windows a protégé votre ordinateur », car il ne connaît pas encore le fichier. Cette alerte ne dit ni que le fichier est dangereux, ni qu'il est sûr.

1. Téléchargez `ShintView-Setup.exe` et `ShintView-Setup.exe.sha256` sur la [page des versions](https://github.com/VortexLabs-Arts/ShintView/releases), nulle part ailleurs.
2. Ouvrez PowerShell dans le dossier du téléchargement et tapez `Get-FileHash ShintView-Setup.exe`.
3. Comparez le résultat avec le contenu du fichier `.sha256`. Les majuscules ne comptent pas.

Si un seul caractère change, supprimez le fichier. Si tout est identique, c'est bien le fichier publié ici, et le choix vous revient : **Informations complémentaires** montre le bouton qui l'ouvre.

Si votre antivirus bloque ShintView, laissez-le activé et [prévenez-nous](https://github.com/VortexLabs-Arts/ShintView/issues) avec son nom et son message.
