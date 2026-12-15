using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using I2.Loc;

namespace CaseCracker2ClueCounter
{
    internal struct CounterResult
    {
        public int Count;
        public int Locked;
        public int LockedDialogue;
        public int LockedWarrant;
        public int LockedMonitor;
        public int LockedCombo;
        public int LockedPassword;
        public int LockedSystem;
        public int CaseTotal;
        public int CaseUndiscovered;
    }

    /// <summary>
    /// Per-clue page counter.
    /// For the clue page currently opened, counts how many clues of the same case are still
    /// undiscovered and currently obtainable from this page:
    ///   - clues whose search keyword appears in the always-visible text of this clue's page
    ///     (police investigation text / extra death texts / person profile description),
    ///     plus those rows' curated ContainClue entries;
    ///   - clues from special-operation results (search warrant / monitor / combo / password / system)
    ///     only when that operation has been completed for this clue
    ///     (its id is present in ClueAttribute.specialOperating);
    ///   - clues contained in the person dialogues (QueryNotes) attached to this clue,
    ///     only when that dialogue is unlocked (ClueAttribute.queryDic contains its Questionkey).
    /// Locked sources' clues are skipped and reported as Locked (broken down by type).
    /// </summary>
    internal sealed class CounterEngine
    {
        private static readonly Regex RichTagRegex = new Regex("<.*?>", RegexOptions.Compiled);

        private enum OpType
        {
            Warrant,
            Monitor,
            Combo,
            Password,
            System
        }

        private sealed class DialogueRow
        {
            public string clueId;
            public string questionKey;
            public string questionLower;
            public string answerLower;
            public HashSet<string> containClues;
            public HashSet<string> clueSet;
        }

        private sealed class OpBlock
        {
            public OpType type;
            public string opId;
            public List<string> textsLower;
            public HashSet<string> explicitClues;
            public HashSet<string> clueSet;
        }

        private sealed class PageInfo
        {
            public HashSet<string> baseClues;
            public List<OpBlock> opBlocks;
            public List<DialogueRow> dialogues;
        }

        private sealed class GlobalData
        {
            public string language;
            public Dictionary<string, string> clueCase = new Dictionary<string, string>();
            public Dictionary<string, List<string>> cluesByCase = new Dictionary<string, List<string>>();
            public Dictionary<string, HashSet<string>> caseClueSets = new Dictionary<string, HashSet<string>>();
            public Dictionary<string, List<string>> keywords = new Dictionary<string, List<string>>();
            public Dictionary<string, List<DialogueRow>> dialoguesByClue = new Dictionary<string, List<DialogueRow>>();
            public Dictionary<string, List<string>> baseTextsByClue = new Dictionary<string, List<string>>();
            public Dictionary<string, HashSet<string>> baseExplicitByClue = new Dictionary<string, HashSet<string>>();
            public Dictionary<string, List<OpBlock>> opBlocksByClue = new Dictionary<string, List<OpBlock>>();
            public Dictionary<string, PageInfo> pageCache = new Dictionary<string, PageInfo>();
        }

        private GlobalData _global;

