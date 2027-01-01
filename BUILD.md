# Build AizenVI 1.0.5

The launcher is in **launcher**. The engine is Darner v2026.12.28.01 (commit 738fa445bb6b646a024bc0aa9401339d7f14f081), unmodified. Its source is in **engine**, and engine/README.md says how to build it.

Use Windows x64 with the .NET Framework 4.8 C# compiler.

1. Create launcher/runtime and put darner.exe there: the [official release](https://git.gtahub.st/TrustNo1/Darner/releases/tag/v2026.12.28.01), SHA-256 `ac837b022910ff8ac4457559a41a67326d503aa676770a072ed88385bfa400d2`, or your own build of engine.
2. Copy LICENSE, NOTICE.md, THIRD-PARTY-NOTICES.md and CREDITS.md from engine into launcher/runtime.
3. Add the official SDL 3.4.20 Windows x64 SDL3.dll and its license as sdl3-license.txt, and the license of Microsoft's Direct3D Agility SDK 1.620.2 as microsoft-d3d12-license.txt.
4. Extract the Microsoft.Web.WebView2 1.0.2903.40 NuGet package into a temporary folder. Copy lib/net462 and runtimes/win-x64/native to the same paths in launcher.
5. Run launcher/Build.ps1. The result is launcher/AizenVI-1.0.5-win-x64.exe.

Run the EXE with --portable-check in a new writable folder to check that it unpacks under AizenVI-test without starting the game.

launcher/tests/Run.ps1 covers migration and updates, RunFeatures.ps1 backups, reports and session figures, and RunPresence.ps1 Discord.

The dashboard includes adapted VODKA 0.9.2 styles and section definitions under GPLv3 and Archivo fonts under SIL OFL. See launcher/dashboard/LICENSE and launcher/dashboard/fonts/OFL.txt.
