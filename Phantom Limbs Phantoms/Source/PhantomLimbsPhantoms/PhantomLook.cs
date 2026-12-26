using System.Collections.Generic;
using System.Linq;
using PhantomLimbsProjectors;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    [HarmonyLib.HarmonyPatch(typeof(HediffWithComps), nameof(HediffWithComps.Description), HarmonyLib.MethodType.Getter)]
    public static class Patch_ProjectorDescription_Phantom
    {
        public static void Postfix(HediffWithComps __instance, ref string __result)
        {
            if (__instance.def == PLPDefOf.PLP_Projector && PhantomPath.HasPhantomPath(__instance.pawn))
            {
                __result = "PLPH_ProjectorPhantomDesc".Translate();
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class PhantomLook
    {
        static PhantomLook()
        {
            ProjectorVisibility.Hidden = PhantomPath.HasPhantomPath;
        }

        public static void ShedProjector(Pawn pawn, bool dropItem = true)
        {
            ThingDef def = dropItem && PLPDefOf.PLP_Projector != null ? DefDatabase<ThingDef>.GetNamedSilentFail(PLPDefOf.PLP_Projector.defName) : null;
            if (def != null)
            {
                Thing item = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                if (pawn.Spawned)
                {
                    GenPlace.TryPlaceThing(item, pawn.Position, pawn.Map, ThingPlaceMode.Near);
                }
                else if (pawn.inventory == null || !pawn.inventory.innerContainer.TryAdd(item))
                {
                    item.Destroy();
                }
            }
            GrowEyes(pawn);
            if (pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
            }
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static void GrowEyes(Pawn pawn)
        {
            HediffDef eyeDef = PLPHDefOf.PLPH_NaturalPhantomEye;
            HediffSet set = pawn?.health?.hediffSet;
            if (eyeDef == null || set == null || pawn.Dead)
            {
                return;
            }
            bool changed = false;
            foreach (BodyPartRecord eye in pawn.RaceProps.body.AllParts.Where(p => p.def == BodyPartDefOf.Eye))
            {
                if (eye.parent != null && set.PartIsMissing(eye.parent))
                {
                    continue;
                }
                Hediff added = set.GetDirectlyAddedPartFor(eye);
                if (added != null && !PhantomProjection.IsPhantom(added.def))
                {
                    continue;
                }
                if (added == null || added.def != eyeDef)
                {
                    foreach (Hediff h in set.hediffs.Where(h => h.Part == eye).ToList())
                    {
                        pawn.health.RemoveHediff(h);
                    }
                    pawn.health.AddHediff(HediffMaker.MakeHediff(eyeDef, pawn, eye), eye);
                    changed = true;
                }
            }
            if (changed)
            {
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            }
        }
    }
}
