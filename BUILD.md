# Build AizenVI 1.0.5

The launcher is in **launcher**. The engine in **engine** is a fork of [Darner](https://git.gtahub.st/TrustNo1/Darner) v2026.12.30.01 (commit ff37fe3ab4c2653c641c1792d7e5d363b0c464c4).

Changed for AizenVI on 1 January 2027: the in-game menu, panels and notices (`native/crates/darner-pc/src/panels`), their texts (`locales`) and letters (`assets/fonts`), the names in the preparation window, dialogs and icon, and how often controllers are read (`native/crates/darner-input/src/sdl.rs`). The launcher shows the engine's preparation in its own screen. Darner's README.md was left out. The renderer is Darner's.

Use Windows x64 with the .NET Framework 4.8 C# compiler.

1. Build the engine (see the end of this page) and put darner.exe into launcher/runtime.
2. Copy LICENSE, NOTICE.md, THIRD-PARTY-NOTICES.md and CREDITS.md from engine into launcher/runtime.
3. Add the official SDL 3.4.20 Windows x64 SDL3.dll and its license as sdl3-license.txt, and the license of Microsoft's Direct3D Agility SDK 1.620.2 as microsoft-d3d12-license.txt.
4. Extract the Microsoft.Web.WebView2 1.0.2903.40 NuGet package into a temporary folder. Copy lib/net462 and runtimes/win-x64/native to the same paths in launcher.
5. Run launcher/Build.ps1. The result is launcher/AizenVI-1.0.5-win-x64.exe.

Run the EXE with --portable-check in a new writable folder to check that it unpacks under AizenVI-test without starting the game.

launcher/tests/Run.ps1 covers migration and updates, RunFeatures.ps1 backups, reports and session figures, and RunPresence.ps1 Discord.

The dashboard includes adapted VODKA 0.9.2 styles and section definitions under GPLv3 and Archivo fonts under SIL OFL. See launcher/dashboard/LICENSE and launcher/dashboard/fonts/OFL.txt.

## Build the engine

Run these steps in **engine**.

Requirements: Windows 10/11 x64, Rust through rustup (it takes the version `rust-toolchain.toml` names), Visual Studio 2022 C++ Build Tools, and Windows 10/11 SDK (`dxc.exe`).

`darner.exe` carries the game's Windows program, which has a workspace of its own in `native/`. So that is built first, and `DARNER_NATIVE_DIR` says where it is:

```powershell
cd native
cargo build --release --locked -p darner-native --target x86_64-pc-windows-msvc
cd ..
$env:DARNER_NATIVE_DIR = "$PWD\native\target\x86_64-pc-windows-msvc\release"
cargo build --release --locked -p darner
# Then run target\release\darner.exe where it is, or copy it beside the release darner.exe you play with
```

The release's `darner_native.dll` is also tuned by a recorded play: see "A build that knows how it is played" in `engine/native/docs/PC_SYSTEM.md`. That is optional and changes only the speed.

The release also carries two files of Darner's own release: Microsoft's D3D12Core.dll with its license (`DARNER_D3D12_DIR`) and the list of the game's pipelines (`DARNER_NATIVE_LIST`). Set each variable to the folder or file before the last step. Both are optional.

Without `DARNER_NATIVE_DIR` the build goes through as well, but that `darner.exe` cannot start the game: it says that it "was made without the game's Windows program". The variable counts for the one PowerShell window. The tests (`cargo test --workspace`, here and in `native/`) are for changes to the code; a build does not need them.
