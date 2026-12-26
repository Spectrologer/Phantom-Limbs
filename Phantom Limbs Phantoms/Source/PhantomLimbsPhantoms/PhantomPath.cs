using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public static class PhantomPath
    {
        public static bool HasPhantomPath(Pawn pawn)
        {
            return pawn?.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_Phantom);
        }

        public static bool InHead(BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (p.def == BodyPartDefOf.Head)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool AncestorIsPhantom(Pawn pawn, BodyPartRecord part)
        {
            for (BodyPartRecord p = part.parent; p != null; p = p.parent)
            {
                if (PartUtility.AnyOnPart(pawn, p, h => h is Hediff_PhantomLimb))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool CanInstallOn(Pawn pawn, BodyPartRecord part)
        {
            return InHead(part) || (!PhantomBody.HasFrame(pawn) && !AncestorIsPhantom(pawn, part));
        }

        public static bool IsGauntlet(HediffDef def)
        {
            return def != null && def.HasModExtension<JadeGauntletExtension>();
        }

        public static void ShedGauntlets(Pawn pawn)
        {
            List<Hediff> gauntlets = pawn.health.hediffSet.hediffs.Where(h => IsGauntlet(h.def)).ToList();
            for (int i = 0; i < gauntlets.Count; i++)
            {
                BodyPartRecord part = gauntlets[i].Part;
                ThingDef item = gauntlets[i].def.spawnThingOnRemoved;
                pawn.health.RemoveHediff(gauntlets[i]);
                if (part != null && !pawn.health.hediffSet.PartIsMissing(part))
                {
                    Hediff_MissingPart lost = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, pawn, part);
                    lost.IsFresh = false;
                    lost.lastInjury = HediffDefOf.Cut;
                    pawn.health.AddHediff(lost, part);
                }
                if (pawn.Spawned)
                {
                    JadeGauntlets.Drop(item, pawn.Position, pawn.Map);
                }
            }
            if (gauntlets.Count > 0 && pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
            }
            PhantomBody.ProjectNow(pawn);
        }

        private static Dictionary<HediffDef, HediffDef> swaps;

        public static HediffDef Swap(HediffDef def)
        {
            if (swaps == null)
            {
                swaps = new Dictionary<HediffDef, HediffDef>
                {
                    { PLPDefOf.PLP_Manifestation, PLPHDefOf.PLPH_Manifestation },
                    { PLPHDefOf.PLP_EyeManifestation, PLPHDefOf.PLPH_EyeManifestation },
                    { PLPHDefOf.PLP_PartManifestation, PLPHDefOf.PLPH_PartManifestation },
                    { PLPHDefOf.PLP_FeatureManifestation, PLPHDefOf.PLPH_FeatureManifestation },
                };
            }
            return def != null && swaps.TryGetValue(def, out HediffDef swapped) ? swapped : def;
        }

        private static readonly Dictionary<List<PhantomBodyPartMapping>, List<PhantomBodyPartMapping>> swappedMappings =
            new Dictionary<List<PhantomBodyPartMapping>, List<PhantomBodyPartMapping>>();

        public static List<PhantomBodyPartMapping> Swap(List<PhantomBodyPartMapping> mappings)
        {
            if (mappings == null)
            {
                return null;
            }
            if (!swappedMappings.TryGetValue(mappings, out List<PhantomBodyPartMapping> swapped))
            {
                swapped = new List<PhantomBodyPartMapping>(mappings.Count);
                for (int i = 0; i < mappings.Count; i++)
                {
                    swapped.Add(new PhantomBodyPartMapping { part = mappings[i].part, hediff = Swap(mappings[i].hediff) });
                }
                PhantomPathExtension ext = PhantomBody.Ext;
                if (ext?.organParts != null && ext.organHediff != null)
                {
                    for (int i = 0; i < ext.organParts.Count; i++)
                    {
                        swapped.Add(new PhantomBodyPartMapping { part = ext.organParts[i], hediff = ext.organHediff });
                    }
                }
                swappedMappings[mappings] = swapped;
            }
            return swapped;
        }
    }

    [HarmonyPatch(typeof(PhantomProjection), nameof(PhantomProjection.ProjectMissing))]
    public static class Patch_ProjectMissing
    {
        public static void Prefix(Pawn pawn, ref HediffDef limbManifestation, ref List<PhantomBodyPartMapping> mappings)
        {
            if (PhantomPath.HasPhantomPath(pawn))
            {
                if (PhantomBody.HasFrame(pawn))
                {
                    PhantomBody.Absorb(pawn);
                }
                limbManifestation = PhantomPath.Swap(limbManifestation);
                mappings = PhantomPath.Swap(mappings);
            }
        }
    }

    [HarmonyPatch(typeof(JadeGauntlets), nameof(JadeGauntlets.Count))]
    public static class Patch_JadeGauntlets_Count
    {
        public static void Postfix(Pawn pawn, ref int __result)
        {
            if (__result > 0 && PhantomPath.HasPhantomPath(pawn))
            {
                __result = 0;
            }
        }
    }

    [HarmonyPatch(typeof(PhantomWeaponOverlay), nameof(PhantomWeaponOverlay.Allowed))]
    public static class Patch_WeaponOverlay_Allowed
    {
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result && PhantomPath.HasPhantomPath(pawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_Install_Parts
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Recipe_InstallArtificialBodyPart), nameof(Recipe_InstallArtificialBodyPart.GetPartsToApplyOn));
            yield return AccessTools.Method(typeof(Recipe_InstallNaturalBodyPart), nameof(Recipe_InstallNaturalBodyPart.GetPartsToApplyOn));
            yield return AccessTools.Method(typeof(Recipe_InstallImplant), nameof(Recipe_InstallImplant.GetPartsToApplyOn));
        }

        public static IEnumerable<BodyPartRecord> Postfix(IEnumerable<BodyPartRecord> parts, Pawn pawn, RecipeDef recipe)
        {
            if (!PhantomPath.HasPhantomPath(pawn))
            {
                return parts;
            }
            if (PhantomPath.IsGauntlet(recipe?.addsHediff))
            {
                return Enumerable.Empty<BodyPartRecord>();
            }
            if (PhantomsMod.Settings?.allowAllInstalls == true)
            {
                return parts;
            }
            return parts.Where(part => PhantomPath.CanInstallOn(pawn, part));
        }
    }
}
