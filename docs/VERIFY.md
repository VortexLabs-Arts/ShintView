# Check ShintView before you open it

[Français](VERIFIER.md)

ShintView is new and **not signed**. Windows may then say "Windows protected your PC", because it does not know the file yet. This warning does not say that the file is dangerous, nor that it is safe.

1. Download `ShintView-Setup.exe` and `ShintView-Setup.exe.sha256` from the [releases page](https://github.com/VortexLabs-Arts/ShintView/releases), nowhere else.
2. Open PowerShell in the download folder and type `Get-FileHash ShintView-Setup.exe`.
3. Compare the result with the content of the `.sha256` file. Capital letters do not matter.

If one character differs, delete the file. If everything matches, it is the file published here, and the choice is yours: **More info** shows the button that opens it.

If your antivirus blocks ShintView, leave it on and [tell us](https://github.com/VortexLabs-Arts/ShintView/issues), with its name and its message.
