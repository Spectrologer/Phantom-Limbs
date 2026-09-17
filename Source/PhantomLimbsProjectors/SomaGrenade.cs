using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class CompProperties_AbilityHungerCost : CompProperties_AbilityEffect
    {
        public float foodCost = 0.75f;
        public float minFood = 0.7f;

        public CompProperties_AbilityHungerCost()
        {
            compClass = typeof(CompAbilityEffect_HungerCost);
        }
    }

    public class CompAbilityEffect_HungerCost : CompAbilityEffect
    {
        public new CompProperties_AbilityHungerCost Props => (CompProperties_AbilityHungerCost)props;

        public override bool GizmoDisabled(out string reason)
        {
            Need_Food food = parent.pawn.needs?.food;
            if (food != null && food.CurLevelPercentage < Props.minFood)
            {
                reason = "PLP_Ability_TooHungry".Translate(Props.minFood.ToStringPercent());
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            return "PLP_Ability_HungerCost".Translate(Props.foodCost.ToStringPercent(), Props.minFood.ToStringPercent());
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Need_Food food = parent.pawn.needs?.food;
            if (food != null)
            {
                food.CurLevel -= Props.foodCost * food.MaxLevel;
            }
        }
    }

    public class CompProperties_AbilitySunGrenade : CompProperties_AbilityEffect
    {
        public DamageDef damageDef;
        public int damageAmount = -1;
        public float armorPenetration = -1f;
        public float radius = 1.9f;

        public ThingDef wetFilth;
        public bool soakPawns = true;

        public CompProperties_AbilitySunGrenade()
        {
            compClass = typeof(CompAbilityEffect_SunGrenade);
        }
    }

    public class CompAbilityEffect_SunGrenade : CompAbilityEffect
    {
        public new CompProperties_AbilitySunGrenade Props => (CompProperties_AbilitySunGrenade)props;

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            Pawn victim = target.Pawn;
            return victim != null && !victim.Downed && victim.HostileTo(parent.pawn);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Map map = parent.pawn.Map;
            if (map == null || Props.damageDef == null)
            {
                return;
            }
            IntVec3 center = target.Cell;
            GenExplosion.DoExplosion(center, map, Props.radius, Props.damageDef, parent.pawn, Props.damageAmount, Props.armorPenetration,
                applyDamageToExplosionCellsNeighbors: true);
            GenExplosion.DoExplosion(center, map, Props.radius, DamageDefOf.Extinguish, parent.pawn,
                postExplosionSpawnThingDef: Props.wetFilth, postExplosionSpawnChance: Props.wetFilth == null ? 0f : 1f,
                doSoundEffects: false, screenShakeFactor: 0f);
            if (!Props.soakPawns)
            {
                return;
            }
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, map, Props.radius, useCenter: true))
            {
                if (thing is Pawn pawn && !pawn.Dead)
                {
                    pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(ThoughtDefOf.SoakingWet);
                }
            }
        }
    }
}
