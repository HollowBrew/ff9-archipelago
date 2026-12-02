using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Assets.Sources.Scripts.UI.Common;
using FF9;
using Memoria.Assets;
using Memoria.Data;
using UnityEngine;

namespace Memoria.Archipelago
{
    public static partial class APShopScalingManager
    {
        private sealed class EquipBand
        {
            public readonly double MinTier;
            public readonly double MaxTier;
            public readonly int[] Items;

            public EquipBand(double minTier, double maxTier, int[] items)
            {
                MinTier = minTier;
                MaxTier = maxTier;
                Items = items;
            }
        }

        private sealed class SynthTier
        {
            public readonly double MinTier;
            public readonly int[] RecipeIds;

            public SynthTier(double minTier, int[] recipeIds)
            {
                MinTier = minTier;
                RecipeIds = recipeIds;
            }
        }

        private static readonly int[] IpsenStarterWeapons = new int[]
        {
            1,  // Dagger
            16, // Broadsword
            31, // Javelin
            41, // Cat's Claws
            51, // Air Racket
            57, // Rod
            64, // Golem's Flute
            70, // Mage Staff
            79  // Fork
        };

        private static readonly int[] HadesSecretRecipeIds = new int[]
        {
            23, // Robe of Lords
            24, // Tin Armour
            50, // Protect Ring
            51, // Pumice
            52, // Garnet
            53, // Amethyst
            54, // Peridot
            55, // Sapphire
            56, // Opal
            57, // Topaz
            58, // Lapis Lazuli
            59, // Pumice Piece
            60, // Save the Queen
            61, // Phoenix Pinion
            62  // Ether
        };

        // Five overlapping progression bands covering all characters' weapons, armlets/gloves,
        // hats/helms, light/heavy armor/robes, and accessories (excluding price <= 20 collectibles).
        private static readonly EquipBand[] EquipmentBands = new EquipBand[]
        {
            // Band 0 (0.00 .. 0.30): Starter / Early Mist Continent
            new EquipBand(0.00, 0.30, new int[]
            {
                1, 2, 16, 17, 31, 41, 51, 57, 70, 71, 72, 79, 85,
                88, 89, 90, 102, 103,
                112, 113, 114, 115, 116, 136, 137, 138,
                149, 150, 151, 152, 153, 168, 177, 178, 179,
                192, 193, 200, 202, 212
            }),
            // Band 1 (0.15 .. 0.50): Early-Mid (Treno D2, Cleyra, Lindblum D2, Conde Petie)
            new EquipBand(0.15, 0.50, new int[]
            {
                3, 4, 7, 18, 19, 32, 33, 42, 43, 52, 58, 59, 64, 73, 74, 80, 81, 86,
                91, 92, 93, 104,
                117, 118, 119, 120, 121, 122, 139, 140,
                154, 155, 156, 157, 169, 180, 181, 182,
                194, 195, 196, 201, 213, 214, 217, 218, 219, 220
            }),
            // Band 2 (0.38 .. 0.72): Mid-Game (BMV D2, Madain Sari, Alexandria D3, Treno D3)
            new EquipBand(0.38, 0.72, new int[]
            {
                5, 8, 9, 10, 20, 21, 34, 35, 44, 45, 53, 54, 60, 61, 65, 66, 75, 82,
                94, 95, 105, 106,
                123, 124, 125, 126, 127, 141, 142,
                158, 159, 160, 161, 170, 171, 183, 184,
                197, 199, 203, 205, 206, 215, 216
            }),
            // Band 3 (0.60 .. 0.88): Late-Game (Oeilvert, Desert Palace, Esto Gaza, Gulug, Ipsen, Terra)
            new EquipBand(0.60, 0.88, new int[]
            {
                6, 11, 22, 23, 24, 36, 37, 46, 47, 55, 62, 67, 68, 76, 83, 87,
                96, 97, 98, 107, 108,
                128, 129, 130, 131, 143, 144,
                162, 163, 164, 172, 173, 185, 186, 187,
                198, 204, 207, 208
            }),
            // Band 4 (0.78 .. 1.00): Endgame (Daguerreo, Disc 4 Cities, Memoria)
            new EquipBand(0.78, 1.00, new int[]
            {
                12, 13, 14, 25, 27, 38, 39, 48, 49, 50, 56, 63, 69, 77, 84,
                99, 100, 101, 110, 111,
                132, 133, 134, 135, 145, 147,
                165, 166, 167, 174, 175, 188, 190, 191,
                198, 204, 207, 208, 209
            })
        };

