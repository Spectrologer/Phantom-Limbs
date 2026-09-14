using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace PhantomLimbsProjectors
{
    // The projector implant. Every tick interval it projects phantom limbs over missing
    // arms/legs (and, for phantom-blood pawns, phantom body parts over missing vital parts),
    // keeps the death-preventing anchor in step with psyfocus, scales every phantom's strength
    // from psyfocus and psychic sensitivity, and regenerates injuries on them.
    public class HediffComp_PhantomProjector : HediffComp
    {
        // Recovery latch: set when non-vital phantoms fade out, cleared once psyfocus would put
        // them back at the release severity. Holds them at 0% in between.
        private bool recovering;

        // Player toggle: whether phantoms knit their injuries back (costs neural heat).
        public bool regenerate = true;

        public HediffCompProperties_PhantomProjector Props => (HediffCompProperties_PhantomProjector)props;

        public bool Recovering => recovering;

        public static HediffComp_PhantomProjector For(Pawn pawn)
        {
            return (pawn.health?.hediffSet?.GetFirstHediffOfDef(PLPDefOf.PLP_Projector) as HediffWithComps)?.TryGetComp<HediffComp_PhantomProjector>();
        }

        // Grown by the inborn psy projector gene rather than implanted: it goes when the gene does,
        // and that takes nothing else with it.
        public bool inborn;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref recovering, "recovering", defaultValue: false);
            Scribe_Values.Look(ref regenerate, "regenerate", defaultValue: true);
            Scribe_Values.Look(ref inborn, "inborn", defaultValue: false);
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            if (!Pawn.IsHashIntervalTick(Props.tickInterval, delta))
            {
                return;
            }
            if (Pawn.Dead || Pawn.health?.hediffSet == null)
            {
                return;
            }

            JadeGauntlets.Update(Pawn);
            CompPhantomWeapon.DissipatePocketed(Pawn);

            PhantomProjection.ProjectLimbs(Pawn, Props.projectableParts, PLPDefOf.PLP_Manifestation);
            PhantomProjection.ProjectMapped(Pawn, Props.minorParts);
            // The Projector's trick: phantoms over prosthetics. Overlays that are no longer
            // allowed remove themselves.
            if (PhantomProjection.CanOverlay(Pawn, Props))
            {
                PhantomProjection.OverlayProsthetics(Pawn, Props);
            }
            PhantomWeaponOverlay.Update(Pawn, Props);
            PhantomProjection.RestingRegen(Pawn, Props.restingPsyfocusPerDay, Props.downedPsyfocusPerDay, Props.tickInterval);
            PhantomProjection.DrainForBleeding(Pawn, Props.psyfocusPerBleedRate);

            PhantomProjection.Status status = PhantomProjection.GetStatus(Pawn, Props.minSeverity, Props.maxSeverity);
            UpdateRecovery(status);
            PhantomProjection.Scale(Pawn, status, recovering);
            if (regenerate)
            {
                PhantomProjection.Regenerate(Pawn, Props.regenPerInterval, Props.neuralHeatPerSeverityHealed, Props.psyfocusPerSeverityHealed);
            }
        }

        private void UpdateRecovery(PhantomProjection.Status status)
        {
            if (status.phantomCount == 0)
            {
                recovering = false;
            }
            else if (!recovering && status.severity < Props.recoveryLatchSeverity)
            {
                recovering = true;
            }
            else if (recovering && status.severity >= Props.recoveryReleaseSeverity)
            {
                recovering = false;
            }
        }

        // Every hit strains the projection: drain psyfocus in proportion to damage taken.
        public override void Notify_PawnPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.Notify_PawnPostApplyDamage(dinfo, totalDamageDealt);
            if (totalDamageDealt <= 0f || !dinfo.Def.harmsHealth || Pawn.psychicEntropy == null || Props.psyfocusPerDamage <= 0f)
            {
                return;
            }
            if (PhantomProjection.HasAnyPhantom(Pawn))
            {
                Pawn.psychicEntropy.OffsetPsyfocusDirectly(-totalDamageDealt * Props.psyfocusPerDamage);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            if (Pawn.Faction != Faction.OfPlayer || Pawn.Dead)
            {
                yield break;
            }
            yield return new Gizmo_PhantomStatus(Pawn, Props);
        }

        public override string CompLabelInBracketsExtra
        {
            get
            {
                PhantomProjection.Status status = PhantomProjection.GetStatus(Pawn, Props.minSeverity, Props.maxSeverity);
                if (status.phantomCount == 0)
                {
                    return null;
                }
                return status.phantomCount == 1
                    ? "PLP_PhantomCountOne".Translate()
                    : "PLP_PhantomsCount".Translate(status.phantomCount);
            }
        }

        public override string CompTipStringExtra => Gizmo_PhantomStatus.TipString(Pawn, Props);

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            Hediff anchor = Pawn.health?.hediffSet?.GetFirstHediffOfDef(PLPDefOf.PLP_Anchor);
            if (anchor != null)
            {
                Pawn.health.RemoveHediff(anchor);
            }
            // Torn loose from a living head: the needles take the brain with them.
            if (Props.lethalOnRemoval && !inborn && !Pawn.Dead && !Pawn.Destroyed)
            {
                Pawn pawn = Pawn;
                Hediff culprit = parent;
                LongEventHandler.ExecuteWhenFinished(delegate
                {
                    if (!pawn.Dead && !pawn.Destroyed)
                    {
                        if (pawn.MapHeld != null)
                        {
                            PhantomFx.Puff(pawn);
                        }
                        pawn.Kill(null, culprit);
                    }
                });
            }
        }
    }
}
