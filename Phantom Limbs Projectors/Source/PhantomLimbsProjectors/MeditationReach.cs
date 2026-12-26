using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PhantomLimbsProjectors
{
    [HarmonyPatch(typeof(MeditationUtility), nameof(MeditationUtility.AllMeditationSpotCandidates))]
    public static class Patch_MeditationSpotCandidates
    {
        public static IEnumerable<LocalTargetInfo> Postfix(IEnumerable<LocalTargetInfo> candidates, Pawn pawn)
        {
            float maxCells = MeditationReach.MaxCells(pawn);
            return maxCells < 0f ? candidates : MeditationReach.InReach(candidates, pawn, maxCells);
        }
    }

    public static class MeditationReach
    {
        private const float StableSeverity = 1f;

        private const float PathSlack = 1.3f;

        private const int MinMeditationTicks = 2500;

        private const float NearbyRadius = 10f;

        public static float MaxCells(Pawn pawn)
        {
            Need_Rest rest = pawn?.needs?.rest;
            if (rest == null || pawn.Map == null || pawn.health?.hediffSet == null || !HasUnstableMovingPhantom(pawn))
            {
                return -1f;
            }
            float travelTicks = TicksUntilVeryTired(pawn, rest) - MinMeditationTicks;
            if (travelTicks <= 0f)
            {
                return 0f;
            }
            return travelTicks / (Mathf.Max(pawn.TicksPerMoveCardinal, 1f) * PathSlack);
        }

        private static bool HasUnstableMovingPhantom(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.Part != null && h.Severity < StableSeverity && PhantomProjection.IsPhantom(h.def) && IsMovingPart(h.Part))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsMovingPart(BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                List<BodyPartTagDef> tags = p.def.tags;
                if (tags != null && (tags.Contains(BodyPartTagDefOf.MovingLimbCore) || tags.Contains(BodyPartTagDefOf.MovingLimbSegment) || tags.Contains(BodyPartTagDefOf.MovingLimbDigit)))
                {
                    return true;
                }
            }
            return false;
        }

        private static float TicksUntilVeryTired(Pawn pawn, Need_Rest rest)
        {
            float perTick = 1.5833333E-05f * pawn.health.hediffSet.RestFallFactor * pawn.GetStatValue(StatDefOf.RestFallRateFactor);
            if (perTick <= 0f)
            {
                return float.MaxValue;
            }
            float level = rest.CurLevel;
            float ticks = 0f;
            if (level > Need_Rest.ThreshTired)
            {
                ticks += (level - Need_Rest.ThreshTired) / perTick;
                level = Need_Rest.ThreshTired;
            }
            if (level > Need_Rest.ThreshVeryTired)
            {
                ticks += (level - Need_Rest.ThreshVeryTired) / (perTick * 0.7f);
            }
            return ticks;
        }

        private static bool Within(Pawn pawn, IntVec3 cell, float maxCells)
        {
            return cell.InHorDistOf(pawn.Position, maxCells);
        }

        public static IEnumerable<LocalTargetInfo> InReach(IEnumerable<LocalTargetInfo> candidates, Pawn pawn, float maxCells)
        {
            bool any = false;
            foreach (LocalTargetInfo candidate in candidates)
            {
                if (Within(pawn, candidate.Cell, maxCells))
                {
                    any = true;
                    yield return candidate;
                }
            }
            if (any || maxCells <= 0f)
            {
                yield break;
            }

            List<Thing> foci = pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.MeditationFocus);
            for (int i = 0; i < foci.Count; i++)
            {
                Thing focus = foci[i];
                if (focus.def == ThingDefOf.Wall || !Within(pawn, focus.Position, maxCells))
                {
                    continue;
                }
                Room room = focus.GetRoom();
                if ((room == null || MeditationUtility.CanUseRoomToMeditate(room, pawn)) && focus.GetStatValueForPawn(StatDefOf.MeditationFocusStrength, pawn) > 0f)
                {
                    LocalTargetInfo spot = MeditationUtility.MeditationSpotForFocus(focus, pawn);
                    if (spot.IsValid && Within(pawn, spot.Cell, maxCells))
                    {
                        yield return spot;
                    }
                }
            }

            IntVec3 nearby = RCellFinder.RandomWanderDestFor(pawn, pawn.Position, Mathf.Min(NearbyRadius, maxCells), delegate (Pawn p, IntVec3 c, IntVec3 r)
            {
                if (!c.Standable(p.Map) || c.GetDoor(p.Map) != null || !p.CanReserveAndReach(c, PathEndMode.OnCell, p.NormalMaxDanger()))
                {
                    return false;
                }
                Room cellRoom = c.GetRoom(p.Map);
                return cellRoom == null || MeditationUtility.CanUseRoomToMeditate(cellRoom, p);
            }, pawn.NormalMaxDanger());
            if (nearby.IsValid)
            {
                yield return nearby;
            }
        }
    }
}
