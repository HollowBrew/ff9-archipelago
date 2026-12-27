using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Canonical spell families supported by Phase 2 bidirectional tier promotion/demotion.
    /// </summary>
    public enum SpellTierFamily
    {
        None = 0,
        Fire = 1,
        Ice = 2,
        Thunder = 3,
        Cure = 4,
        Water = 5,
        Wind = 6
    }

    /// <summary>
    /// Resolved metadata describing how an enemy spell slot should be renamed and have its
    /// in-memory VFX sequence token swapped for a target level tier.
    /// </summary>
    public struct SpellTierUpgrade
    {
        public SpellTierFamily Family;
        public int SourceTier;
        public int TargetTier;
        public string SourceCleanName;
        public string TargetCleanName;
        public string TargetFormattedName;
        public string SingleSfxName;
        public string MultiSfxName;
        public short SingleVfxId;
        public short MultiVfxId;
    }

    public static partial class APEnemyScalingManager
    {
        public const int SpellTier2MinLevel = 20;
        public const int SpellTier3MinLevel = 31;

        private sealed class SpellTierEntry
        {
            public readonly SpellTierFamily Family;
            public readonly int Tier;
            public readonly int RequiredScriptId;
            public readonly string CleanName;
            public readonly int DefaultStrtWidth;
            public readonly string SingleSfxName;
            public readonly string MultiSfxName;
            public readonly short SingleVfxId;
            public readonly short MultiVfxId;

            public SpellTierEntry(
                SpellTierFamily family,
                int tier,
                int requiredScriptId,
                string cleanName,
                int defaultStrtWidth,
                string singleSfxName,
                string multiSfxName,
                short singleVfxId,
                short multiVfxId)
            {
                Family = family;
                Tier = tier;
                RequiredScriptId = requiredScriptId;
                CleanName = cleanName;
                DefaultStrtWidth = defaultStrtWidth;
                SingleSfxName = singleSfxName;
                MultiSfxName = multiSfxName;
                SingleVfxId = singleVfxId;
                MultiVfxId = multiVfxId;
            }
        }

        private sealed class SfxTokenInfo
        {
            public readonly SpellTierFamily Family;
            public readonly bool HasTargetVariant;
            public readonly bool IsMulti;

            public SfxTokenInfo(SpellTierFamily family, bool hasTargetVariant, bool isMulti)
            {
                Family = family;
                HasTargetVariant = hasTargetVariant;
                IsMulti = isMulti;
            }
        }

        private static readonly SpellTierEntry[] FireTiers = new SpellTierEntry[]
        {
            new SpellTierEntry(SpellTierFamily.Fire, 1, 9, "Fire", 23, "Fire__Single", "Fire__Multi", 0, 70),
            new SpellTierEntry(SpellTierFamily.Fire, 2, 9, "Fira", 23, "Fira__Single", "Fira__Multi", 2, 71),
            new SpellTierEntry(SpellTierFamily.Fire, 3, 9, "Firaga", 37, "Firaga__Single", "Firaga__Multi", 7, 72),
        };

        private static readonly SpellTierEntry[] IceTiers = new SpellTierEntry[]
        {
            new SpellTierEntry(SpellTierFamily.Ice, 1, 9, "Blizzard", 47, "Blizzard__Single", "Blizzard__Multi", 6, 62),
            new SpellTierEntry(SpellTierFamily.Ice, 2, 9, "Blizzara", 47, "Blizzara__Single", "Blizzara__Multi", 4, 77),
            new SpellTierEntry(SpellTierFamily.Ice, 3, 9, "Blizzaga", 48, "Blizzaga__Single", "Blizzaga__Multi", 151, 152),
        };

        // Note: Memoria's SpecialEffect enum spells single-target Thundara as "Thundera__Single" (5)
        // and multi-target as "Thundara__Multi" (73).
        private static readonly SpellTierEntry[] ThunderTiers = new SpellTierEntry[]
        {
            new SpellTierEntry(SpellTierFamily.Thunder, 1, 9, "Thunder", 45, "Thunder__Single", "Thunder__Multi", 3, 66),
            new SpellTierEntry(SpellTierFamily.Thunder, 2, 9, "Thundara", 52, "Thundera__Single", "Thundara__Multi", 5, 73),
            new SpellTierEntry(SpellTierFamily.Thunder, 3, 9, "Thundaga", 53, "Thundaga__Single", "Thundaga__Multi", 24, 133),
        };

        private static readonly SpellTierEntry[] CureTiers = new SpellTierEntry[]
        {
            new SpellTierEntry(SpellTierFamily.Cure, 1, 10, "Cure", 26, "Cure__Single", "Cure__Multi", 8, 9),
            new SpellTierEntry(SpellTierFamily.Cure, 2, 10, "Cura", 26, "Cura__Single", "Cura__Multi", 141, 162),
            new SpellTierEntry(SpellTierFamily.Cure, 3, 10, "Curaga", 40, "Curaga__Single", "Curaga__Multi", 142, 144),
        };

        private static readonly SpellTierEntry[] WaterTiers = new SpellTierEntry[]
        {
            new SpellTierEntry(SpellTierFamily.Water, 1, 9, "Water", 33, "Water__Single", "Water__Multi", 22, 95),
            new SpellTierEntry(SpellTierFamily.Water, 2, 9, "Water", 33, "Water__Single", "Water__Multi", 22, 95),
            new SpellTierEntry(SpellTierFamily.Water, 3, 9, "Waterga", 47, "Waterga", "Waterga", 427, 427),
        };

        private static readonly SpellTierEntry[] WindTiers = new SpellTierEntry[]
        {
            new SpellTierEntry(SpellTierFamily.Wind, 1, 9, "Aero", 27, "Aero", "Aero", 180, 180),
            new SpellTierEntry(SpellTierFamily.Wind, 2, 9, "Aera", 27, "Aera_1", "Aera_1", 502, 502),
            new SpellTierEntry(SpellTierFamily.Wind, 3, 9, "Aera", 27, "Aera_1", "Aera_1", 502, 502),
        };

        private static readonly Dictionary<string, SpellTierEntry> _spellEntriesByName =
            new Dictionary<string, SpellTierEntry>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<SpellTierFamily, SpellTierEntry[]> _spellTiersByFamily =
            new Dictionary<SpellTierFamily, SpellTierEntry[]>();

        private static readonly Dictionary<string, SfxTokenInfo> _sfxTokensByName =
            new Dictionary<string, SfxTokenInfo>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<int, SfxTokenInfo> _sfxTokensById =
            new Dictionary<int, SfxTokenInfo>();

        static APEnemyScalingManager()
        {
            RegisterSpellFamily(SpellTierFamily.Fire, FireTiers);
            RegisterSpellFamily(SpellTierFamily.Ice, IceTiers);
            RegisterSpellFamily(SpellTierFamily.Thunder, ThunderTiers);
            RegisterSpellFamily(SpellTierFamily.Cure, CureTiers);
            RegisterSpellFamily(SpellTierFamily.Water, WaterTiers);
            RegisterSpellFamily(SpellTierFamily.Wind, WindTiers);

            // Register secondary Wind SFX alias present in Memoria's SpecialEffect enum
            RegisterSfxToken("Aera_2", 205, SpellTierFamily.Wind, hasTargetVariant: false, isMulti: false);
        }

        private static void RegisterSpellFamily(SpellTierFamily family, SpellTierEntry[] tiers)
        {
            _spellTiersByFamily[family] = tiers;
            for (int i = 0; i < tiers.Length; i++)
            {
                SpellTierEntry entry = tiers[i];
                if (!_spellEntriesByName.ContainsKey(entry.CleanName))
                    _spellEntriesByName[entry.CleanName] = entry;

                bool sameSingleMulti = entry.SingleVfxId == entry.MultiVfxId;
                RegisterSfxToken(entry.SingleSfxName, entry.SingleVfxId, family, hasTargetVariant: !sameSingleMulti, isMulti: false);
                if (!sameSingleMulti)
                    RegisterSfxToken(entry.MultiSfxName, entry.MultiVfxId, family, hasTargetVariant: true, isMulti: true);
            }
        }

        private static void RegisterSfxToken(string sfxName, int vfxId, SpellTierFamily family, bool hasTargetVariant, bool isMulti)
        {
            SfxTokenInfo info = new SfxTokenInfo(family, hasTargetVariant, isMulti);
            if (!string.IsNullOrEmpty(sfxName))
                _sfxTokensByName[sfxName] = info;
            if (vfxId >= 0)
                _sfxTokensById[vfxId] = info;
        }

        /// <summary>
        /// Resolves the canonical spell tier (1..3) for a scaled target level:
        /// Lv 1-19 -> Tier 1, Lv 20-30 -> Tier 2, Lv 31+ -> Tier 3.
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static int ResolveSpellTier(int targetLevel)
        {
            if (targetLevel >= SpellTier3MinLevel)
                return 3;
            if (targetLevel >= SpellTier2MinLevel)
                return 2;
            return 1;
        }

        /// <summary>
        /// Strips Memoria battle text formatting tags (<c>[STRT=...]</c> and <c>[ENDN]</c>) from an enemy ability name.
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static string StripBattleNameTags(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
                return string.Empty;

            string s = rawName.Trim();
            if (s.StartsWith("[STRT=", StringComparison.OrdinalIgnoreCase))
            {
                int closeIdx = s.IndexOf(']');
                if (closeIdx >= 0 && closeIdx + 1 < s.Length)
                    s = s.Substring(closeIdx + 1);
            }

            if (s.EndsWith("[ENDN]", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(0, s.Length - 6);
            }

            return s.Trim();
        }

        /// <summary>
        /// Formats a promoted/demoted ability name, preserving Memoria <c>[STRT=W,1]...[ENDN]</c>
        /// wrapper tags when the original name carried them.
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static string FormatBattleAbilityName(string originalRawName, string newCleanName, int defaultStrtWidth)
        {
            if (string.IsNullOrEmpty(newCleanName))
                return originalRawName ?? string.Empty;

            if (!string.IsNullOrEmpty(originalRawName) &&
                (originalRawName.IndexOf("[STRT=", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 originalRawName.IndexOf("[ENDN]", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return $"[STRT={defaultStrtWidth},1]{newCleanName}[ENDN]";
            }

            return newCleanName;
        }

        /// <summary>
        /// Resolves whether an enemy ability should be promoted or demoted to a different tier
        /// for <paramref name="targetLevel"/>. Matches clean spell name and required <c>ScriptId</c>.
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static bool TryResolveSpellTierUpgrade(
            string rawAbilityName,
            int scriptId,
            int targetLevel,
            out SpellTierUpgrade upgrade)
        {
            upgrade = default(SpellTierUpgrade);
            if (targetLevel <= 0 || string.IsNullOrEmpty(rawAbilityName))
                return false;

            string cleanName = StripBattleNameTags(rawAbilityName);
            if (string.IsNullOrEmpty(cleanName))
                return false;

            SpellTierEntry source;
            if (!_spellEntriesByName.TryGetValue(cleanName, out source))
                return false;

            if (source.RequiredScriptId != scriptId)
                return false;

            SpellTierEntry[] familyTiers;
            if (!_spellTiersByFamily.TryGetValue(source.Family, out familyTiers) || familyTiers == null || familyTiers.Length < 3)
                return false;

            int targetTier = ResolveSpellTier(targetLevel);
            SpellTierEntry target = familyTiers[targetTier - 1];

            if (string.Equals(source.CleanName, target.CleanName, StringComparison.OrdinalIgnoreCase))
                return false;

            upgrade = new SpellTierUpgrade
            {
                Family = source.Family,
                SourceTier = source.Tier,
                TargetTier = target.Tier,
                SourceCleanName = source.CleanName,
                TargetCleanName = target.CleanName,
                TargetFormattedName = FormatBattleAbilityName(rawAbilityName, target.CleanName, target.DefaultStrtWidth),
                SingleSfxName = target.SingleSfxName,
                MultiSfxName = target.MultiSfxName,
                SingleVfxId = target.SingleVfxId,
                MultiVfxId = target.MultiVfxId,
            };
            return true;
        }

        /// <summary>
        /// Remaps a Memoria <c>SFX</c> argument token (enum name or numeric ID string) to the target
        /// tier within the same spell family while preserving Single vs. Multi targeting.
        /// Pure C# helper safe for offline unit tests.
        /// </summary>
        public static bool TryRemapSpellSfxToken(
            string oldSfxToken,
            SpellTierUpgrade upgrade,
            bool defaultIsMulti,
            out string newSfxToken,
            out short newVfxId)
        {
            newSfxToken = null;
            newVfxId = -1;

            if (upgrade.Family == SpellTierFamily.None || string.IsNullOrEmpty(oldSfxToken))
                return false;

            string trimmed = oldSfxToken.Trim();
            SfxTokenInfo info;
            if (!_sfxTokensByName.TryGetValue(trimmed, out info))
            {
                int numericId;
                if (!int.TryParse(trimmed, out numericId) || !_sfxTokensById.TryGetValue(numericId, out info))
                    return false;
            }

            // Never remap unrelated or cross-family SFX tokens inside a battle sequence.
            if (info.Family != upgrade.Family)
                return false;

            bool useMulti = info.HasTargetVariant ? info.IsMulti : defaultIsMulti;
            newSfxToken = useMulti ? upgrade.MultiSfxName : upgrade.SingleSfxName;
            newVfxId = useMulti ? upgrade.MultiVfxId : upgrade.SingleVfxId;

            return !string.Equals(trimmed, newSfxToken, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMultiTargetTypeValue(int targetTypeValue)
        {
            // TargetType: ManyAny=3, ManyAlly=4, ManyEnemy=5, AllAny=6, AllAlly=7, AllEnemy=8, Everyone=12
            return (targetTypeValue >= 3 && targetTypeValue <= 8) || targetTypeValue == 12;
        }

        /// <summary>
        /// Promotes or demotes a live <c>AA_DATA</c> enemy spell slot in memory: updates its banner name,
        /// fallback <c>VfxIndex</c>, and <c>SFX</c> token inside its <c>UnifiedBattleSequencer.BattleAction</c>
        /// AST while preserving bespoke 3D monster animations, single/multi targeting, and vanilla <c>aa.MP</c>.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryApplySpellTierToAttackInternal(
            AA_DATA aa,
            int slotIndex,
            int targetLevel,
            out string logTransition)
        {
            logTransition = null;
            if (aa?.Ref == null)
                return false;

            SpellTierUpgrade upgrade;
            if (!TryResolveSpellTierUpgrade(aa.Name, aa.Ref.ScriptId, targetLevel, out upgrade))
                return false;

            bool defaultIsMulti = aa.Info != null && IsMultiTargetTypeValue((int)aa.Info.Target);

            aa.Name = upgrade.TargetFormattedName;

            if (aa.Info != null)
            {
                string ignoredSfx;
                short mappedVfxId;
                if (TryRemapSpellSfxToken(aa.Info.VfxIndex.ToString(), upgrade, defaultIsMulti, out ignoredSfx, out mappedVfxId))
                {
                    aa.Info.VfxIndex = mappedVfxId;
                }

                try
                {
                    if (Memoria.Configuration.Battle.SFXRework)
                    {
                        UnifiedBattleSequencer.BattleAction action = aa.Info.VfxAction
                            ?? new UnifiedBattleSequencer.BattleAction(UnifiedBattleSequencer.EffectType.EnemySequence, slotIndex);

                        bool vfxUpdated = false;
                        if (action?.threadList != null)
                        {
                            for (int t = 0; t < action.threadList.Count; t++)
                            {
                                BattleActionThread thread = action.threadList[t];
                                if (thread?.code == null)
                                    continue;

                                foreach (BattleActionCode code in thread.code)
                                {
                                    if (code?.argument == null)
                                        continue;

                                    string oldSfx;
                                    if (code.argument.TryGetValue("SFX", out oldSfx))
                                    {
                                        string newSfx;
                                        short newId;
                                        if (TryRemapSpellSfxToken(oldSfx, upgrade, defaultIsMulti, out newSfx, out newId))
                                        {
                                            code.argument["SFX"] = newSfx;
                                            vfxUpdated = true;
                                        }
                                    }

                                    string msgText;
                                    if (string.Equals(code.operation, "Message", StringComparison.Ordinal) &&
                                        code.argument.TryGetValue("Text", out msgText) &&
                                        !string.Equals(msgText, "[CastName]", StringComparison.Ordinal))
                                    {
                                        if (string.Equals(StripBattleNameTags(msgText), upgrade.SourceCleanName, StringComparison.OrdinalIgnoreCase))
                                        {
                                            code.argument["Text"] = upgrade.TargetFormattedName;
                                            vfxUpdated = true;
                                        }
                                    }
                                }
                            }
                        }

                        if (vfxUpdated)
                            aa.Info.VfxAction = action;
                    }
                }
                catch (Exception ex)
                {
                    APBootstrap.Log($"[APEnemyScalingManager] Spell VFX swap note for slot {slotIndex} ({upgrade.SourceCleanName}->{upgrade.TargetCleanName}): {ex.Message}");
                }
            }

            logTransition = $"{upgrade.SourceCleanName}->{upgrade.TargetCleanName}";
            return true;
        }
    }
}
