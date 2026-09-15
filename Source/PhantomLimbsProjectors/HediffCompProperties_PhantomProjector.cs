using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffCompProperties_PhantomProjector : HediffCompProperties
    {
        public int tickInterval = 250;

        public List<BodyPartDef> projectableParts;

        public List<PhantomBodyPartMapping> minorParts;

        public HediffDef overlayHediff;
        public List<BodyPartDef> overlayParts;

        public HediffDef weaponOverlayHediff;

        public bool lethalOnRemoval = true;

        public float focusReserve = 0.15f;
        public List<PhantomFocusOption> focusOptions;

        public float regenPerInterval = 0.06f;

        public float neuralHeatPerSeverityHealed = 8f;

        public float psyfocusPerSeverityHealed = 0.005f;

        public float psyfocusPerDamage = 0.004f;
        public float psyfocusPerBleedRate = 0.01f;

        public float restingPsyfocusPerDay = 0.1f;
        public float downedPsyfocusPerDay = 0.3f;

        public float recoveryLatchSeverity = 0.25f;
        public float recoveryReleaseSeverity = 0.75f;

        public float minSeverity = 0f;
        public float maxSeverity = 3f;

        public HediffCompProperties_PhantomProjector()
        {
            compClass = typeof(HediffComp_PhantomProjector);
        }
    }
}
