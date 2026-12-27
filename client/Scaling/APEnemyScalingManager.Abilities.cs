using System;
using System.Runtime.CompilerServices;
using System.Text;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Classifies how an enemy ability's <c>Ref.Power</c> responds to target level scaling
    /// based on its Memoria <c>BattleScript</c> ID.
    /// </summary>
    public enum AbilityPowerScalingKind
    {
        /// <summary>Do not modify Power (percentage/gravity, fixed HP, level-multiplied, weapon-multiplier, or status-only scripts).</summary>
        None = 0,
        /// <summary>Standard <c>Attack * max(1, Power - TargetDefense)</c> damage scripts.</summary>
        DefenseSubtractedDamage = 1,
        /// <summary>Magic recovery (<c>ScriptId 10</c>: <c>AttackPower * Attack</c>, no defense subtraction).</summary>
        DirectRecovery = 2,
        /// <summary>Defense-ignoring magic (<c>ScriptId 18</c>: Meteorite, Comet, Meteor, Twister).</summary>
        DirectDamageNoDefense = 3
    }

    public static partial class APEnemyScalingManager
    {
        private const int MaxAbilityLogEntries = 8;

        /// <summary>
        /// Maps a Memoria <c>BattleScript</c> ID to its Phase 1 ability power scaling strategy.
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static AbilityPowerScalingKind ClassifyAbilityPowerScript(int scriptId)
        {
            switch (scriptId)
            {
                case 8:   // EnemyPhysicalAttackScript
                case 9:   // MagicAttackScript
                case 16:  // DrainHpScript
                case 21:  // GoblinPunchScript
                case 23:  // LvHolyScript
                case 85:  // SummonScript
                case 98:  // SimpleAttackGaiaScript
                case 100: // PreciseEnemyPhysicalAttackScript (Aerial Slash, Sandstorm, Paper Storm, Jet Fire, etc.)
                case 102: // EnemyMugScript
                case 107: // PreciseEnemyPhysicalAttackAndChangeRowScript
                    return AbilityPowerScalingKind.DefenseSubtractedDamage;

                case 10:  // MagicRecoveryScript (Cure, Cura, Curaga)
                    return AbilityPowerScalingKind.DirectRecovery;

                case 18:  // MeteoriteScript (Comet, Meteor, Twister, Meteorite)
                    return AbilityPowerScalingKind.DirectDamageNoDefense;

                default:
                    // Explicitly leaves gravity/percentage (17, 86, 91), fixed/level-based (22, 25, 26, 27, 28, 30, 99),
                    // weapon-multiplier (19, 20), revive/death/osmose (13, 14, 15), and status-only (11, 12, 103, 105, 109) untouched.
                    return AbilityPowerScalingKind.None;
            }
        }

        /// <summary>
        /// Estimates expected party PDEF/MDEF for a given level so defense-subtracted enemy
        /// abilities preserve meaningful damage margins when scaled up or down.
        /// </summary>
        public static double ComputeExpectedDefense(int level)
        {
            int clamped = Math.Max(1, Math.Min(99, level));
            return 5.0 + 0.65 * clamped;
        }

        /// <summary>
        /// Scales an enemy's <c>MaxMP</c> using a gentle downscale curve and a generous upscale curve
        /// so high-level promoted casters retain sufficient MP without changing vanilla <c>aa.MP</c> costs.
        /// </summary>
        public static uint ComputeScaledMaxMp(uint origMaxMp, double levelRatio)
        {
            if (origMaxMp == 0u)
                return 0u;

            double r = Math.Max(0.08, Math.Min(20.0, levelRatio));
            double mpExp = r < 1.0 ? 0.45 : 0.85;
            double scaled = Math.Round(origMaxMp * Math.Pow(r, mpExp));
            return (uint)Math.Max(1.0, Math.Min(9999.0, scaled));
        }

        /// <summary>
        /// Computes scaled <c>AA_DATA.Ref.Power</c> for an enemy ability given its <c>ScriptId</c>,
        /// baseline enemy level, target scaled level, and effective recruited party size (1..4).
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static int ComputeScaledAbilityPower(
            int origPower,
            int scriptId,
            int origLevel,
            int targetLevel,
            int effectivePartySize = 4)
        {
            if (origPower <= 0 || targetLevel <= 0)
                return origPower;

            AbilityPowerScalingKind kind = ClassifyAbilityPowerScript(scriptId);
            if (kind == AbilityPowerScalingKind.None)
                return origPower;

            int clampedOrig = Math.Max(1, Math.Min(99, origLevel));
            int clampedTarget = Math.Max(1, Math.Min(99, targetLevel));
            double partyAtkMult = GetPartySizeAtkMultiplier(effectivePartySize);

            if (clampedOrig == clampedTarget && effectivePartySize >= 4)
                return origPower;

            double r = Math.Max(0.08, Math.Min(20.0, (double)clampedTarget / clampedOrig));

            switch (kind)
            {
                case AbilityPowerScalingKind.DefenseSubtractedDamage:
                {
                    double origDef = ComputeExpectedDefense(clampedOrig);
                    double targetDef = ComputeExpectedDefense(clampedTarget);
                    double origMargin = Math.Max(4.0, origPower - origDef);
                    double marginExp = r < 1.0 ? 0.45 : 0.30;
                    double scaledMargin = Math.Max(2.0, origMargin * Math.Pow(r, marginExp) * partyAtkMult);
                    int scaled = (int)Math.Round(targetDef + scaledMargin);
                    return Math.Max(4, Math.Min(250, scaled));
                }

                case AbilityPowerScalingKind.DirectRecovery:
                {
                    int scaled = (int)Math.Round(origPower * Math.Pow(r, 0.50));
                    return Math.Max(4, Math.Min(200, scaled));
                }

                case AbilityPowerScalingKind.DirectDamageNoDefense:
                {
                    int scaled = (int)Math.Round(origPower * Math.Pow(r, 0.35) * partyAtkMult);
                    return Math.Max(6, Math.Min(160, scaled));
                }

                default:
                    return origPower;
            }
        }

        /// <summary>
        /// Scales <c>Ref.Power</c> on <c>btlsys.enemy_attack</c> entries once per battle scene.
        /// Never modifies <c>aa.MP</c> so hardcoded <c>.eb</c> AI MP checks stay synchronized with
        /// <c>btl_cmd.CheckMpCondition</c>.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ScaleBattleAbilitiesInternal(
            FF9StateBattleSystem btlsys,
            int avgOrigLevel,
            int targetLevel,
            int effectivePartySize,
            int battleId)
        {
            if (btlsys?.enemy_attack == null || btlsys.enemy_attack.Count == 0)
                return;

            int powerScaledCount = 0;
            int powerLoggedCount = 0;
            StringBuilder powerPreview = new StringBuilder();

            int spellScaledCount = 0;
            int spellLoggedCount = 0;
            StringBuilder spellPreview = new StringBuilder();

            for (int i = 0; i < btlsys.enemy_attack.Count; i++)
            {
                AA_DATA aa = btlsys.enemy_attack[i];
                if (aa?.Ref == null)
                    continue;

                if (ScaleAbilityPowerEnabled && aa.Ref.Power > 0)
                {
                    int origPower = aa.Ref.Power;
                    int newPower = ComputeScaledAbilityPower(origPower, aa.Ref.ScriptId, avgOrigLevel, targetLevel, effectivePartySize);
                    if (newPower != origPower)
                    {
                        aa.Ref.Power = newPower;
                        powerScaledCount++;

                        if (powerLoggedCount < MaxAbilityLogEntries)
                        {
                            if (powerLoggedCount > 0)
                                powerPreview.Append(", ");
                            string label = !string.IsNullOrEmpty(aa.Name) ? aa.Name.Trim() : $"Slot{i}";
                            powerPreview.Append(label).Append(':').Append(origPower).Append("->").Append(newPower);
                            powerLoggedCount++;
                        }
                    }
                }

                if (ScaleSpellTiersEnabled)
                {
                    string spellTransition;
                    if (TryApplySpellTierToAttackInternal(aa, i, targetLevel, out spellTransition))
                    {
                        spellScaledCount++;
                        if (spellLoggedCount < MaxAbilityLogEntries)
                        {
                            if (spellLoggedCount > 0)
                                spellPreview.Append(", ");
                            spellPreview.Append(spellTransition);
                            spellLoggedCount++;
                        }
                    }
                }
            }

            if (powerScaledCount > 0)
            {
                if (powerScaledCount > MaxAbilityLogEntries)
                    powerPreview.Append(", ... (+").Append(powerScaledCount - MaxAbilityLogEntries).Append(" more)");

                APBootstrap.Log(
                    $"[APEnemyScalingManager] Scaled {powerScaledCount} abilities for Battle {battleId} " +
                    $"(Lv {avgOrigLevel}->{targetLevel}, Party={effectivePartySize}): {powerPreview}");
            }

            if (spellScaledCount > 0)
            {
                if (spellScaledCount > MaxAbilityLogEntries)
                    spellPreview.Append(", ... (+").Append(spellScaledCount - MaxAbilityLogEntries).Append(" more)");

                APBootstrap.Log(
                    $"[APEnemyScalingManager] Updated {spellScaledCount} spell tier(s) for Battle {battleId} " +
                    $"(Lv {avgOrigLevel}->{targetLevel}): {spellPreview}");
            }
        }
    }
}
