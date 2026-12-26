using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            Harmony harmony = new Harmony("Hauntologist.PhantomLimbsPhantoms");
            foreach (System.Type type in AccessTools.GetTypesFromAssembly(typeof(HarmonyPatches).Assembly))
            {
                if (!type.IsDefined(typeof(HarmonyPatch), false))
                {
                    continue;
                }
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (System.Exception e)
                {
                    Log.Error("[Phantom Limbs: Phantoms] Patch " + type.Name + " failed and is skipped: " + e);
                }
            }
        }
    }

    [DefOf]
    public static class PLPHDefOf
    {
        public static HediffDef PLPH_Phantom;
        public static HediffDef PLPH_Manifestation;
        public static HediffDef PLPH_EyeManifestation;
        public static HediffDef PLPH_PartManifestation;
        public static HediffDef PLPH_FeatureManifestation;
        public static HediffDef PLPH_MemecedeHost;
        public static HediffDef PLPH_MemecedeLocked;
        public static HediffDef PLPH_PopBodyLanding;
        public static ThingDef PLPH_PopBodyFlyer;
        public static ThingDef PLPH_ThronePedestal;
        public static ThingDef PLPH_FloatingThrone;
        public static HediffDef PLPH_FloatingThroneInstalled;
        public static HediffDef PLPH_ThroneDrained;
        public static HediffDef PLPH_AnimalBody;
        public static HediffDef PLPH_PsychicComa;
        public static HediffDef PLPH_InhabitedBody;
        public static JobDef PLPH_InhabitCorpse;
        public static JobDef PLPH_LeaveAnimalBody;
        public static JobDef PLPH_LoadCarrier;
        public static AbilityDef PLPH_OverclockCorpse;
        public static AbilityDef PLPH_EjectBody;
        public static HediffDef PLPH_OverclockedCorpse;
        public static HediffDef PLPH_OverclockedHost;
        public static HediffDef PLPH_PassiveTending;
        public static HediffDef PLPH_NaturalPhantomEye;
        public static JobDef PLPH_DyeThrone;
        public static ThoughtDef PLPH_WitnessedPopBodyAlly;
        public static ThoughtDef PLPH_WitnessedPopBodyNonAlly;
        public static ThoughtDef PLPH_WitnessedPopBodyFamily;
        public static ThoughtDef PLPH_WitnessedPopBodyBloodlust;

        public static HediffDef PLP_EyeManifestation;
        public static HediffDef PLP_PartManifestation;
        public static HediffDef PLP_FeatureManifestation;

        static PLPHDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(PLPHDefOf));
        }
    }

    public static class PhantomConversion
    {
        public static bool IsSanguophageGerm(XenotypeDef xenotype, IEnumerable<GeneDef> genes)
        {
            return xenotype == XenotypeDefOf.Sanguophage
                || (GeneDefOf.Hemogenic != null && genes.Contains(GeneDefOf.Hemogenic));
        }

        public static bool ShouldBecomePhantom(Pawn pawn)
        {
            return pawn != null && PhantomProjection.IsProjectorTier(pawn);
        }

        public static bool ReimplantMakesPhantom(Pawn caster, Pawn recipient)
        {
            return caster?.genes != null && ShouldBecomePhantom(recipient)
                && IsSanguophageGerm(caster.genes.Xenotype, caster.genes.Xenogenes.Select(g => g.def));
        }

        public static void MakePhantom(Pawn pawn, bool dropProjector = true)
        {
            if (!pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_Phantom))
            {
                pawn.health.AddHediff(PLPHDefOf.PLPH_Phantom);
            }
            PhantomPath.ShedGauntlets(pawn);
            JadeGauntlets.Update(pawn);
            PhantomLook.ShedProjector(pawn, dropProjector);
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
            {
                Find.LetterStack.ReceiveLetter(
                    "PLPH_LetterLabelBecamePhantom".Translate(),
                    "PLPH_LetterBecamePhantom".Translate(pawn.Named("PAWN")),
                    LetterDefOf.NeutralEvent, pawn);
            }
        }
    }

    [HarmonyPatch(typeof(CompAbilityEffect_ReimplantXenogerm), nameof(CompAbilityEffect_ReimplantXenogerm.Apply))]
    public static class Patch_ReimplantXenogerm_Apply
    {
        public static bool Prefix(CompAbilityEffect_ReimplantXenogerm __instance, LocalTargetInfo target)
        {
            Pawn caster = __instance.parent.pawn;
            Pawn recipient = target.Pawn;
            if (!PhantomConversion.ReimplantMakesPhantom(caster, recipient))
            {
                return true;
            }
            GeneUtility.ReimplantXenogerm(caster, recipient);
            FleckMaker.AttachedOverlay(recipient, FleckDefOf.FlashHollow, new Vector3(0f, 0f, 0.26f));
            return false;
        }
    }

    [HarmonyPatch(typeof(GeneUtility), nameof(GeneUtility.ReimplantXenogerm))]
    public static class Patch_ReimplantXenogerm
    {
        public static bool Prefix(Pawn caster, Pawn recipient)
        {
            if (!PhantomConversion.ReimplantMakesPhantom(caster, recipient))
            {
                return true;
            }
            QuestUtility.SendQuestTargetSignals(caster.questTags, "XenogermReimplanted", caster.Named("SUBJECT"));
            if (!caster.genes.Xenotype.soundDefOnImplant.NullOrUndefined())
            {
                caster.genes.Xenotype.soundDefOnImplant.PlayOneShot(SoundInfo.InMap(recipient));
            }
            GeneUtility.ExtractXenogerm(caster);
            PhantomConversion.MakePhantom(recipient);
            return false;
        }
    }

    [HarmonyPatch(typeof(GeneUtility), nameof(GeneUtility.ImplantXenogermItem))]
    public static class Patch_ImplantXenogermItem
    {
        public static bool Prefix(Pawn pawn, Xenogerm xenogerm)
        {
            if (xenogerm?.GeneSet == null
                || !PhantomConversion.ShouldBecomePhantom(pawn)
                || !PhantomConversion.IsSanguophageGerm(null, xenogerm.GeneSet.GenesListForReading))
            {
                return true;
            }
            PhantomConversion.MakePhantom(pawn);
            return false;
        }
    }
}
