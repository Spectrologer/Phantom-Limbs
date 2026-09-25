using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public static class ProjectileUtility
    {
        // Spawns the projectile at the pawn and launches it. The caller checks the pawn has a map.
        public static Projectile Fire(Pawn pawn, ThingDef projectileDef, LocalTargetInfo aim, LocalTargetInfo intended, ProjectileHitFlags hitFlags, bool preventFriendlyFire)
        {
            Projectile projectile = (Projectile)GenSpawn.Spawn(projectileDef, pawn.Position, pawn.Map);
            projectile.Launch(pawn, pawn.DrawPos, aim, intended, hitFlags, preventFriendlyFire);
            return projectile;
        }

        public static Projectile Fire(Pawn pawn, ThingDef projectileDef, LocalTargetInfo target, bool preventFriendlyFire)
        {
            return Fire(pawn, projectileDef, target, target, ProjectileHitFlags.IntendedTarget, preventFriendlyFire);
        }
    }
}
