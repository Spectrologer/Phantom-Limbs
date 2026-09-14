using System.Collections.Generic;
using RimWorld;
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
            return def.HasModExtension<Unremovable>() || (def.GetModExtension<PhantomPartExtension>()?.unremovable ?? false);
        }
    }
}
