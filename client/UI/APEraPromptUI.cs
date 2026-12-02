using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Handles World Map multi-era selection via FF9's native DialogManager choice window
    /// (with legacy IMGUI fallback), World Map dungeon proximity prompts, and early-disc town HUD.
    /// </summary>
    public static class APEraPromptUI
    {
        public static bool IsNativeEraDialogActive { get; private set; }
        private static Dialog _activeNativeEraDialog;
        private static bool _worldInputLockedByEraDialog;

        /// <summary>
        /// Builds an FF9 native [CHOO] dialog phrase for selecting a town era.
        /// Single-line labels keep FF9's hand cursor aligned with each choice.
        /// </summary>
        public static string BuildNativeEraDialogPhrase(string townName, TownEraOption[] options)
        {
            if (options == null || options.Length == 0)
                return null;

            string headerTown = string.IsNullOrEmpty(townName) ? "Location" : townName;
            int choiceCount = options.Length + 1;
            int cancelIndex = options.Length;
            int totalLines = 2 + choiceCount;

            var sb = new StringBuilder();
            sb.Append("[STRT=0,").Append(totalLines).Append("][IMME]")
              .Append("[CENT]").Append(headerTown).Append('\n')
              .Append("[CENT]Choose an era:\n")
              .Append("[CHOO][PCHC=").Append(choiceCount).Append(',').Append(cancelIndex).Append(']');

            for (int i = 0; i < options.Length; i++)
            {
                string label = string.IsNullOrEmpty(options[i].Label) ? $"Era {i + 1}" : options[i].Label;
                sb.Append(label).Append('\n');
            }

            sb.Append("Cancel[ENDN]");
            return sb.ToString();
        }

        /// <summary>
        /// Maps a native dialog choice index to the corresponding <see cref="TownEraOption"/>,
        /// returning false when cancelled or out of range.
        /// </summary>
        public static bool ResolveEraChoiceIndex(int choiceIndex, TownEraOption[] options, out TownEraOption selectedOption)
        {
            if (options != null && choiceIndex >= 0 && choiceIndex < options.Length)
            {
                selectedOption = options[choiceIndex];
                return true;
            }

            selectedOption = default;
            return false;
        }

        /// <summary>
        /// Opens FF9's native DialogManager choice window for the given town and era options.
        /// </summary>
        public static bool TryOpenNativeEraDialog(string townName, TownEraOption[] options)
        {
            if (options == null || options.Length == 0)
                return false;

            try
            {
                return TryOpenNativeEraDialogInternal(townName, options);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEraPromptUI] Failed to open native era dialog, falling back to overlay: {ex.Message}");
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryOpenNativeEraDialogInternal(string townName, TownEraOption[] options)
        {
            if (_activeNativeEraDialog != null || IsNativeEraDialogActive)
                CloseNativeEraDialogInternal();

            DialogManager dm = Singleton<DialogManager>.Instance;
            if (dm == null)
                return false;

            string phrase = BuildNativeEraDialogPhrase(townName, options);
            if (string.IsNullOrEmpty(phrase))
                return false;

            ETb.sChoose = 0;

            // Mirror DialogManager.AttachDialog(string, ...) using GetDialogFromPool() so IsETbDialog = true
            // is set BEFORE Phrase/Show (calling Show() only once). Memoria's NGUIText.Align forcibly centers
            // [CHOO] lines and omits ChoiceIndent when !IsETbDialog.
            Dialog dlg = dm.GetDialogFromPool();
            if (dlg == null)
                return false;

            dlg.Reset();
            dlg.IsETbDialog = true;
            dlg.Width = 0f;
            dlg.WidthHint = 0f;
            dlg.LineNumber = 0f;
            dlg.Style = Dialog.WindowStyle.WindowStylePlain;
            dlg.Tail = Dialog.TailPosition.Center;
            dlg.Position = Vector2.zero;
            dlg.Id = 9;
            dlg.Caption = string.Empty;
            dlg.Phrase = phrase;
            dlg.Show();
            if (!dm.Activate)
            {
                MethodInfo activateMethod = typeof(DialogManager).GetMethod(
                    "ActivateDialogScene",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                activateMethod?.Invoke(dm, null);
            }

            dlg.AfterDialogHidden = new Dialog.DialogIntDelegate(OnNativeEraDialogHidden);

            EventInput.IsProcessingInput = false;
            if (UIManager.Instance != null)
            {
                UIManager.Instance.SetPlayerControlEnable(false, null);
                UIManager.Instance.SetMenuControlEnable(false);
                UIManager.Instance.SetEventEnable(false);
            }
            _worldInputLockedByEraDialog = true;

            _activeNativeEraDialog = dlg;
            IsNativeEraDialogActive = true;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnNativeEraDialogHidden(int choice)
        {
            TownEraOption[] options = APEntranceManager.PromptEraOptions;
            _activeNativeEraDialog = null;
            IsNativeEraDialogActive = false;
            RestoreWorldInputAfterEraDialog();

            if (ResolveEraChoiceIndex(choice, options, out TownEraOption selected))
            {
                APEntranceManager.SelectTownEraOption(selected);
            }
            else
            {
                APEntranceManager.IsEraPromptOpen = false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RestoreWorldInputAfterEraDialog()
        {
            if (!_worldInputLockedByEraDialog)
                return;

            _worldInputLockedByEraDialog = false;
            EventInput.IsProcessingInput = true;
            if (UIManager.Instance != null)
            {
                bool userControl = PersistenSingleton<EventEngine>.Instance == null
                    || PersistenSingleton<EventEngine>.Instance.GetUserControl();
                UIManager.Instance.SetPlayerControlEnable(userControl, null);
                UIManager.Instance.SetMenuControlEnable(userControl);
                UIManager.Instance.SetEventEnable(true);
            }
            if (UIManager.Input != null)
            {
                UIManager.Input.ResetKeyCode();
            }
        }

        /// <summary>
        /// Closes any active native era selection dialog and restores World Map input.
        /// Safe to call in offline test environments when no native dialog is active.
        /// </summary>
        public static void CloseNativeEraDialog()
        {
            if (!IsNativeEraDialogActive && !_worldInputLockedByEraDialog)
                return;

            try
            {
                CloseNativeEraDialogInternal();
            }
            catch (Exception ex)
            {
                IsNativeEraDialogActive = false;
                _activeNativeEraDialog = null;
                _worldInputLockedByEraDialog = false;
                APBootstrap.Log($"[APEraPromptUI] CloseNativeEraDialog note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CloseNativeEraDialogInternal()
        {
            if (_activeNativeEraDialog != null)
            {
                _activeNativeEraDialog.AfterDialogHidden = null;
                _activeNativeEraDialog.ForceClose();
                _activeNativeEraDialog = null;
            }
            IsNativeEraDialogActive = false;
            RestoreWorldInputAfterEraDialog();
        }

        public static void Draw()
        {
            try
            {
                // Safety net: if the player left the World Map while a native era dialog was open, clean up & restore input.
                if (IsNativeEraDialogActive && (FF9StateSystem.Instance == null || FF9StateSystem.Instance.mode != 3))
                {
                    CloseNativeEraDialog();
                    APEntranceManager.IsEraPromptOpen = false;
                }

                // 1. Legacy IMGUI fallback if native DialogManager.AttachDialog was unavailable
                if (APEntranceManager.IsEraPromptOpen && !IsNativeEraDialogActive && APEntranceManager.PromptEraOptions != null)
                {
                    int count = APEntranceManager.PromptEraOptions.Length;
                    float width = 540f;
                    float height = 135f + (count * 50f);
                    float x = (Screen.width - width) / 2f;
                    float y = (Screen.height - height) / 2f;

                    var oldBg = GUI.backgroundColor;
                    var oldColor = GUI.color;
                    GUI.backgroundColor = new Color(0.1f, 0.1f, 0.2f, 0.95f);
                    GUI.Box(new Rect(x, y, width, height), "");
                    GUI.Box(new Rect(x + 5, y + 5, width - 10, height - 10),
                        $"<b><size=16>{APEntranceManager.PromptTownName}: Choose Historical Era</size></b>\n<size=12>Select which era of {APEntranceManager.PromptTownName} to explore:</size>");

                    if (Event.current != null && Event.current.type == EventType.KeyDown)
                    {
                        int maxHotkeys = System.Math.Min(count, 9);
                        for (int i = 0; i < maxHotkeys; i++)
                        {
                            if (Event.current.keyCode == (KeyCode.Alpha1 + i) || Event.current.keyCode == (KeyCode.Keypad1 + i))
                            {
                                Event.current.Use();
                                APEntranceManager.SelectTownEraOption(APEntranceManager.PromptEraOptions[i]);
                                return;
                            }
                        }
                        if (Event.current.keyCode == KeyCode.Escape)
                        {
                            Event.current.Use();
                            APEntranceManager.IsEraPromptOpen = false;
                            return;
                        }
                    }

                    for (int i = 0; i < count; i++)
                    {
                        TownEraOption opt = APEntranceManager.PromptEraOptions[i];
                        float btnY = y + 55f + (i * 50f);
                        if (GUI.Button(new Rect(x + 25f, btnY, width - 50f, 44f),
                            $"<size=13><b>[{i + 1}] {opt.Label}</b></size>"))
                        {
                            APEntranceManager.SelectTownEraOption(opt);
                            GUI.backgroundColor = oldBg;
                            GUI.color = oldColor;
                            return;
                        }
                    }

                    float cancelY = y + 60f + (count * 50f);
                    if (GUI.Button(new Rect(x + 25f, cancelY, width - 50f, 30f),
                        "<size=12>[Esc] Cancel (Stay on World Map)</size>"))
                    {
                        APEntranceManager.IsEraPromptOpen = false;
                    }

                    GUI.backgroundColor = oldBg;
                    GUI.color = oldColor;
                }

                // 2. World Map Proximity Confirm Prompt (Earth Shrine, Cleyra, Desert Palace, Evil Forest, Shimmering Island)
                if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 3 && !APEntranceManager.IsEraPromptOpen)
                {
                    string worldPrompt = APEntranceManager.GetActiveWorldDungeonPromptName();
                    if (worldPrompt != null)
                    {
                        float w = worldPrompt.Length > 20 ? 390f : 320f;
                        float h = 34f;
                        float x = (Screen.width - w) / 2f;
                        float y = 20f;
                        var oldBg = GUI.backgroundColor;
                        GUI.backgroundColor = new Color(0.15f, 0.25f, 0.15f, 0.9f);
                        GUI.Box(new Rect(x, y, w, h), $"<size=13><b>{worldPrompt}</b> — Press Confirm to enter</size>");
                        GUI.backgroundColor = oldBg;
                    }
                }

                // 3. In-Field Navigation HUD when exploring any early-disc town era (ScenarioCounter < 11090)
                bool inEarlyEra = (APEntranceManager.CurrentAlexandriaEra == AlexandriaEra.Disc1Kingdom
                        || APEntranceManager.CurrentAlexandriaEra == AlexandriaEra.Disc3Kingdom)
                    || (!string.IsNullOrEmpty(APEntranceManager.ActiveEraTownName)
                        && APEntranceManager.ActiveEraScenarioCounter > 0
                        && APEntranceManager.ActiveEraScenarioCounter < 11090);

                if (FF9StateSystem.Instance != null && FF9StateSystem.Instance.mode == 1)
                {
                    int currentFldMapNo = FF9StateSystem.Common?.FF9?.fldMapNo ?? 0;

                    if (APEntranceManager.WasInFossilRooExitTunnelZone && currentFldMapNo == 1425)
                    {
                        float w = 360f;
                        float h = 34f;
                        float x = (Screen.width - w) / 2f;
                        float y = 20f;
                        var oldBg = GUI.backgroundColor;
                        GUI.backgroundColor = new Color(0.15f, 0.25f, 0.15f, 0.9f);
                        GUI.Box(new Rect(x, y, w, h), "<size=13><b>Fossil Roo Entrance</b> — Press Confirm to enter</size>");
                        GUI.backgroundColor = oldBg;
                    }

                    if (inEarlyEra)
                    {
                        string label = !string.IsNullOrEmpty(APEntranceManager.ActiveEraLabel)
                            ? APEntranceManager.ActiveEraLabel
                            : "Alexandria Kingdom (Disc 1)";
                        float hudW = 380f;
                        float hudH = 34f;
                        float hudX = Screen.width - hudW - 20f;
                        float hudY = 20f;

                        var oldBg = GUI.backgroundColor;
                        GUI.backgroundColor = new Color(0.1f, 0.2f, 0.4f, 0.9f);
                        if (GUI.Button(new Rect(hudX, hudY, hudW, hudH),
                            $"<size=12><b>{label}</b> | Exit to World</size>"))
                        {
                            APEntranceManager.TriggerExitFieldToWorld();
                        }

                        if (currentFldMapNo == 1425)
                        {
                            GUI.backgroundColor = new Color(0.15f, 0.35f, 0.2f, 0.9f);
                            if (GUI.Button(new Rect(hudX, hudY + hudH + 6f, hudW, hudH),
                                "<size=12><b>Enter Fossil Roo Entrance</b> (Map 1422)</size>"))
                            {
                                APEntranceManager.TriggerEnterFossilRooFromExit();
                            }
                        }
                        GUI.backgroundColor = oldBg;
                    }
                }
            }
            catch
            {
            }
        }
    }
}
