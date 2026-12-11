using System;
using System.Text.RegularExpressions;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Replaces FF9's native pickup dialog text with Archipelago scouted item messages
    /// when a mapped location check is intercepted, and suppresses harmless engine debug popups.
    /// </summary>
    public static class APDialogHook
    {
        private static readonly object _lock = new object();
        private static string _pendingMessage;
        private static DateTime _pendingTimestamp;
        private static string _lastOriginalPhrase;

        // Test clock hook used by tests/Program.cs
        public static Func<DateTime> UtcNow = () => DateTime.UtcNow;

        /// <summary>
        /// Temporarily suppresses dialog phrase rewriting while internal AP UI dialogs
        /// (such as the World Map location-name box or Era Selector) assign <c>Dialog.Phrase</c>.
        /// </summary>
        public static bool SuppressRewrite { get; set; }

        /// <summary>
        /// Returns true if a queued AP pickup message is still within its 2-second TTL window.
        /// </summary>
        public static bool HasPending
        {
            get
            {
                lock (_lock)
                {
                    if (string.IsNullOrEmpty(_pendingMessage))
                        return false;
                    // Expire stale messages so unrelated later NPC dialogs aren't overwritten
                    if ((UtcNow() - _pendingTimestamp).TotalSeconds > 2.0)
                    {
                        _pendingMessage = null;
                        return false;
                    }
                    return true;
                }
            }
        }

        /// <summary>
        /// Queues an Archipelago pickup message to overwrite the next eligible field dialog.
        /// </summary>
        public static void SetPendingItemDialog(string message)
        {
            lock (_lock)
            {
                _pendingMessage = SanitizeTags(message);
                _pendingTimestamp = UtcNow();
            }
        }

        /// <summary>
        /// Clears any pending dialog replacement (called on save load / scene reset).
        /// </summary>
        public static void Clear()
        {
            lock (_lock)
            {
                _pendingMessage = null;
                _lastOriginalPhrase = null;
            }
            SuppressRewrite = false;
            APMoogleWarpManager.Clear();
        }

        /// <summary>
        /// Strips any stray literal [H] tags that lack a preceding color tag
        /// and wraps the message cleanly for FF9's Dialog window.
        /// </summary>
        private static string SanitizeTags(string msg)
        {
            if (string.IsNullOrEmpty(msg))
                return msg;

            // Remove bare [H] if not preceded by [C8B040] or [YADD]
            msg = msg.Replace("Checked: [H]", "Checked: ");
            return msg;
        }

        /// <summary>
        /// Returns true when <paramref name="phrase"/> is a harmless vanilla engine ambient/env debug popup
        /// (e.g. "Error [C8B040][HSHD]Env Play()\n[68C0D8][HSHD]Slot=1" or plain "Error Env Play() Slot=0").
        /// </summary>
        public static bool IsEngineDebugPopup(string phrase)
        {
            if (string.IsNullOrEmpty(phrase))
                return false;

            return phrase.IndexOf("Env Play()", StringComparison.OrdinalIgnoreCase) >= 0
                || phrase.IndexOf("Error Env", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Cecil hook target for DialogManager/Dialog phrase creation.
        /// Suppresses "Error Env Play" debug popups and substitutes any pending AP pickup message.
        /// </summary>
        public static string RewriteDialogPhraseIfPending(string originalPhrase)
        {
            // 1. Suppress vanilla FF9 "Error Env Play()" debug popups (Slot=0, Slot=1, etc.) when party slots are empty
            if (IsEngineDebugPopup(originalPhrase))
            {
                APBootstrap.Log($"[APDialogHook] Suppressed engine debug popup: '{originalPhrase}'");
                return "[TIME=1][ENDN]";
            }

            if (SuppressRewrite)
                return originalPhrase;

            lock (_lock)
            {
                if (string.IsNullOrEmpty(_pendingMessage) ||
                    (UtcNow() - _pendingTimestamp).TotalSeconds > 2.0 ||
                    APEngineTracer.IsBattleAuditRunning)
                {
                    _pendingMessage = null;
                    return originalPhrase;
                }

                // Ignore overhead icon bubbles (like '!' or '?'), choice menus, or empty strings
                if (string.IsNullOrEmpty(originalPhrase)
                    || originalPhrase.Contains("[ICON=")
                    || originalPhrase.Contains("[CHOO]")
                    || originalPhrase.Contains("{Choice}"))
                    return originalPhrase;

                _lastOriginalPhrase = originalPhrase;
                string finalPhrase = BuildWrappedPhrase(originalPhrase, _pendingMessage);
                APBootstrap.Log($"[APDialogHook] Replaced vanilla dialog '{originalPhrase}' -> '{finalPhrase}'");

                _pendingMessage = null;
                return finalPhrase;
            }
        }

        private static string BuildWrappedPhrase(string originalPhrase, string replacement)
        {
            string suffix = "";
            int timeIdx = originalPhrase != null ? originalPhrase.IndexOf("[TIME=") : -1;
            if (timeIdx >= 0)
            {
                suffix = originalPhrase.Substring(timeIdx);
            }

            // Force [STRT=0,1] so the text box shrinks/expands to perfectly fit your AP message
            string prefix = "[STRT=0,1]";
            if (!string.IsNullOrEmpty(originalPhrase) && originalPhrase.Contains("[CENT]"))
            {
                prefix += "[CENT]";
            }

            return prefix + replacement + suffix;
        }
    }
}