        public CounterResult Count(string clueId)
        {
            CounterResult result = new CounterResult();
            if (string.IsNullOrEmpty(clueId))
            {
                return result;
            }

            GlobalData g = GetGlobal();
            string caseId;
            if (!g.clueCase.TryGetValue(clueId, out caseId))
            {
                return result;
            }
            HashSet<string> caseSet;
            if (!g.caseClueSets.TryGetValue(caseId, out caseSet))
            {
                return result;
            }

            PageInfo page = GetPageInfo(g, clueId, caseSet);

            Dictionary<string, ClueAttribute> discovered = new Dictionary<string, ClueAttribute>();
            List<ClueAttribute> clues = LoadMainCluesManager.clues;
            if (clues != null)
            {
                for (int i = 0; i < clues.Count; i++)
                {
                    ClueAttribute ca = clues[i];
                    if (ca != null && !string.IsNullOrEmpty(ca.clueId))
                    {
                        discovered[ca.clueId] = ca;
                    }
                }
            }

            ClueAttribute pageClue;
            if (!discovered.TryGetValue(clueId, out pageClue))
            {
                pageClue = null;
            }
            ArrayList doneOps = pageClue != null ? pageClue.specialOperating : null;
            Dictionary<string, bool> queryDic = pageClue != null ? pageClue.queryDic : null;

            List<string> caseClues;
            if (g.cluesByCase.TryGetValue(caseId, out caseClues))
            {
                result.CaseTotal = caseClues.Count;
                int undiscovered = 0;
                for (int i = 0; i < caseClues.Count; i++)
                {
                    if (!discovered.ContainsKey(caseClues[i]))
                    {
                        undiscovered++;
                    }
                }
                result.CaseUndiscovered = undiscovered;
            }

            HashSet<string> counted = new HashSet<string>();
            AddUndiscovered(counted, page.baseClues, clueId, discovered);

            HashSet<string> lockedDialogue = new HashSet<string>();
            HashSet<string> lockedWarrant = new HashSet<string>();
            HashSet<string> lockedMonitor = new HashSet<string>();
            HashSet<string> lockedCombo = new HashSet<string>();
            HashSet<string> lockedPassword = new HashSet<string>();
            HashSet<string> lockedSystem = new HashSet<string>();

            if (page.opBlocks != null)
            {
                for (int i = 0; i < page.opBlocks.Count; i++)
                {
                    OpBlock block = page.opBlocks[i];
                    bool unlocked = doneOps != null && !string.IsNullOrEmpty(block.opId) && doneOps.Contains(block.opId);
                    if (unlocked)
                    {
                        AddUndiscovered(counted, block.clueSet, clueId, discovered);
                    }
                    else
                    {
                        HashSet<string> target;
                        switch (block.type)
                        {
                            case OpType.Warrant:
                                target = lockedWarrant;
                                break;
                            case OpType.Monitor:
                                target = lockedMonitor;
                                break;
                            case OpType.Combo:
                                target = lockedCombo;
                                break;
                            case OpType.Password:
                                target = lockedPassword;
                                break;
                            default:
                                target = lockedSystem;
                                break;
                        }
                        AddUndiscovered(target, block.clueSet, clueId, discovered);
                    }
                }
            }

            if (page.dialogues != null)
            {
                for (int i = 0; i < page.dialogues.Count; i++)
                {
                    DialogueRow d = page.dialogues[i];
                    bool unlocked = queryDic != null && !string.IsNullOrEmpty(d.questionKey) && queryDic.ContainsKey(d.questionKey);
                    if (unlocked)
                    {
                        AddUndiscovered(counted, d.clueSet, clueId, discovered);
                    }
                    else
                    {
                        AddUndiscovered(lockedDialogue, d.clueSet, clueId, discovered);
                    }
                }
            }

            // Remove clues that are already counted (visible from an unlocked source) from the locked sets,
            // then make each remaining locked clue count only once (first matching category wins).
            HashSet<string> assigned = new HashSet<string>(counted);
            result.LockedDialogue = TakeUnique(lockedDialogue, assigned);
            result.LockedWarrant = TakeUnique(lockedWarrant, assigned);
            result.LockedMonitor = TakeUnique(lockedMonitor, assigned);
            result.LockedCombo = TakeUnique(lockedCombo, assigned);
            result.LockedPassword = TakeUnique(lockedPassword, assigned);
            result.LockedSystem = TakeUnique(lockedSystem, assigned);
            result.Count = counted.Count;
            result.Locked = result.LockedDialogue + result.LockedWarrant + result.LockedMonitor +
                            result.LockedCombo + result.LockedPassword + result.LockedSystem;
            return result;
        }

        private static void AddUndiscovered(HashSet<string> target, HashSet<string> source, string pageClueId, Dictionary<string, ClueAttribute> discovered)
        {
            if (source == null)
            {
                return;
            }
            foreach (string y in source)
            {
                if (y != pageClueId && !discovered.ContainsKey(y))
                {
                    target.Add(y);
                }
            }
        }

        private static int TakeUnique(HashSet<string> locked, HashSet<string> assigned)
        {
            int count = 0;
            foreach (string y in locked)
            {
                if (assigned.Add(y))
                {
                    count++;
                }
            }
            return count;
        }

        private GlobalData GetGlobal()
        {
            string lang = LocalizationManager.CurrentLanguage;
            if (_global == null || _global.language != lang)
            {
                _global = BuildGlobalData(lang);
            }
            return _global;
        }

        private static string Cell(string[] row, int index)
        {
            if (row == null || index < 0 || index >= row.Length)
            {
                return "";
            }
            return row[index] ?? "";
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return "";
            }
            return RichTagRegex.Replace(s, "");
        }

