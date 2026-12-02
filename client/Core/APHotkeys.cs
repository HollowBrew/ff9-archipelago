using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Polls convenience hotkeys (F5 connect/sync, F11 party menu) and opens the Party Setting screen.
    /// </summary>
    internal static class APHotkeys
    {
        private static readonly Dictionary<KeyCode, int> _lastHotkeyFrame = new Dictionary<KeyCode, int>();

        private static bool ConsumeKeyDown(KeyCode key)
        {
            if (!Input.GetKeyDown(key))
                return false;

            int currentFrame = Time.frameCount;
            if (_lastHotkeyFrame.TryGetValue(key, out int lastFrame) && lastFrame == currentFrame)
                return false;

            _lastHotkeyFrame[key] = currentFrame;
            return true;
        }

        public static void CheckDebugHotkey()
        {
            try
            {
                if (ConsumeKeyDown(KeyCode.F5))
                {
                    if (APBridgeClient.Instance.IsConnected)
                    {
                        APBootstrap.Log("[Hotkey] F5 pressed: Bridge connected to Launcher Client. Flushing checks...");
                        APReceiver.Instance?.AddNotification("Launcher Client Active: Synced!", Color.green);
                        APLocationInterceptor.FlushCheckedLocations();
                    }
                    else
                    {
                        APBootstrap.LoadConfiguration();
                        APBootstrap.Log($"[Hotkey] F5 pressed: Connecting to Archipelago server {APBootstrap.ServerHost}:{APBootstrap.ServerPort} as '{APBootstrap.SlotName}'...");
                        APReceiver.Instance?.AddNotification($"Connecting to AP {APBootstrap.ServerHost}:{APBootstrap.ServerPort} as '{APBootstrap.SlotName}'...", Color.cyan);
                        APClientManager.Instance.ConnectAsync(APBootstrap.ServerHost, APBootstrap.ServerPort, APBootstrap.SlotName, APBootstrap.Password);
                    }
                }

                if (ConsumeKeyDown(KeyCode.F11))
                {
                    APBootstrap.Log("[Hotkey] F11 pressed: Opening Party Setting Menu...");
                    OpenPartyMenu();
                }
            }
            catch
            {
            }
        }

        public static void OpenPartyMenu()
        {
            try
            {
                OpenPartyMenuInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[PartyMenu] OpenPartyMenu note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OpenPartyMenuInternal()
        {
            UIManager ui = PersistenSingleton<UIManager>.Instance;
            if (ui != null && ui.PartySettingScene != null)
            {
                if (ui.State != UIManager.UIState.FieldHUD && ui.State != UIManager.UIState.WorldHUD)
                {
                    APBootstrap.Log($"[PartyMenu] Cannot open PartySettingUI from UI state {ui.State}.");
                    return;
                }

                FF9PARTY_INFO info = Memoria.UISceneHelper.GetCurrentPartyForMenu();
                APPartyManager.SanitizePartySettingInfo(info);
                EventService.OpenPartyMenu(info);
                APBootstrap.Log("[PartyMenu] Opened PartySettingUI cleanly via EventService.OpenPartyMenu.");
            }
            else
            {
                APBootstrap.Log("[PartyMenu] UIManager or PartySettingScene not available.");
            }
        }
    }
}
