using Verse;

namespace PhantomLimbsProjectors
{
    // Marks a HediffDef as a phantom manifestation and says how much psyfocus it costs to hold.
    public class PhantomPartExtension : DefModExtension
    {
        public float psyfocusCost = 0.07f;

        // Vital phantoms (organs) always scale continuously: forcing one to 0% is a death sentence,
        // so the recovery latch that holds faded limbs down never applies to them.
        public bool vital;

        // Never comes out: the remove-part surgery skips it and nothing can be installed over it.
        public bool unremovable;
    }
}
