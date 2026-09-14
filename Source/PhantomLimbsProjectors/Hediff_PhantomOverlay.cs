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

        public override string LabelInBrackets
        {
            get
            {
                string label = base.LabelInBrackets;
                Hediff_AddedPart under = Part != null ? PhantomProjection.ProstheticUnder(pawn, Part) : null;
                if (under != null)
                {
                    string over = "PLP_OverlayOver".Translate(under.def.label);
                    label = label.NullOrEmpty() ? over : label + ", " + over;
                }
                return label;
            }
        }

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

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra;
                PhantomPartExtension ext = def.GetModExtension<PhantomPartExtension>();
                if (ext != null)
                {
                    float upkeep = ext.psyfocusCost * PhantomProjection.UpkeepFactor(pawn);
                    tip += "\n" + "PLP_PhantomUpkeep".Translate() + ": " + upkeep.ToStringPercent();
                }
                float bonus = CurStage?.partEfficiencyOffset ?? 0f;
                tip += "\n" + "PLP_OverlayBonus".Translate() + ": " + (bonus >= 0f ? "+" : "") + bonus.ToStringPercent();
                return tip;
            }
        }
    }
}
