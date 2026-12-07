# Anarchy Casting Mod

A casting mod for Gorilla Tag (BepInEx 5): a free stream camera, overlays, a full color-grading shader engine, replays, an auto referee, OBS control, Twitch chat and a Stream Deck / phone remote.

## Install

Download the release zip, run **AnarchyLauncher.exe** and press **Install**. It finds the game, installs BepInEx if needed, and installs the mod. Keep `casterpro.shaders` next to the launcher so the shader pack is installed too.

## Build from source

- **Mod:** `dotnet build DevicularAllInOne.csproj -c Release -p:OutputCopyDir=dist\` (add `-p:GamePath="D:\path\to\Gorilla Tag"` if the game isn't in the default Steam folder; it references the game's own DLLs from there).
- **Launcher:** `dotnet publish Launcher\CasterProLauncher.csproj -c Release -o out` (it embeds `dist\DevicularAllInOne.dll`, so build the mod first).
- **Shader pack:** needs Unity 6000.2.9f1, the game's exact version. Copy `ShaderKit` to a short folder such as `C:\kit` (long paths crash Unity's shader compiler), then run `ShaderKit\build-shaders.ps1`.
