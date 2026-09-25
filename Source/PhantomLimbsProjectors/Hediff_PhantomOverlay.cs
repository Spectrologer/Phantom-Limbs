using Verse;

namespace PhantomLimbsProjectors
{
    public class Hediff_PhantomOverlay : HediffWithComps
    {
        public override bool ShouldRemove
        {
            get
            {
                if (base.ShouldRemove || Part == null || pawn.Dead)
                {
                    return true;
                }
                if (PhantomProjection.ProstheticUnder(pawn, Part) == null)
                {
                    return true;
                }
                return !PhantomProjection.CanOverlay(pawn, HediffComp_PhantomProjector.For(pawn)?.Props);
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
