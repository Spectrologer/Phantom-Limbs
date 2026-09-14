using Verse;

namespace PhantomLimbsProjectors
{
    // The anchor prevents death, so it must never outlive the projector that manages it,
    // nor the brain the projector sits in. It is organ insurance, not immortality: the moment
    // the pawn has taken enough total damage to die outright, it lets go.
    public class HediffComp_PhantomAnchor : HediffComp
    {
        public override bool CompShouldRemove
        {
            get
            {
                if (base.CompShouldRemove)
                {
                    return true;
                }
                HediffSet hediffSet = Pawn.health.hediffSet;
                return hediffSet.GetBrain() == null
                    || !hediffSet.HasHediff(PLPDefOf.PLP_Projector)
                    || Pawn.health.ShouldBeDeadFromLethalDamageThreshold();
            }
        }
    }

    public class HediffCompProperties_PhantomAnchor : HediffCompProperties
    {
        public HediffCompProperties_PhantomAnchor()
        {
            compClass = typeof(HediffComp_PhantomAnchor);
        }
    }
}
