using System.Collections.Generic;
using Verse;

namespace PhantomLimbsProjectors
{
    // The manifested limb. Injuries on an added part never report pain themselves
    // (Hediff_Injury.PainOffset returns 0 under any added part), so the phantom reports
    // the pain of every injury sitting on it. PainTotal is cached by the game and only
    // recomputed when a hediff changes, so this runs rarely.
    public class Hediff_PhantomLimb : Hediff_AddedPart
    {
        // "Consider new organs": a per-part efficiency offset on top of the stage ladder, rerolled
        // each time the Phantom reconsiders. Applied by handing out a cloned stage, since the game
        // reads efficiency from CurStage; the clone is cached and only rebuilt when it must be.
        public float juggleOffset;

        // Hollow rite: the organ this phantom replaced sits in a hollow anima tree, and while it
        // does, this phantom costs hollowUpkeepFactor of its normal upkeep. The link is checked
        // every time the cost is read and dropped for good the first time the organ is gone.
        public Thing hollow;
        public Thing organ;
        public float hollowUpkeepFactor = 1f;

        public bool Hollowed
        {
            get
            {
                if (hollow == null && organ == null)
                {
                    return false;
                }
                if (hollow == null || organ == null || hollow.Destroyed || organ.Destroyed || organ.ParentHolder != hollow)
                {
                    hollow = null;
                    organ = null;
                    hollowUpkeepFactor = 1f;
                    return false;
                }
                return true;
            }
        }

        // Psyfocus this phantom costs to hold, after the hollow discount.
        public float PsyfocusCost
        {
            get
            {
                float cost = def.GetModExtension<PhantomPartExtension>()?.psyfocusCost ?? 0f;
                return Hollowed ? cost * hollowUpkeepFactor : cost;
            }
        }

        private HediffStage cachedStage;
        private HediffStage cachedBase;
        private float cachedOffset;

        public override HediffStage CurStage
        {
            get
            {
                HediffStage stage = base.CurStage;
                if (juggleOffset == 0f || stage == null)
                {
                    return stage;
                }
                if (cachedStage == null || cachedBase != stage || cachedOffset != juggleOffset)
                {
                    cachedStage = Gen.MemberwiseClone(stage);
                    cachedStage.partEfficiencyOffset = stage.partEfficiencyOffset + juggleOffset;
                    cachedBase = stage;
                    cachedOffset = juggleOffset;
                }
                return cachedStage;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref juggleOffset, "juggleOffset", 0f);
            Scribe_References.Look(ref hollow, "hollow");
            Scribe_References.Look(ref organ, "organ");
            Scribe_Values.Look(ref hollowUpkeepFactor, "hollowUpkeepFactor", 1f);
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            PhantomFx.Puff(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            PhantomFx.Puff(pawn);
        }

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra;
                PhantomPartExtension ext = def.GetModExtension<PhantomPartExtension>();
                if (ext != null)
                {
                    float upkeep = PsyfocusCost * PhantomProjection.UpkeepFactor(pawn);
                    tip += "\n" + "PLP_PhantomUpkeep".Translate() + ": " + upkeep.ToStringPercent();
                    if (Hollowed)
                    {
                        tip += "\n" + "PLP_Hollowed".Translate(hollowUpkeepFactor.ToStringPercent());
                    }
                }
                float efficiency = def.addedPartProps.partEfficiency + (CurStage?.partEfficiencyOffset ?? 0f);
                tip += "\n" + "PLP_Efficiency".Translate() + ": " + efficiency.ToStringPercent();
                if (juggleOffset != 0f)
                {
                    tip += "\n" + "PLP_Considered".Translate() + ": " + (juggleOffset > 0f ? "+" : "") + juggleOffset.ToStringPercent();
                }
                return tip;
            }
        }

        public override float PainOffset
        {
            get
            {
                float pain = base.PainOffset;
                if (pawn.Dead || Part == null)
                {
                    return pain;
                }
                List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i] is Hediff_Injury injury && IsOnThisPart(injury.Part))
                    {
                        pain += InjuryPain(injury);
                    }
                }
                return pain;
            }
        }

        private bool IsOnThisPart(BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (p == Part)
                {
                    return true;
                }
            }
            return false;
        }

        // Mirrors the vanilla injury pain formula minus the added-part exclusion.
        private float InjuryPain(Hediff_Injury injury)
        {
            HediffComp_GetsPermanent permanent = injury.TryGetComp<HediffComp_GetsPermanent>();
            float pain;
            if (permanent != null && permanent.IsPermanent)
            {
                pain = injury.Severity * injury.def.injuryProps.averagePainPerSeverityPermanent * permanent.PainFactor;
            }
            else
            {
                pain = injury.Severity * injury.def.injuryProps.painPerSeverity;
            }
            return pain / pawn.HealthScale;
        }
    }
}
