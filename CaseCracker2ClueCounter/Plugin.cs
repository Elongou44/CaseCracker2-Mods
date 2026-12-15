using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CaseCracker2ClueCounter
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class ClueCounterPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "local.casecracker2.cluecounter";
        public const string PluginName = "CaseCracker2 Clue Counter";
        public const string PluginVersion = "1.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> ShowLockedDialogueNote;
        internal static ConfigEntry<bool> ShowClueListBadges;
        internal static ConfigEntry<bool> ShowCaseTotal;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind(
                "General",
                "Enabled",
                true,
                "When true, opening a clue page shows how many clues of the current case are still undiscovered.");
            ShowLockedDialogueNote = Config.Bind(
                "General",
                "ShowLockedDialogueNote",
                true,
                "When true, a second line shows how many undiscovered clues are not counted yet because they require unlocking a person's dialogue.");
            ShowClueListBadges = Config.Bind(
                "General",
                "ShowClueListBadges",
                true,
                "When true, each clue card in the left clue list shows a corner badge with its own undiscovered clue count (hidden when 0).");
            ShowCaseTotal = Config.Bind(
                "General",
                "ShowCaseTotal",
                true,
                "When true, the clue page label also shows the current case's total undiscovered clue count.");

            GameObject host = new GameObject("CaseCracker2ClueCounter_Behaviour");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<ClueCounterBehaviour>();
            Logger.LogInfo(PluginName + " v" + PluginVersion + " loaded.");
        }
    }

    internal sealed class ClueCounterBehaviour : MonoBehaviour
    {
        private const float RefreshInterval = 0.25f;

        private sealed class BadgeWidget
        {
            public GameObject Root;
            public Text Label;
        }

        private readonly CounterEngine _engine = new CounterEngine();
        private readonly Dictionary<Transform, BadgeWidget> _badges = new Dictionary<Transform, BadgeWidget>();
        private GameObject _labelGo;
        private Text _labelText;
        private Transform _labelParent;
        private float _nextRefresh;
        private float _nextErrorLog;
        private string _lastText;

        private void Update()
        {
            try
            {
                if (!ClueCounterPlugin.Enabled.Value)
                {
                    SetLabelActive(false);
                    SetAllBadgesVisible(false);
                    return;
                }

                if (SceneManager.GetActiveScene().name != SceneName._Main)
                {
                    SetLabelActive(false);
                    return;
                }

                string clueId = ListenerShowClueID.persentShowClueId;
                Transform content = string.IsNullOrEmpty(clueId) ? null : FindActivePoliceContent();
                if (content != null)
                {
                    if (_labelGo == null || _labelParent != content)
                    {
                        EnsureLabel(content);
                    }
                    if (_labelGo != null)
                    {
                        SetLabelActive(true);
                    }
                }
                else
                {
                    SetLabelActive(false);
                }

                if (Time.unscaledTime < _nextRefresh)
                {
                    return;
                }
                _nextRefresh = Time.unscaledTime + RefreshInterval;

                if (ClueCounterPlugin.ShowClueListBadges.Value)
                {
                    RefreshBadges();
                }
                else
                {
                    SetAllBadgesVisible(false);
                }

                if (content != null && _labelGo != null)
                {
                    Refresh(clueId);
                }
            }
            catch (Exception e)
            {
                if (Time.unscaledTime >= _nextErrorLog)
                {
                    _nextErrorLog = Time.unscaledTime + 10f;
                    ClueCounterPlugin.Log.LogError("Clue counter update failed: " + e);
                }
            }
        }

        private static Transform FindActivePoliceContent()
        {
            GameObject panel = GameObject.FindWithTag("ClueContent");
            if (panel == null)
            {
                return null;
            }
            Transform controller = panel.transform.Find("PoliceController");
            if (controller == null)
            {
                return null;
            }
            for (int i = 0; i < controller.childCount; i++)
            {
                Transform page = controller.GetChild(i);
                if (page.gameObject.activeInHierarchy)
                {
                    Transform content = page.Find("PoliceContent");
                    if (content != null)
                    {
                        return content;
                    }
                }
            }
            return null;
        }

        private void EnsureLabel(Transform content)
        {
            if (_labelGo == null)
            {
                Text src = null;
                Transform title = content.Find("PoliceIcon/PoliceTxt");
                if (title != null)
                {
                    src = title.GetComponent<Text>();
                }
                if (src == null)
                {
                    src = content.GetComponentInChildren<Text>(true);
                }

                _labelGo = new GameObject("ClueCounterLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                _labelGo.layer = content.gameObject.layer;
                _labelText = _labelGo.GetComponent<Text>();
                if (src != null)
                {
                    _labelText.font = src.font;
                    _labelText.material = src.material;
                }
                _labelText.fontSize = 24;
                _labelText.fontStyle = FontStyle.Normal;
                _labelText.alignment = TextAnchor.UpperRight;
                _labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
                _labelText.verticalOverflow = VerticalWrapMode.Overflow;
                _labelText.supportRichText = true;
                _labelText.raycastTarget = false;
                _labelText.color = new Color32(255, 229, 138, 255);
                _lastText = null;
            }

            if (_labelGo.transform.parent != content)
            {
                _labelGo.transform.SetParent(content, false);
                _labelGo.transform.SetAsLastSibling();
                _labelParent = content;
            }

            RectTransform rt = _labelGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(326f, 146f);
            rt.sizeDelta = new Vector2(460f, 96f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
        }

        private void SetLabelActive(bool active)
        {
            if (_labelGo != null && _labelGo.activeSelf != active)
            {
                _labelGo.SetActive(active);
            }
        }

        private void Refresh(string clueId)
        {
            CounterResult result = _engine.Count(clueId);
            string text = "此页未发现线索：" + result.Count;
            if (ClueCounterPlugin.ShowLockedDialogueNote.Value && result.Locked > 0)
            {
                List<string> parts = new List<string>();
                string singleLabel = "";
                if (result.LockedDialogue > 0) { singleLabel = "人物对话"; parts.Add("人物对话 " + result.LockedDialogue); }
                if (result.LockedWarrant > 0) { singleLabel = "搜查令"; parts.Add("搜查令 " + result.LockedWarrant); }
                if (result.LockedMonitor > 0) { singleLabel = "监控"; parts.Add("监控 " + result.LockedMonitor); }
                if (result.LockedSystem > 0) { singleLabel = "系统"; parts.Add("系统 " + result.LockedSystem); }
                if (result.LockedCombo > 0) { singleLabel = "组合调查"; parts.Add("组合调查 " + result.LockedCombo); }
                if (result.LockedPassword > 0) { singleLabel = "密码"; parts.Add("密码 " + result.LockedPassword); }
                if (parts.Count == 1)
                {
                    text += "\n<size=17><color=#C8C8C8>另有 " + result.Locked + " 条需解锁" + singleLabel + "</color></size>";
                }
                else
                {
                    text += "\n<size=17><color=#C8C8C8>另有 " + result.Locked + " 条待解锁：" + string.Join("、", parts.ToArray()) + "</color></size>";
                }
            }
            if (ClueCounterPlugin.ShowCaseTotal.Value && result.CaseTotal > 0)
            {
                text += "\n<size=18><color=#9FD8FF>本案未发现线索：" + result.CaseUndiscovered +
                        "（已发现 " + (result.CaseTotal - result.CaseUndiscovered) + " / 共 " + result.CaseTotal + " 条）</color></size>";
            }

            if (text != _lastText)
            {
                _lastText = text;
                _labelText.text = text;
            }
        }

        // ---------------- clue list corner badges ----------------

        private void RefreshBadges()
        {
            // prune destroyed card keys
            List<Transform> dead = null;
            foreach (KeyValuePair<Transform, BadgeWidget> kv in _badges)
            {
                if (kv.Key == null)
                {
                    if (dead == null)
                    {
                        dead = new List<Transform>();
                    }
                    dead.Add(kv.Key);
                }
            }
            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    _badges.Remove(dead[i]);
                }
            }

            ClueScriptsController[] cards = Resources.FindObjectsOfTypeAll<ClueScriptsController>();
            for (int i = 0; i < cards.Length; i++)
            {
                ClueScriptsController ctrl = cards[i];
                if (ctrl == null)
                {
                    continue;
                }
                GameObject go = ctrl.gameObject;
                Scene scene = go.scene;
                if (!scene.IsValid() || scene.name != SceneName._Main)
                {
                    continue;
                }
                string clueId = go.name;
                if (string.IsNullOrEmpty(clueId))
                {
                    continue;
                }
                Transform group = ctrl.transform;
                BadgeWidget badge;
                if (!_badges.TryGetValue(group, out badge))
                {
                    badge = CreateBadge(group);
                    if (badge == null)
                    {
                        continue;
                    }
                    _badges[group] = badge;
                }

                CounterResult result = _engine.Count(clueId);
                int count = result.Count;
                bool show = count > 0;
                if (badge.Root.activeSelf != show)
                {
                    badge.Root.SetActive(show);
                }
                if (show)
                {
                    string s = count > 99 ? "99+" : count.ToString();
                    if (badge.Label.text != s)
                    {
                        badge.Label.text = s;
                    }
                }
            }
        }

        private static BadgeWidget CreateBadge(Transform group)
        {
            Text nameText = null;
            Transform nameT = group.Find("ClueNameTxt");
            if (nameT != null)
            {
                nameText = nameT.GetComponent<Text>();
            }
            if (nameText == null)
            {
                nameText = group.GetComponentInChildren<Text>(true);
            }
            if (nameText == null)
            {
                return null;
            }

            Sprite circleSprite = null;
            Material circleMaterial = null;
            Transform circleT = group.Find("Circle");
            if (circleT != null)
            {
                Image circleImg = circleT.GetComponent<Image>();
                if (circleImg != null)
                {
                    circleSprite = circleImg.sprite;
                    circleMaterial = circleImg.material;
                }
            }
            if (circleSprite == null)
            {
                try
                {
                    circleSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
                }
                catch
                {
                    circleSprite = null;
                }
            }

            GameObject root = new GameObject("ClueCountBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            root.layer = group.gameObject.layer;
            root.transform.SetParent(group, false);
            root.transform.SetAsLastSibling();

            Image bg = root.GetComponent<Image>();
            bg.sprite = circleSprite;
            bg.material = circleMaterial;
            bg.color = new Color(0.90f, 0.30f, 0.20f, 0.96f);
            bg.raycastTarget = false;

            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-67f, -16.5f);
            rt.sizeDelta = new Vector2(24f, 24f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            textGo.layer = group.gameObject.layer;
            textGo.transform.SetParent(root.transform, false);
            RectTransform trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            trt.localScale = Vector3.one;

            Text label = textGo.GetComponent<Text>();
            label.font = nameText.font;
            label.material = nameText.material;
            label.fontSize = 15;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.color = Color.white;
            label.text = "";

            root.SetActive(false);

            BadgeWidget widget = new BadgeWidget();
            widget.Root = root;
            widget.Label = label;
            return widget;
        }

        private void SetAllBadgesVisible(bool visible)
        {
            foreach (KeyValuePair<Transform, BadgeWidget> kv in _badges)
            {
                if (kv.Value != null && kv.Value.Root != null && kv.Value.Root.activeSelf != visible)
                {
                    kv.Value.Root.SetActive(visible);
                }
            }
        }
    }
}
