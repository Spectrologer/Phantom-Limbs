using System.Collections.Generic;
using Verse;

namespace PhantomLimbsProjectors
{
    public class Unremovable : DefModExtension
    {
    }

    public static class UnremovableUtility
    {
        public static bool IsUnremovable(HediffDef def)
        {
            return def.HasModExtension<Unremovable>();
        }

        public static bool OnPart(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].Part == part && IsUnremovable(hediffs[i].def))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