        private static string Loc(string key, string fallback)
        {
            string value = null;
            if (!string.IsNullOrEmpty(key))
            {
                try
                {
                    value = LocalizationManager.GetTranslation(key);
                }
                catch
                {
                    value = null;
                }
            }
            if (string.IsNullOrEmpty(value) || value == key)
            {
                value = fallback;
            }
            return Clean(value);
        }

        private static void AddText(Dictionary<string, List<string>> map, string clueId, string text)
        {
            if (string.IsNullOrEmpty(clueId) || string.IsNullOrEmpty(text))
            {
                return;
            }
            List<string> list;
            if (!map.TryGetValue(clueId, out list))
            {
                list = new List<string>();
                map[clueId] = list;
            }
            list.Add(text.ToLowerInvariant());
        }

        private static void AddExplicit(Dictionary<string, HashSet<string>> map, string clueId, string value)
        {
            if (string.IsNullOrEmpty(clueId) || string.IsNullOrEmpty(value))
            {
                return;
            }
            HashSet<string> set;
            if (!map.TryGetValue(clueId, out set))
            {
                set = new HashSet<string>();
                map[clueId] = set;
            }
            AddSplitIds(set, value);
        }

        private static void AddSplitIds(HashSet<string> set, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            string[] parts = value.Split('-');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length > 0)
                {
                    set.Add(part);
                }
            }
        }

        private static void AddOpBlock(GlobalData g, string clueId, OpType type, string opId, string text, string explicitValue)
        {
            if (string.IsNullOrEmpty(clueId))
            {
                return;
            }
            OpBlock block = new OpBlock();
            block.type = type;
            block.opId = (opId ?? "").Trim();
            block.textsLower = new List<string>();
            if (!string.IsNullOrEmpty(text))
            {
                block.textsLower.Add(text.ToLowerInvariant());
            }
            block.explicitClues = new HashSet<string>();
            AddSplitIds(block.explicitClues, explicitValue);
            List<OpBlock> list;
            if (!g.opBlocksByClue.TryGetValue(clueId, out list))
            {
                list = new List<OpBlock>();
                g.opBlocksByClue[clueId] = list;
            }
            list.Add(block);
        }

        private static GlobalData BuildGlobalData(string language)
        {
            GlobalData g = new GlobalData();
            g.language = language;
            LoadLevelData data = LoadLevelData.instance;
            if (data == null)
            {
                return g;
            }

            // Clues whose police investigation text is marked as obsolete ("废弃信息。",
            // e.g. CC22060650041 未知线索) are not real clues and are excluded from the
            // official clue statistics, so they must not be counted here either.
            HashSet<string> deprecated = new HashSet<string>();
            string[][] policeRows = data.policeArray;
            if (policeRows != null)
            {
                for (int i = 2; i < policeRows.Length; i++)
                {
                    string[] r = policeRows[i];
                    if (Cell(r, 3).IndexOf("废弃信息", StringComparison.Ordinal) >= 0)
                    {
                        string id = Cell(r, 1).Trim();
                        if (id.Length > 0)
                        {
                            deprecated.Add(id);
                        }
                    }
                }
            }

            // ---- clue table: case membership ----
            string[][] clueRows = data.clue;
            if (clueRows != null)
            {
                for (int i = 2; i < clueRows.Length; i++)
                {
                    string[] r = clueRows[i];
                    string cid = Cell(r, 1).Trim();
                    if (cid.Length == 0)
                    {
                        continue;
                    }
                    string caseNum = Cell(r, 4).Trim();
                    if (caseNum.Length == 0)
                    {
                        continue;
                    }
                    g.clueCase[cid] = caseNum;
                    if (deprecated.Contains(cid))
                    {
                        continue;
                    }
                    List<string> list;
                    if (!g.cluesByCase.TryGetValue(caseNum, out list))
                    {
                        list = new List<string>();
                        g.cluesByCase[caseNum] = list;
                    }
                    if (!list.Contains(cid))
                    {
                        list.Add(cid);
                    }
                }
                foreach (KeyValuePair<string, List<string>> kv in g.cluesByCase)
                {
                    g.caseClueSets[kv.Key] = new HashSet<string>(kv.Value);
                }
            }

            // ---- search keywords per clue (1-character keywords such as "信" are ignored for
            // substring matching because they produce false positives; curated ContainClue
            // entries still cover those clues) ----
            string[][] searchRows = data.searchArray;
            if (searchRows != null)
            {
                for (int i = 2; i < searchRows.Length; i++)
                {
                    string[] r = searchRows[i];
                    string cid = Cell(r, 4).Trim();
                    if (cid.Length == 0)
                    {
                        continue;
                    }
                    string kw = Loc(Cell(r, 2), Cell(r, 3)).Trim().ToLowerInvariant();
                    if (kw.Length < 2)
                    {
                        continue;
                    }
                    List<string> list;
                    if (!g.keywords.TryGetValue(cid, out list))
                    {
                        list = new List<string>();
                        g.keywords[cid] = list;
                    }
                    if (!list.Contains(kw))
                    {
                        list.Add(kw);
                    }
                }
            }

            // ---- person dialogue rows (QueryNotes) grouped by the clue they belong to ----
            string[][] queryRows = data.queryNotes;
            if (queryRows != null)
            {
                for (int i = 2; i < queryRows.Length; i++)
                {
                    string[] r = queryRows[i];
                    string clueId = Cell(r, 1).Trim();
                    string peopleId = Cell(r, 3).Trim();
                    string questionKey = Cell(r, 5).Trim();
                    if (clueId.Length == 0 || peopleId.Length == 0 || questionKey.Length == 0)
                    {
                        continue;
                    }
                    string caseId;
                    HashSet<string> caseSet;
                    if (!g.clueCase.TryGetValue(clueId, out caseId) || !g.caseClueSets.TryGetValue(caseId, out caseSet))
                    {
                        continue;
                    }
                    DialogueRow d = new DialogueRow();
                    d.clueId = clueId;
                    d.questionKey = questionKey;
                    d.questionLower = Loc(Cell(r, 5), Cell(r, 6)).ToLowerInvariant();
                    d.answerLower = Loc(Cell(r, 7), Cell(r, 8)).ToLowerInvariant();
                    d.containClues = new HashSet<string>();
                    AddSplitIds(d.containClues, Cell(r, 9).Trim());
                    d.clueSet = new HashSet<string>();
                    foreach (string y in caseSet)
                    {
                        if (y == clueId)
                        {
                            continue;
                        }
                        if (d.containClues.Contains(y) || MatchesKeyword(g, y, d.questionLower) || MatchesKeyword(g, y, d.answerLower))
                        {
                            d.clueSet.Add(y);
                        }
                    }
                    List<DialogueRow> list;
                    if (!g.dialoguesByClue.TryGetValue(clueId, out list))
                    {
                        list = new List<DialogueRow>();
                        g.dialoguesByClue[clueId] = list;
                    }
                    list.Add(d);
                }
            }

            // ---- always-visible page texts (police investigation / person profile) ----
            if (policeRows != null)
            {
                for (int i = 2; i < policeRows.Length; i++)
                {
                    string[] r = policeRows[i];
                    string cid = Cell(r, 1).Trim();
                    AddText(g.baseTextsByClue, cid, Loc(Cell(r, 2), Cell(r, 3)));
                    AddText(g.baseTextsByClue, cid, Loc(Cell(r, 6), Cell(r, 7)));
                    AddText(g.baseTextsByClue, cid, Loc(Cell(r, 9), Cell(r, 10)));
                    AddExplicit(g.baseExplicitByClue, cid, Cell(r, 11));
                    AddExplicit(g.baseExplicitByClue, cid, Cell(r, 12));
                    AddExplicit(g.baseExplicitByClue, cid, Cell(r, 13));
                }
            }

            string[][] peopleRows = data.peopleInfo;
            if (peopleRows != null)
            {
                for (int i = 2; i < peopleRows.Length; i++)
                {
                    string[] r = peopleRows[i];
                    string cid = Cell(r, 1).Trim();
                    AddText(g.baseTextsByClue, cid, Loc(Cell(r, 16), Cell(r, 17)));
                    AddExplicit(g.baseExplicitByClue, cid, Cell(r, 20));
                }
            }

            // ---- special-operation results (only visible once the operation id is in specialOperating) ----
            string[][] monitorRows = data.monitor;
            if (monitorRows != null)
            {
                for (int i = 2; i < monitorRows.Length; i++)
                {
                    string[] r = monitorRows[i];
                    AddOpBlock(g, Cell(r, 1).Trim(), OpType.Monitor, Cell(r, 8), Loc(Cell(r, 6), Cell(r, 7)), Cell(r, 9));
                }
            }

            string[][] warrantRows = data.searchWarrant;
            if (warrantRows != null)
            {
                for (int i = 2; i < warrantRows.Length; i++)
                {
                    string[] r = warrantRows[i];
                    AddOpBlock(g, Cell(r, 1).Trim(), OpType.Warrant, Cell(r, 9), Loc(Cell(r, 7), Cell(r, 8)), Cell(r, 10));
                }
            }

            string[][] comboRows = data.comboInvestigate;
            if (comboRows != null)
            {
                for (int i = 2; i < comboRows.Length; i++)
                {
                    string[] r = comboRows[i];
                    AddOpBlock(g, Cell(r, 1).Trim(), OpType.Combo, Cell(r, 11), Loc(Cell(r, 9), Cell(r, 10)), Cell(r, 12));
                }
            }

            string[][] passwordRows = data.password;
            if (passwordRows != null)
            {
                for (int i = 2; i < passwordRows.Length; i++)
                {
                    string[] r = passwordRows[i];
                    AddOpBlock(g, Cell(r, 1).Trim(), OpType.Password, Cell(r, 13), Loc(Cell(r, 11), Cell(r, 12)), Cell(r, 14));
                }
            }

            string[][] systemRows = data.system;
            if (systemRows != null)
            {
                for (int i = 2; i < systemRows.Length; i++)
                {
                    string[] r = systemRows[i];
                    AddOpBlock(g, Cell(r, 1).Trim(), OpType.System, Cell(r, 10), Loc(Cell(r, 8), Cell(r, 9)), Cell(r, 11));
                }
            }

            return g;
        }

        private static bool MatchesKeyword(GlobalData g, string clueId, string lowerText)
        {
            if (string.IsNullOrEmpty(lowerText))
            {
                return false;
            }
            List<string> kws;
            if (!g.keywords.TryGetValue(clueId, out kws))
            {
                return false;
            }
            for (int i = 0; i < kws.Count; i++)
            {
                if (lowerText.IndexOf(kws[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool MatchesAnyText(GlobalData g, string clueId, List<string> texts)
        {
            if (texts == null)
            {
                return false;
            }
            for (int i = 0; i < texts.Count; i++)
            {
                if (MatchesKeyword(g, clueId, texts[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<string> BuildClueSet(GlobalData g, string pageClueId, HashSet<string> caseSet, List<string> texts, HashSet<string> explicitClues)
        {
            HashSet<string> set = new HashSet<string>();
            bool hasTexts = texts != null && texts.Count > 0;
            bool hasExplicit = explicitClues != null && explicitClues.Count > 0;
            if (!hasTexts && !hasExplicit)
            {
                return set;
            }
            foreach (string y in caseSet)
            {
                if (y == pageClueId)
                {
                    continue;
                }
                if ((hasExplicit && explicitClues.Contains(y)) || (hasTexts && MatchesAnyText(g, y, texts)))
                {
                    set.Add(y);
                }
            }
            return set;
        }

        private static PageInfo GetPageInfo(GlobalData g, string clueId, HashSet<string> caseSet)
        {
            PageInfo info;
            if (g.pageCache.TryGetValue(clueId, out info))
            {
                return info;
            }
            info = new PageInfo();
            g.pageCache[clueId] = info;

            List<string> baseTexts;
            g.baseTextsByClue.TryGetValue(clueId, out baseTexts);
            HashSet<string> baseExplicit;
            g.baseExplicitByClue.TryGetValue(clueId, out baseExplicit);
            info.baseClues = BuildClueSet(g, clueId, caseSet, baseTexts, baseExplicit);

            List<OpBlock> blocks;
            if (g.opBlocksByClue.TryGetValue(clueId, out blocks))
            {
                for (int i = 0; i < blocks.Count; i++)
                {
                    OpBlock b = blocks[i];
                    b.clueSet = BuildClueSet(g, clueId, caseSet, b.textsLower, b.explicitClues);
                }
                info.opBlocks = blocks;
            }

            List<DialogueRow> dialogues;
            if (g.dialoguesByClue.TryGetValue(clueId, out dialogues))
            {
                info.dialogues = dialogues;
            }

            LogInfo("[ClueCounter] page " + clueId + " base=" + info.baseClues.Count +
                " opBlocks=" + (info.opBlocks != null ? info.opBlocks.Count : 0) +
                " dialogues=" + (info.dialogues != null ? info.dialogues.Count : 0));
            return info;
        }

        private static void LogInfo(string message)
        {
            try
            {
                ClueCounterPlugin.Log.LogInfo(message);
            }
            catch
            {
                // logging is best-effort only
            }
        }
    }
}
