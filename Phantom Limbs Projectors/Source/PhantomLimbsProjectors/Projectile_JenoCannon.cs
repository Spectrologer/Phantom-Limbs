using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class JenoCannonExtension : DefModExtension
    {
        public float recoverChance = 0.8f;
    }

    public class Projectile_JenoCannon : Projectile_Explosive
    {
        public ThingDef gauntlet;

        protected override void Explode()
        {
            Map map = Map;
            IntVec3 cell = Position;
            base.Explode();
            float chance = def.GetModExtension<JenoCannonExtension>()?.recoverChance ?? 1f;
            if (gauntlet != null && Rand.Chance(chance))
            {
                JadeGauntlets.Drop(gauntlet, cell, map);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref gauntlet, "gauntlet");
        }
    }
}
