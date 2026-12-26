using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public static partial class NeoOrgans
    {
        public static float DrawScale(Pawn pawn)
        {
            Hediff_NeoOrgan organ = First(pawn, o => o.Ext.drawScale != 1f);
            return organ?.Ext.drawScale ?? 1f;
        }

        public static float HitChanceBonus(Pawn pawn)
        {
            return Sum(pawn, o => NeoOrganExtension.At(o.Ext.hitChanceBonusPerLevel, o.Level));
        }

        public static float DeathLineDrop(Pawn pawn)
        {
            return Sum(pawn, o => o.Ext.deathLineDrop);
        }

        public static void Reflect(Pawn initiator, Pawn recipient, InteractionDef intDef)
        {
            if (intDef?.recipientThought == null || First(recipient, o => o.Ext.reflectedInteractions != null && o.Ext.reflectedInteractions.Contains(intDef)) == null)
            {
                return;
            }
            initiator.needs?.mood?.thoughts?.memories?.TryGainMemory(intDef.recipientThought, recipient);
        }
    }

    [HarmonyPatch(typeof(PawnRenderTree), nameof(PawnRenderTree.TryGetMatrix))]
    public static class Patch_TryGetMatrix_NeoOrgans
    {
        [System.ThreadStatic] private static Pawn cachedPawn;
        [System.ThreadStatic] private static int cachedFrame;
        [System.ThreadStatic] private static float cachedScale;

        public static void Postfix(bool __result, PawnDrawParms parms, ref Matrix4x4 matrix)
        {
            if (!__result || parms.pawn == null)
            {
                return;
            }
            int frame = RealTime.frameCount;
            if (cachedPawn != parms.pawn || cachedFrame != frame)
            {
                cachedPawn = parms.pawn;
                cachedFrame = frame;
                cachedScale = NeoOrgans.DrawScale(parms.pawn);
            }
            float scale = cachedScale;
            if (scale == 1f)
            {
                return;
            }
            matrix = parms.matrix * Matrix4x4.Scale(new Vector3(scale, 1f, scale)) * parms.matrix.inverse * matrix;
        }
    }

    [HarmonyPatch(typeof(ShotReport), nameof(ShotReport.HitReportFor))]
    public static class Patch_HitReportFor_NeoOrgans
    {
        private static readonly AccessTools.StructFieldRef<ShotReport, float> factorFromTargetSize =
            AccessTools.StructFieldRefAccess<ShotReport, float>("factorFromTargetSize");

        public static void Postfix(LocalTargetInfo target, ref ShotReport __result)
        {
            if (target.Thing is Pawn pawn)
            {
                float bonus = NeoOrgans.HitChanceBonus(pawn);
                if (bonus != 0f)
                {
                    factorFromTargetSize(ref __result) *= 1f + bonus;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack), "GetNonMissChance")]
    public static class Patch_MeleeNonMiss_NeoOrgans
    {
        public static void Postfix(LocalTargetInfo target, ref float __result)
        {
            if (target.Thing is Pawn pawn)
            {
                float bonus = NeoOrgans.HitChanceBonus(pawn);
                if (bonus != 0f)
                {
                    __result = Mathf.Min(1f, __result * (1f + bonus));
                }
            }
        }
    }

    [HarmonyPatch(typeof(DamageWorker_AddInjury), "GetExactPartFromDamageInfo")]
    public static class Patch_HitPart_NeoOrgans
    {
        public static void Postfix(DamageInfo dinfo, Pawn pawn, ref BodyPartRecord __result)
        {
            if (__result == null || dinfo.Def == null || !dinfo.Def.ExternalViolenceFor(pawn) || !PhantomPath.InHead(__result))
            {
                return;
            }
            if (NeoOrgans.First(pawn, o => o.Ext.headHitsToTorso) != null)
            {
                __result = pawn.RaceProps.body.corePart;
            }
        }
    }

    [HarmonyPatch(typeof(MentalBreaker), nameof(MentalBreaker.TryDoMentalBreak))]
    public static class Patch_TryDoMentalBreak_NeoOrgans
    {
        public static void Prefix(Pawn ___pawn, ref MentalBreakDef breakDef)
        {
            Hediff_NeoOrgan organ = NeoOrgans.First(___pawn, o => o.Ext.forcedMentalBreak != null);
            MentalBreakDef forced = organ?.Ext.forcedMentalBreak;
            if (forced != null && breakDef != forced && forced.Worker.BreakCanOccur(___pawn))
            {
                breakDef = forced;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
    public static class Patch_StartJob_NeoOrgans
    {
        public static bool Prefix(Pawn ___pawn, Job newJob)
        {
            return newJob?.def != JobDefOf.Vomit || NeoOrgans.First(___pawn, o => o.Ext.blocksVomiting) == null;
        }
    }

    [StaticConstructorOnStartup]
    [HarmonyPatch(typeof(MapInterface), nameof(MapInterface.MapInterfaceOnGUI_BeforeMainTabs))]
    public static class Patch_MapInterfaceOnGUI_NeoOrgans
    {
        private static Texture2D dotTex;

        public static void Postfix()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Map map = Find.CurrentMap;
            if (map == null || WorldRendererUtility.WorldRendered)
            {
                return;
            }
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            Hediff_NeoOrgan ear = null;
            for (int i = 0; i < pawns.Count && ear == null; i++)
            {
                if (pawns[i].Faction == Faction.OfPlayer)
                {
                    ear = NeoOrgans.First(pawns[i], o => o.Ext.hearsPawns && o.hearing);
                }
            }
            if (ear == null)
            {
                return;
            }
            if (dotTex == null)
            {
                dotTex = ContentFinder<Texture2D>.Get("UI/Overlays/Circle75Solid");
            }
            float cell = (new Vector3(1f, 0f, 0f).MapToUIPosition() - Vector3.zero.MapToUIPosition()).x;
            float size = Mathf.Max(8f, cell * ear.Ext.hearDotSize);
            Color old = GUI.color;
            GUI.color = ear.Ext.hearDotColor;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (!pawn.Position.Fogged(map) && !pawn.IsHiddenFromPlayer())
                {
                    continue;
                }
                Vector2 at = pawn.DrawPos.MapToUIPosition();
                GUI.DrawTexture(new Rect(at.x - size / 2f, at.y - size / 2f, size, size), dotTex);
            }
            GUI.color = old;
        }
    }

    [HarmonyPatch(typeof(VacuumUtility), nameof(VacuumUtility.PawnVacuumTickInterval))]
    public static class Patch_PawnVacuum_NeoOrgans
    {
        public static void Prefix(Pawn pawn, int delta)
        {
            if (!ModsConfig.OdysseyActive || !pawn.IsHashIntervalTick(60, delta) || !pawn.Spawned
                || !pawn.Map.Biome.inVacuum || !pawn.HarmedByVacuum || !NeoOrgans.HasAny(pawn))
            {
                return;
            }
            if (pawn.Position.GetVacuum(pawn.Map) < 0.5f || pawn.GetStatValue(StatDefOf.VacuumResistance) >= 1f)
            {
                return;
            }
            Hediff_NeoOrgan organ = NeoOrgans.First(pawn, o => !o.Ext.vacuumBubble.NullOrEmpty() && o.Ready);
            HediffDef bubble = organ == null ? null : DefDatabase<HediffDef>.GetNamedSilentFail(organ.Ext.vacuumBubble);
            if (bubble == null || pawn.health.hediffSet.HasHediff(bubble))
            {
                return;
            }
            organ.Use();
            pawn.health.AddHediff(bubble);
            PhantomFx.Puff(pawn);
        }
    }

    public class StatPart_NeoOrganMoveSpeed : StatPart
    {
        private static float Factor(StatRequest req)
        {
            if (!(req.Thing is Pawn pawn) || !NeoOrgans.HasAny(pawn))
            {
                return 1f;
            }
            float factor = 1f;
            float injured = NeoOrgans.Sum(pawn, o => NeoOrganExtension.At(o.Ext.moveSpeedWhenInjuredPerLevel, o.Level));
            if (injured != 0f && (pawn.health.hediffSet.HasHediff<Hediff_Injury>()
                || AnimalBody.Of(pawn)?.Animal?.health.hediffSet.HasHediff<Hediff_Injury>() == true))
            {
                factor *= 1f + injured;
            }
            float perPsyfocus = NeoOrgans.Sum(pawn, o => o.Ext.moveSpeedPerPsyfocus);
            if (perPsyfocus != 0f && pawn.psychicEntropy != null)
            {
                factor *= 1f + perPsyfocus * pawn.psychicEntropy.CurrentPsyfocus;
            }
            return factor;
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            val *= Factor(req);
        }

        public override string ExplanationPart(StatRequest req)
        {
            float factor = Factor(req);
            return factor == 1f ? null : "PLPH_NeoOrgan_MoveSpeed".Translate() + ": x" + factor.ToStringPercent();
        }
    }
}
