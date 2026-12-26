using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class CompProperties_PhantomTint : CompProperties
    {
        public Color color = Color.white;

        public CompProperties_PhantomTint()
        {
            compClass = typeof(CompPhantomTint);
        }
    }

    public class CompPhantomTint : ThingComp
    {
        public CompProperties_PhantomTint Props => (CompProperties_PhantomTint)props;

        public override Color? ForceColor()
        {
            return Props.color;
        }
    }
}
