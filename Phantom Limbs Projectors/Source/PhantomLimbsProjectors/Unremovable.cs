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
            return PartUtility.AnyOnPart(pawn, part, h => IsUnremovable(h.def));
        }
    }
}
