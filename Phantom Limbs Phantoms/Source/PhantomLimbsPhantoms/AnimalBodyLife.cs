using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    [HarmonyPatch(typeof(MeditationUtility), nameof(MeditationUtility.CanMeditateNow))]
    public static class Patch_CanMeditate_AnimalBody
    {
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result || !AnimalBody.Has(pawn))
            {
                return;
            }
            __result = (pawn.needs?.rest == null || pawn.needs.rest.CurCategory < RestCategory.VeryTired)
                && (pawn.needs?.food == null || !pawn.needs.food.Starving)
                && !pawn.Downed && pawn.Awake();
        }
    }

    public static class AnimalBodyLife
    {
        public static RaceProperties Diet(Pawn pawn)
        {
            Pawn animal = AnimalBody.Of(pawn)?.Animal;
            return animal != null && !animal.RaceProps.IsMechanoid ? animal.RaceProps : null;
        }

        public static bool IsToxin(HediffDef def)
        {
            return def == HediffDefOf.ToxicBuildup || def.defName.Contains("Tox") || def.defName.Contains("LungRot");
        }

        public static bool Absorbed(HediffDef def)
        {
            return def == HediffDefOf.Hypothermia || def == HediffDefOf.Heatstroke || (def.makesSickThought && !IsToxin(def));
        }

        public static void ApplyToxins(Pawn pawn, DamageInfo dinfo)
        {
            DamageDef def = dinfo.Def;
            if (def?.additionalHediffs == null || dinfo.Amount <= 0f
                || !def.applyAdditionalHediffsIfHuntingForFood && dinfo.Instigator is Pawn hunter && hunter.CurJob?.def == JobDefOf.PredatorHunt)
            {
                return;
            }
            foreach (DamageDefAdditionalHediff spec in def.additionalHediffs)
            {
                if (spec.hediff == null || !IsToxin(spec.hediff))
                {
                    continue;
                }
                float severity = spec.severityFixed <= 0f ? dinfo.Amount * spec.severityPerDamageDealt : spec.severityFixed;
                if (spec.victimSeverityScalingByInvBodySize)
                {
                    severity /= pawn.BodySize;
                }
                if (spec.victimSeverityScaling != null)
                {
                    float stat = pawn.GetStatValue(spec.victimSeverityScaling);
                    severity *= spec.inverseStatScaling ? Mathf.Max(1f - stat, 0f) : stat;
                }
                if (severity > 0f)
                {
                    HealthUtility.AdjustSeverity(pawn, spec.hediff, severity);
                }
            }
        }
    }

    public class StatPart_AnimalBodyTemperature : StatPart
    {
        private static Pawn Animal(StatRequest req) => req.Thing is Pawn pawn ? AnimalBody.Of(pawn)?.Animal : null;

        private float Shift(StatRequest req, Pawn animal)
        {
            return animal.GetStatValue(parentStat) - req.Thing.def.GetStatValueAbstract(parentStat);
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            Pawn animal = Animal(req);
            if (animal != null && parentStat != null)
            {
                val += Shift(req, animal);
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            Pawn animal = Animal(req);
            if (animal != null && parentStat != null)
            {
                return "PLPH_AnimalBody_TemperaturePart".Translate(animal.KindLabel) + ": " + Shift(req, animal).ToStringTemperatureOffset();
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff), new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class Patch_AddHediff_AnimalBody
    {
        public static bool Prefix(Hediff hediff, Pawn ___pawn)
        {
            return hediff?.def == null || !AnimalBodyLife.Absorbed(hediff.def) || !AnimalBody.Has(___pawn);
        }
    }
}
