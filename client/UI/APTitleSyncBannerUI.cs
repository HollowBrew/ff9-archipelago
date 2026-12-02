using System;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Renders a centered Title Screen banner whenever New Game / Continue / Load are locked awaiting AP sync.
    /// </summary>
    internal static class APTitleSyncBannerUI
    {
        public static void Draw()
        {
            try
            {
                if (!APSaveManager.IsTitleMenuVisible)
                    return;

                byte mode = FF9StateSystem.Instance != null ? FF9StateSystem.Instance.mode : (byte)0;
                if (mode == 1 || mode == 3)
                    return;

                if (APSaveManager.IsTitleLoadAllowed())
                    return;

                bool recentClick = (DateTime.UtcNow - APSaveManager.LastTitleBlockedNoticeUtc).TotalSeconds < 2.5;
                string message = APClientManager.Instance != null && APClientManager.Instance.IsConnected
                    ? "Archipelago: Syncing items... (New Game / Continue / Load disabled)"
                    : "Archipelago: Waiting for connection & sync (New Game / Continue / Load disabled)";

                var style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                    fontStyle = FontStyle.Bold
                };

                Color oldBg = GUI.backgroundColor;
                Color oldColor = GUI.color;
                GUI.backgroundColor = new Color(0f, 0f, 0f, 0.8f);
                GUI.color = recentClick ? new Color(1f, 0.45f, 0.35f, 1f) : new Color(1f, 0.85f, 0.35f, 1f);

                float width = 620f;
                GUI.Box(new Rect(Screen.width / 2f - width / 2f, 24f, width, 38f), message, style);

                GUI.backgroundColor = oldBg;
                GUI.color = oldColor;
            }
            catch
            {
            }
        }
    }
}
