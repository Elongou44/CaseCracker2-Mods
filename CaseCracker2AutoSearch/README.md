# CaseCracker2 Auto Search

A BepInEx 5 plugin for *CaseCracker2* that runs the clue search automatically as soon as a left-button text selection is dropped into the search box.

## Behaviour

- Vanilla flow: left-drag over text -> selected text is copied into the `SearchClueInputField` box -> player still has to click the search button or press Enter.
- With this plugin: the moment the left-drag ends and the text has been written into the search box, the plugin calls the same routine the search button / Enter key uses (`SearchBtn.ClickSearchBtn()` in the Main scene, `SearchBtnInQA.ClickSearchBtn()` in the QA scene).
- Right-button multi-select highlighting is untouched.
- Each auto search writes a line to `BepInEx\LogOutput.log`:
  `Auto search triggered: "<selected text>"`

## How it works

`TextDragAndCopyNew.OnEndDrag` calls the private method `CopyToInputFiled(string)` only in its left-button selection branch, right after assigning the selected text to the search `InputField`. The plugin applies a Harmony postfix to that method.

## Configuration

`BepInEx\config\local.casecracker2.autosearch.cfg`

```ini
[General]
Enabled = true
```

Set `Enabled = false` to restore the original two-step behaviour.

## Installed files (game directory)

- `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` — UnityDoorstop / BepInEx loader
- `BepInEx\` — BepInEx 5.4.23.6 x64 runtime
- `BepInEx\plugins\CaseCracker2AutoSearch.dll` — this plugin

## Rebuild

Requires a .NET SDK (8.0 used) and the game with BepInEx installed at `GameDir`:

```bash
dotnet build -c Release -p:GameDir="D:\path\to\CaseCracker2"
```

Output: `bin\Release\CaseCracker2AutoSearch.dll`. Copy it to `BepInEx\plugins\`.
