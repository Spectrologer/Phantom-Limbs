using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    public static class PhantomNudity
    {
        public static bool Applies(Pawn p) => p != null && PhantomBody.HasFrame(p);

        public static void HeadCover(Pawn p, out bool hair, out bool face)
        {
            hair = false;
            face = false;
            List<Apparel> worn = p.apparel?.WornApparel;
            if (worn == null)
            {
                return;
            }
            for (int i = 0; i < worn.Count; i++)
            {
                List<BodyPartGroupDef> groups = worn[i].def.apparel.bodyPartGroups;
                for (int j = 0; j < groups.Count; j++)
                {
                    if (groups[j] == BodyPartGroupDefOf.UpperHead)
                    {
                        hair = true;
                    }
                    else if (groups[j] == BodyPartGroupDefOf.Eyes)
                    {
                        face = true;
                    }
                    else if (groups[j] == BodyPartGroupDefOf.FullHead)
                    {
                        hair = true;
                        face = true;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(ThoughtWorker_Precept_GroinUncovered), nameof(ThoughtWorker_Precept_GroinUncovered.HasUncoveredGroin))]
    public static class Patch_GroinUncovered_Phantom
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (__result && PhantomNudity.Applies(p))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(ThoughtWorker_Precept_GroinOrChestUncovered), nameof(ThoughtWorker_Precept_GroinOrChestUncovered.HasUncoveredGroinOrChest))]
    public static class Patch_GroinOrChestUncovered_Phantom
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (__result && PhantomNudity.Applies(p))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.PsychologicallyNude), MethodType.Getter)]
    public static class Patch_PsychologicallyNude_Phantom
    {
        public static void Postfix(Pawn ___pawn, ref bool __result)
        {
            if (__result && PhantomNudity.Applies(___pawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(ThoughtWorker_Precept_GroinChestOrHairUncovered), nameof(ThoughtWorker_Precept_GroinChestOrHairUncovered.HasUncoveredGroinChestOrHair))]
    public static class Patch_GroinChestOrHairUncovered_Phantom
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (__result && PhantomNudity.Applies(p) && p.apparel != null)
            {
                PhantomNudity.HeadCover(p, out bool hair, out _);
                __result = !hair;
            }
        }
    }

    [HarmonyPatch(typeof(ThoughtWorker_Precept_GroinChestHairOrFaceUncovered), nameof(ThoughtWorker_Precept_GroinChestHairOrFaceUncovered.HasUncoveredGroinChestHairOrFace))]
    public static class Patch_GroinChestHairOrFaceUncovered_Phantom
    {
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (__result && PhantomNudity.Applies(p) && p.apparel != null)
            {
                PhantomNudity.HeadCover(p, out bool hair, out bool face);
                __result = !(hair && face);
            }
        }
    }
}
