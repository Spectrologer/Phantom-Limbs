using System;
using System.Collections.Generic;
using Verse;

namespace PhantomLimbsProjectors
{
    public static class PartUtility
    {
        // True when root is part itself or any part above it.
        public static bool IsSelfOrAncestorOf(this BodyPartRecord root, BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (p == root)
                {
                    return true;
                }
            }
            return false;
        }

        // True when part or any part above it has one of the defs.
        public static bool SelfOrAncestorHasDef(BodyPartRecord part, List<BodyPartDef> defs)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (defs.Contains(p.def))
                {
                    return true;
                }
            }
            return false;
        }

        // First hediff sitting directly on part that passes match, else null. Pass a lambda that captures nothing so it is not allocated per call.
        public static Hediff FirstOnPart(Pawn pawn, BodyPartRecord part, Func<Hediff, bool> match)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].Part == part && match(hediffs[i]))
                {
                    return hediffs[i];
                }
            }
            return null;
        }

        public static bool AnyOnPart(Pawn pawn, BodyPartRecord part, Func<Hediff, bool> match)
        {
            return FirstOnPart(pawn, part, match) != null;
        }
    }
}
