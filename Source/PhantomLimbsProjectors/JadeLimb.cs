using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffCompProperties_JadeLimb : HediffCompProperties
    {
        public int tickInterval = 250;

        public float inertSeverity = -1f;

        public bool countsAsArm = true;

        public HediffCompProperties_JadeLimb()
        {
            compClass = typeof(HediffComp_JadeLimb);
        }
    }

    public class HediffComp_JadeLimb : HediffComp
    {
        public HediffCompProperties_JadeLimb Props => (HediffCompProperties_JadeLimb)props;

        public bool Animated => !Pawn.Dead && PhantomProjection.IsProjectorTier(Pawn);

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

        public static bool IsInert(Hediff hediff)
        {
            HediffComp_JadeLimb comp = (hediff as HediffWithComps)?.TryGetComp<HediffComp_JadeLimb>();
            return comp != null && !comp.Animated;
        }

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
}
