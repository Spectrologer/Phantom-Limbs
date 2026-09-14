using System.Collections.Generic;
using Verse;

namespace PhantomLimbsProjectors
{
    public class Hediff_PhantomLimb : Hediff_AddedPart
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

        public override string TipStringExtra => base.TipStringExtra + PhantomProjection.UpkeepLine(this) + PhantomProjection.EfficiencyLine(this);

        public override float PainOffset
        {
            get
            {
                float pain = base.PainOffset;
                if (pawn.Dead || Part == null)
                {
                    return pain;
                }
                List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i] is Hediff_Injury injury && IsOnThisPart(injury.Part))
                    {
                        pain += InjuryPain(injury);
                    }
                }
                return pain;
            }
        }

        private bool IsOnThisPart(BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (p == Part)
                {
                    return true;
                }
            }
            return false;
        }

        private float InjuryPain(Hediff_Injury injury)
        {
            HediffComp_GetsPermanent permanent = injury.TryGetComp<HediffComp_GetsPermanent>();
            float pain;
            if (permanent != null && permanent.IsPermanent)
            {
                pain = injury.Severity * injury.def.injuryProps.averagePainPerSeverityPermanent * permanent.PainFactor;
            }
            else
            {
                pain = injury.Severity * injury.def.injuryProps.painPerSeverity;
            }
            return pain / pawn.HealthScale;
        }
    }
}
