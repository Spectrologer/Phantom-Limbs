using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffCompProperties_PhantomProjector : HediffCompProperties
    {
        public int tickInterval = 250;

        // Arms and legs when left unset.
        public List<BodyPartDef> projectableParts;

        public List<PhantomBodyPartMapping> minorParts;

        public HediffDef overlayHediff;
        public List<BodyPartDef> overlayParts;

        public HediffDef weaponOverlayHediff;

        public bool lethalOnRemoval = true;

        public float focusReserve = 0.15f;
        public List<PhantomFocusOption> focusOptions;
        public string focusNoneIconPath = "UI/Commands/Halt";

        public Color gizmoBarColor = new Color(0.45f, 0.3f, 0.7f);
        public Color gizmoEmptyColor = new Color(0.03f, 0.035f, 0.05f);
        public Color gizmoUpkeepMarkColor = new Color(0.95f, 0.95f, 0.95f);
        public Color gizmoReserveMarkColor = new Color(0.5f, 0.85f, 0.6f);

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

        public override void ResolveReferences(HediffDef parent)
        {
            base.ResolveReferences(parent);
            if (projectableParts.NullOrEmpty())
            {
                projectableParts = new List<BodyPartDef> { BodyPartDefOf.Arm, BodyPartDefOf.Leg };
            }
        }
    }
}
