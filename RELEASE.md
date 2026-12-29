[**Download AizenVI 1.0.0 for Windows x64**](https://github.com/Natryzz/AizenVI/releases/download/v1.0.0/AizenVI-1.0.0-win-x64.exe) · [**Join the Discord community**](https://discord.gg/XrKPNMmcdT)

Open **AizenVI-1.0.0-win-x64.exe** directly. Choose your game folder, a Series S or Series X profile and a Performance, Balanced or Quality preset. Select **Prepare & play** to translate shaders and prepare known pipelines. New scenes can still trigger compilation during play.

## Dashboard and controls

Choose **Dashboard** under **Startup** to see the launcher before each game, or **Direct launch** to skip it. The dashboard includes light and dark themes, a searchable settings editor, game files, save tools and runtime setup.

| Key | Action |
| --- | --- |
| Hold **Ctrl** when opening AizenVI | Open the dashboard once |
| Hold **Shift** when opening AizenVI | Run setup again |
| **F10** in game | Open **Display and info → Start → Show launcher on startup** to change the next launch |
| **F9** in game | Cycle through FPS only, compact, full and off |
| **F4** in game | Toggle the standalone FPS line |

Already using the earlier 1.0.0 build? Download the new EXE manually and open it instead. The updater only prompts for higher version numbers.

## Requirements and local files

> NVIDIA is the primary GPU target. AMD support is experimental. Intel graphics are unsupported.


Windows x64, .NET Framework 4.8, a DirectX 12 GPU with compatible drivers and your own game files are required. The EXE includes the engine, SDL3 and Direct3D Agility. Optional graphics runtimes are available separately through **Runtimes**.

The runtime installs under %LOCALAPPDATA%\AizenVI\1.0.0. Settings and saves live under %APPDATA%\app.aizeniv.build. Use **Import saves** to migrate a compatible 7952987A profile. Import replaces the entire profile after making a backup.

## Verification and source

The EXE is unsigned. Check the download against **SHA256SUMS.txt** and keep Windows security protections enabled. This build includes new code since the earlier Microsoft submission. In-game behavior and performance still need player testing.

For the matching launcher and modified engine sources, download **AizenVI-1.0.0-source.zip**. GitHub's automatic source archives reflect the earlier v1.0.0 tag.