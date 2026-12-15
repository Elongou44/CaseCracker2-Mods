using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CaseCracker2AutoSearch
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class AutoSearchPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "local.casecracker2.autosearch";
        public const string PluginName = "CaseCracker2 Auto Search";
        public const string PluginVersion = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind(
                "General",
                "Enabled",
                true,
                "When true, finishing a left-button text selection immediately runs the clue search (same as clicking the search button).");

            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll(typeof(CopyToInputFiledPatch));
            Logger.LogInfo(PluginName + " v" + PluginVersion + " loaded.");
        }
    }

    /// <summary>
    /// TextDragAndCopyNew.CopyToInputFiled is called only by the left-button selection branch
    /// of OnEndDrag, right after the selected text has been written into the search InputField.
    /// Postfixing it lets us trigger the same search routine the search button / Enter key uses.
    /// </summary>
    [HarmonyPatch(typeof(TextDragAndCopyNew), "CopyToInputFiled")]
    internal static class CopyToInputFiledPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                if (!AutoSearchPlugin.Enabled.Value)
                {
                    return;
                }

                GameObject inputGo = GameObject.FindWithTag("SearchClueInputField");
                if (inputGo == null)
                {
                    return;
                }

                InputField inputField = inputGo.GetComponent<InputField>();
                if (inputField == null || string.IsNullOrWhiteSpace(inputField.text))
                {
                    return;
                }

                string query = inputField.text;
                if (TryRunSearch(inputGo))
                {
                    AutoSearchPlugin.Log.LogInfo("Auto search triggered: \"" + query + "\"");
                }
                else
                {
                    AutoSearchPlugin.Log.LogWarning("Auto search skipped: no active search controller found for scene \"" +
                        SceneManager.GetActiveScene().name + "\".");
                }
            }
            catch (Exception e)
            {
                AutoSearchPlugin.Log.LogError("Auto search failed: " + e);
            }
        }

        private static bool TryRunSearch(GameObject inputGo)
        {
            bool isMain = SceneManager.GetActiveScene().name == SceneName._Main;
            InputFieldSubmit submit = inputGo.GetComponent<InputFieldSubmit>();

            if (isMain)
            {
                if (submit != null && submit.sb != null)
                {
                    submit.sb.ClickSearchBtn();
                    return true;
                }
                if (TrySearchBtnFallback())
                {
                    return true;
                }
                if (submit != null && submit.sbQA != null)
                {
                    submit.sbQA.ClickSearchBtn();
                    return true;
                }
                SearchBtnInQA qa = FindActive<SearchBtnInQA>();
                if (qa != null)
                {
                    qa.ClickSearchBtn();
                    return true;
                }
            }
            else
            {
                if (submit != null && submit.sbQA != null)
                {
                    submit.sbQA.ClickSearchBtn();
                    return true;
                }
                SearchBtnInQA qa = FindActive<SearchBtnInQA>();
                if (qa != null)
                {
                    qa.ClickSearchBtn();
                    return true;
                }
                if (submit != null && submit.sb != null)
                {
                    submit.sb.ClickSearchBtn();
                    return true;
                }
                if (TrySearchBtnFallback())
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TrySearchBtnFallback()
        {
            ListenEnterToBtn enter = UnityEngine.Object.FindObjectOfType<ListenEnterToBtn>();
            if (enter != null && enter.sb != null)
            {
                enter.sb.ClickSearchBtn();
                return true;
            }

            SearchBtn sb = FindActive<SearchBtn>();
            if (sb != null)
            {
                sb.ClickSearchBtn();
                return true;
            }

            return false;
        }

        private static T FindActive<T>() where T : UnityEngine.Object
        {
            T[] all = Resources.FindObjectsOfTypeAll<T>();
            for (int i = 0; i < all.Length; i++)
            {
                Component c = all[i] as Component;
                if (c != null && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy)
                {
                    return all[i];
                }
            }
            return null;
        }
    }
}
