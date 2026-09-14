using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffCompProperties_JadeLimb : HediffCompProperties
    {
        public int tickInterval = 250;

        public float inertSeverity = -1f;

        public HediffCompProperties_JadeLimb()
        {
            compClass = typeof(HediffComp_JadeLimb);
        }
    }

    public class HediffComp_JadeLimb : HediffComp
    {
        public HediffCompProperties_JadeLimb Props => (HediffCompProperties_JadeLimb)props;

        public bool Animated => PhantomProjection.IsProjectorTier(Pawn);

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
                string tip = Animated ? PhantomProjection.UpkeepLine(parent) : "";
                tip += PhantomProjection.EfficiencyLine(parent);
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
        public static bool IsInert(Hediff hediff)
        {
            HediffComp_JadeLimb comp = (hediff as HediffWithComps)?.TryGetComp<HediffComp_JadeLimb>();
            return comp != null && !comp.Animated;
        }
    }
}
