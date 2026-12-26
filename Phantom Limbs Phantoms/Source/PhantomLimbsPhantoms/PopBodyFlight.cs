using System.Collections.Concurrent;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class PopBodyFlyerExtension : DefModExtension
    {
        public float bloodTrailChance = 0.6f;

        public int hiddenAfterLandingTicks = 180;
        public int flickerTicks = 60;
    }

    public class PopBodyFlyer : PawnFlyer, IThingHolderWithDrawnPawn
    {
        private IntVec3 lastCell = IntVec3.Invalid;

        private static readonly ConcurrentDictionary<Pawn, int> Landed = new ConcurrentDictionary<Pawn, int>();

        public static void ClearState() => Landed.Clear();

        private static PopBodyFlyerExtension settings;

        private static PopBodyFlyerExtension Settings => settings ?? (settings =
            PLPHDefOf.PLPH_PopBodyFlyer?.GetModExtension<PopBodyFlyerExtension>() ?? new PopBodyFlyerExtension());

        private static int HiddenTicks => Settings.hiddenAfterLandingTicks;

        private static int FlickerTicks => Settings.flickerTicks;

        public static bool HeadOnly(Pawn pawn)
        {
            if (pawn == null)
            {
                return false;
            }
            if (pawn.ParentHolder is PopBodyFlyer || pawn.Dead && PhantomBody.HasBody(pawn) || FloatingThrone.Has(pawn))
            {
                return true;
            }
            if (!Landed.IsEmpty && Landed.TryGetValue(pawn, out int landedTick) && HiddenAfterLanding(landedTick))
            {
                return true;
            }
            return PedestalRest.BodyHidden(pawn) || AnimalBody.FlickerHidden(pawn);
        }

        private static bool HiddenAfterLanding(int landedTick)
        {
            int since = Find.TickManager.TicksGame - landedTick;
            if (since < HiddenTicks)
            {
                return true;
            }
            int into = since - HiddenTicks;
            if (into >= FlickerTicks)
            {
                return false;
            }
            float hiddenShare = 0.66f * (1f - (float)into / FlickerTicks);
            return (into % 4) < 4f * hiddenShare;
        }

        protected override void RespawnPawn()
        {
            Pawn pawn = FlyingPawn;
            base.RespawnPawn();
            if (pawn == null)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            foreach (Pawn old in Landed.Keys)
            {
                if (now - Landed[old] > HiddenTicks + FlickerTicks)
                {
                    Landed.TryRemove(old, out _);
                }
            }
            Landed[pawn] = now;

            HediffDef landing = PLPHDefOf.PLPH_PopBodyLanding;
            if (landing != null && !pawn.Dead)
            {
                Hediff hediff = pawn.health.AddHediff(landing);
                HediffComp_Disappears disappears = hediff?.TryGetComp<HediffComp_Disappears>();
                if (disappears != null)
                {
                    disappears.ticksToDisappear = HiddenTicks + FlickerTicks;
                }
            }
        }

        public float HeldPawnDrawPos_Y => def.Altitude;

        public float HeldPawnBodyAngle => (DestinationPos - startVec).AngleFlat();

        public PawnPosture HeldPawnPosture => PawnPosture.LayingOnGroundNormal;

        protected override void TickInterval(int delta)
        {
            if (Spawned && ticksFlightTime > 0)
            {
                float t = def.pawnFlyer.Worker.AdjustedProgress(Mathf.Clamp01((float)ticksFlying / ticksFlightTime));
                IntVec3 cell = Vector3.Lerp(startVec, DestinationPos, t).ToIntVec3();
                if (cell != lastCell)
                {
                    lastCell = cell;
                    float chance = def.GetModExtension<PopBodyFlyerExtension>()?.bloodTrailChance ?? 0f;
                    if (cell.InBounds(Map) && cell.Standable(Map) && Rand.Chance(chance))
                    {
                        FilthMaker.TryMakeFilth(cell, Map, ThingDefOf.Filth_Blood);
                    }
                }
            }
            base.TickInterval(delta);
        }
    }

    [HarmonyPatch(typeof(Pawn_DrawTracker), nameof(Pawn_DrawTracker.DrawPos), MethodType.Getter)]
    public static class Patch_DrawPos_PopBodyShake
    {
        private const float MinShake = 0.03f;
        private const float MaxShake = 0.12f;

        public static void Postfix(Pawn ___pawn, ref Vector3 __result)
        {
            if (!(___pawn.stances?.curStance is Stance_Warmup warmup) || !(warmup.verb is Verb_PopBody verb))
            {
                return;
            }
            float total = verb.verbProps.warmupTime.SecondsToTicks();
            float progress = total <= 0f ? 1f : Mathf.Clamp01(1f - warmup.ticksLeft / total);
            float amount = Mathf.Lerp(MinShake, MaxShake, progress);
            float time = Time.realtimeSinceStartup * 40f;
            __result.x += (Mathf.PerlinNoise(time, 0.5f) - 0.5f) * 2f * amount;
            __result.z += (Mathf.PerlinNoise(0.5f, time) - 0.5f) * 2f * amount;
        }
    }

    [HarmonyPatch]
    public static class Patch_GetDrawParms_PopBodyHeadOnly
    {
        private static System.Reflection.MethodBase Target => AccessTools.Method(typeof(PawnRenderer), "GetDrawParms");

        public static bool Prepare() => Target != null;

        public static System.Reflection.MethodBase TargetMethod() => Target;

        public static void Postfix(ref PawnDrawParms __result)
        {
            Pawn pawn = __result.pawn;
            if (!PhantomPath.HasPhantomPath(pawn))
            {
                return;
            }
            if (!__result.flags.FlagSet(PawnRenderFlags.Portrait))
            {
                Building_ThronePedestal pedestal = PedestalRest.PedestalOf(pawn);
                if (pedestal != null)
                {
                    ThronePedestalExtension rest = PedestalRest.Settings;
                    Vector3 head = pedestal.DrawPos + (FloatingThrone.Has(pawn) ? rest.thronedHeadOffset : rest.headOffset);
                    Vector3 root = head - pawn.Drawer.renderer.BaseHeadOffsetAt(Rot4.South) + pawn.ageTracker.CurLifeStage.bodyDrawOffset;
                    root.y = AltitudeLayer.Pawn.AltitudeFor();
                    __result.matrix = Matrix4x4.TRS(root, Quaternion.identity, Vector3.one);
                    __result.facing = Rot4.South;
                    __result.posture = PawnPosture.Standing;
                    __result.bed = null;
                }
                else if (FloatingThrone.Has(pawn) && !pawn.Dead)
                {
                    bool lying = __result.posture != PawnPosture.Standing && pawn.CurrentBed() == null;
                    float drop = FloatingThrone.RestDrop(pawn, lying);
                    if (lying)
                    {
                        Vector3 root = pawn.DrawPos + pawn.ageTracker.CurLifeStage.bodyDrawOffset;
                        root.y = __result.matrix.GetColumn(3).y;
                        root.z -= drop;
                        float angle = pawn.Downed ? FloatingThrone.DownedWobble(pawn) : 0f;
                        __result.matrix = Matrix4x4.TRS(root, Quaternion.AngleAxis(angle, Vector3.up), Vector3.one);
                        __result.posture = PawnPosture.Standing;
                        if (!__result.facing.IsHorizontal && __result.facing != Rot4.South)
                        {
                            __result.facing = Rot4.South;
                        }
                    }
                    else
                    {
                        __result.matrix = Matrix4x4.Translate(new Vector3(0f, 0f, FloatingThrone.HoverOffset(pawn) - drop)) * __result.matrix;
                    }
                }
            }
            if (PopBodyFlyer.HeadOnly(pawn))
            {
                __result.flags |= PawnRenderFlags.NoBody;
                if (PedestalRest.PedestalOf(pawn) != null)
                {
                    __result.flags &= ~PawnRenderFlags.Headgear;
                }
                else if (!FloatingThrone.Has(pawn))
                {
                    __result.flags &= ~PawnRenderFlags.Clothes;
                }
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_PreRenderResults_PopBodyNoCache
    {
        private static System.Reflection.MethodBase Target => AccessTools.Method(typeof(PawnRenderer), "ParallelGetPreRenderResults");

        public static bool Prepare() => Target != null;

        public static System.Reflection.MethodBase TargetMethod() => Target;

        public static void Prefix(Pawn ___pawn, ref bool disableCache)
        {
            if (disableCache || !PhantomPath.HasPhantomPath(___pawn))
            {
                return;
            }
            if (OverclockCorpse.Flashing(___pawn))
            {
                disableCache = true;
                return;
            }
            if (PopBodyFlyer.HeadOnly(___pawn) || PedestalRest.PedestalOf(___pawn) != null
                || (PhantomBody.HasBody(___pawn) && !AnimalBody.Has(___pawn) && (PhantomBodyArt.PathFor(___pawn) == null || PhantomBody.Ext?.artNoise == true)))
            {
                disableCache = true;
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderNode), nameof(PawnRenderNode.AppendRequests))]
    public static class Patch_AppendRequests_HeadOnlyBody
    {
        public static bool Prefix(PawnRenderNode __instance, PawnDrawParms parms, List<PawnGraphicDrawRequest> requests)
        {
            if (!(__instance.Worker is PawnRenderNodeWorker_Body) || !parms.flags.FlagSet(PawnRenderFlags.NoBody)
                || __instance.children.NullOrEmpty() || !PopBodyFlyer.HeadOnly(parms.pawn))
            {
                return true;
            }
            foreach (PawnRenderNode child in __instance.children)
            {
                BodyPartRecord part = child.hediff?.Part;
                bool shown = part != null ? PhantomPath.InHead(part) : child is PawnRenderNode_FloatingThrone;
                if (shown && child.Worker.CanDrawNow(child, parms))
                {
                    child.AppendRequests(parms, requests);
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker_Body), nameof(PawnRenderNodeWorker_Body.CanDrawNow))]
    public static class Patch_BodyCanDraw_HeadOnly
    {
        public static void Postfix(PawnDrawParms parms, ref bool __result)
        {
            if (!__result && !parms.Portrait && parms.flags.FlagSet(PawnRenderFlags.NoBody) && PopBodyFlyer.HeadOnly(parms.pawn))
            {
                __result = true;
            }
        }
    }
}
