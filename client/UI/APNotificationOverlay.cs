using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Renders timed Archipelago item/status notification banners using FF9's native
    /// non-blocking DialogManager window, with automatic IMGUI fallback when DialogManager
    /// is unavailable (e.g. Title screen).
    /// </summary>
    public sealed class APNotificationOverlay
    {
        public const int NotificationWindowId = -10;
        public const int MaxVisibleBanners = 5;
        public const string DefaultDialogHex = "C8C8C8";
        public const string ProgressionDialogHex = "C8B040";
        public const string UsefulDialogHex = "68C0D8";
        public const string TrapDialogHex = "E06868";

        private sealed class NotificationBanner
        {
            public string Text { get; set; }
            public string NativeLine { get; set; }
            public Color TextColor { get; set; }
            public float TimeRemaining { get; set; }
        }

        private readonly List<NotificationBanner> _activeBanners = new List<NotificationBanner>();
        private readonly object _bannerLock = new object();

        private Dialog _activeNativeDialog;
        private string _lastRenderedPhrase;
        private int _lastRenderedTail = -99;
        private bool _isUsingNativeDialog;

        /// <summary>
        /// Sanitizes a notification message so item or player names cannot inject FF9 dialog tags or line breaks.
        /// </summary>
        public static string SanitizeNotificationText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text
                .Replace("[", "(")
                .Replace("]", ")")
                .Replace("\r", string.Empty)
                .Replace("\n", " ")
                .Trim();
        }

        private static string SanitizeInlineSegment(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text
                .Replace("[", "(")
                .Replace("]", ")")
                .Replace("\r", string.Empty)
                .Replace("\n", " ");
        }

        /// <summary>
        /// Maps Archipelago item flags (1=Progression, 2=Useful, 4=Trap, 0=Filler) to FF9 dialog hex codes
        /// matching the Item Shop and native pickup dialogs.
        /// </summary>
        public static string GetItemClassificationHex(int itemFlags)
        {
            if ((itemFlags & 1) != 0)
                return ProgressionDialogHex;
            if ((itemFlags & 2) != 0)
                return UsefulDialogHex;
            if ((itemFlags & 4) != 0)
                return TrapDialogHex;
            return DefaultDialogHex;
        }

        /// <summary>
        /// Maps Archipelago item flags (1=Progression, 2=Useful, 4=Trap, 0=Filler) to Unity colors
        /// matching the Item Shop tier palette.
        /// </summary>
        public static Color GetItemClassificationColor(int itemFlags)
        {
            if ((itemFlags & 1) != 0)
                return new Color(1.0f, 0.88f, 0.42f, 1.0f);
            if ((itemFlags & 2) != 0)
                return new Color(0.72f, 0.92f, 1.0f, 1.0f);
            if ((itemFlags & 4) != 0)
                return new Color(1.0f, 0.45f, 0.45f, 1.0f);
            return Color.white;
        }

        /// <summary>
        /// Formats a single centered FF9 native notification line where only the item label is tinted
        /// by Archipelago classification (Gold=Progression, Cyan=Useful, Red=Trap, White=Filler).
        /// </summary>
        public static string FormatStyledItemNotificationLine(string prefix, string highlightedItem, string suffix, int itemFlags)
        {
            string cleanPrefix = SanitizeInlineSegment(prefix).TrimStart();
            string cleanItem = SanitizeNotificationText(highlightedItem);
            string cleanSuffix = SanitizeInlineSegment(suffix).TrimEnd();

            if (cleanItem.Length == 0)
            {
                string combined = SanitizeNotificationText($"{cleanPrefix}{cleanSuffix}");
                return combined.Length == 0 ? string.Empty : $"[CENT][{DefaultDialogHex}]{combined}";
            }

            string hex = GetItemClassificationHex(itemFlags);
            if (string.Equals(hex, DefaultDialogHex, StringComparison.Ordinal))
            {
                return $"[CENT][{DefaultDialogHex}]{cleanPrefix}{cleanItem}{cleanSuffix}";
            }

            return $"[CENT][{DefaultDialogHex}]{cleanPrefix}[{hex}]{cleanItem}[{DefaultDialogHex}]{cleanSuffix}";
        }

        /// <summary>
        /// Maps a Unity notification color to a readable FF9 [RRGGBB] dialog hex color code.
        /// </summary>
        public static string MapColorToFF9Hex(Color color)
        {
            if (color.r >= 0.85f && color.g >= 0.85f && color.b >= 0.85f)
                return DefaultDialogHex;

            if (color.g >= 0.70f && color.r < 0.50f && color.b < 0.50f)
                return "68D878";

            if (color.g >= 0.70f && color.b >= 0.70f && color.r < 0.50f)
                return "68C0D8";

            if (color.r >= 0.70f && color.g >= 0.70f && color.b < 0.50f)
                return "C8B040";

            if (color.r >= 0.70f && color.g < 0.60f && color.b < 0.60f)
                return "E06868";

            return $"{ToColorByte(color.r):X2}{ToColorByte(color.g):X2}{ToColorByte(color.b):X2}";
        }

        private static byte ToColorByte(float component)
        {
            if (component <= 0f) return 0;
            if (component >= 1f) return 255;
            return (byte)Math.Round(component * 255f);
        }

        /// <summary>
        /// Builds a multi-line FF9 [STRT=0,N][IMME] phrase from up to <see cref="MaxVisibleBanners"/>
        /// recent non-empty notifications. Returns null when there are no visible lines.
        /// </summary>
        public static string BuildNativeNotificationPhrase(IList<string> texts, IList<Color> colors)
        {
            if (texts == null || texts.Count == 0)
                return null;

            var validLines = new List<string>();
            for (int i = 0; i < texts.Count; i++)
            {
                string clean = SanitizeNotificationText(texts[i]);
                if (clean.Length == 0)
                    continue;

                Color color = (colors != null && i < colors.Count) ? colors[i] : Color.white;
                string hex = MapColorToFF9Hex(color);
                validLines.Add($"[CENT][{hex}]{clean}[{DefaultDialogHex}]");
            }

            if (validLines.Count == 0)
                return null;

            return BuildNativeNotificationPhraseFromLines(validLines);
        }

        /// <summary>
        /// Builds a multi-line FF9 [STRT=0,N][IMME] phrase from up to <see cref="MaxVisibleBanners"/>
        /// pre-formatted native dialog lines. Returns null when there are no visible lines.
        /// </summary>
        public static string BuildNativeNotificationPhraseFromLines(IList<string> nativeLines)
        {
            if (nativeLines == null || nativeLines.Count == 0)
                return null;

            var validLines = new List<string>();
            for (int i = 0; i < nativeLines.Count; i++)
            {
                string line = nativeLines[i];
                if (!string.IsNullOrEmpty(line))
                    validLines.Add(line);
            }

            if (validLines.Count == 0)
                return null;

            int startIdx = validLines.Count > MaxVisibleBanners
                ? validLines.Count - MaxVisibleBanners
                : 0;
            int count = validLines.Count - startIdx;

            var sb = new StringBuilder();
            sb.Append("[STRT=0,").Append(count).Append("][IMME]");
            for (int i = startIdx; i < validLines.Count; i++)
            {
                if (i > startIdx)
                    sb.Append('\n');
                sb.Append(validLines[i]);
            }
            sb.Append("[ENDN]");
            return sb.ToString();
        }

        public void AddNotification(string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
                return;

            lock (_bannerLock)
            {
                _activeBanners.Add(new NotificationBanner
                {
                    Text = text,
                    TextColor = color,
                    TimeRemaining = 4.0f
                });
            }
        }

        public void AddStyledNotification(string plainText, string nativeLine, Color fallbackColor)
        {
            if (string.IsNullOrEmpty(plainText) && string.IsNullOrEmpty(nativeLine))
                return;

            lock (_bannerLock)
            {
                _activeBanners.Add(new NotificationBanner
                {
                    Text = plainText ?? string.Empty,
                    NativeLine = nativeLine,
                    TextColor = fallbackColor,
                    TimeRemaining = 4.0f
                });
            }
        }

        public void Update()
        {
            float dt = GetDeltaTime();
            List<string> snapshotLines = null;

            lock (_bannerLock)
            {
                for (int i = _activeBanners.Count - 1; i >= 0; i--)
                {
                    _activeBanners[i].TimeRemaining -= dt;
                    if (_activeBanners[i].TimeRemaining <= 0)
                        _activeBanners.RemoveAt(i);
                }

                if (_activeBanners.Count > 0)
                {
                    int startIdx = _activeBanners.Count > MaxVisibleBanners
                        ? _activeBanners.Count - MaxVisibleBanners
                        : 0;
                    int count = _activeBanners.Count - startIdx;
                    snapshotLines = new List<string>(count);
                    for (int i = startIdx; i < _activeBanners.Count; i++)
                    {
                        NotificationBanner b = _activeBanners[i];
                        if (!string.IsNullOrEmpty(b.NativeLine))
                        {
                            snapshotLines.Add(b.NativeLine);
                        }
                        else
                        {
                            string clean = SanitizeNotificationText(b.Text);
                            if (clean.Length > 0)
                            {
                                string hex = MapColorToFF9Hex(b.TextColor);
                                snapshotLines.Add($"[CENT][{hex}]{clean}[{DefaultDialogHex}]");
                            }
                        }
                    }
                }
            }

            SyncNativeDialog(snapshotLines);
        }

        private void SyncNativeDialog(List<string> nativeLines)
        {
            try
            {
                SyncNativeDialogInternal(nativeLines);
            }
            catch
            {
                _isUsingNativeDialog = false;
                _activeNativeDialog = null;
                _lastRenderedPhrase = null;
                _lastRenderedTail = -99;
            }
        }

        public static bool ShouldUseNativeNotificationDialog(
            bool hasUIAndDialogManager,
            bool isBlockedUIState,
            bool isEraPromptOpen,
            bool isNativeEraDialogActive)
        {
            return hasUIAndDialogManager
                && !isBlockedUIState
                && !isEraPromptOpen
                && !isNativeEraDialogActive;
        }

        /// <summary>
        /// Immediately closes any active native notification dialog (including one mid-CloseAnimation)
        /// without animation so DialogManager pooling settles synchronously. Safe outside Unity.
        /// </summary>
        public void DismissNativeDialogImmediately()
        {
            try
            {
                DismissNativeDialogImmediatelyInternal();
            }
            catch
            {
                _activeNativeDialog = null;
                _lastRenderedPhrase = null;
                _lastRenderedTail = -99;
                _isUsingNativeDialog = false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DismissNativeDialogImmediatelyInternal()
        {
            CloseNativeDialogInternal();
            DialogManager dm = Singleton<DialogManager>.Instance;
            Dialog existing = dm != null ? dm.GetDialogByWindowID(NotificationWindowId) : null;
            if (existing != null)
            {
                CloseDialogImmediately(existing);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CloseDialogImmediately(Dialog dlg)
        {
            if (dlg == null)
                return;

            dlg.AfterDialogHidden = null;
            if (dlg.DialogAnimate != null)
                dlg.DialogAnimate.ShowWithoutAnimation = true;

            if (dlg.gameObject != null && dlg.gameObject.activeSelf && dlg.CurrentState != Dialog.State.Idle)
                dlg.Hide();
            else
                dlg.ForceClose();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SyncNativeDialogInternal(List<string> nativeLines)
        {
            UIManager ui = UIManager.Instance;
            DialogManager dm = Singleton<DialogManager>.Instance;
            bool isBlockedState = ui != null
                && (ui.State == UIManager.UIState.Title
                    || ui.State == UIManager.UIState.Initial
                    || ui.State == UIManager.UIState.Ending);
            bool eraPromptActive = APEntranceManager.IsEraPromptOpen || APEraPromptUI.IsNativeEraDialogActive;
            bool canUseNative = ShouldUseNativeNotificationDialog(
                ui != null && dm != null,
                isBlockedState,
                APEntranceManager.IsEraPromptOpen,
                APEraPromptUI.IsNativeEraDialogActive);

            if (!canUseNative)
            {
                CloseNativeDialogInternal();
                _isUsingNativeDialog = eraPromptActive && ui != null && dm != null && !isBlockedState;
                return;
            }

            string phrase = BuildNativeNotificationPhraseFromLines(nativeLines);
            if (string.IsNullOrEmpty(phrase))
            {
                CloseNativeDialogInternal();
                _isUsingNativeDialog = true;
                return;
            }

            Dialog.TailPosition desiredTail = APEraPromptUI.IsNativeWorldPromptActive
                ? Dialog.TailPosition.LowerCenter
                : Dialog.TailPosition.UpperCenter;
            int desiredTailInt = (int)desiredTail;

            bool alive = IsNativeDialogAliveInternal();
            if (alive && string.Equals(_lastRenderedPhrase, phrase, StringComparison.Ordinal) && _lastRenderedTail == desiredTailInt)
            {
                _isUsingNativeDialog = true;
                return;
            }

            if (alive && _lastRenderedTail == desiredTailInt)
            {
                try
                {
                    APDialogHook.SuppressRewrite = true;
                    _activeNativeDialog.ChangePhraseSoft(phrase);
                }
                finally
                {
                    APDialogHook.SuppressRewrite = false;
                }
                _lastRenderedPhrase = phrase;
                _isUsingNativeDialog = true;
                return;
            }

            CloseNativeDialogInternal();

            Dialog existing = dm.GetDialogByWindowID(NotificationWindowId);
            if (existing != null)
            {
                CloseDialogImmediately(existing);
            }

            Dialog dlg = dm.GetDialogFromPool();
            if (dlg == null)
            {
                _isUsingNativeDialog = false;
                return;
            }

            dlg.Reset();
            dlg.IsETbDialog = true;
            dlg.Id = NotificationWindowId;
            dlg.Width = 0f;
            dlg.WidthHint = 0f;
            dlg.LineNumber = 0f;
            dlg.Style = Dialog.WindowStyle.WindowStyleNoTail;
            dlg.Tail = desiredTail;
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

            _activeNativeDialog = dlg;
            _lastRenderedPhrase = phrase;
            _lastRenderedTail = desiredTailInt;
            _isUsingNativeDialog = true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool IsNativeDialogAliveInternal()
        {
            if (_activeNativeDialog == null || _activeNativeDialog.gameObject == null)
                return false;

            if (!_activeNativeDialog.gameObject.activeSelf)
                return false;

            Dialog.State state = _activeNativeDialog.CurrentState;
            return state != Dialog.State.Idle
                && state != Dialog.State.StartHide
                && state != Dialog.State.CloseAnimation;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CloseNativeDialogInternal()
        {
            if (_activeNativeDialog != null)
            {
                CloseDialogImmediately(_activeNativeDialog);
                _activeNativeDialog = null;
            }
            _lastRenderedPhrase = null;
            _lastRenderedTail = -99;
        }

        public void DrawGUI()
        {
            if (_isUsingNativeDialog || APEntranceManager.IsEraPromptOpen || APEraPromptUI.IsNativeEraDialogActive)
                return;

            lock (_bannerLock)
            {
                if (_activeBanners.Count == 0) return;

                int yOffset = 20;
                foreach (var banner in _activeBanners)
                {
                    float alpha = Mathf.Clamp01(banner.TimeRemaining);
                    var style = new GUIStyle(GUI.skin.box)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 18,
                        fontStyle = FontStyle.Bold
                    };

                    Color bg = Color.black;
                    bg.a = alpha * 0.75f;
                    Color fg = banner.TextColor;
                    fg.a = alpha;

                    var oldBg = GUI.backgroundColor;
                    var oldColor = GUI.color;

                    GUI.backgroundColor = bg;
                    GUI.color = fg;

                    GUI.Box(new Rect(Screen.width / 2f - 250, yOffset, 500, 36), banner.Text, style);

                    GUI.backgroundColor = oldBg;
                    GUI.color = oldColor;

                    yOffset += 42;
                }
            }
        }

        private static float GetDeltaTime()
        {
            try
            {
                return GetUnityDeltaTime();
            }
            catch
            {
                return 0.016f;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float GetUnityDeltaTime()
        {
            return Time.unscaledDeltaTime;
        }
    }
}
