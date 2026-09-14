using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // For Phantom's sake: vanilla only offers a limb for amputation when it is diseased or holds
    // a prosthetic. This surgery offers a healthy one (the limb defs the recipe lists in
    // appliedOnFixedBodyParts) on anyone with a psy projector, so a phantom can take its place.
    // The rest is vanilla's remove-part: the surgery can fail, a prosthetic further down the limb
    // drops, and cutting a guest or prisoner is a violation. Left off: Liches, limbs vanilla
    // already offers (no duplicate bills), limbs under anything that never comes out (a jade
    // gauntlet on the hand), and vanilla's organ-harvest mood hits.
    public class Recipe_AmputateLimb : Recipe_RemoveBodyPart
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            HediffSet set = pawn.health?.hediffSet;
            if (set == null || recipe.appliedOnFixedBodyParts.NullOrEmpty()
                || !set.HasHediff(PLPDefOf.PLP_Projector))
            {
                yield break;
            }
            foreach (BodyPartRecord part in set.GetNotMissingParts())
            {
                if (!recipe.appliedOnFixedBodyParts.Contains(part.def) || set.PartOrAnyAncestorHasDirectlyAddedParts(part))
                {
                    continue;
                }
                if (VanillaOffers(pawn, part) || HoldsUnremovable(pawn, part))
                {
                    continue;
                }
                yield return part;
            }
        }

        public override string GetLabelWhenUsedOn(Pawn pawn, BodyPartRecord part)
        {
            return "Amputate".Translate();
        }

        // The limb is the pawn's to give; nobody feels an organ was harvested.
        public override void ApplyThoughts(Pawn pawn, Pawn billDoer)
        {
        }

        // Vanilla's remove-part already lists this part.
        private static bool VanillaOffers(Pawn pawn, BodyPartRecord part)
        {
            HediffSet set = pawn.health.hediffSet;
            if (set.HasDirectlyAddedPartFor(part) || MedicalRecipesUtility.IsCleanAndDroppable(pawn, part) || part.def.forceAlwaysRemovable)
            {
                return true;
            }
            if (part == pawn.RaceProps.body.corePart || !part.def.canSuggestAmputation)
            {
                return false;
            }
            List<Hediff> hediffs = set.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff d = hediffs[i];
                if (d.Part == part && d.def.isBad && d.Visible && (!(d is Hediff_Injury) || d.IsPermanent()))
                {
                    return true;
                }
            }
            return false;
        }

        // Something on the limb or further down it that no surgery takes out.
        private static bool HoldsUnremovable(Pawn pawn, BodyPartRecord part)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!UnremovableUtility.IsUnremovable(hediffs[i].def))
                {
                    continue;
                }
                for (BodyPartRecord p = hediffs[i].Part; p != null; p = p.parent)
                {
                    if (p == part)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
