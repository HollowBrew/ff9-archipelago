using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Color = UnityEngine.Color;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Immediate-GUI overlay rendering timed Archipelago item/status notification banners.
    /// </summary>
    internal sealed class APNotificationOverlay
    {
        private sealed class NotificationBanner
        {
            public string Text { get; set; }
            public Color TextColor { get; set; }
            public float TimeRemaining { get; set; }
        }

        private readonly List<NotificationBanner> _activeBanners = new List<NotificationBanner>();
        private readonly object _bannerLock = new object();

        public void AddNotification(string text, Color color)
        {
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

            lock (_bannerLock)
            {
                for (int i = _activeBanners.Count - 1; i >= 0; i--)
                {
                    _activeBanners[i].TimeRemaining -= dt;
                    if (_activeBanners[i].TimeRemaining <= 0)
                        _activeBanners.RemoveAt(i);
                }
            }
        }

        public void DrawGUI()
        {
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
