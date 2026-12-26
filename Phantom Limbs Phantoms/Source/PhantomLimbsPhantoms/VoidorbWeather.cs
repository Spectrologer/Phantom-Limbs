using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    public static class VoidorbWeather
    {
        public static bool Shielded(Pawn pawn)
        {
            return pawn != null && NeoOrgans.HasAny(pawn) && NeoOrgans.First(pawn, o => o.Ext.weatherproof) != null;
        }
    }

    [HarmonyPatch(typeof(ToxicUtility), nameof(ToxicUtility.DoAirbornePawnToxicDamage))]
    public static class Patch_AirborneToxic_Voidorb
    {
        public static bool Prefix(Pawn p)
        {
            return !VoidorbWeather.Shielded(p);
        }
    }

    [HarmonyPatch(typeof(GameCondition_ToxicFallout), "DoPawnsToxicDamage")]
    public static class Patch_ToxicFallout_Voidorb
    {
        public static bool Prefix(Map map)
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!pawn.kindDef.immuneToGameConditionEffects && !VoidorbWeather.Shielded(pawn))
                {
                    ToxicUtility.DoAirbornePawnToxicDamage(pawn);
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(NoxiousHazeUtility), nameof(NoxiousHazeUtility.IsExposedToNoxiousHaze), new[] { typeof(Thing) })]
    public static class Patch_NoxiousHaze_Voidorb
    {
        public static void Postfix(Thing thing, ref bool __result)
        {
            if (__result && thing is Pawn pawn && VoidorbWeather.Shielded(pawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(NoxiousHazeUtility), nameof(NoxiousHazeUtility.IsExposedToNoxiousHaze), new[] { typeof(Thing), typeof(IntVec3), typeof(Map) })]
    public static class Patch_NoxiousHazeCell_Voidorb
    {
        public static void Postfix(Thing thing, ref bool __result)
        {
            if (__result && thing is Pawn pawn && VoidorbWeather.Shielded(pawn))
            {
                __result = false;
            }
        }
    }
}
