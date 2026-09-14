using System.Collections.Generic;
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
            if (recipe.removesHediff != null && UnremovableUtility.IsUnremovable(recipe.removesHediff))
            {
                yield break;
            }
            foreach (BodyPartRecord part in parts)
            {
                yield return part;
            }
        }
    }

    [HarmonyPatch(typeof(Recipe_InstallArtificialBodyPart), nameof(Recipe_InstallArtificialBodyPart.GetPartsToApplyOn))]
    public static class Patch_InstallArtificial_Parts
    {
        public static IEnumerable<BodyPartRecord> Postfix(IEnumerable<BodyPartRecord> parts, Pawn pawn)
        {
            return PhantomSurgery.WithoutUnremovable(parts, pawn);
        }
    }

    [HarmonyPatch(typeof(Recipe_InstallNaturalBodyPart), nameof(Recipe_InstallNaturalBodyPart.GetPartsToApplyOn))]
    public static class Patch_InstallNatural_Parts
    {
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
                if (!JadeLimbUtility.HasUnremovable(pawn, part))
                {
                    yield return part;
                }
            }
        }
    }
}
