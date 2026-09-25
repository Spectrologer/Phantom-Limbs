using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class CompProperties_AbilityTieredProjectile : CompProperties_AbilityEffect
    {
        public ThingDef projectileDef;
        public List<PsylinkTier> tiers;
        public int maxLevel = 5;

        public bool detachGauntlet;

        public CompProperties_AbilityTieredProjectile()
        {
            compClass = typeof(CompAbilityEffect_TieredProjectile);
        }
    }

    public class CompAbilityEffect_TieredProjectile : CompAbilityEffect
    {
        public new CompProperties_AbilityTieredProjectile Props => (CompProperties_AbilityTieredProjectile)props;

        public ThingDef ProjectileFor(Pawn pawn)
        {
            return PsylinkTiers.Pick(Props.tiers, PsylinkTiers.Level(pawn, Props.maxLevel), Props.projectileDef);
        }

        public override string ExtraTooltipPart()
        {
            ThingDef shot = ProjectileFor(parent.pawn);
            if (shot?.projectile == null)
            {
                return null;
            }
            return "PLP_HandCannon_Tip".Translate(shot.projectile.GetDamageAmount((Thing)null).ToString("0"), shot.projectile.explosionRadius.ToString("0.0"), PsylinkTiers.Level(parent.pawn, Props.maxLevel), Props.maxLevel);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            ThingDef shot = ProjectileFor(pawn);
            if (shot == null || pawn.Map == null)
            {
                return;
            }
            Projectile projectile = (Projectile)GenSpawn.Spawn(shot, pawn.Position, pawn.Map);
            projectile.Launch(pawn, pawn.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, parent.verb.preventFriendlyFire);
            if (Props.detachGauntlet)
            {
                JadeGauntlets.Detach(pawn, target.Cell);
            }
        }

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            return target.Pawn != null;
        }
    }
}
