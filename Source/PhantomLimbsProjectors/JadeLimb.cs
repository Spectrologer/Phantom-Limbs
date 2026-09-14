using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // ---------------------------------------------------------------------------------------
    // Jade arms. On their own they are puppet limbs: carved jade and wood, hanging limp. A
    // Projector can animate one, and then it works almost as well as a bionic arm, at a phantom
    // overlay's upkeep. Nothing else can animate it: a Phantom, a Wraith or a Lich wearing jade
    // arms has two dead weights it can never take off.
    //
    // The hediff carries PhantomPartExtension, so the projector scales it with every other
    // phantom (severity from psyfocus), the remove-part surgery refuses to cut it out, and
    // Consider new organs never touches it (it is not a Hediff_PhantomLimb).
    // ---------------------------------------------------------------------------------------
    public class HediffCompProperties_JadeLimb : HediffCompProperties
    {
        public int tickInterval = 250;

        // Severity held while no Projector animates the limb. Below zero means the floor (limp);
        // 1.0 makes it a plain working part on anyone.
        public float inertSeverity = -1f;

        // Whether this limb counts as a jade arm for the Tulpa (arms do; jaws and gauntlets don't).
        public bool countsAsArm = true;

        public HediffCompProperties_JadeLimb()
        {
            compClass = typeof(HediffComp_JadeLimb);
        }
    }

    public class HediffComp_JadeLimb : HediffComp
    {
        public HediffCompProperties_JadeLimb Props => (HediffCompProperties_JadeLimb)props;

        // Whether the bearer can currently animate this limb.
        public bool Animated => !Pawn.Dead && PhantomProjection.IsProjectorTier(Pawn);

        // The projector drives severity while it animates the limb. Without one (or once the
        // bearer stops being a Projector) nothing else would, so the limb pulls itself limp.
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            if (!Pawn.IsHashIntervalTick(Props.tickInterval, delta) || Pawn.Dead)
            {
                return;
            }
            if (!Animated)
            {
                float inert = Props.inertSeverity < 0f ? PhantomProjection.SeverityFloor : Props.inertSeverity;
                if (parent.Severity != inert)
                {
                    bool falling = parent.Severity > inert;
                    parent.Severity = inert;
                    if (falling)
                    {
                        PhantomFx.Puff(Pawn);
                    }
                }
            }
        }

        public override string CompTipStringExtra
        {
            get
            {
                string tip = "";
                PhantomPartExtension ext = parent.def.GetModExtension<PhantomPartExtension>();
                if (ext != null && Animated)
                {
                    float upkeep = ext.psyfocusCost * PhantomProjection.UpkeepFactor(Pawn);
                    tip += "\n" + "PLP_PhantomUpkeep".Translate() + ": " + upkeep.ToStringPercent();
                }
                float efficiency = parent.def.addedPartProps.partEfficiency + (parent.CurStage?.partEfficiencyOffset ?? 0f);
                tip += "\n" + "PLP_Efficiency".Translate() + ": " + efficiency.ToStringPercent();
                if (!Animated && Props.inertSeverity < 0f)
                {
                    tip += "\n" + "PLP_JadeArm_Limp".Translate();
                }
                return tip;
            }
        }
    }

    public class Hediff_JadeLimb : Hediff_AddedPart
    {
        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            PhantomFx.Puff(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            PhantomFx.Puff(pawn);
        }
    }

    public static class JadeLimbUtility
    {
        public static bool IsJadeLimb(Hediff hediff)
        {
            return hediff is HediffWithComps withComps && withComps.TryGetComp<HediffComp_JadeLimb>() != null;
        }

        // A jade limb nobody is animating: no upkeep, no strength, never a phantom for Ground.
        public static bool IsInert(Hediff hediff)
        {
            HediffComp_JadeLimb comp = (hediff as HediffWithComps)?.TryGetComp<HediffComp_JadeLimb>();
            return comp != null && !comp.Animated;
        }

        // Jade limbs in place; by default only the ones that count as arms.
        public static int Count(Pawn pawn, bool animatedOnly, bool armsOnly = true)
        {
            int count = 0;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_JadeLimb comp = (hediffs[i] as HediffWithComps)?.TryGetComp<HediffComp_JadeLimb>();
                if (comp == null || (armsOnly && !comp.Props.countsAsArm))
                {
                    continue;
                }
                if (!animatedOnly || comp.Animated)
                {
                    count++;
                }
            }
            return count;
        }

        public static bool HasUnremovable(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].Part == part && (hediffs[i].def.GetModExtension<PhantomPartExtension>()?.unremovable ?? false))
                {
                    return true;
                }
            }
            return false;
        }
    }

    // Installing a jade limb: only into a Projector. The projector must already be in the
    // head, and the patient must not have gone down the phantom-blood path.
    public class Recipe_InstallJadeLimb : Recipe_InstallArtificialBodyPart
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            return base.AvailableOnNow(thing, part) && Report(thing).Accepted;
        }

        public override AcceptanceReport AvailableReport(Thing thing, BodyPartRecord part = null)
        {
            AcceptanceReport report = base.AvailableReport(thing, part);
            if (!report.Accepted)
            {
                return report;
            }
            return Report(thing);
        }

        private static AcceptanceReport Report(Thing thing)
        {
            if (!(thing is Pawn pawn) || pawn.health?.hediffSet == null)
            {
                return false;
            }
            if (!pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector))
            {
                return "PLP_JadeArm_NoProjector".Translate();
            }
            return true;
        }
    }
}
