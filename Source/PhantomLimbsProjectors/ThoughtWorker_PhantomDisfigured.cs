using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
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
