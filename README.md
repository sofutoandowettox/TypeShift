# TypeShift

[![TypeShift corrects an initial z and the word that follows it.](docs/preview.png)](https://sofutoandowettox.github.io/TypeShift/)

<p align="center">
  <a href="https://github.com/sofutoandowettox/TypeShift/releases/download/v3.0.0/TypeShift-3.0.0-win-x64.zip"><strong>Download for Windows</strong></a> ·
  <a href="https://sofutoandowettox.github.io/TypeShift/">Interactive examples</a> ·
  <a href="GUIDE.md">Guide in Russian</a> ·
  <a href="https://github.com/sofutoandowettox/TypeShift/releases/tag/v3.0.0">Release notes</a>
</p>

TypeShift runs in the Windows system tray and corrects Russian and English keyboard layout mistakes while you type. It uses local dictionaries, a small neural network and the surrounding words to decide when to switch.

| You type | TypeShift writes | What changed |
| --- | --- | --- |
| `z gbie` | я пишу | The next word resolves the initial pronoun |
| `Z yt [jxe` | Я не хочу | Capitalization is preserved |
| `я yt знаю` | я не знаю | A short word after a pronoun |
| `ghbdtn` | привет | English to Russian |
| `руддщ` | hello | Russian to English |
| `ghbdn` | привет | A missing letter |
| `руддщщ` | hello | A repeated letter |
| `как дела&!` | как дела?! | Punctuation |

## Get started

1. Enable the US and Russian (ЙЦУКЕН) keyboard layouts in Windows. Quit any running copy from the system tray.
2. [Download the portable ZIP](https://github.com/sofutoandowettox/TypeShift/releases/download/v3.0.0/TypeShift-3.0.0-win-x64.zip), extract it to a permanent folder and open **TypeShift.exe**. The Windows x64 build includes .NET.
3. Try typing `ghbdtn` in Notepad with the US layout. Double-click the orange tray arrow to reopen the control panel. From there you can pause corrections, open the editor, manage exceptions and check for updates. The desktop interface is in Russian.

**Start at sign-in** is optional. Select **Запускать при входе в Windows** in the main window. The shortcut launches TypeShift silently in the tray. Toggle it off and on once to refresh an older shortcut. If you move the executable, turn the option on from its new location.

The **Обновления** button checks the latest release on GitHub only when pressed. It sends no typed text. Quit TypeShift before extracting an update over the old files.

<details>
<summary>Preview the Russian control panel</summary>

![TypeShift 3.0.0 control panel with pause, startup, learning and update controls](docs/control-panel.png)

</details>

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Space</kbd> | Pause or resume automatic correction |
| <kbd>Pause</kbd> | Switch the layout of the previous word |
| <kbd>Shift</kbd> + <kbd>Pause</kbd> | Switch a selected line |
| <kbd>Ctrl</kbd> + <kbd>Z</kbd> | Undo through the active application |

## How it works

Confident corrections can start after three keystrokes. Typo repair waits for a word boundary. At the start of a sentence, a single `z` stays unchanged until TypeShift sees evidence of Russian input. Add `z` to the personal dictionary to keep it literal.

TypeShift monitors keyboard events and uses Windows UI Automation to read a short fragment near the caret. Processing stays on your computer. TypeShift does not save a typing history. Optional learning is off by default and stores encrypted word fingerprints and counters. Settings and the personal dictionary remain in `%LOCALAPPDATA%\LanguageFix` for compatibility.

The focused field must expose its text and caret. Fields marked as passwords are skipped. Some terminals and code editors default to disabled or manual mode. You can change these profiles in Settings. Ambiguous words and unusual text controls can still cause missed or incorrect replacements.

## Build and test

On Windows with the .NET 10 SDK, open PowerShell in the repository root.

```powershell
dotnet publish LanguageFix.csproj -c Release -o out
.\out\TypeShift.exe
```

This build uses the installed .NET Desktop Runtime 10. For a self-contained executable, run `dotnet publish LanguageFix.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o bin/portable`.

Run `.\regression.ps1` for the algorithm tests. To test Windows input, exit TypeShift from the tray, run `.\probe.ps1` and keep the test window focused. See [test methodology and reports](tests/README.md) and [dictionary and model credits](NOTICE.md).
