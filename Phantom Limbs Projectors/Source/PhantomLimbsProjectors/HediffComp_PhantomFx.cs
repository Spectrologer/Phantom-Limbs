using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffCompProperties_PhantomFx : HediffCompProperties
    {
        public HediffCompProperties_PhantomFx()
        {
            compClass = typeof(HediffComp_PhantomFx);
        }
    }

    public class HediffComp_PhantomFx : HediffComp
    {
        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            PhantomFx.Puff(Pawn);
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            PhantomFx.Puff(Pawn);
        }
    }

    public enum OverLabelSource
    {
        ProstheticUnder,
        HeldWeapon,
    }

    public class HediffCompProperties_OverLabel : HediffCompProperties
    {
        public OverLabelSource source = OverLabelSource.ProstheticUnder;

        public HediffCompProperties_OverLabel()
        {
            compClass = typeof(HediffComp_OverLabel);
        }
    }

    public class HediffComp_OverLabel : HediffComp
    {
        public HediffCompProperties_OverLabel Props => (HediffCompProperties_OverLabel)props;

        public override string CompLabelInBracketsExtra
        {
            get
            {
                string over = OverWhat();
                return over == null ? null : "PLP_OverlayOver".Translate(over).Resolve();
            }
        }

        private string OverWhat()
        {
            switch (Props.source)
            {
                case OverLabelSource.HeldWeapon:
                    return PhantomWeaponOverlay.Weapon(Pawn)?.LabelNoCount;
                default:
                    return parent.Part != null ? PhantomProjection.ProstheticUnder(Pawn, parent.Part)?.def.label : null;
            }
        }
    }
}
