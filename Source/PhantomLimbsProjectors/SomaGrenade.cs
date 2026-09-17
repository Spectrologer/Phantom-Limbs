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

    public class CompProperties_AbilitySomaGrenade : CompProperties_AbilityEffect
    {
        public ThingDef projectileDef;

        public CompProperties_AbilitySomaGrenade()
        {
            compClass = typeof(CompAbilityEffect_SomaGrenade);
        }
    }

    // Lobs the soma projectile at the target. Damage, filth and soaking happen where it lands.
    public class CompAbilityEffect_SomaGrenade : CompAbilityEffect
    {
        public new CompProperties_AbilitySomaGrenade Props => (CompProperties_AbilitySomaGrenade)props;

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            Pawn victim = target.Pawn;
            return victim != null && !victim.Downed && victim.HostileTo(parent.pawn);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Map map = pawn.Map;
            if (map == null || Props.projectileDef == null)
            {
                return;
            }
            Projectile projectile = (Projectile)GenSpawn.Spawn(Props.projectileDef, pawn.Position, map);
            projectile.Launch(pawn, pawn.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, parent.verb.preventFriendlyFire);
        }
    }

    // Bursts with the def's blunt explosion, then puts out fires and soaks everyone in the radius.
    public class Projectile_SomaGrenade : Projectile_Explosive
    {
        protected override void Explode()
        {
            Map map = Map;
            IntVec3 center = Position;
            Thing thrower = launcher;
            float radius = def.projectile.explosionRadius;

            base.Explode();

            if (map == null)
            {
                return;
            }
            GenExplosion.DoExplosion(center, map, radius, DamageDefOf.Extinguish, thrower, doSoundEffects: false, screenShakeFactor: 0f);
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, map, radius, useCenter: true))
            {
                if (thing is Pawn pawn && !pawn.Dead)
                {
                    pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(ThoughtDefOf.SoakingWet);
                }
            }
        }
    }
}
