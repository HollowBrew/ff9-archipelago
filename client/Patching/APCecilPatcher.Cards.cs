using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Memoria.Archipelago
{
    public static partial class APCecilPatcher
    {
        private static bool PatchCardSanityHooks(AssemblyDefinition assembly, AssemblyNameReference apAsmRef)
        {
            bool patched = false;
            var cardMgrType = new TypeReference("Memoria.Archipelago", "APCardManager", assembly.MainModule, apAsmRef);

            // 1. QuadMistDatabase.MiniGame_SetCard(TetraMasterCardId) prefix -> APCardManager.OnQuadMistSetCard(cardId)
            var qmDbType = assembly.MainModule.GetType("QuadMistDatabase");
            if (qmDbType != null)
            {
                var setCardMethod = qmDbType.Methods.FirstOrDefault(m =>
                    m.Name == "MiniGame_SetCard" && m.Parameters.Count == 1);
                if (setCardMethod != null && TryInjectHook(
                    setCardMethod,
                    cardMgrType,
                    "OnQuadMistSetCard",
                    new TypeReference[] { setCardMethod.Parameters[0].ParameterType },
                    atEnd: false,
                    OpCodes.Ldarg_0))
                {
                    patched = true;
                }

                // 2. QuadMistDatabase.Add(QuadMistCard) prefix -> APCardManager.OnQuadMistAddCard(card)
                var addCardMethod = qmDbType.Methods.FirstOrDefault(m =>
                    m.Name == "Add" && m.Parameters.Count == 1);
                if (addCardMethod != null && TryInjectHook(
                    addCardMethod,
                    cardMgrType,
                    "OnQuadMistAddCard",
                    new TypeReference[] { addCardMethod.Parameters[0].ParameterType },
                    atEnd: false,
                    OpCodes.Ldarg_0))
                {
                    patched = true;
                }
            }

            // 3. FF9.btl_sys.SetBonus(ENEMY) prefix -> APCardManager.OnBeforeBattleSetBonus(enemy)
            var btlSysType = assembly.MainModule.GetType("FF9.btl_sys");
            if (btlSysType != null)
            {
                var setBonusMethod = btlSysType.Methods.FirstOrDefault(m =>
                    m.Name == "SetBonus" &&
                    m.Parameters.Count == 1 &&
                    m.Parameters[0].ParameterType.Name == "ENEMY");
                if (setBonusMethod != null && TryInjectHook(
                    setBonusMethod,
                    cardMgrType,
                    "OnBeforeBattleSetBonus",
                    new TypeReference[] { setBonusMethod.Parameters[0].ParameterType },
                    atEnd: false,
                    OpCodes.Ldarg_0))
                {
                    patched = true;
                }
            }

            // 4. EnemyData.Load() postfix -> APCardManager.OnAfterEnemyDataLoad(this)
            var enemyDataType = assembly.MainModule.GetType("EnemyData");
            if (enemyDataType != null)
            {
                var loadMethod = enemyDataType.Methods.FirstOrDefault(m =>
                    m.Name == "Load" && m.Parameters.Count == 0);
                if (loadMethod != null && TryInjectHookBeforeAllReturns(
                    loadMethod,
                    cardMgrType,
                    "OnAfterEnemyDataLoad",
                    new TypeReference[] { enemyDataType },
                    OpCodes.Ldarg_0))
                {
                    patched = true;
                }
            }

            return patched;
        }
    }
}
