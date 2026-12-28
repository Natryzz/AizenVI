# AizenVI

A Windows x64 launcher for the Suspect Native engine. Choose a console profile and a graphics preset, prepare known shaders and pipelines, then launch from the same executable next time.

[Download AizenVI 1.0.0 for Windows x64](https://github.com/Natryzz/AizenVI/releases/download/v1.0.0/AizenVI-1.0.0-win-x64.exe) · [Release files and checksums](https://github.com/Natryzz/AizenVI/releases/tag/v1.0.0)

![AizenVI first launch](docs/setup.png)

## Before you start

You need 64-bit Windows, .NET Framework 4.8, a DirectX 12 capable graphics card with a compatible driver, and your own compatible game files. The download contains no game installation, saves or prebuilt game caches. The executable is unsigned. Check its SHA-256 against the published checksums. Keep Windows security protections enabled.

## First launch

1. Run **AizenVI-1.0.0-win-x64.exe**. The app unpacks its runtime under `%LOCALAPPDATA%\AizenVI\1.0.0`. Keep free space there for generated files.
2. Browse to the game folder or drop it onto the folder screen. AizenVI checks for `game_scarlett_master.exe`, `common.rpf` and the `data` folder.
3. Select Series S or Series X and choose a preset. Start with **Series S · Balanced** if unsure.
4. Click **Prepare & play**. The first run can take time. You may minimize preparation. The compact splash appears as the game starts.

Run the same executable again to reuse your choices. Hold **Shift** at startup or use `--setup` to revisit setup. Applying a preset again replaces the five settings below. Later launches preserve in-game edits.

## Presets

| Profile | Preset | Upscaler mode | Texture levels down | Draw distance | Crowd and traffic |
|---|---|---|---:|---:|---:|
| Series S | Performance | Performance | 2 | 40% | 25% |
| Series S | Balanced | Balanced | 2 | 50% | 40% |
| Series S | Quality | Quality | 1 | 60% | 50% |
| Series X | Performance | Performance | 2 | 50% | 40% |
| Series X | Balanced | Balanced | 1 | 70% | 50% |
| Series X | Quality | Quality | 0 | 90% | 65% |

Render scale depends on an active upscaler. GPU-specific features such as XeSS frame generation require separate compatible runtimes and drivers. The package does not bundle XeSS, DLSS or Streamline. The engine may offer optional runtime downloads. New scenes can still trigger compilation, especially before a pipeline list exists.

## Local data and support

Settings and saves live under `%LOCALAPPDATA%\AizenVI\1.0.0\home\data`. Back this up before removing the runtime. Existing test installations are separate. This build does not import their saves automatically.

[Report a problem](https://github.com/Natryzz/AizenVI/issues) with your GPU, driver, profile and steps to reproduce. Remove personal paths and identifiers from any log excerpts.

## Source and credits

See [BUILD.md](BUILD.md) for the launcher and corresponding engine source. AizenVI is an independent community project built on Suspect Native and Darner. The engine's GPL license, credits and third-party notices are included in the matching source archive and installed runtime. Microsoft Direct3D and SDL are provided under their own terms. No affiliation with the game developer, publisher or console manufacturers is implied.
