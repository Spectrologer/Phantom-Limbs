using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    [DefOf]
    public static class PLPDefOf
    {
        public static HediffDef PLP_Projector;
        public static HediffDef PLP_Manifestation;
        public static HediffDef PLP_Anchor;
        public static StatDef PLP_UpkeepFactor;

        static PLPDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(PLPDefOf));
        }
    }
}
