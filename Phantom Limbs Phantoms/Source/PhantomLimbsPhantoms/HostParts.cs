using System.Collections.Generic;
using System.Linq;
using PhantomLimbsProjectors;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    [StaticConstructorOnStartup]
    public static class HostParts
    {
        static HostParts()
        {
            PhantomProjection.ExtraBody = pawn => AnimalBody.Of(pawn)?.Animal;
        }

        public static void Project(Hediff_AnimalBody body)
        {
            Pawn animal = body?.Animal;
            HediffCompProperties_PhantomProjector props = HediffComp_PhantomProjector.For(body?.pawn)?.Props;
            if (animal?.health == null || props == null || body.destroyed || Hediff_AnimalBody.Ruined(animal))
            {
                return;
            }
            List<PhantomBodyPartMapping> mappings = PhantomPath.Swap(props.minorParts);
            HediffDef limb = PhantomPath.Swap(PLPDefOf.PLP_Manifestation);
            foreach (Hediff_MissingPart missing in animal.health.hediffSet.GetMissingPartsCommonAncestors().ToList())
            {
                BodyPartRecord part = missing.Part;
                if (part == null || part == animal.RaceProps.body.corePart)
                {
                    continue;
                }
                BodyPartDef kind = Hediff_AnimalBody.Settings?.hostPartEquivalents?.FirstOrDefault(e => e.part == part.def)?.sameAs ?? part.def;
                HediffDef def = props.projectableParts != null && props.projectableParts.Contains(kind)
                    ? limb
                    : mappings?.FirstOrDefault(m => m.part == kind)?.hediff ?? PLPHDefOf.PLPH_PartManifestation;
                if (def == null)
                {
                    continue;
                }
                animal.health.RemoveHediff(missing);
                animal.health.AddHediff(HediffMaker.MakeHediff(def, animal, part), part);
            }
        }

        public static void Withdraw(Pawn animal)
        {
            if (animal?.health == null)
            {
                return;
            }
            List<Hediff> phantoms = animal.health.hediffSet.hediffs
                .Where(h => h.Part != null && PhantomProjection.IsPhantom(h.def))
                .OrderBy(h => Depth(h.Part))
                .ToList();
            if (phantoms.Count == 0)
            {
                return;
            }
            foreach (Hediff phantom in phantoms)
            {
                if (!animal.health.hediffSet.hediffs.Contains(phantom))
                {
                    continue;
                }
                BodyPartRecord part = phantom.Part;
                animal.health.RemoveHediff(phantom);
                if (!animal.health.hediffSet.PartIsMissing(part))
                {
                    Hediff_MissingPart missing = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, animal, part);
                    missing.IsFresh = false;
                    animal.health.AddHediff(missing, part);
                }
            }
        }

        public static void CleanLoose(Pawn animal)
        {
            HediffSet set = animal?.health?.hediffSet;
            if (set == null)
            {
                return;
            }
            bool any = false;
            List<Hediff> hediffs = set.hediffs;
            for (int i = 0; i < hediffs.Count && !any; i++)
            {
                HediffDef def = hediffs[i].def;
                any = PhantomProjection.IsPhantom(def) || def == PLPHDefOf.PLPH_InhabitedBody || def == PLPHDefOf.PLPH_PassiveTending
                    || def == PLPHDefOf.PLPH_OverclockedHost;
            }
            if (!any)
            {
                return;
            }
            Withdraw(animal);
            foreach (Hediff marker in set.hediffs.Where(h => h.def == PLPHDefOf.PLPH_InhabitedBody || h.def == PLPHDefOf.PLPH_PassiveTending
                || h.def == PLPHDefOf.PLPH_OverclockedHost).ToList())
            {
                animal.health.RemoveHediff(marker);
            }
        }

        private static int Depth(BodyPartRecord part)
        {
            int depth = 0;
            for (BodyPartRecord p = part.parent; p != null; p = p.parent)
            {
                depth++;
            }
            return depth;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Corpse), nameof(Corpse.SpawnSetup))]
    public static class Patch_CorpseSpawn_HostParts
    {
        public static void Postfix(Corpse __instance)
        {
            Pawn inner = __instance.InnerPawn;
            if (inner != null && (inner.RaceProps.Animal || inner.RaceProps.IsMechanoid))
            {
                HostParts.CleanLoose(inner);
            }
        }
    }
}
