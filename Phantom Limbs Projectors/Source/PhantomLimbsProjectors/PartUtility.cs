using System;
using System.Collections.Generic;
using Verse;

namespace PhantomLimbsProjectors
{
    public static class PartUtility
    {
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
