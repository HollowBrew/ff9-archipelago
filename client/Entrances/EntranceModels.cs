using System.Collections.Generic;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Represents the entrance requirements and metadata for a gated city or dungeon.
    /// </summary>
    public class GateInfo
    {
        public int MapId { get; set; }
        public string LocationName { get; set; }
        public string RequiredItemName { get; set; }
        public List<string> AlternativeItemNames { get; set; }
        public int GameItemId { get; set; }
        public long APItemId { get; set; }

        public GateInfo(int mapId, string locationName, string requiredItemName, int gameItemId = 0, long apItemId = 0, params string[] alternatives)
        {
            MapId = mapId;
            LocationName = locationName;
            RequiredItemName = requiredItemName;
            GameItemId = gameItemId;
            APItemId = apItemId;
            AlternativeItemNames = new List<string>();
            if (alternatives != null)
            {
                foreach (string alt in alternatives)
                {
                    if (!string.IsNullOrEmpty(alt))
                    {
                        AlternativeItemNames.Add(alt);
                    }
                }
            }
        }
    }

    public enum AlexandriaEra
    {
        None,
        Disc1Kingdom,
        Disc3Kingdom,
        Disc4Rebuilt
    }

    public struct TownEraOption
    {
        public string Label;
        public string Subtitle;
        public int EntryMapNo;
        public int ScenarioCounter;
        public int FieldEntrance;

        public TownEraOption(string label, string subtitle, int entryMapNo, int scenarioCounter, int fieldEntrance = 0)
        {
            Label = label;
            Subtitle = subtitle;
            EntryMapNo = entryMapNo;
            ScenarioCounter = scenarioCounter;
            FieldEntrance = fieldEntrance;
        }
    }

    /// <summary>
    /// Tracks World Map entry/return state for a custom-triggered or Story-redirected dungeon
    /// (Evil Forest, Cleyra, Desert Palace, Earth Shrine, Esto Gaza, Terra, Memoria).
    /// </summary>
    internal sealed class WorldDungeonSession
    {
        public readonly string Name;
        public readonly Vector3 DefaultReturnAbsPos;
        public readonly Vector3 DefaultResetAbsPos;
        public readonly int DefaultPreWorldMapNo;
        public readonly bool RequireSavedPosOnReturn;
        public readonly Vector3? FallbackReturnOffset;

        public float LastTransitionTime = -10f;
        public Vector3 SavedAbsPos;
        public bool HasSavedWorldPos = false;
        public int PreScenarioCounter = 11090;
        public int PreWorldMapNo = 9003;
        public int PreTransport = 0;
        public bool Returning = false;
        public bool SessionActive = false;
        public int ReturnSettleFrames = 0;
        public bool WasInWorldZone = false;

        public WorldDungeonSession(
            string name,
            Vector3 defaultReturnAbsPos,
            Vector3? initialSavedAbsPos = null,
            int defaultPreWorldMapNo = 9003,
            bool requireSavedPosOnReturn = true,
            Vector3? fallbackReturnOffset = null)
        {
            Name = name;
            DefaultReturnAbsPos = defaultReturnAbsPos;
            DefaultResetAbsPos = defaultReturnAbsPos;
            DefaultPreWorldMapNo = defaultPreWorldMapNo;
            RequireSavedPosOnReturn = requireSavedPosOnReturn;
            FallbackReturnOffset = fallbackReturnOffset;
            SavedAbsPos = initialSavedAbsPos ?? defaultReturnAbsPos;
            PreWorldMapNo = defaultPreWorldMapNo;
        }

        public void Reset()
        {
            Returning = false;
            SessionActive = false;
            ReturnSettleFrames = 0;
            HasSavedWorldPos = false;
            SavedAbsPos = DefaultResetAbsPos;
            PreScenarioCounter = 11090;
            PreWorldMapNo = DefaultPreWorldMapNo;
            PreTransport = 0;
            WasInWorldZone = false;
        }

        public void CancelReturn()
        {
            Returning = false;
            ReturnSettleFrames = 0;
        }

        public Vector3 ResolveReturnAbsPos()
        {
            if (SavedAbsPos.sqrMagnitude > 0.001f)
                return SavedAbsPos;

            return FallbackReturnOffset.HasValue
                ? DefaultReturnAbsPos + FallbackReturnOffset.Value
                : DefaultReturnAbsPos;
        }
    }
}
