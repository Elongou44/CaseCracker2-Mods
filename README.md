# CaseCracker2 Mods

BepInEx 5 plugins for *CaseCracker2* (真探2). All mods here are free; only the plugin code is stored in this repository — no game files, assets or save data are included.

## Mods

| Mod | Description | Prebuilt DLL |
|---|---|---|
| [CaseCracker2 Auto Search](CaseCracker2AutoSearch/README.md) | Automatically searches when left-drag selected text is dropped into the clue search box. | `CaseCracker2AutoSearch/releases/CaseCracker2AutoSearch.dll` |
| [CaseCracker2 Clue Counter](CaseCracker2ClueCounter/README.md) | Shows how many clues are still discoverable from the opened clue page, locked-source notes, case total, and per-clue corner badges. | `CaseCracker2ClueCounter/releases/CaseCracker2ClueCounter.dll` |

## Install

1. Install BepInEx 5 (x64) into the game root. The loader files (`winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`) and the `BepInEx\` folder come from BepInEx.
2. Copy the wanted DLL(s) from the `releases\` folders into:

   ```
   <Game root>\BepInEx\plugins\
   ```

3. Start the game once. Config files are generated under:

   ```
   <Game root>\BepInEx\config\
   ```

## Build from source

You need a .NET SDK 8 (or later) and the game installed with BepInEx. Point `GameDir` at your game root:

```powershell
dotnet build -c Release -p:GameDir="D:\path\to\CaseCracker2"
```

Each project outputs `bin\Release\<ProjectName>.dll`.

## Dependencies

- BepInEx 5 (LGPL-2.1)
- Harmony (MIT) — used by Auto Search
- Unity / game assemblies are referenced from the installed game and are **not** redistributed here.

## License

The original code in this repository is released under the [MIT License](LICENSE). Third-party dependencies keep their own licenses.
