using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    public static class HostBlood
    {
        private const int Interval = 60;
        private const float LossPerBleed = 0.001f;
        private const float Recovery = 0.00033333333f;
        private const float MinBleed = 0.1f;

        public static bool CanBleed(Pawn animal) => animal?.health != null && animal.RaceProps.IsFlesh && animal.RaceProps.BloodDef != null;

        public static float BleedRate(Pawn animal)
        {
            if (!CanBleed(animal))
            {
                return 0f;
            }
            int clot = Hediff_AnimalBody.Settings?.hostClotTicks ?? 2500;
            int now = Find.TickManager.TicksGame;
            List<Hediff> hediffs = animal.health.hediffSet.hediffs;
            float factor = 1f;
            float total = 0f;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.CurStage != null)
                {
                    factor *= h.CurStage.totalBleedFactor;
                }
                if (!(h is Hediff_Injury injury) || injury.IsTended() || injury.IsPermanent() || now - injury.tickAdded >= clot)
                {
                    continue;
                }
                BodyPartRecord part = injury.Part;
                if (part != null)
                {
                    if (part.def.IsSolid(part, hediffs))
                    {
                        continue;
                    }
                    Hediff added = animal.health.hediffSet.GetDirectlyAddedPartFor(part);
                    if (added != null && !added.def.organicAddedBodypart)
                    {
                        continue;
                    }
                }
                float rate = injury.Severity * injury.def.injuryProps.bleedRate * animal.RaceProps.bleedRateFactor;
                total += part != null ? rate * part.def.bleedRate : rate;
            }
            return total * factor / animal.HealthScale;
        }

        public static Hediff BloodLoss(Pawn animal) => animal?.health?.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);

        public static bool BledOut(Pawn animal) => (BloodLoss(animal)?.Severity ?? 0f) >= 1f;

        public static void Lose(Pawn animal, float damage)
        {
            if (!CanBleed(animal) || damage <= 0f)
            {
                return;
            }
            float per = Hediff_AnimalBody.Settings?.hostBloodLossPerDamage ?? 0.01f;
            AddLoss(animal, damage * per / animal.HealthScale);
        }

        private static Hediff AddLoss(Pawn animal, float severity)
        {
            Hediff loss = BloodLoss(animal);
            if (loss == null)
            {
                loss = HediffMaker.MakeHediff(HediffDefOf.BloodLoss, animal);
                loss.Severity = 0f;
                animal.health.AddHediff(loss);
            }
            loss.Severity += severity;
            return loss;
        }

        public static int TicksToBleedOut(Pawn animal)
        {
            float rate = BleedRate(animal);
            if (rate < MinBleed)
            {
                return -1;
            }
            float left = 1f - (BloodLoss(animal)?.Severity ?? 0f);
            return Mathf.CeilToInt(left / (rate * LossPerBleed) * Interval);
        }

        private static void TendPassively(Pawn pawn, Pawn animal)
        {
            AnimalBodyExtension ext = Hediff_AnimalBody.Settings;
            Pawn_PsychicEntropyTracker entropy = pawn.psychicEntropy;
            if (ext == null || entropy == null || PhantomLimbsProjectors.HediffComp_PhantomProjector.For(pawn)?.regenerate != true)
            {
                return;
            }
            int now = Find.TickManager.TicksGame;
            List<Hediff> hediffs = animal.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_Injury injury) || !injury.def.tendable || injury.IsTended() || injury.IsPermanent()
                    || injury.Severity <= 0f || now - injury.tickAdded < ext.hostTendDelayTicks)
                {
                    continue;
                }
                if (ext.hostTendPsyfocus > 0f)
                {
                    if (entropy.CurrentPsyfocus < ext.hostTendPsyfocus)
                    {
                        return;
                    }
                    entropy.OffsetPsyfocusDirectly(-ext.hostTendPsyfocus);
                }
                injury.Tended(ext.hostTendQuality, ext.hostTendQuality);
            }
        }

        public static void Tick(Hediff_AnimalBody body, int delta)
        {
            Pawn pawn = body.pawn;
            Pawn animal = body.Animal;
            if (body.destroyed || animal == null || pawn.Dead || !pawn.IsHashIntervalTick(Interval, delta) || !CanBleed(animal))
            {
                return;
            }
            TendPassively(pawn, animal);
            float rate = BleedRate(animal);
            Hediff loss = BloodLoss(animal);
            if (rate >= MinBleed)
            {
                loss = AddLoss(animal, rate * LossPerBleed);
                if (pawn.Spawned && Rand.Chance(rate * 0.3f))
                {
                    FilthMaker.TryMakeFilth(pawn.Position, pawn.Map, animal.RaceProps.BloodDef);
                }
            }
            else if (loss != null)
            {
                loss.Severity -= Recovery;
                if (loss.Severity <= 0f)
                {
                    animal.health.RemoveHediff(loss);
                    loss = null;
                }
            }
            if (loss != null && loss.Severity >= 1f && !pawn.Dead)
            {
                body.destroyed = true;
                Patch_PostApplyDamage_AnimalBody.Eject(pawn, body, null);
            }
        }
    }
}
