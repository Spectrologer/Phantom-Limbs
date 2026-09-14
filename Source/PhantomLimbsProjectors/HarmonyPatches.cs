using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            new Harmony("Hauntologist.PhantomLimbs").PatchAll(typeof(HarmonyPatches).Assembly);
        }
    }

    [HarmonyPatch(typeof(Recipe_RemoveBodyPart), nameof(Recipe_RemoveBodyPart.GetPartsToApplyOn))]
    public static class Patch_RemoveBodyPart_Parts
    {
        public static IEnumerable<BodyPartRecord> Postfix(IEnumerable<BodyPartRecord> parts, Pawn pawn)
        {
            foreach (BodyPartRecord part in parts)
            {
                if (!PhantomSurgery.HasPhantom(pawn, part))
                {
                    yield return part;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Recipe_RemoveImplant), nameof(Recipe_RemoveImplant.GetPartsToApplyOn))]
    public static class Patch_RemoveImplant_Parts
    {
        public static IEnumerable<BodyPartRecord> Postfix(IEnumerable<BodyPartRecord> parts, RecipeDef recipe)
        {
            return recipe.removesHediff != null && UnremovableUtility.IsUnremovable(recipe.removesHediff) ? Enumerable.Empty<BodyPartRecord>() : parts;
        }
    }

    [HarmonyPatch]
    public static class Patch_InstallBodyPart_Parts
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Recipe_InstallArtificialBodyPart), nameof(Recipe_InstallArtificialBodyPart.GetPartsToApplyOn));
            yield return AccessTools.Method(typeof(Recipe_InstallNaturalBodyPart), nameof(Recipe_InstallNaturalBodyPart.GetPartsToApplyOn));
        }

        public static IEnumerable<BodyPartRecord> Postfix(IEnumerable<BodyPartRecord> parts, Pawn pawn)
        {
            return PhantomSurgery.WithoutUnremovable(parts, pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryTransferEquipmentToContainer))]
    public static class Patch_Equipment_TransferToContainer
    {
        public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps eq, ref bool __result)
        {
            CompPhantomWeapon comp = eq?.TryGetComp<CompPhantomWeapon>();
            if (comp == null)
            {
                return true;
            }
            comp.Dissipate(__instance.pawn);
            __result = true;
            return false;
        }
    }

    public static class PhantomSurgery
    {
        public static bool HasPhantom(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].Part == part && PhantomProjection.IsPhantom(hediffs[i].def))
                {
                    return true;
                }
            }
            return false;
        }

        public static IEnumerable<BodyPartRecord> WithoutUnremovable(IEnumerable<BodyPartRecord> parts, Pawn pawn)
        {
            foreach (BodyPartRecord part in parts)
            {
                if (!UnremovableUtility.OnPart(pawn, part))
                {
                    yield return part;
                }
            }
        }
    }
}
