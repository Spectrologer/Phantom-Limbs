using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffComp_PhantomProjector : HediffComp
    {
        private bool recovering;

        public bool regenerate = true;

        public HediffDef focus;

        public HediffCompProperties_PhantomProjector Props => (HediffCompProperties_PhantomProjector)props;

        public bool Recovering => recovering;

        private PhantomProjection.Status cachedStatus;
        private int cachedStatusTick = -1;
        private int cachedStatusHediffs = -1;
        private float cachedStatusPsyfocus = -1f;

        // Recomputed at most once per tick, or sooner if the hediff list or psyfocus moved under it (paused edits, casts).
        public PhantomProjection.Status Status
        {
            get
            {
                if ((Find.TickManager?.TicksGame ?? -1) != cachedStatusTick
                    || (Pawn.health?.hediffSet?.hediffs.Count ?? -1) != cachedStatusHediffs
                    || (Pawn.psychicEntropy?.CurrentPsyfocus ?? -1f) != cachedStatusPsyfocus)
                {
                    RefreshStatus();
                }
                return cachedStatus;
            }
        }

        public PhantomProjection.Status RefreshStatus()
        {
            cachedStatus = PhantomProjection.GetStatus(Pawn, Props.minSeverity, Props.maxSeverity);
            cachedStatusTick = Find.TickManager?.TicksGame ?? -1;
            cachedStatusHediffs = Pawn.health?.hediffSet?.hediffs.Count ?? -1;
            cachedStatusPsyfocus = Pawn.psychicEntropy?.CurrentPsyfocus ?? -1f;
            return cachedStatus;
        }

        public static HediffComp_PhantomProjector For(Pawn pawn)
        {
            return (pawn.health?.hediffSet?.GetFirstHediffOfDef(PLPDefOf.PLP_Projector) as HediffWithComps)?.TryGetComp<HediffComp_PhantomProjector>();
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref recovering, "recovering", defaultValue: false);
            Scribe_Values.Look(ref regenerate, "regenerate", defaultValue: true);
            Scribe_Defs.Look(ref focus, "focus");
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

            PhantomProjection.ProjectMissing(Pawn, Props.projectableParts, PLPDefOf.PLP_Manifestation, Props.minorParts);
            if (PhantomProjection.CanOverlay(Pawn, Props))
            {
                PhantomProjection.OverlayProsthetics(Pawn, Props);
            }
            PhantomWeaponOverlay.Update(Pawn, Props);
            PhantomProjection.RestingRegen(Pawn, Props.restingPsyfocusPerDay, Props.downedPsyfocusPerDay, Props.tickInterval);
            PhantomProjection.DrainForBleeding(Pawn, Props.psyfocusPerBleedRate);

            PhantomProjection.Status status = RefreshStatus();
            UpdateRecovery(status);
            PhantomProjection.Scale(Pawn, status, recovering);
            PhantomFocus.Update(Pawn, this, status);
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
            Gizmo focusGizmo = PhantomFocus.Gizmo(Pawn, this);
            if (focusGizmo != null)
            {
                yield return focusGizmo;
            }
        }

        public override string CompLabelInBracketsExtra
        {
            get
            {
                PhantomProjection.Status status = Status;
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
            if (Props.lethalOnRemoval && !Pawn.Dead && !Pawn.Destroyed)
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
