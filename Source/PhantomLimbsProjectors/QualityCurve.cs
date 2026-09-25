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
            return Mathf.Clamp01(curve.Evaluate((int)quality));
        }
    }
}
