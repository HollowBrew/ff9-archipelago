using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Memoria.Data;

namespace Memoria.Archipelago
{
    public static partial class APEnemyScalingManager
    {
        private static readonly FieldInfo _battleHudTargetPanelField =
            typeof(BattleHUD).GetField("_targetPanel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo _battleHudTargetCursorField =
            typeof(BattleHUD).GetField("_targetCursor", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo _battleHudIsAllTargetField =
            typeof(BattleHUD).GetField("_isAllTarget", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo _battleHudGetEnemyDisplayNameMethod =
            typeof(BattleHUD).GetMethod("GetEnemyDisplayName", BindingFlags.Instance | BindingFlags.NonPublic);

        private static FieldInfo _panelTargetEnemiesField = null;
        private static FieldInfo _goArrayEntriesField = null;
        private static FieldInfo _navButtonGroupField = null;

        /// <summary>
        /// Formats a compact 3-line battle HELP tooltip for an enemy target containing Name, Level, HP, and MP.
        /// Automatically strips the internal +10,000 HP death-threshold script buffer when applicable.
        /// </summary>
        public static string FormatEnemyHelpText(
            string enemyName,
            byte level,
            uint currentHp,
            uint maxHp,
            uint currentMp,
            uint maxMp,
            int battleId = 0,
            uint enemyFlags = 0,
            bool? has10kBufferOverride = null)
        {
            string name = (string.IsNullOrEmpty(enemyName) || enemyName.Trim().Length == 0)
                ? "Enemy"
                : enemyName.Trim();

            bool bufferActive = has10kBufferOverride ?? IsTenThousandHpBufferActiveForCurrentParty(battleId);
            bool has10kBuffer = bufferActive && maxHp > 10000u && (IsTenThousandHpBufferBattle(battleId) || (enemyFlags & 4u) != 0);
            uint displayMaxHp = has10kBuffer ? maxHp - 10000u : maxHp;
            uint displayCurHp = has10kBuffer ? (currentHp > 10000u ? currentHp - 10000u : 0u) : currentHp;

            return $"{name}  Lv.{level}\nHP: {displayCurHp} / {displayMaxHp}\nMP: {currentMp} / {maxMp}";
        }

        /// <summary>
        /// Postfix hook for <c>BattleHUD.SetTargetHelp()</c>. Replaces single-target enemy help text
        /// with live enemy Name, Level, HP, and MP.
        /// </summary>
        public static void OnAfterSetTargetHelp(BattleHUD hud)
        {
            try
            {
                UpdateEnemyTargetHelpInternal(hud, onlyIfChanged: false);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEnemyScalingManager] OnAfterSetTargetHelp note: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix hook for <c>BattleHUD.UpdateTargetStates()</c>. Refreshes the open battle HELP box
        /// when a targeted enemy's HP, MP, or level changes while targeting is active.
        /// </summary>
        public static void OnAfterUpdateTargetStates(BattleHUD hud)
        {
            if (!ButtonGroupState.HelpEnabled || !string.Equals(ButtonGroupState.ActiveGroup, "Battle.Target", StringComparison.Ordinal))
                return;

            try
            {
                UpdateEnemyTargetHelpInternal(hud, onlyIfChanged: true);
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APEnemyScalingManager] OnAfterUpdateTargetStates note: {ex.Message}");
            }
        }

        private static FieldInfo FindFieldInHierarchy(Type type, string fieldName)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field;
                type = type.BaseType;
            }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateEnemyTargetHelpInternal(BattleHUD hud, bool onlyIfChanged)
        {
            if (hud == null || FF9StateSystem.Battle?.FF9Battle == null)
                return;

            if (_battleHudTargetPanelField == null || _battleHudTargetCursorField == null || _battleHudIsAllTargetField == null)
                return;

            object targetPanel = _battleHudTargetPanelField.GetValue(hud);
            if (targetPanel == null)
                return;

            bool isAllTarget = (bool)_battleHudIsAllTargetField.GetValue(hud);
            int targetCursorInt = Convert.ToInt32(_battleHudTargetCursorField.GetValue(hud));
            bool isSingleTarget = !isAllTarget && (targetCursorInt <= 5 || targetCursorInt == 13);
            if (!isSingleTarget)
            {
                _lastEnemyHelpSignature = null;
                return;
            }

            if (_panelTargetEnemiesField == null)
                _panelTargetEnemiesField = FindFieldInHierarchy(targetPanel.GetType(), "Enemies");
            object enemiesObj = _panelTargetEnemiesField?.GetValue(targetPanel);
            if (enemiesObj == null)
                return;

            if (_goArrayEntriesField == null)
                _goArrayEntriesField = FindFieldInHierarchy(enemiesObj.GetType(), "Entries");
            Array entries = _goArrayEntriesField?.GetValue(enemiesObj) as Array;
            if (entries == null || entries.Length == 0)
                return;

            int battleId = FF9StateSystem.Battle != null
                ? FF9StateSystem.Battle.battleMapIndex
                : (FF9StateSystem.Common?.FF9?.btlMapNo ?? 0);

            var pendingUpdates = new List<KeyValuePair<int, string>>(entries.Length);
            var sigBuilder = new StringBuilder();
            sigBuilder.Append(battleId).Append('|');

            int enemyIdx = 0;
            foreach (Memoria.BattleUnit unit in FF9StateSystem.Battle.FF9Battle.EnumerateBattleUnits())
            {
                if (unit == null || unit.Id == 0 || !unit.IsTargetable || unit.IsPlayer)
                    continue;
                if (enemyIdx >= entries.Length)
                    break;

                string displayName = null;
                if (_battleHudGetEnemyDisplayNameMethod != null)
                    displayName = _battleHudGetEnemyDisplayNameMethod.Invoke(hud, new object[] { unit }) as string;
                if (string.IsNullOrEmpty(displayName))
                    displayName = unit.Name;

                uint enemyFlags = (unit.Enemy?.Data?.info != null) ? (uint)unit.Enemy.Data.info.flags : 0u;
                string helpText = FormatEnemyHelpText(
                    displayName,
                    unit.Level,
                    unit.CurrentHp,
                    unit.MaximumHp,
                    unit.CurrentMp,
                    unit.MaximumMp,
                    battleId,
                    enemyFlags);

                sigBuilder.Append(enemyIdx).Append(':')
                    .Append(unit.Id).Append(':')
                    .Append(displayName).Append(':')
                    .Append(unit.Level).Append(':')
                    .Append(unit.CurrentHp).Append('/')
                    .Append(unit.MaximumHp).Append(':')
                    .Append(unit.CurrentMp).Append('/')
                    .Append(unit.MaximumMp).Append(':')
                    .Append(enemyFlags).Append(';');

                pendingUpdates.Add(new KeyValuePair<int, string>(enemyIdx, helpText));
                enemyIdx++;
            }

            string signature = sigBuilder.ToString();
            if (onlyIfChanged && string.Equals(signature, _lastEnemyHelpSignature, StringComparison.Ordinal))
                return;

            _lastEnemyHelpSignature = signature;

            for (int i = 0; i < pendingUpdates.Count; i++)
            {
                KeyValuePair<int, string> entry = pendingUpdates[i];
                object btnObj = entries.GetValue(entry.Key);
                if (btnObj == null)
                    continue;

                if (_navButtonGroupField == null)
                    _navButtonGroupField = FindFieldInHierarchy(btnObj.GetType(), "ButtonGroup");
                ButtonGroupState bgs = _navButtonGroupField?.GetValue(btnObj) as ButtonGroupState;
                if (bgs?.Help == null)
                    continue;

                bgs.Help.Enable = true;
                bgs.Help.TextKey = string.Empty;
                bgs.Help.Text = entry.Value;
            }

            if (onlyIfChanged)
                ButtonGroupState.RefreshHelpDialog();
        }

    }
}
