using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HediffCompProperties_PhantomProjector : HediffCompProperties
    {
        // How often the projector runs, in ticks. 250 is the vanilla "rare tick" cadence.
        public int tickInterval = 250;

        // Body parts a phantom limb may be projected onto when missing. Falls back to Arm and Leg if empty.
        public List<BodyPartDef> projectableParts;

        // Smaller parts anyone with the projector may project onto, and which manifestation to use.
        public List<PhantomBodyPartMapping> minorParts;

        // Overlay: a phantom projected over an existing prosthetic, adding to its efficiency.
        // overlayParts empty = every part in projectableParts and minorParts.
        public HediffDef overlayHediff;
        public List<BodyPartDef> overlayParts;

        // Weapon overlay: a phantom laid over a jade weapon in hand (a jade bow, knife or club). Same
        // rules as the prosthetic overlay; its stages carry combat stats (see the hediff def).
        public HediffDef weaponOverlayHediff;

        // The needles are through the skull. If the implant leaves a living head by any route
        // (surgery is already refused; dev tools and other mods are not), the bearer dies.
        public bool lethalOnRemoval = true;

        // Jade gauntlets can't be worn over this (the jade arm hediff).
        public HediffDef jadeArmHediff;

        // Injury severity healed per interval on phantom parts, before sensitivity scaling.
        public float regenPerInterval = 0.06f;

        // Neural heat added per point of injury severity regenerated. Regeneration pauses
        // when the pawn's neural heat is full, so heavy wounds knit back slowly.
        public float neuralHeatPerSeverityHealed = 8f;

        // Psyfocus spent per point of injury severity regenerated. Regeneration stops at 0 psyfocus.
        public float psyfocusPerSeverityHealed = 0.005f;

        // Holding phantoms under strain costs focus: psyfocus lost per point of damage taken,
        // and per interval per 1.0 total bleed rate, while the pawn has any phantom.
        public float psyfocusPerDamage = 0.004f;
        public float psyfocusPerBleedRate = 0.01f;

        // A trickle of psyfocus regained per day while resting awake in bed, and a faster one
        // while downed (the mind has nothing else to do).
        public float restingPsyfocusPerDay = 0.1f;
        public float downedPsyfocusPerDay = 0.3f;

        // Recovery latch: once non-vital phantoms fall below recoveryLatchSeverity they are held
        // at 0% until psyfocus would put them at recoveryReleaseSeverity or better, so a pawn
        // stays down once and gets up once instead of oscillating around the downed threshold.
        public float recoveryLatchSeverity = 0.25f;
        public float recoveryReleaseSeverity = 0.75f;

        // Severity range every manifestation is clamped to.
        public float minSeverity = 0f;
        public float maxSeverity = 3f;

        public HediffCompProperties_PhantomProjector()
        {
            compClass = typeof(HediffComp_PhantomProjector);
        }
    }
}
