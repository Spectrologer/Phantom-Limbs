using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // Marks an implant hediff as one no surgery takes out: the psy projector. (Jade limbs and
    // phantoms use PhantomPartExtension.unremovable instead, which the install and remove-part
    // workers read.) Losing the head is still the end of it.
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

    // The surgery that would take one out is closed off by a postfix on the vanilla worker
    // (HarmonyPatches.cs), so no worker class of our own is needed.
}
