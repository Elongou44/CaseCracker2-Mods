# CaseCracker2 Clue Counter

A BepInEx 5 plugin for *CaseCracker2*. Whenever a clue page is opened in the main scene, it shows how many clues can still be discovered from **this clue's page**.

## Display

Top-right of the clue page (same row as the page title):

```
此页未发现线索：1
另有 2 条需解锁搜查令
本案未发现线索：14（已发现 25 / 共 39 条）
```

- Line 1: undiscovered clues currently obtainable from this clue page.
- Line 2 (optional): undiscovered clues that are not counted yet because their source on this page is still locked. Single type: `另有 N 条需解锁<类型>`; mixed: `另有 N 条待解锁：人物对话 a、搜查令 b、监控 c…`. Types: 人物对话, 搜查令, 监控, 系统, 组合调查, 密码.
- Line 3: current case's total undiscovered clues (official case clue total minus discovered clues, excluding the obsolete `CC22060650041` row). Toggle with `ShowCaseTotal`.
- The page number is per clue page (each clue has its own count); it updates while the page stays open as clues are discovered, operations are done or dialogues are unlocked.

### Clue list corner badges

Each clue card in the left clue list gets a small round red-orange badge at its bottom-left corner showing that clue page's current undiscovered count (same number as Line 1). Badges with count 0 are hidden; they refresh every 0.25 s, so they follow clue discoveries, executed operations and unlocked dialogues without opening the page. Toggle with `ShowClueListBadges`.

## Counting rule

For the opened clue `X`, only clues `Y` of the same case (`Y != X`, excluding the obsolete `CC22060650041` 未知线索 whose police text is `废弃信息。`) are considered, and only while `Y` is undiscovered (not present in `LoadMainCluesManager.clues`):

1. **Always-visible page text** — `Y` counts when its `SearchClue` keyword (localized, length >= 2, so a 1-character keyword like "信" cannot match "信息") appears in the always-visible text of `X`'s page:
   - `PoliceInvestigation` text for `X` (main text plus extra-death texts `Condition1Text` / `Condition2Text`),
   - `PeopleInfo` description when `X` is a person clue,
   - or the curated `ContainClue` columns of those rows list `Y`.
2. **Special-operation results** (`Monitor` / `SearchWarrant` / `CombinationInvestigate` / `Password` / `System`) — each result row is tied to an operation id (`SpecialOperating`). Its clues (keyword in the result text, or the row's `ContainClue`) count only when that operation id is present in `X`'s `ClueAttribute.specialOperating` (i.e. the result has actually been unlocked on the page: warrant executed, monitor date watched, system search done, combo/password solved). Example: on 迟帅's page the two clues 阿扑吗啡 / 注射器 come from his search warrant result; they stay uncounted as `搜查令 2` until the warrant is executed.
3. **Person dialogues about `X`** — `QueryNotes` rows with `ClueID == X`: the clues contained in a row's question/answer text (keyword match or `ContainClue`) count only when that dialogue is unlocked: `X`'s `ClueAttribute.queryDic` contains the row's `Questionkey` (the state the game's own `AddClueQueryCondition` logic produces when the person toggle is available). Locked dialogues' clues are reported as `人物对话`.
4. Anything already counted via an unlocked source is not counted again in the locked breakdown.

## Configuration

`BepInEx\config\local.casecracker2.cluecounter.cfg`

```ini
[General]
Enabled = true
ShowLockedDialogueNote = true
ShowClueListBadges = true
ShowCaseTotal = true
```

## Notes

- The label is created at runtime as a child of the active clue page (`Police1`..`Police5` under `ClueContent`) and does not modify the game's own clue text, so right-click excerpt highlighting is unaffected.
- Data is indexed once per language on first use; each clue page's clue set is cached on first open and logged to `BepInEx\LogOutput.log`:
  `[ClueCounter] page CC22060631019 base=3 opBlocks=1 dialogues=1`

## Installed files (game directory)

- `BepInEx\plugins\CaseCracker2ClueCounter.dll`

## Rebuild

```bash
dotnet build -c Release -p:GameDir="D:\path\to\CaseCracker2"
```

Output: `bin\Release\CaseCracker2ClueCounter.dll`. Copy it to `BepInEx\plugins\`.
