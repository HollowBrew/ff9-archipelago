using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace Memoria.Archipelago
{
    public enum WorldPromptAction
    {
        None = 0,
        OpenOrRefresh = 1,
        Close = 2
    }

    /// <summary>
    /// Handles World Map multi-era selection via FF9's native DialogManager choice window
    /// (with legacy IMGUI fallback) and World Map dungeon proximity prompts via native EIcon
    /// overhead '!' bubbles paired with a non-blocking DialogManager location-name box.
    /// </summary>
    public static class APEraPromptUI
    {
        public static bool IsNativeEraDialogActive { get; private set; }
        private static Dialog _activeNativeEraDialog;
        private static bool _worldInputLockedByEraDialog;

        public static bool IsNativeWorldPromptActive { get; private set; }
        public static string ActiveWorldPromptName { get; private set; }
        private static Dialog _activeWorldPromptDialog;
        private static bool _ownedWorldPromptBubble;
        private const int WorldPromptWindowId = 8;
        private static bool _eiconMethodsResolved;
        private static MethodInfo _miEIconShowDialogBubble;
        private static MethodInfo _miEIconHideDialogBubble;
        private static readonly object[] FalseArg = new object[] { false };

        /// <summary>
        /// Builds an FF9 native [STRT=0,1] label phrase for a World Map dungeon location-name box.
        /// Returns null for null, empty, or whitespace-only names.
        /// </summary>
        public static string BuildNativeWorldPromptPhrase(string locationName)
        {
            if (string.IsNullOrEmpty(locationName))
                return null;

            string trimmed = locationName.Trim();
            if (trimmed.Length == 0)
                return null;

            return $"[STRT=0,1][IMME][CENT]{trimmed}[ENDN]";
        }

        /// <summary>
        /// Pure predicate determining whether the native World Map proximity prompt should be displayed.
        /// </summary>
        public static bool ShouldShowNativeWorldPrompt(
            byte systemMode,
            bool isEraPromptOpen,
            bool isPaused,
            bool isWorldHudActive,
            bool hasUserControl,
            string promptName)
        {
            return systemMode == 3
                && !isEraPromptOpen
                && !isPaused
                && isWorldHudActive
                && hasUserControl
                && !string.IsNullOrEmpty(promptName);
        }

        /// <summary>
        /// Pure state-transition decision for the native World Map proximity prompt.
        /// Ensures we only close when we own prompt state, never disturbing vanilla World Map bubbles.
        /// </summary>
        public static WorldPromptAction ResolveWorldPromptTransition(
            string currentShownName,
            bool isDialogAlive,
            bool isBubbleAlive,
            bool hasOwnedPromptState,
            string desiredName)
        {
            if (string.IsNullOrEmpty(desiredName))
                return hasOwnedPromptState ? WorldPromptAction.Close : WorldPromptAction.None;

            if (!string.Equals(currentShownName, desiredName, StringComparison.Ordinal)
                || !isDialogAlive
                || !isBubbleAlive)
            {
                return WorldPromptAction.OpenOrRefresh;
            }

            return WorldPromptAction.None;
        }

        /// <summary>
        /// Per-frame update for the World Map dungeon proximity '!' bubble and location-name box.
        /// </summary>
        public static void UpdateNativeWorldPrompt()
        {
            try
            {
                UpdateNativeWorldPromptInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEraPromptUI] UpdateNativeWorldPrompt note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateNativeWorldPromptInternal()
        {
            byte sysMode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
            bool isPaused = UIManager.Instance != null && UIManager.Instance.IsPause;
            bool isWorldHudActive = UIManager.Instance != null && UIManager.Instance.State == UIManager.UIState.WorldHUD;
            bool hasUserControl = PersistenSingleton<EventEngine>.Instance == null
                || PersistenSingleton<EventEngine>.Instance.GetUserControl();
            string rawPrompt = APEntranceManager.GetActiveWorldDungeonPromptName();

            string desiredName = ShouldShowNativeWorldPrompt(
                sysMode,
                APEntranceManager.IsEraPromptOpen,
                isPaused,
                isWorldHudActive,
                hasUserControl,
                rawPrompt)
                ? rawPrompt
                : null;

            bool isDialogAlive = IsWorldPromptDialogAliveInternal();
            bool isBubbleAlive = _ownedWorldPromptBubble
                && Singleton<BubbleUI>.Instance != null
                && Singleton<BubbleUI>.Instance.IsActive;
            bool hasOwnedPromptState = IsNativeWorldPromptActive
                || _ownedWorldPromptBubble
                || _activeWorldPromptDialog != null;

            WorldPromptAction action = ResolveWorldPromptTransition(
                ActiveWorldPromptName,
                isDialogAlive,
                isBubbleAlive,
                hasOwnedPromptState,
                desiredName);

            if (action == WorldPromptAction.Close)
            {
                CloseNativeWorldPromptInternal();
            }
            else if (action == WorldPromptAction.OpenOrRefresh)
            {
                ShowNativeWorldPromptInternal(desiredName);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsWorldPromptDialogAliveInternal()
        {
            if (_activeWorldPromptDialog == null || _activeWorldPromptDialog.gameObject == null)
                return false;

            if (!_activeWorldPromptDialog.gameObject.activeSelf)
                return false;

            Dialog.State state = _activeWorldPromptDialog.CurrentState;
            return state != Dialog.State.Idle
                && state != Dialog.State.StartHide
                && state != Dialog.State.CloseAnimation;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ShowNativeWorldPromptInternal(string locationName)
        {
            string phrase = BuildNativeWorldPromptPhrase(locationName);
            if (string.IsNullOrEmpty(phrase))
            {
                CloseNativeWorldPromptInternal();
                return;
            }

            if (_activeWorldPromptDialog != null
                && (!string.Equals(ActiveWorldPromptName, locationName, StringComparison.Ordinal)
                    || !IsWorldPromptDialogAliveInternal()))
            {
                _activeWorldPromptDialog.AfterDialogHidden = null;
                _activeWorldPromptDialog.ForceClose();
                _activeWorldPromptDialog = null;
            }

            if (_activeWorldPromptDialog == null)
            {
                DialogManager dm = Singleton<DialogManager>.Instance;
                if (dm != null)
                {
                    Dialog existing = dm.GetDialogByWindowID(WorldPromptWindowId);
                    if (existing != null && existing != _activeWorldPromptDialog)
                    {
                        existing.AfterDialogHidden = null;
                        existing.ForceClose();
                    }

                    Dialog dlg = dm.GetDialogFromPool();
                    if (dlg != null)
                    {
                        dlg.Reset();
                        dlg.IsETbDialog = true;
                        dlg.Id = WorldPromptWindowId;
                        dlg.Width = 0f;
                        dlg.WidthHint = 0f;
                        dlg.LineNumber = 0f;
                        dlg.Style = Dialog.WindowStyle.WindowStyleNoTail;
                        dlg.Tail = Dialog.TailPosition.UpperCenter;
                        dlg.Position = Vector2.zero;
                        dlg.Po = null;
                        dlg.Caption = string.Empty;
                        dlg.TypeEffect = false;
                        dlg.FlagButtonInh = true;
                        dlg.FlagResetChoice = false;
                        try
                        {
                            APDialogHook.SuppressRewrite = true;
                            dlg.Phrase = phrase;
                        }
                        finally
                        {
                            APDialogHook.SuppressRewrite = false;
                        }
                        dlg.Show();
                        _activeWorldPromptDialog = dlg;
                    }
                }
            }

            if (!_ownedWorldPromptBubble
                || Singleton<BubbleUI>.Instance == null
                || !Singleton<BubbleUI>.Instance.IsActive)
            {
                if (TryShowWorldDialogBubbleInternal())
                    _ownedWorldPromptBubble = true;
            }

            ActiveWorldPromptName = locationName;
            IsNativeWorldPromptActive = true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnsureEIconMethodsResolved()
        {
            if (_eiconMethodsResolved)
                return;

            _eiconMethodsResolved = true;
            Type eiconType = typeof(BubbleUI).Assembly.GetType("EIcon")
                ?? Type.GetType("EIcon, Assembly-CSharp");
            if (eiconType != null)
            {
                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                _miEIconShowDialogBubble = eiconType.GetMethod("ShowDialogBubble", flags, null, new[] { typeof(bool) }, null);
                _miEIconHideDialogBubble = eiconType.GetMethod("HideDialogBubble", flags, null, Type.EmptyTypes, null);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryShowWorldDialogBubbleInternal()
        {
            EnsureEIconMethodsResolved();
            if (_miEIconShowDialogBubble == null)
                return false;

            _miEIconShowDialogBubble.Invoke(null, FalseArg);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void HideWorldDialogBubbleInternal()
        {
            EnsureEIconMethodsResolved();
            _miEIconHideDialogBubble?.Invoke(null, null);
        }

        /// <summary>
        /// Closes any Archipelago-owned World Map proximity dialog and overhead '!' bubble.
        /// Safe to call in offline test environments when no native UI is active.
        /// </summary>
        public static void CloseNativeWorldPrompt()
        {
            if (!IsNativeWorldPromptActive && !_ownedWorldPromptBubble && _activeWorldPromptDialog == null)
                return;

            try
            {
                CloseNativeWorldPromptInternal();
            }
            catch (Exception ex)
            {
                IsNativeWorldPromptActive = false;
                ActiveWorldPromptName = null;
                _activeWorldPromptDialog = null;
                _ownedWorldPromptBubble = false;
                APBootstrap.Log($"[APEraPromptUI] CloseNativeWorldPrompt note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CloseNativeWorldPromptInternal()
        {
            if (_activeWorldPromptDialog != null)
            {
                _activeWorldPromptDialog.AfterDialogHidden = null;
                if (_activeWorldPromptDialog.DialogAnimate != null)
                    _activeWorldPromptDialog.DialogAnimate.ShowWithoutAnimation = true;
                if (_activeWorldPromptDialog.gameObject != null
                    && _activeWorldPromptDialog.gameObject.activeSelf
                    && _activeWorldPromptDialog.CurrentState != Dialog.State.Idle)
                {
                    _activeWorldPromptDialog.Hide();
                }
                else
                {
                    _activeWorldPromptDialog.ForceClose();
                }
                _activeWorldPromptDialog = null;
            }

            if (_ownedWorldPromptBubble)
            {
                _ownedWorldPromptBubble = false;
                HideWorldDialogBubbleInternal();
            }

            ActiveWorldPromptName = null;
            IsNativeWorldPromptActive = false;
        }

        /// <summary>
        /// Closes vanilla World Map warning dialogs (such as "Petrified. Cannot enter...")
        /// without closing the Archipelago World Map location-name box.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void CloseVanillaWorldBlockDialogs()
        {
            try
            {
                DialogManager dm = UIManager.Instance != null ? UIManager.Instance.Dialogs : null;
                if (dm == null || dm.ActiveDialogList == null)
                    return;

                var snapshot = new List<Dialog>(dm.ActiveDialogList);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    Dialog d = snapshot[i];
                    if (d != null && d != _activeWorldPromptDialog && d.Id != APNotificationOverlay.NotificationWindowId)
                    {
                        d.ForceClose();
                    }
                }
            }
            catch
            {
            }
        }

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
            CloseNativeWorldPromptInternal();
            APReceiver.Instance?.DismissNativeNotificationImmediately();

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
            try
            {
                APDialogHook.SuppressRewrite = true;
                dlg.Phrase = phrase;
            }
            finally
            {
                APDialogHook.SuppressRewrite = false;
            }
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
            }
            catch
            {
            }
        }
    }
}
