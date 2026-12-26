using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PhantomLimbsPhantoms
{
    public static class ThroneLife
    {
        public static FloatingThroneExtension Ext => PLPHDefOf.PLPH_FloatingThroneInstalled?.GetModExtension<FloatingThroneExtension>();

        public static void PassiveMeditation(Pawn pawn, int ticks)
        {
            FloatingThroneExtension ext = Ext;
            if (ext == null || ext.passiveMeditationFactor <= 0f || pawn.psychicEntropy == null || !pawn.HasPsylink
                || !pawn.Awake() || pawn.Downed || pawn.jobs?.curDriver is JobDriver_Meditate)
            {
                return;
            }
            pawn.psychicEntropy.OffsetPsyfocusDirectly(MeditationUtility.PsyfocusGainPerTick(pawn) * ticks * ext.passiveMeditationFactor);
        }

        public static bool TryFindTableSpot(Pawn pawn, Thing ingestible, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            float radius = ingestible.def?.ingestible?.chairSearchRadius ?? 0f;
            if (ingestible is Building_NutrientPasteDispenser dispenser && dispenser.DispensableDef?.ingestible != null)
            {
                radius = dispenser.DispensableDef.ingestible.chairSearchRadius;
            }
            if (radius <= 0f || !pawn.Spawned)
            {
                return false;
            }
            IntVec3 found = IntVec3.Invalid;
            Thing table = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForGroup(ThingRequestGroup.BuildingArtificial),
                PathEndMode.Touch, TraverseParms.For(pawn), radius, t =>
                {
                    if (t.def.surfaceType != SurfaceType.Eat || t.IsForbidden(pawn) || !t.IsSociallyProper(pawn) || t.IsBurning() || t.HostileTo(pawn)
                        || (pawn.IsColonist && t.Position.Fogged(t.Map)))
                    {
                        return false;
                    }
                    foreach (IntVec3 c in GenAdj.CellsAdjacentCardinal(t))
                    {
                        if (c.InBounds(t.Map) && c.Standable(t.Map) && c.GetDangerFor(pawn, t.Map) == Danger.None && pawn.CanReserveSittableOrSpot(c)
                            && pawn.CanReach(c, PathEndMode.OnCell, Danger.Some))
                        {
                            found = c;
                            return true;
                        }
                    }
                    return false;
                });
            if (table == null || !found.IsValid)
            {
                return false;
            }
            cell = found;
            return true;
        }
    }

    [HarmonyPatch(typeof(Need_Comfort), nameof(Need_Comfort.CurInstantLevel), MethodType.Getter)]
    public static class Patch_Comfort_Throne
    {
        public static void Postfix(Pawn ___pawn, ref float __result)
        {
            if (___pawn == null || !___pawn.Awake() || ___pawn.InBed())
            {
                return;
            }
            Hediff_FloatingThrone throne = FloatingThrone.Of(___pawn);
            if (throne != null)
            {
                float comfort = Mathf.Clamp01(throne.Comfort);
                if (comfort > __result)
                {
                    __result = comfort;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Toils_Ingest), nameof(Toils_Ingest.TryFindChairOrSpot))]
    public static class Patch_ChairOrSpot_Throne
    {
        public static bool Prefix(Pawn pawn, Thing ingestible, ref IntVec3 cell, ref bool __result)
        {
            if (!FloatingThrone.Has(pawn) || !ThroneLife.TryFindTableSpot(pawn, ingestible, out IntVec3 spot))
            {
                return true;
            }
            cell = spot;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(MeditationUtility), nameof(MeditationUtility.FindMeditationSpot))]
    public static class Patch_MeditationSpot_Throne
    {
        public static void Postfix(Pawn pawn, ref MeditationSpotAndFocus __result)
        {
            if (!FloatingThrone.Has(pawn) || !pawn.Spawned)
            {
                return;
            }
            IntVec3 here = pawn.Position;
            if (!here.Standable(pawn.Map) || here.IsForbidden(pawn) || !MeditationUtility.SafeEnvironmentalConditions(pawn, here, pawn.Map))
            {
                return;
            }
            __result = new MeditationSpotAndFocus(here, MeditationUtility.BestFocusAt(here, pawn));
        }
    }

    [HarmonyPatch(typeof(Verb), nameof(Verb.IsStillUsableBy))]
    public static class Patch_VerbUsable_ThroneHeadOnly
    {
        private static readonly string[] HeadGroups = { "HeadAttackTool", "Teeth", "FullHead", "UpperHead", "Mouth" };

        public static void Postfix(Verb __instance, Pawn pawn, ref bool __result)
        {
            if (!__result || __instance.EquipmentSource != null || !(FloatingThrone.Has(pawn) || AnimalBody.Has(pawn)))
            {
                return;
            }
            if (AnimalBody.Has(pawn))
            {
                if (!(__instance.DirectOwner is HediffComp_AnimalVerbs))
                {
                    __result = false;
                }
                return;
            }
            Hediff source = __instance.HediffCompSource?.parent;
            if (source != null)
            {
                if (source.Part != null && !PhantomPath.InHead(source.Part))
                {
                    __result = false;
                }
                return;
            }
            BodyPartGroupDef group = __instance.tool?.linkedBodyPartsGroup;
            if (group != null && System.Array.IndexOf(HeadGroups, group.defName) < 0)
            {
                __result = false;
            }
        }
    }
}
