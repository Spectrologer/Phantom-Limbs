using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // Phantoms are invisible. A phantom nose works, but the face still has no nose on it, so the
    // vanilla "disfigured" opinion should keep applying. Vanilla only counts missing parts and
    // injuries, and a phantom is neither, so this mirrors ThoughtWorker_Disfigured for phantoms
    // on beauty-related parts. It stands down whenever vanilla's own thought already applies.
    public class ThoughtWorker_PhantomDisfigured : ThoughtWorker
    {
        protected override ThoughtState CurrentSocialStateInternal(Pawn pawn, Pawn other)
        {
            if (!other.RaceProps.Humanlike || other.Dead)
            {
                return false;
            }
            if (!RelationsUtility.PawnsKnowEachOther(pawn, other))
            {
                return false;
            }
            if (RelationsUtility.IsDisfigured(other, pawn))
            {
                return false;
            }
            if (PawnUtility.IsBiologicallyBlind(pawn))
            {
                return false;
            }
            if (!pawn.story.CaresAboutOthersAppearance)
            {
                return false;
            }
            bool ignoreSightSources = pawn.Ideo != null && pawn.Ideo.IdeoApprovesOfBlindness();
            return HasPhantomOnBeautyPart(other, ignoreSightSources);
        }

        public static bool HasPhantomOnBeautyPart(Pawn pawn, bool ignoreSightSources)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                BodyPartRecord part = hediffs[i].Part;
                if (part == null || !part.def.beautyRelated || !PhantomProjection.IsPhantom(hediffs[i].def))
                {
                    continue;
                }
                if (ignoreSightSources && part.def.tags.Contains(BodyPartTagDefOf.SightSource))
                {
                    continue;
                }
                return true;
            }
            return false;
        }
    }
}
