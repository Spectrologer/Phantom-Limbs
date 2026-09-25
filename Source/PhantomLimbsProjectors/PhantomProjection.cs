using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public static class PhantomProjection
    {
        public const float SeverityFloor = 0.001f;

        public static bool IsPhantom(HediffDef def)
        {
            return def.HasModExtension<PhantomPartExtension>();
        }

        public static float UpkeepFactor(Pawn pawn)
        {
            return Mathf.Max(pawn.GetStatValue(PLPDefOf.PLP_UpkeepFactor), 0f) * PhantomLimbsProjectorsMod.UpkeepScale;
        }

        public static string UpkeepLine(float upkeep)
        {
            return "\n" + "PLP_PhantomUpkeep".Translate() + ": " + upkeep.ToStringPercent();
        }

        public static string UpkeepLine(Hediff hediff)
        {
            PhantomPartExtension ext = hediff.def.GetModExtension<PhantomPartExtension>();
            return ext == null ? "" : UpkeepLine(ext.psyfocusCost * UpkeepFactor(hediff.pawn));
        }

        public static string EfficiencyLine(Hediff hediff)
        {
            float efficiency = hediff.def.addedPartProps.partEfficiency + (hediff.CurStage?.partEfficiencyOffset ?? 0f);
            return "\n" + "PLP_Efficiency".Translate() + ": " + efficiency.ToStringPercent();
        }

        public static void ProjectMissing(Pawn pawn, List<BodyPartDef> limbs, HediffDef limbManifestation, List<PhantomBodyPartMapping> mappings)
        {
            // Snapshot: Manifest mutates the hediff list.
            List<Hediff_MissingPart> missing = new List<Hediff_MissingPart>(pawn.health.hediffSet.GetMissingPartsCommonAncestors());
            for (int i = 0; i < missing.Count; i++)
            {
                BodyPartRecord part = missing[i].Part;
                if (part == null)
                {
                    continue;
                }
                HediffDef manifestation = IsProjectableLimb(part.def, limbs) ? limbManifestation : MappedManifestation(part.def, mappings);
                if (manifestation != null)
                {
                    Manifest(pawn, missing[i], manifestation);
                }
            }
        }

        private static HediffDef MappedManifestation(BodyPartDef def, List<PhantomBodyPartMapping> mappings)
        {
            if (mappings != null)
            {
                for (int i = 0; i < mappings.Count; i++)
                {
                    if (mappings[i].part == def && mappings[i].hediff != null)
                    {
                        return mappings[i].hediff;
                    }
                }
            }
            return null;
        }

        public static bool CanOverlay(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            return props?.overlayHediff != null && !pawn.Dead && pawn.HasPsylink;
        }

        public static void OverlayProsthetics(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            List<BodyPartRecord> overlayParts = new List<BodyPartRecord>();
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
                overlayParts.Add(added.Part);
            }
            for (int i = 0; i < overlayParts.Count; i++)
            {
                pawn.health.AddHediff(HediffMaker.MakeHediff(props.overlayHediff, pawn, overlayParts[i]), overlayParts[i]);
            }
        }

        private static bool IsOverlayPart(BodyPartDef def, HediffCompProperties_PhantomProjector props)
        {
            if (!props.overlayParts.NullOrEmpty())
            {
                return props.overlayParts.Contains(def);
            }
            if (IsProjectableLimb(def, props.projectableParts))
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

        private static bool HasOverlay(Pawn pawn, BodyPartRecord part)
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

        private static bool IsProjectableLimb(BodyPartDef def, List<BodyPartDef> parts)
        {
            if (parts.NullOrEmpty())
            {
                return def == BodyPartDefOf.Arm || def == BodyPartDefOf.Leg;
            }
            return parts.Contains(def);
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
            public float reserve;
            public bool focusFed;
        }

        public static bool IsProjectorTier(Pawn pawn)
        {
            return !pawn.Dead
                && pawn.health?.hediffSet != null
                && pawn.HasPsylink
                && pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector);
        }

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

        public static Status GetStatus(Pawn pawn, float minSeverity, float maxSeverity)
        {
            Status status = default(Status);
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                PhantomPartExtension ext = hediffs[i].def.GetModExtension<PhantomPartExtension>();
                if (ext == null)
                {
                    continue;
                }
                status.phantomCount++;
                if (!JadeLimbUtility.IsInert(hediffs[i]))
                {
                    status.upkeep += ext.psyfocusCost;
                }
            }
            status.upkeep *= UpkeepFactor(pawn);
            status.upkeep += CompPhantomWeapon.HeldUpkeep(pawn);
            HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);
            if (comp != null && comp.focus != null && JadeGauntlets.Paired(pawn))
            {
                status.reserve = comp.Props.focusReserve;
                status.upkeep += status.reserve;
            }

            status.psyfocus = pawn.psychicEntropy?.CurrentPsyfocus ?? 0f;
            status.focusFed = status.reserve > 0f && status.psyfocus >= status.upkeep;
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

        public static bool IsFaded(Hediff phantom, float severity)
        {
            List<HediffStage> stages = phantom.def.stages;
            return !stages.NullOrEmpty() && StageAt(phantom.def, severity) == stages[0];
        }

        public static void Scale(Pawn pawn, Status status, bool holdDown)
        {
            if (pawn.psychicEntropy == null || status.phantomCount == 0)
            {
                return;
            }
            bool crossed = false;
            List<Hediff> phantoms = CollectPhantoms(pawn);
            for (int i = 0; i < phantoms.Count; i++)
            {
                Hediff phantom = phantoms[i];
                float severity = holdDown ? SeverityFloor : status.severity;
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
            if (crossed)
            {
                PhantomFx.Puff(pawn);
            }
        }

        public static void Regenerate(Pawn pawn, float regenPerInterval, float heatPerSeverity, float psyfocusPerSeverity)
        {
            List<Hediff> phantoms = CollectPhantoms(pawn);
            if (phantoms.Count == 0)
            {
                return;
            }
            float amount = regenPerInterval * pawn.GetStatValue(StatDefOf.PsychicSensitivity);
            if (amount <= 0f)
            {
                return;
            }
            List<BodyPartRecord> phantomParts = new List<BodyPartRecord>(phantoms.Count);
            for (int i = 0; i < phantoms.Count; i++)
            {
                if (phantoms[i].Part != null)
                {
                    phantomParts.Add(phantoms[i].Part);
                }
            }

            // Snapshot: healing removes spent injuries from the hediff list.
            List<Hediff_Injury> injuries = new List<Hediff_Injury>();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_Injury injury && IsOnPhantomPart(injury.Part, phantomParts))
                {
                    injuries.Add(injury);
                }
            }
            for (int i = 0; i < injuries.Count; i++)
            {
                Hediff_Injury injury = injuries[i];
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

        private static bool IsRestingForFocus(Pawn pawn)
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

        private static bool IsOnPhantomPart(BodyPartRecord part, List<BodyPartRecord> phantomParts)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (phantomParts.Contains(p))
                {
                    return true;
                }
            }
            return false;
        }

        // Snapshot for callers that change severity or the hediff list while iterating.
        private static List<Hediff> CollectPhantoms(Pawn pawn)
        {
            List<Hediff> phantoms = new List<Hediff>();
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (IsPhantom(hediffs[i].def))
                {
                    phantoms.Add(hediffs[i]);
                }
            }
            return phantoms;
        }
    }
}
