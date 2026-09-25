using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public static class QualityCurve
    {
        public static float Evaluate(SimpleCurve curve, Thing thing)
        {
            if (curve == null)
            {
                return 0f;
            }
            if (!thing.TryGetQuality(out QualityCategory quality))
            {
                quality = QualityCategory.Normal;
            }
            return Chance(curve, (int)quality);
        }

        // Curves in this mod give probabilities; no curve means never.
        public static float Chance(SimpleCurve curve, float x)
        {
            return curve == null ? 0f : Mathf.Clamp01(curve.Evaluate(x));
        }
    }
}