        // Cumulative Synthesis Shop tiers matching Synthesis.csv IDs 0..63 (excluding Hades-only IDs).
        private static readonly SynthTier[] CumulativeSynthTiers = new SynthTier[]
        {
            new SynthTier(0.00, new int[] { 0, 1, 16, 26, 27, 28 }),
            new SynthTier(0.15, new int[] { 29, 30, 31, 32 }),
            new SynthTier(0.30, new int[] { 2, 17, 33, 34, 35 }),
            new SynthTier(0.45, new int[] { 3, 36, 37, 38, 39 }),
            new SynthTier(0.62, new int[] { 4, 18, 40, 41, 42, 43 }),
            new SynthTier(0.76, new int[] { 5, 19, 20, 21, 44, 45, 46, 47, 52, 53, 54, 55, 56, 57, 63 }),
            new SynthTier(0.88, new int[] { 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 22, 25, 48, 49, 58 })
        };

        // Exact ingredient item IDs from Synthesis.csv (0..63) used to keep buyable ingredients stocked.
        private static readonly Dictionary<int, int[]> RecipeIngredients = new Dictionary<int, int[]>
        {
            { 0, new int[] { 1, 2 } },
            { 1, new int[] { 2 } },
            { 2, new int[] { 2, 3 } },
            { 3, new int[] { 3 } },
            { 4, new int[] { 3, 4 } },
            { 5, new int[] { 4, 5 } },
            { 6, new int[] { 5, 6 } },
            { 7, new int[] { 45, 46 } },
            { 8, new int[] { 51, 218 } },
            { 9, new int[] { 197, 107 } },
            { 10, new int[] { 104, 99 } },
            { 11, new int[] { 141, 128 } },
            { 12, new int[] { 129, 204 } },
            { 13, new int[] { 142, 200 } },
            { 14, new int[] { 163, 95 } },
            { 15, new int[] { 154, 58 } },
            { 16, new int[] { 88, 115 } },
            { 17, new int[] { 150, 118 } },
            { 18, new int[] { 70, 156 } },
            { 19, new int[] { 81, 168 } },
            { 20, new int[] { 161, 97 } },
            { 21, new int[] { 161, 96 } },
            { 22, new int[] { 170, 90 } },
            { 23, new int[] { 172, 173 } },
            { 24, new int[] { 0, 254 } },
            { 25, new int[] { 18, 180 } },
            { 26, new int[] { 112, 149 } },
            { 27, new int[] { 114, 115 } },
            { 28, new int[] { 90, 89 } },
            { 29, new int[] { 192, 79 } },
            { 30, new int[] { 117, 136 } },
            { 31, new int[] { 73, 57 } },
            { 32, new int[] { 178, 242 } },
            { 33, new int[] { 194, 91 } },
            { 34, new int[] { 80, 139 } },
            { 35, new int[] { 202, 179 } },
            { 36, new int[] { 91, 59 } },
            { 37, new int[] { 93, 242 } },
            { 38, new int[] { 120, 52 } },
            { 39, new int[] { 199, 203 } },
            { 40, new int[] { 213, 231 } },
            { 41, new int[] { 193, 249 } },
            { 42, new int[] { 122, 157 } },
            { 43, new int[] { 229, 239 } },
            { 44, new int[] { 94, 230 } },
            { 45, new int[] { 196, 87 } },
            { 46, new int[] { 227, 199 } },
            { 47, new int[] { 214, 219 } },
            { 48, new int[] { 197, 228 } },
            { 49, new int[] { 203, 38 } },
            { 50, new int[] { 250, 208 } },
            { 51, new int[] { 210 } },
            { 52, new int[] { 254, 247 } },
            { 53, new int[] { 254, 248 } },
            { 54, new int[] { 254, 242 } },
            { 55, new int[] { 254, 243 } },
            { 56, new int[] { 254, 236 } },
            { 57, new int[] { 254, 244 } },
            { 58, new int[] { 254, 252 } },
            { 59, new int[] { 0, 211 } },
            { 60, new int[] { 31, 103 } },
            { 61, new int[] { 240, 251 } },
            { 62, new int[] { 241, 246 } },
            { 63, new int[] { 92, 12 } }
        };

        // Items that must never be stocked in shops as cheap/unique collectibles.
        private static readonly HashSet<int> ExcludedRareItemIds = new HashSet<int>
        {
            0,   // Hammer
            26,  // Save the Queen
            109, // Genji Gloves
            146, // Genji Helmet
            176, // Tin Armor
            189, // Genji Armor
            210, // Pumice Piece
            211, // Pumice
            221, // Ribbon
            222, // Maiden Prayer
            223, // Ancient Aroma
            224, 225, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, // Gems
            239, // Elixir
            250  // Dark Matter
        };

    }
}
