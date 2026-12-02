using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Memoria.Data;
using UnityEngine;

namespace Memoria.Archipelago
{
    /// <summary>
    /// Defensive FF9/Memoria dictionary initializers and actor/animation/shadow safety detours
    /// that prevent KeyNotFoundException / NullReferenceException during open-world event scripts.
    /// </summary>
    internal static class APEngineSafety
    {
        public static void SafeInitBattleIcons()
        {
            try
            {
                SafeInitBattleIconsInternal();
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APBootstrap] SafeInitBattleIcons: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SafeInitBattleIconsInternal()
        {
            if (BattleHUD.DebuffIconNames == null)
                BattleHUD.DebuffIconNames = new Dictionary<BattleStatusId, string>();
            if (BattleHUD.BuffIconNames == null)
                BattleHUD.BuffIconNames = new Dictionary<BattleStatusId, string>();
        }

        public static void SafePatchDictionaries()
        {
            try
            {
                Type eeUtilsType = Type.GetType("EventEngineUtils, Assembly-CSharp");
                if (eeUtilsType == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        eeUtilsType = asm.GetType("EventEngineUtils");
                        if (eeUtilsType != null) break;
                    }
                }

                if (eeUtilsType != null)
                {
                    FieldInfo fbgField = eeUtilsType.GetField("eventIDToFBGID", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (fbgField != null)
                    {
                        var dict = fbgField.GetValue(null) as IDictionary;
                        if (dict != null && !dict.Contains(700))
                            dict[700] = "FBG_N12_GZML_MAP251_GZ_ENT_1";
                    }

                    FieldInfo mesField = eeUtilsType.GetField("eventIDToMESID", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (mesField != null)
                    {
                        var dict = mesField.GetValue(null) as IDictionary;
                        if (dict != null && !dict.Contains(700))
                            dict[700] = 51;
                    }
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APBootstrap] SafePatchDictionaries note: {ex.Message}");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SafeAddAnimationClip(Animation anim, AnimationClip clip, string newName)
        {
            if (anim == null || clip == null || string.IsNullOrEmpty(newName))
                return;

            anim.AddClip(clip, newName);
        }

        public static FF9Char SafeGetCharPtr(FF9StateGlobal self, int uid)
        {
            if (self == null) return new FF9Char();
            if (self.charArray == null)
                self.charArray = new Dictionary<int, FF9Char>();

            if (self.charArray.TryGetValue(uid, out FF9Char chr) && chr != null)
                return chr;

            return new FF9Char();
        }

        public static FF9FieldCharState SafeGetFieldCharState(Dictionary<int, FF9FieldCharState> dict, int uid)
        {
            if (dict == null) return null;
            return dict.TryGetValue(uid, out FF9FieldCharState state) ? state : null;
        }

        public static void SafeShadowOffField(int uid)
        {
            try
            {
                FF9Char chr = SafeGetCharPtr(FF9StateSystem.Common != null ? FF9StateSystem.Common.FF9 : null, uid);
                if (chr != null)
                    chr.attr |= 16;

                var map = FF9StateSystem.Field?.FF9Field?.loc?.map;
                if (map != null && map.shadowArray != null &&
                    map.shadowArray.TryGetValue(uid, out FF9Shadow shadow) && shadow != null)
                {
                    shadow.needUpdate = true;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APBootstrap] SafeShadowOffField note: {ex.Message}");
            }
        }

        public static void SafeShadowOnField(int uid)
        {
            try
            {
                FF9Char chr = SafeGetCharPtr(FF9StateSystem.Common != null ? FF9StateSystem.Common.FF9 : null, uid);
                if (chr != null)
                    chr.attr &= ~16u;

                var map = FF9StateSystem.Field?.FF9Field?.loc?.map;
                if (map != null && map.shadowArray != null &&
                    map.shadowArray.TryGetValue(uid, out FF9Shadow shadow) && shadow != null)
                {
                    shadow.needUpdate = true;
                }
            }
            catch (Exception ex)
            {
                APBootstrap.Log($"[APBootstrap] SafeShadowOnField note: {ex.Message}");
            }
        }
    }
}
