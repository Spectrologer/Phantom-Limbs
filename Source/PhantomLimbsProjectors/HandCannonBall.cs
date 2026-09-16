using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HandCannonBallExtension : DefModExtension
    {
        public ThingDef knockbackFlyer;
        public IntRange knockbackCells = new IntRange(1, 2);
        public float wallSlamDamage = 6f;
        public IntRange wallSlamStunTicks = new IntRange(60, 120);
    }

    // Solid shot: normal bullet damage, then the pawn it connects with is thrown away from the shooter.
    public class Projectile_HandCannonBall : Bullet
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Pawn victim = hitThing as Pawn;
            IntVec3 from = launcher != null && launcher.Spawned ? launcher.Position : origin.ToIntVec3();
            HandCannonBallExtension ext = def.GetModExtension<HandCannonBallExtension>();

            base.Impact(hitThing, blockedByShield);

            if (blockedByShield || ext == null || victim == null || victim.Dead || !victim.Spawned)
            {
                return;
            }
            CompAbilityEffect_HandCannon.Fling(victim, from, ext.knockbackFlyer, ext.knockbackCells, ext.wallSlamDamage, ext.wallSlamStunTicks, faceFrom: false);
        }
    }
}
