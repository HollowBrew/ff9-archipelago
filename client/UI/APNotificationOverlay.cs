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

        private sealed class NotificationBanner
        {
            public string Text { get; set; }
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

        /// <summary>
        /// Maps a Unity notification color to a readable FF9 [RRGGBB] dialog hex color code.
        /// </summary>
        public static string MapColorToFF9Hex(Color color)
        {
            if (color.r >= 0.85f && color.g >= 0.85f && color.b >= 0.85f)
                return "383838";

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
                validLines.Add($"[CENT][{hex}]{clean}[383838]");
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

        public void Update()
        {
            float dt = GetDeltaTime();
            List<string> snapshotTexts = null;
            List<Color> snapshotColors = null;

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
                    snapshotTexts = new List<string>(count);
                    snapshotColors = new List<Color>(count);
                    for (int i = startIdx; i < _activeBanners.Count; i++)
                    {
                        snapshotTexts.Add(_activeBanners[i].Text);
                        snapshotColors.Add(_activeBanners[i].TextColor);
                    }
                }
            }

            SyncNativeDialog(snapshotTexts, snapshotColors);
        }

        private void SyncNativeDialog(List<string> texts, List<Color> colors)
        {
            try
            {
                SyncNativeDialogInternal(texts, colors);
            }
            catch
            {
                _isUsingNativeDialog = false;
                _activeNativeDialog = null;
                _lastRenderedPhrase = null;
                _lastRenderedTail = -99;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SyncNativeDialogInternal(List<string> texts, List<Color> colors)
        {
            UIManager ui = UIManager.Instance;
            DialogManager dm = Singleton<DialogManager>.Instance;
            bool canUseNative = ui != null
                && dm != null
                && ui.State != UIManager.UIState.Title
                && ui.State != UIManager.UIState.Initial
                && ui.State != UIManager.UIState.Ending;

            if (!canUseNative)
            {
                CloseNativeDialogInternal();
                _isUsingNativeDialog = false;
                return;
            }

            string phrase = BuildNativeNotificationPhrase(texts, colors);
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
                existing.AfterDialogHidden = null;
                existing.ForceClose();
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
                _activeNativeDialog.AfterDialogHidden = null;
                _activeNativeDialog.ForceClose();
                _activeNativeDialog = null;
            }
            _lastRenderedPhrase = null;
            _lastRenderedTail = -99;
        }

        public void DrawGUI()
        {
            if (_isUsingNativeDialog)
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
