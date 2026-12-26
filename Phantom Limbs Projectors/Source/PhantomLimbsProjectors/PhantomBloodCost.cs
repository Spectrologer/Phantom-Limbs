using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public static class PhantomBloodCost
    {
        private static readonly Color BloodRed = new Color(0.85f, 0.15f, 0.15f);

        public static void Take(Pawn pawn, float amount)
        {
            if (amount <= 0f || pawn == null || pawn.Dead)
            {
                return;
            }
            HealthUtility.AdjustSeverity(pawn, HediffDefOf.BloodLoss, amount);
            if (pawn.Spawned)
            {
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "PLP_Blood_Float".Translate(amount.ToStringPercent()), BloodRed);
            }
        }
    }

    public class CompProperties_AbilityBloodCost : CompProperties_AbilityEffect
    {
        public float bloodLoss = 0.08f;

        public CompProperties_AbilityBloodCost()
        {
            compClass = typeof(CompAbilityEffect_BloodCost);
        }
    }

    public class CompAbilityEffect_BloodCost : CompAbilityEffect
    {
        public new CompProperties_AbilityBloodCost Props => (CompProperties_AbilityBloodCost)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            PhantomBloodCost.Take(parent.pawn, Props.bloodLoss);
        }

        public override string ExtraTooltipPart()
        {
            return "PLP_Ability_BloodCost".Translate(Props.bloodLoss.ToStringPercent());
        }
    }
}
