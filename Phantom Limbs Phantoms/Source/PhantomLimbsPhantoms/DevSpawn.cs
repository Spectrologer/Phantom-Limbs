using System.Linq;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public static class DevSpawn
    {
        [DebugAction("Spawning", "Spawn Throne Phantom", false, false, false, false, false, 1000, false,
            actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnThronePhantom()
        {
            Pawn pawn = SpawnPhantom();
            if (pawn == null)
            {
                return;
            }
            foreach (Apparel worn in pawn.apparel?.WornApparel.ToList() ?? new System.Collections.Generic.List<Apparel>())
            {
                if (!PhantomBody.IsHeadApparel(worn.def))
                {
                    pawn.apparel.Remove(worn);
                    worn.Destroy();
                }
            }
            FloatingThrone.Install(pawn, RandomThrone());
            pawn.psychicEntropy?.OffsetPsyfocusDirectly(1f);
        }

        [DebugAction("Spawning", "Spawn Phantom", false, false, false, false, false, 1000, false,
            actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnPhantomColonist()
        {
            SpawnPhantom();
        }

        private static Pawn SpawnPhantom()
        {
            Map map = Find.CurrentMap;
            IntVec3 cell = UI.MouseCell();
            if (map == null || !cell.InBounds(map) || !cell.Standable(map))
            {
                return null;
            }
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, developmentalStages: DevelopmentalStage.Adult));
            GenSpawn.Spawn(pawn, cell, map);

            int level = Rand.RangeInclusive(1, 6);
            int current = pawn.GetPsylinkLevel();
            if (ModsConfig.RoyaltyActive && level != current)
            {
                pawn.ChangePsylinkLevel(level - current, false);
            }
            if (!pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector))
            {
                pawn.health.AddHediff(PLPDefOf.PLP_Projector, pawn.health.hediffSet.GetBrain());
            }
            if (!pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_Phantom))
            {
                pawn.health.AddHediff(PLPHDefOf.PLPH_Phantom);
            }
            PhantomPath.ShedGauntlets(pawn);
            JadeGauntlets.Update(pawn);
            pawn.psychicEntropy?.OffsetPsyfocusDirectly(1f);
            return pawn;
        }

        private static Thing RandomThrone()
        {
            ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
            ThingDef stuff = GenStuff.AllowedStuffsFor(def).RandomElementWithFallback(GenStuff.DefaultStuffFor(def));
            Thing item = ThingMaker.MakeThing(def, stuff);
            ThingComp comp = FloatingThrone.SecondaryOf(item);
            ThingDef textile = DefDatabase<ThingDef>.AllDefs
                .Where(d => d.stuffProps?.categories != null
                    && (d.stuffProps.categories.Contains(StuffCategoryDefOf.Fabric) || d.stuffProps.categories.Contains(StuffCategoryDefOf.Leathery)))
                .RandomElementWithFallback();
            if (comp != null && textile != null)
            {
                Traverse.Create(comp).Field("stuff").SetValue(textile);
            }
            item.TryGetComp<CompQuality>()?.SetQuality(QualityUtility.AllQualityCategories.RandomElement(), ArtGenerationContext.Colony);
            return item;
        }
    }
}
