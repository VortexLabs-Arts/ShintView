# ShintView

[Français](README.fr.md)

Understand in 10 seconds why your PC is slow or full. Free, no ads, no account.

![Home screen: what is slowing the PC down and what to do](docs/captures/sombre-en/02-accueil-3-orange.png)

- **Home**: one plain sentence, one cause, one piece of advice.
- **Assistant**: ready-made questions, answered with the real numbers of your PC. With an AI installed on your PC, you ask in your own words.
- **Programs**: what uses your PC, what it is for, and a button to close it. Programs that start with Windows are turned off here.
- **Disk**: a map of what takes space, duplicates, big old files, games and apps, what grew.
- **Components**: what your PC is made of, in plain words.
- **Widget**: a small display on the desktop, with your colors. In the workshop, you build it piece by piece.

![Map of the disk](docs/captures/clair-en/04-disque-3-carte.png)

## Install

1. Download `ShintView-Setup.exe` from the [releases page](https://github.com/VortexLabs-Arts/ShintView/releases).
2. Open it. No administrator rights are needed.

### If Windows or your antivirus warns you

ShintView is new and **not signed**. Windows may then say "Windows protected your PC", because it does not know the file yet. This warning does not say that the file is dangerous, nor that it is safe. Check it first:

1. Download `ShintView-Setup.exe` and `ShintView-Setup.exe.sha256` from the releases page above, nowhere else.
2. Open PowerShell in the download folder and type `Get-FileHash ShintView-Setup.exe`.
3. Compare the result with the content of the `.sha256` file. Capital letters do not matter.

If one character differs, delete the file. If everything matches, it is the file published here, and the choice is yours: **More info** shows the button that opens it. If your antivirus blocks ShintView, leave the antivirus on and [tell us](https://github.com/VortexLabs-Arts/ShintView/issues), with its name and its message.

Windows 10 (1809 or later) or Windows 11, 64-bit. To remove ShintView, use Windows Settings, Apps: nothing stays behind.

## Your files and your privacy

- Nothing about you or your PC is ever sent. The only internet connection looks for new versions on GitHub, and you can refuse it.
- The AI is optional. ShintView does not contain one: it connects to Ollama, LM Studio or Bionic, on your PC only, and refuses AIs that answer over the internet or from another PC. It also recognizes Jan, GPT4All, AnythingLLM and Msty, without connecting to them. If you ask to install one, that app downloads it.
- The AI picks from a closed list of functions. It cannot delete, close or change anything unless you press a button in ShintView.
- ShintView never erases a file for good. It moves it to the Recycle Bin, after asking. If that is impossible, it refuses.
- Windows and program folders are locked.
- Only "Fast analysis" and "Read everything" ask for administrator rights, when you click them. They only read names and sizes, then stop.

## Not tested yet

Every change is tested on a real Windows machine at GitHub (Windows Server 2025). These have not been tested:

- Windows 10 and Windows 11 on a home PC;
- the widget above a real game;
- a PC that really goes to sleep, several screens, a real OneDrive folder;
- a real restart after turning off a program at startup;
- the assistant with LM Studio or Bionic, and an AI on a graphics card.

## Build

```bash
dotnet build
dotnet test
```

On Windows, `tools/pack.ps1` builds the installer.

[MIT](LICENSE) license. Other people's work used here: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
