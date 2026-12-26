using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    public static class HoverCaravan
    {
        private const float Impassable = 1000f;

        private static int depth;
        private static PlanetLayer openLayer;
        private static readonly Dictionary<PlanetLayer, int[]> WaterTiles = new Dictionary<PlanetLayer, int[]>();

        public static bool Active => depth > 0;

        public static bool Is(Caravan caravan)
        {
            List<Pawn> pawns = caravan?.PawnsListForReading;
            if (pawns == null || pawns.Count == 0)
            {
                return false;
            }
            for (int i = 0; i < pawns.Count; i++)
            {
                if (!FloatingThrone.Has(pawns[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool Enter(Caravan caravan)
        {
            if (!UnityData.IsInMainThread || !Is(caravan) || !caravan.Tile.Valid)
            {
                return false;
            }
            if (depth == 0)
            {
                openLayer = caravan.Tile.Layer;
                SetWater(openLayer, WaterDifficulty);
            }
            depth++;
            return true;
        }

        public static void Exit(bool entered)
        {
            if (!entered || depth <= 0)
            {
                return;
            }
            depth--;
            if (depth == 0 && openLayer != null)
            {
                SetWater(openLayer, Impassable);
                openLayer = null;
            }
        }

        private static void SetWater(PlanetLayer layer, float value)
        {
            if (!Find.WorldPathGrid.layerMovementDifficulty.TryGetValue(layer, out float[] costs))
            {
                return;
            }
            int[] water = WaterOn(layer);
            for (int i = 0; i < water.Length; i++)
            {
                costs[water[i]] = value;
            }
        }

        private static int[] WaterOn(PlanetLayer layer)
        {
            if (!WaterTiles.TryGetValue(layer, out int[] water))
            {
                List<int> found = new List<int>();
                for (int i = 0; i < layer.TilesCount; i++)
                {
                    if (IsWater(new PlanetTile(i, layer)))
                    {
                        found.Add(i);
                    }
                }
                water = found.ToArray();
                WaterTiles[layer] = water;
            }
            return water;
        }

        public static bool IsWater(PlanetTile tile)
        {
            if (!tile.Valid || !Find.WorldGrid.InBounds(tile))
            {
                return false;
            }
            Tile t = Find.WorldGrid[tile];
            return t.PrimaryBiome != null && t.PrimaryBiome.impassable && t.hilliness != Hilliness.Impassable;
        }

        public static float WaterDifficulty => Mathf.Min(FloatingThrone.Settings?.oceanMovementDifficulty ?? 1f, Impassable - 1f);

        public static bool Floats(Pawn pawn)
        {
            ThingDef stuff = FloatingThrone.Of(pawn)?.stuff;
            return stuff?.stuffProps?.categories != null && stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Woody);
        }
    }

    [HarmonyPatch(typeof(Caravan_PathFollower), "TryEnterNextPathTile")]
    public static class Patch_EnterNextTile_Hover
    {
        public static void Prefix(Caravan ___caravan, out bool __state) => __state = HoverCaravan.Enter(___caravan);
        public static void Finalizer(bool __state) => HoverCaravan.Exit(__state);
    }

    [HarmonyPatch(typeof(Caravan_PathFollower), nameof(Caravan_PathFollower.PatherTickInterval))]
    public static class Patch_PatherTick_Hover
    {
        public static void Postfix(Caravan ___caravan, int delta)
        {
            if (___caravan == null || ___caravan.Destroyed || (Find.TickManager.TicksGame + ___caravan.ID) % 60 >= delta
                || !HoverCaravan.IsWater(___caravan.Tile))
            {
                return;
            }
            foreach (Pawn pawn in ___caravan.PawnsListForReading.ToArray())
            {
                if (pawn.Dead || !pawn.Downed || HoverCaravan.Floats(pawn))
                {
                    continue;
                }
                string name = pawn.LabelShort;
                pawn.Kill(null);
                if (pawn.Dead)
                {
                    pawn.Corpse?.Destroy();
                    Messages.Message("PLPH_SankIntoDepths".Translate(name), ___caravan, MessageTypeDefOf.PawnDeath);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Caravan_PathFollower), nameof(Caravan_PathFollower.StartPath))]
    public static class Patch_StartPath_Hover
    {
        public static void Prefix(Caravan ___caravan, out bool __state) => __state = HoverCaravan.Enter(___caravan);
        public static void Finalizer(bool __state) => HoverCaravan.Exit(__state);
    }

    [HarmonyPatch(typeof(WorldPathing), nameof(WorldPathing.FindPath))]
    public static class Patch_FindPath_Hover
    {
        public static void Prefix(Caravan caravan, out bool __state) => __state = HoverCaravan.Enter(caravan);
        public static void Finalizer(bool __state) => HoverCaravan.Exit(__state);
    }

    [HarmonyPatch(typeof(CaravanUtility), nameof(CaravanUtility.BestGotoDestNear))]
    public static class Patch_BestGotoDest_Hover
    {
        public static void Prefix(Caravan c, out bool __state) => __state = HoverCaravan.Enter(c);
        public static void Finalizer(bool __state) => HoverCaravan.Exit(__state);
    }

    [HarmonyPatch(typeof(WorldReachability), nameof(WorldReachability.CanReach), new[] { typeof(PlanetTile), typeof(PlanetTile) })]
    public static class Patch_CanReach_Hover
    {
        public static void Postfix(PlanetTile startTile, PlanetTile destTile, ref bool __result)
        {
            if (!__result && HoverCaravan.Active && startTile.Valid && destTile.Valid && startTile.Layer == destTile.Layer
                && Find.WorldPathGrid.Passable(destTile))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(WorldPathGrid), nameof(WorldPathGrid.CalculatedMovementDifficultyAt))]
    public static class Patch_MovementDifficulty_Hover
    {
        public static void Postfix(PlanetTile tile, ref float __result)
        {
            if (HoverCaravan.Active && __result >= 1000f && HoverCaravan.IsWater(tile))
            {
                __result = HoverCaravan.WaterDifficulty;
            }
        }
    }

    [HarmonyPatch(typeof(CaravanTweenerUtility), nameof(CaravanTweenerUtility.PatherTweenedPosRoot))]
    public static class Patch_TweenedPos_Hover
    {
        public static void Postfix(Caravan caravan, ref Vector3 __result)
        {
            Caravan_PathFollower pather = caravan?.pather;
            if (pather == null || !caravan.Spawned || !pather.Moving || !pather.nextTile.Valid || pather.nextTileCostTotal <= 0f
                || !HoverCaravan.IsWater(pather.nextTile) || !HoverCaravan.Is(caravan))
            {
                return;
            }
            WorldGrid grid = Find.WorldGrid;
            float t = Mathf.Clamp01(1f - pather.nextTileCostLeft / pather.nextTileCostTotal);
            PlanetTile from = pather.nextTile == caravan.Tile && pather.previousTileForDrawingIfInDoubt.Valid
                ? pather.previousTileForDrawingIfInDoubt
                : caravan.Tile;
            __result = grid.GetTileCenter(pather.nextTile) * t + grid.GetTileCenter(from) * (1f - t);
        }
    }

    [HarmonyPatch(typeof(CaravanUtility), nameof(CaravanUtility.GetTileCurrentlyOver))]
    public static class Patch_TileCurrentlyOver_Hover
    {
        public static void Postfix(Caravan caravan, ref PlanetTile __result)
        {
            Caravan_PathFollower pather = caravan?.pather;
            if (pather == null || !pather.Moving || !pather.nextTile.Valid || pather.nextTileCostTotal <= 0f
                || __result == pather.nextTile || !HoverCaravan.IsWater(pather.nextTile) || !HoverCaravan.Is(caravan))
            {
                return;
            }
            if (1f - pather.nextTileCostLeft / pather.nextTileCostTotal > 0.5f)
            {
                __result = pather.nextTile;
            }
        }
    }

    [HarmonyPatch(typeof(CaravanIncidentUtility), nameof(CaravanIncidentUtility.CanFireIncidentWhichWantsToGenerateMapAt))]
    public static class Patch_CaravanIncident_Water
    {
        public static void Postfix(PlanetTile tile, ref bool __result)
        {
            if (__result && HoverCaravan.IsWater(tile))
            {
                __result = false;
            }
        }
    }
}
