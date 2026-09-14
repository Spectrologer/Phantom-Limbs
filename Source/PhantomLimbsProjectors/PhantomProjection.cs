using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    // The projection rules, shared by everything that drives phantoms.
    public static class PhantomProjection
    {
        // The health tracker removes any hediff whose severity reaches 0, which would dissolve
        // the phantom. Hold it at an epsilon instead so it stays present at 0% efficiency.
        public const float SeverityFloor = 0.001f;

        private static readonly List<Hediff_MissingPart> tmpMissing = new List<Hediff_MissingPart>();
        private static readonly List<Hediff_Injury> tmpInjuries = new List<Hediff_Injury>();
        private static readonly List<Hediff> tmpPhantoms = new List<Hediff>();
        private static readonly HashSet<BodyPartRecord> tmpPhantomParts = new HashSet<BodyPartRecord>();

        public static bool IsPhantom(HediffDef def)
        {
            return def.HasModExtension<PhantomPartExtension>();
        }

        public static float UpkeepFactor(Pawn pawn)
        {
            return Mathf.Max(pawn.GetStatValue(PLPDefOf.PLP_UpkeepFactor), 0f);
        }

        // Replace any missing part in the list with the given manifestation.
        public static void ProjectLimbs(Pawn pawn, List<BodyPartDef> parts, HediffDef manifestation)
        {
            tmpMissing.Clear();
            tmpMissing.AddRange(pawn.health.hediffSet.GetMissingPartsCommonAncestors());
            for (int i = 0; i < tmpMissing.Count; i++)
            {
                BodyPartRecord part = tmpMissing[i].Part;
                if (part != null && IsProjectableLimb(part, parts))
                {
                    Manifest(pawn, tmpMissing[i], manifestation);
                }
            }
            tmpMissing.Clear();
        }

        // Replace any missing part in the mapping list with the manifestation mapped to it.
        public static void ProjectMapped(Pawn pawn, List<PhantomBodyPartMapping> mappings)
        {
            if (mappings.NullOrEmpty())
            {
                return;
            }
            tmpMissing.Clear();
            tmpMissing.AddRange(pawn.health.hediffSet.GetMissingPartsCommonAncestors());
            for (int i = 0; i < tmpMissing.Count; i++)
            {
                BodyPartRecord part = tmpMissing[i].Part;
                if (part == null)
                {
                    continue;
                }
                for (int j = 0; j < mappings.Count; j++)
                {
                    if (mappings[j].part == part.def && mappings[j].hediff != null)
                    {
                        Manifest(pawn, tmpMissing[i], mappings[j].hediff);
                        break;
                    }
                }
            }
            tmpMissing.Clear();
        }

        // Whether this pawn may lay phantoms over prosthetics: a Projector with a psylink.
        public static bool CanOverlay(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            return props?.overlayHediff != null && !pawn.Dead && pawn.HasPsylink;
        }

        private static readonly List<BodyPartRecord> tmpOverlayParts = new List<BodyPartRecord>();

        // Lay an overlay over every eligible prosthetic that has none yet. A prosthetic is any
        // added part that isn't itself a phantom, on a part the projector could project, with no
        // added part above it (the game reads efficiency from the highest added part).
        public static void OverlayProsthetics(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            tmpOverlayParts.Clear();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_AddedPart added) || added.Part == null || IsPhantom(added.def))
                {
                    continue;
                }
                if (!IsOverlayPart(added.Part.def, props) || HasAddedPartAbove(pawn, added.Part) || HasOverlay(pawn, added.Part))
                {
                    continue;
                }
                tmpOverlayParts.Add(added.Part);
            }
            for (int i = 0; i < tmpOverlayParts.Count; i++)
            {
                pawn.health.AddHediff(HediffMaker.MakeHediff(props.overlayHediff, pawn, tmpOverlayParts[i]), tmpOverlayParts[i]);
            }
            tmpOverlayParts.Clear();
        }

        private static bool IsOverlayPart(BodyPartDef def, HediffCompProperties_PhantomProjector props)
        {
            if (!props.overlayParts.NullOrEmpty())
            {
                return props.overlayParts.Contains(def);
            }
            if (props.projectableParts.NullOrEmpty() ? (def == BodyPartDefOf.Arm || def == BodyPartDefOf.Leg) : props.projectableParts.Contains(def))
            {
                return true;
            }
            if (props.minorParts != null)
            {
                for (int i = 0; i < props.minorParts.Count; i++)
                {
                    if (props.minorParts[i].part == def)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool HasAddedPartAbove(Pawn pawn, BodyPartRecord part)
        {
            for (BodyPartRecord p = part.parent; p != null; p = p.parent)
            {
                if (pawn.health.hediffSet.HasDirectlyAddedPartFor(p))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool HasOverlay(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_PhantomOverlay && hediffs[i].Part == part)
                {
                    return true;
                }
            }
            return false;
        }

        // The prosthetic an overlay sits on, if it's still there.
        public static Hediff_AddedPart ProstheticUnder(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_AddedPart added && added.Part == part && !IsPhantom(added.def))
                {
                    return added;
                }
            }
            return null;
        }

        private static bool IsProjectableLimb(BodyPartRecord part, List<BodyPartDef> parts)
        {
            if (parts.NullOrEmpty())
            {
                return part.def == BodyPartDefOf.Arm || part.def == BodyPartDefOf.Leg;
            }
            return parts.Contains(part.def);
        }

        private static void Manifest(Pawn pawn, Hediff_MissingPart missing, HediffDef manifestation)
        {
            BodyPartRecord part = missing.Part;
            pawn.health.RemoveHediff(missing);
            Hediff phantom = HediffMaker.MakeHediff(manifestation, pawn, part);
            pawn.health.AddHediff(phantom, part);
        }

        public struct Status
        {
            public int phantomCount;
            public float upkeep;
            public float psyfocus;
            public float sensitivity;
            public float severity;
        }

        // A Projector: the implant and a psylink. The tier that overlays prosthetics and
        // animates jade.
        public static bool IsProjectorTier(Pawn pawn)
        {
            return !pawn.Dead
                && pawn.health?.hediffSet != null
                && pawn.HasPsylink
                && pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector);
        }

        // The psyfocus a pawn would need for their phantoms to reach the given severity.
        public static float PsyfocusForSeverity(Status status, float severity)
        {
            if (status.sensitivity <= 0f || status.upkeep <= 0f)
            {
                return 0f;
            }
            float baseSeverity = severity / status.sensitivity;
            if (baseSeverity <= 1f)
            {
                return baseSeverity * status.upkeep;
            }
            if (status.upkeep >= 1f)
            {
                return 1f;
            }
            return Mathf.Min(status.upkeep + (baseSeverity - 1f) * (1f - status.upkeep), 1f);
        }

        // What psyfocus is currently holding, and the severity that implies.
        // Each phantom costs its psyfocusCost to hold at full strength; psyfocus beyond that
        // pushes severity above 1 towards maxSeverity.
        public static Status GetStatus(Pawn pawn, float minSeverity, float maxSeverity)
        {
            Status status = default(Status);
            CollectPhantoms(pawn);
            status.phantomCount = tmpPhantoms.Count;
            for (int i = 0; i < tmpPhantoms.Count; i++)
            {
                PhantomPartExtension ext = tmpPhantoms[i].def.GetModExtension<PhantomPartExtension>();
                // A jade limb nobody animates hangs limp and costs nothing.
                if (JadeLimbUtility.IsInert(tmpPhantoms[i]))
                {
                    continue;
                }
                status.upkeep += (tmpPhantoms[i] as Hediff_PhantomLimb)?.PsyfocusCost ?? ext.psyfocusCost;
            }
            tmpPhantoms.Clear();
            // Worn gear (the phantom mask) scales the whole bill.
            status.upkeep *= UpkeepFactor(pawn);

            status.psyfocus = pawn.psychicEntropy?.CurrentPsyfocus ?? 0f;
            float sensitivity = pawn.GetStatValue(StatDefOf.PsychicSensitivity);
            status.sensitivity = sensitivity;

            float baseSeverity;
            if (status.upkeep <= 0f)
            {
                baseSeverity = 1f;
            }
            else if (status.psyfocus <= status.upkeep)
            {
                baseSeverity = status.psyfocus / status.upkeep;
            }
            else if (status.upkeep >= 1f)
            {
                baseSeverity = 1f;
            }
            else
            {
                baseSeverity = 1f + (status.psyfocus - status.upkeep) / (1f - status.upkeep);
            }

            status.severity = Mathf.Clamp(baseSeverity * sensitivity, minSeverity, maxSeverity);
            status.severity = Mathf.Max(status.severity, SeverityFloor);
            return status;
        }

        // The stage a manifestation would be in at the given severity.
        public static HediffStage StageAt(HediffDef manifestation, float severity)
        {
            List<HediffStage> stages = manifestation.stages;
            if (stages.NullOrEmpty())
            {
                return null;
            }
            HediffStage stage = stages[0];
            for (int i = 1; i < stages.Count; i++)
            {
                if (stages[i].minSeverity <= severity)
                {
                    stage = stages[i];
                }
            }
            return stage;
        }

        // A phantom in its first stage (faded) is at 0%: effectively not there.
        public static bool IsFaded(Hediff phantom, float severity)
        {
            List<HediffStage> stages = phantom.def.stages;
            return !stages.NullOrEmpty() && StageAt(phantom.def, severity) == stages[0];
        }

        // Drive every phantom's severity from psyfocus and psychic sensitivity. While the
        // recovery latch holds, non-vital phantoms stay at the floor regardless. Crossing into
        // or out of faded is the phantom visibly going or coming, so it gets a puff.
        public static void Scale(Pawn pawn, Status status, bool holdNonVital)
        {
            if (pawn.psychicEntropy == null || status.phantomCount == 0)
            {
                return;
            }
            bool crossed = false;
            CollectPhantoms(pawn);
            for (int i = 0; i < tmpPhantoms.Count; i++)
            {
                Hediff phantom = tmpPhantoms[i];
                bool vital = phantom.def.GetModExtension<PhantomPartExtension>().vital;
                float severity = (holdNonVital && !vital) ? SeverityFloor : status.severity;
                if (JadeLimbUtility.IsInert(phantom))
                {
                    severity = SeverityFloor;
                }
                if (phantom.ageTicks > 1 && IsFaded(phantom, phantom.Severity) != IsFaded(phantom, severity))
                {
                    crossed = true;
                }
                phantom.Severity = severity;
            }
            tmpPhantoms.Clear();
            if (crossed)
            {
                PhantomFx.Puff(pawn);
            }
        }

        // Would the pawn die if every phantom organ faded? A faded organ works at 0%, and the
        // game kills a pawn when a lethal capacity (consciousness, breathing, blood pumping,
        // blood filtration) reaches zero. One phantom lung next to a real one is not lethal;
        // two phantom lungs, or a phantom heart, are. Mirrors the vanilla capacity workers with
        // every phantom organ counted at zero.
        private static readonly List<BodyPartRecord> tmpVitalParts = new List<BodyPartRecord>();

        public static bool VitalPhantomsLethal(Pawn pawn)
        {
            HediffSet set = pawn.health.hediffSet;
            List<Hediff> hediffs = set.hediffs;
            tmpVitalParts.Clear();
            for (int i = 0; i < hediffs.Count; i++)
            {
                PhantomPartExtension ext = hediffs[i].def.GetModExtension<PhantomPartExtension>();
                if (ext != null && ext.vital && hediffs[i].Part != null)
                {
                    tmpVitalParts.Add(hediffs[i].Part);
                }
            }
            if (tmpVitalParts.Count == 0)
            {
                return false;
            }
            BodyDef body = pawn.RaceProps.body;
            bool lethal;
            if (Zeroed(set, body, BodyPartTagDefOf.ConsciousnessSource)
                || Zeroed(set, body, BodyPartTagDefOf.BreathingSource)
                || Zeroed(set, body, BodyPartTagDefOf.BloodPumpingSource))
            {
                lethal = true;
            }
            else if (body.HasPartWithTag(BodyPartTagDefOf.BloodFiltrationKidney) && body.HasPartWithTag(BodyPartTagDefOf.BloodFiltrationLiver))
            {
                lethal = Zeroed(set, body, BodyPartTagDefOf.BloodFiltrationKidney) || Zeroed(set, body, BodyPartTagDefOf.BloodFiltrationLiver);
            }
            else
            {
                lethal = Zeroed(set, body, BodyPartTagDefOf.BloodFiltrationSource);
            }
            tmpVitalParts.Clear();
            return lethal;
        }

        // The tag's total efficiency with every phantom organ at zero.
        private static bool Zeroed(HediffSet set, BodyDef body, BodyPartTagDef tag)
        {
            int count = 0;
            float sum = 0f;
            List<BodyPartRecord> parts = body.GetPartsWithTag(tag);
            for (int i = 0; i < parts.Count; i++)
            {
                count++;
                if (tmpVitalParts.Contains(parts[i]))
                {
                    continue;
                }
                sum += PawnCapacityUtility.CalculatePartEfficiency(set, parts[i]);
            }
            return count > 0 && sum <= 0f;
        }

        // Heal injuries sitting on (or under) any phantom. Knitting flesh out of nothing is
        // psychic work: each point healed adds neural heat and spends psyfocus, and healing
        // stops when heat is full or psyfocus is gone.
        public static void Regenerate(Pawn pawn, float regenPerInterval, float heatPerSeverity, float psyfocusPerSeverity)
        {
            CollectPhantoms(pawn);
            if (tmpPhantoms.Count == 0)
            {
                return;
            }
            tmpPhantomParts.Clear();
            for (int i = 0; i < tmpPhantoms.Count; i++)
            {
                if (tmpPhantoms[i].Part != null)
                {
                    tmpPhantomParts.Add(tmpPhantoms[i].Part);
                }
            }
            tmpPhantoms.Clear();

            float amount = regenPerInterval * pawn.GetStatValue(StatDefOf.PsychicSensitivity);
            if (amount <= 0f)
            {
                tmpPhantomParts.Clear();
                return;
            }

            tmpInjuries.Clear();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_Injury injury && IsOnPhantomPart(injury.Part))
                {
                    tmpInjuries.Add(injury);
                }
            }
            for (int i = 0; i < tmpInjuries.Count; i++)
            {
                Hediff_Injury injury = tmpInjuries[i];
                float heal = Mathf.Min(amount, injury.Severity);
                if (pawn.psychicEntropy != null)
                {
                    if (psyfocusPerSeverity > 0f && pawn.psychicEntropy.CurrentPsyfocus <= 0f)
                    {
                        break;
                    }
                    if (heatPerSeverity > 0f && !pawn.psychicEntropy.TryAddEntropy(heal * heatPerSeverity))
                    {
                        break;
                    }
                    if (psyfocusPerSeverity > 0f)
                    {
                        pawn.psychicEntropy.OffsetPsyfocusDirectly(-heal * psyfocusPerSeverity);
                    }
                }
                injury.Heal(heal);
                if (injury.Severity <= 0f)
                {
                    pawn.health.RemoveHediff(injury);
                }
            }
            tmpInjuries.Clear();
            tmpPhantomParts.Clear();
        }

        // Ground: every non-vital phantom part, for spreading dumped heat across.
        public static void CollectNonVitalPhantomParts(Pawn pawn, List<BodyPartRecord> into)
        {
            into.Clear();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                PhantomPartExtension ext = hediffs[i].def.GetModExtension<PhantomPartExtension>();
                if (ext != null && !ext.vital && hediffs[i] is Hediff_AddedPart && hediffs[i].Part != null && !JadeLimbUtility.IsJadeLimb(hediffs[i]))
                {
                    into.Add(hediffs[i].Part);
                }
            }
        }

        public static bool HasAnyPhantom(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (IsPhantom(hediffs[i].def))
                {
                    return true;
                }
            }
            return false;
        }

        // Downed, or resting awake in bed, the mind can still gather a little focus.
        public static bool IsRestingForFocus(Pawn pawn)
        {
            return pawn.Downed || (pawn.InBed() && pawn.Awake());
        }

        public static void RestingRegen(Pawn pawn, float restingPerDay, float downedPerDay, int ticks)
        {
            if (pawn.psychicEntropy == null || !IsRestingForFocus(pawn))
            {
                return;
            }
            float perDay = pawn.Downed ? downedPerDay : restingPerDay;
            if (perDay > 0f)
            {
                pawn.psychicEntropy.OffsetPsyfocusDirectly(perDay * ticks / 60000f);
            }
        }

        // Bleeding strains the projection: drain psyfocus in proportion to total bleed rate.
        public static void DrainForBleeding(Pawn pawn, float psyfocusPerBleedRate)
        {
            if (pawn.psychicEntropy == null || psyfocusPerBleedRate <= 0f)
            {
                return;
            }
            float bleed = pawn.health.hediffSet.BleedRateTotal;
            if (bleed > 0f && HasAnyPhantom(pawn))
            {
                pawn.psychicEntropy.OffsetPsyfocusDirectly(-bleed * psyfocusPerBleedRate);
            }
        }

        private static bool IsOnPhantomPart(BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (tmpPhantomParts.Contains(p))
                {
                    return true;
                }
            }
            return false;
        }

        private static void CollectPhantoms(Pawn pawn)
        {
            tmpPhantoms.Clear();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (IsPhantom(hediffs[i].def))
                {
                    tmpPhantoms.Add(hediffs[i]);
                }
            }
        }
    }
}
