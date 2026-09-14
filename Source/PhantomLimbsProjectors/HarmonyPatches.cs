using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // ---------------------------------------------------------------------------------------
    // The mod's patches. Two jobs:
    //
    //  - Surgery rules. These used to be vanilla worker classes swapped out wholesale in XML
    //    (Recipe_RemoveBodyPart, Recipe_RemoveImplant, the two install workers). That only held
    //    while no other mod replaced the same worker: whoever patched second lost, silently, and
    //    the phantom rules went with them. Postfixes on the vanilla workers coexist with anyone
    //    else's, in any load order.
    //
    //  - Blood for psyfocus. The spend is caught where it happens instead of being inferred from
    //    a psyfocus reading every tick (BloodForPsyfocus.cs).
    // ---------------------------------------------------------------------------------------
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            new Harmony("Hauntologist.PhantomLimbs").PatchAll(typeof(HarmonyPatches).Assembly);
        }
    }

    // A phantom is not a thing you can cut out: parts holding one never reach the surgery list.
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

    // An implant that never comes out offers no surgery at all.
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

    // Installing over a part replaces what is there, which for a jade limb is the one way to get
    // it off. Parts holding something unremovable are closed to both install surgeries.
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

    // A phantom weapon exists only in a hand. Anything that would pocket it (Combat Extended
    // stows the weapon in hand when another is equipped, on "put away", and for opportunistic
    // attacks) makes it dissipate instead. In a pack it could never be dropped: the gear tab
    // won't drop a destroy-on-drop thing from the inventory.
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

    // ---------------------------------------------------------------------------------------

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
