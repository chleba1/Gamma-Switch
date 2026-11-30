# Gamma Switch

A Windows tray utility for switching between normal display gamma and a brighter low-light setting with one global hotkey.

I built Gamma Switch to make it easier to adjust visibility when Escape from Tarkov gets dark mid-raid. The utility works at the Windows display level.

![Gamma Switch demo](docs/demo.gif)

## Features

- Toggle day and night gamma from the keyboard or a mouse button mapped to a keystroke.
- Set the hotkey by pressing it or clicking a key on the dark keyboard map.
- Preview night strength live with the slider. Returning to day mode restores the captured gamma ramp.
- Minimize to the tray. The app remembers the hotkey and slider setting.

## Install and run

1. Download `GammaSwitch-Windows.zip` from [Releases](../../releases/latest) and extract it to a folder on your Windows PC.
2. Close any existing Gamma Switch instance using **Exit** in the tray menu.
3. Open the extracted folder and double-click **Install-GammaSwitch.cmd**. Keep all the extracted files together. A setup window shows the result.
4. Open **GammaSwitch** from your Desktop. The launcher and icon are installed in your local app data folder.

The default hotkey is **F9**. For a programmable mouse, set the button to send F9 or another key you have selected in the app. Windows PowerShell 5.1 and Windows Script Host are required. The desktop shortcut launches without a terminal window.

## Build from source

Run these commands from the repository root in Windows PowerShell:

```powershell
.\Build.ps1
powershell.exe -NoProfile -File .\dist\GammaSwitch.ps1 -Check
.\dist\Install.ps1
```

`src/GammaSwitch.cs` contains the WinForms UI, hotkey handling, and display gamma logic. The build embeds the source and icon into a PowerShell script; a Windows Script Host launcher starts it hidden. The release ZIP is generated in `dist/`.

## Compatibility

Gamma Switch uses the Win32 display gamma ramp. Driver support varies. With multiple monitors, the change normally applies to the primary display only. HDR and exclusive fullscreen can prevent the adjustment from appearing, even when the hotkey fires. If the game does not respond, try the toggle on the SDR Windows desktop to isolate the display behavior. The `-Check` command checks gamma ramp readability and initializes or renders the key controls. It does not verify a visible change in any particular game.

## Remove

Exit from the tray, remove the **GammaSwitch** Desktop shortcut, and remove the **GammaSwitch** folder under `%LOCALAPPDATA%`. The folder also contains saved preferences.

## License

Gamma Switch is released under the [MIT License](LICENSE). Anyone may use, modify, and redistribute it.
