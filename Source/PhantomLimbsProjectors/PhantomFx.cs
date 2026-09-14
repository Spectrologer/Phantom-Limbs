using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    // A little wisp of blue-purple smoke where a phantom appears or fades.
    public static class PhantomFx
    {
        private static readonly Color WispBlue = new Color(0.45f, 0.4f, 0.95f, 0.8f);
        private static readonly Color WispPurple = new Color(0.65f, 0.3f, 0.85f, 0.8f);

        public static void Puff(Pawn pawn)
        {
            if (pawn.MapHeld == null || !pawn.SpawnedOrAnyParentSpawned)
            {
                return;
            }
            Puff(pawn.DrawPos, pawn.MapHeld);
        }

        public static void Puff(Vector3 origin, Map map)
        {
            if (map == null)
            {
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 loc = origin + new Vector3(Rand.Range(-0.25f, 0.25f), 0f, Rand.Range(-0.1f, 0.35f));
                Color color = Color.Lerp(WispBlue, WispPurple, Rand.Value);
                FleckMaker.ThrowDustPuffThick(loc, map, Rand.Range(0.9f, 1.4f), color);
            }
            FleckMaker.ThrowLightningGlow(origin, map, 0.6f);
        }
    }
}
