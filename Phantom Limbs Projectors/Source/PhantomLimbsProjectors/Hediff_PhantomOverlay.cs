using Verse;

namespace PhantomLimbsProjectors
{
    public class Hediff_PhantomOverlay : HediffWithComps
    {
        private readonly TickThrottle removeCheck = new TickThrottle(TickThrottle.RemoveCheckInterval);

        public override bool ShouldRemove
        {
            get
            {
                if (base.ShouldRemove || Part == null || pawn.Dead)
                {
                    return true;
                }
                if (removeCheck.Fresh(out bool cached))
                {
                    return cached;
                }
                return removeCheck.Set(PhantomProjection.ProstheticUnder(pawn, Part) == null
                    || !PhantomProjection.CanOverlay(pawn, HediffComp_PhantomProjector.For(pawn)?.Props));
            }
        }

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra + PhantomProjection.UpkeepLine(this);
                float bonus = CurStage?.partEfficiencyOffset ?? 0f;
                tip += "\n" + "PLP_OverlayBonus".Translate() + ": " + (bonus >= 0f ? "+" : "") + bonus.ToStringPercent();
                return tip;
            }
        }
    }
}
