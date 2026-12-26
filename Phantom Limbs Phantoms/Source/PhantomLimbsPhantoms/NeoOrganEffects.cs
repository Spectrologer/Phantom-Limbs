using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public static partial class NeoOrgans
    {
        public static void Overhear(Pawn speaker, Pawn listener)
        {
            Map map = speaker.MapHeld;
            if (map == null || speaker.relations == null)
            {
                return;
            }
            foreach (Pawn ear in map.mapPawns.FreeColonistsSpawned)
            {
                if (ear == speaker || ear == listener)
                {
                    continue;
                }
                Hediff_NeoOrgan organ = First(ear, o => o.Ext.overheardThought != null && o.hearing);
                if (organ == null || speaker.relations.OpinionOf(ear) >= 0 || !Rand.Chance(organ.Ext.overheardChance))
                {
                    continue;
                }
                bool bounces = First(ear, o => o.Ext.reflectedInteractions != null) != null;
                Pawn to = bounces ? speaker : ear;
                to.needs?.mood?.thoughts?.memories?.TryGainMemory(organ.Ext.overheardThought, bounces ? ear : speaker);
            }
        }

        public static Hediff_NeoOrgan Lung(Pawn pawn)
        {
            return First(pawn, o => !o.Ext.psyfocusStoragePerLevel.NullOrEmpty());
        }

        public static float LungCapacity(Hediff_NeoOrgan lung)
        {
            return NeoOrganExtension.At(lung.Ext.psyfocusStoragePerLevel, lung.Level);
        }
    }

    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.GainPsyfocus_NewTemp))]
    public static class Patch_GainPsyfocus_NeoOrgans
    {
        public static void Prefix(Pawn ___pawn, float ___currentPsyfocus, int delta, Thing focus)
        {
            Hediff_NeoOrgan lung = NeoOrgans.Lung(___pawn);
            if (lung == null)
            {
                return;
            }
            float overflow = ___currentPsyfocus + MeditationUtility.PsyfocusGainPerTick(___pawn, focus) * delta - 1f;
            if (overflow > 0f)
            {
                lung.stored = Mathf.Min(NeoOrgans.LungCapacity(lung), lung.stored + overflow);
            }
        }
    }

    public class CompProperties_AbilityJadeLung : CompProperties_AbilityEffect
    {
        public int ventCooldownTicks = 7500;

        public CompProperties_AbilityJadeLung()
        {
            compClass = typeof(CompAbilityEffect_JadeLung);
        }
    }

    public class CompAbilityEffect_JadeLung : CompAbilityEffect
    {
        public new CompProperties_AbilityJadeLung Props => (CompProperties_AbilityJadeLung)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn_PsychicEntropyTracker psy = parent.pawn.psychicEntropy;
            Hediff_NeoOrgan lung = NeoOrgans.Lung(parent.pawn);
            if (psy == null || lung == null)
            {
                return;
            }
            if (lung.stored > 0f)
            {
                float give = Mathf.Min(lung.stored, 1f - psy.CurrentPsyfocus);
                psy.OffsetPsyfocusDirectly(give);
                lung.stored -= give;
            }
            else
            {
                psy.RemoveAllEntropy();
                parent.StartCooldown(Props.ventCooldownTicks);
            }
            PhantomFx.Puff(parent.pawn);
        }

        public override bool GizmoDisabled(out string reason)
        {
            Pawn_PsychicEntropyTracker psy = parent.pawn.psychicEntropy;
            Hediff_NeoOrgan lung = NeoOrgans.Lung(parent.pawn);
            reason = null;
            if (psy == null || lung == null)
            {
                return true;
            }
            if (lung.stored > 0f && psy.CurrentPsyfocus >= 1f)
            {
                reason = "PLPH_JadeLung_PsyfocusFull".Translate();
            }
            else if (lung.stored <= 0f && (parent.CooldownTicksRemaining > 0 || psy.EntropyValue <= 0f))
            {
                reason = parent.CooldownTicksRemaining > 0
                    ? "PLPH_NeoOrgan_ReadyIn".Translate(parent.CooldownTicksRemaining.ToStringTicksToPeriod())
                    : "PLPH_JadeLung_NoHeat".Translate();
            }
            return reason != null;
        }
    }

    public class ThoughtExtension_NeoOrganAge : DefModExtension
    {
        public float daysPerStage = 2.5f;
    }

    public class ThoughtWorker_NeoOrganAge : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            Hediff organ = def.hediff == null ? null : p.health?.hediffSet?.GetFirstHediffOfDef(def.hediff);
            float perStage = def.GetModExtension<ThoughtExtension_NeoOrganAge>()?.daysPerStage ?? 2.5f;
            int stage = organ == null ? -1 : Mathf.FloorToInt(organ.ageTicks / 60000f / perStage) - 1;
            return stage < 0 ? ThoughtState.Inactive : ThoughtState.ActiveAtStage(Mathf.Min(stage, def.stages.Count - 1));
        }
    }

    [HarmonyPatch(typeof(MemoryThoughtHandler), nameof(MemoryThoughtHandler.TryGainMemory), new[] { typeof(Thought_Memory), typeof(Pawn) })]
    public static class Patch_TryGainMemory_NeoOrgans
    {
        public static bool Prefix(MemoryThoughtHandler __instance, Thought_Memory newThought, Pawn otherPawn)
        {
            Pawn pawn = __instance.pawn;
            if (otherPawn == null || otherPawn == pawn || otherPawn.MapHeld != pawn.MapHeld
                || NeoOrgans.First(otherPawn, o => o.Ext.preventsNegativeThoughts) == null)
            {
                return true;
            }
            List<ThoughtStage> stages = newThought.def.stages;
            ThoughtStage stage = stages.NullOrEmpty() ? null : stages[Mathf.Clamp(newThought.CurStageIndex, 0, stages.Count - 1)];
            bool negative = stage != null && (stage.baseMoodEffect < 0f || stage.baseOpinionOffset < 0f)
                || newThought is Thought_MemorySocial social && social.opinionOffset < 0f;
            return !negative;
        }
    }

    [HarmonyPatch(typeof(Pawn_AgeTracker), nameof(Pawn_AgeTracker.AgeTickInterval))]
    public static class Patch_AgeTick_NeoOrgans
    {
        public static bool Prefix(Pawn ___pawn)
        {
            return NeoOrgans.First(___pawn, o => o.Ext.stopsAging) == null;
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    public static class Patch_TakeDamage_NeoOrgans
    {
        private static float Bonus(Pawn pawn)
        {
            return NeoOrgans.Sum(pawn, o => NeoOrganExtension.At(o.Ext.mechCombatPerLevel, o.Level));
        }

        public static void Prefix(Thing __instance, ref DamageInfo dinfo)
        {
            if (!(__instance is Pawn target) || !(dinfo.Instigator is Pawn attacker))
            {
                return;
            }
            if (target.RaceProps.IsMechanoid && NeoOrgans.HasAny(attacker))
            {
                dinfo.SetAmount(dinfo.Amount * (1f + Bonus(attacker)));
            }
            else if (attacker.RaceProps.IsMechanoid && NeoOrgans.HasAny(target))
            {
                dinfo.SetAmount(dinfo.Amount * Mathf.Max(0f, 1f - Bonus(target)));
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new[] { typeof(Pawn), typeof(IntVec3) })]
    public static class Patch_PathCost_NeoOrgans
    {
        public static void Postfix(Pawn pawn, IntVec3 c, ref float __result)
        {
            if (!NeoOrgans.HasAny(pawn) || pawn.Map == null)
            {
                return;
            }
            TerrainDef terrain = c.GetTerrain(pawn.Map);
            if (terrain == null || !terrain.IsWater)
            {
                return;
            }
            Hediff_NeoOrgan organ = NeoOrgans.First(pawn, o => o.Ext.waterPathCostFactor < 1f);
            if (organ != null)
            {
                __result = Mathf.Max(1f, __result - terrain.pathCost * (1f - organ.Ext.waterPathCostFactor));
            }
        }
    }
}
