using System.Collections.Concurrent;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class ThronePedestalExtension : DefModExtension
    {
        public Vector3 headOffset = new Vector3(0f, 0f, 0.5f);

        public Vector3 thronedHeadOffset = new Vector3(0f, 0f, 1.5f);

        public int flickerTicks = 60;

        public System.Collections.Generic.List<float> thronePsyfocusPerDayByLevel;

        public float throneRepairPerDay = 0.25f;
    }

    public class Building_ThronePedestal : Building_Bed
    {
        private Pawn resting;

        private bool loaded;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            loaded = respawningAfterLoad;
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (resting != null)
            {
                PedestalRest.GotUp(resting);
                resting = null;
            }
            base.DeSpawn(mode);
        }

        protected override void Tick()
        {
            base.Tick();
            Pawn now = GetCurOccupant(0);
            if (now != resting)
            {
                if (resting != null)
                {
                    PedestalRest.GotUp(resting);
                }
                if (now != null)
                {
                    PedestalRest.LayDown(now, loaded);
                }
                resting = now;
            }
            loaded = false;
            if (now != null && this.IsHashIntervalTick(RegenInterval))
            {
                PedestalRest.ThroneRegen(now, RegenInterval);
            }
        }

        private const int RegenInterval = 250;
    }

    public static class PedestalRest
    {
        private static readonly ConcurrentDictionary<Pawn, int> LaidDown = new ConcurrentDictionary<Pawn, int>();
        private static readonly ConcurrentDictionary<Pawn, int> GotUpAt = new ConcurrentDictionary<Pawn, int>();

        public static void ClearState()
        {
            LaidDown.Clear();
            GotUpAt.Clear();
        }

        private static ThronePedestalExtension settings;

        public static ThronePedestalExtension Settings => settings ?? (settings =
            PLPHDefOf.PLPH_ThronePedestal?.GetModExtension<ThronePedestalExtension>() ?? new ThronePedestalExtension());

        public static bool CanUse(Pawn pawn)
        {
            return PhantomPath.HasPhantomPath(pawn) && PhantomBody.HasFrame(pawn);
        }

        public static void LayDown(Pawn pawn, bool alreadyResting)
        {
            int now = Find.TickManager.TicksGame;
            GotUpAt.TryRemove(pawn, out _);
            LaidDown[pawn] = alreadyResting ? now - Settings.flickerTicks : now;
        }

        public static void GotUp(Pawn pawn)
        {
            LaidDown.TryRemove(pawn, out _);
            GotUpAt[pawn] = Find.TickManager.TicksGame;
        }

        public static void ThroneRegen(Pawn pawn, int ticks)
        {
            Hediff_FloatingThrone throne = FloatingThrone.Of(pawn);
            if (throne == null)
            {
                return;
            }
            throne.Repair(throne.MaxHitPoints * Settings.throneRepairPerDay * ticks / 60000f);
            if (pawn.psychicEntropy == null || Settings.thronePsyfocusPerDayByLevel.NullOrEmpty())
            {
                return;
            }
            float perDay = NeoOrganExtension.At(Settings.thronePsyfocusPerDayByLevel, pawn.GetPsylinkLevel());
            if (perDay > 0f)
            {
                pawn.psychicEntropy.OffsetPsyfocusDirectly(perDay * ticks / 60000f);
            }
        }

        public static Building_ThronePedestal PedestalOf(Pawn pawn)
        {
            return pawn != null && pawn.Spawned ? pawn.CurrentBed() as Building_ThronePedestal : null;
        }

        public static bool BodyHidden(Pawn pawn)
        {
            if (LaidDown.IsEmpty && GotUpAt.IsEmpty)
            {
                return false;
            }
            int flicker = Mathf.Max(1, Settings.flickerTicks);
            int now = Find.TickManager.TicksGame;
            if (LaidDown.TryGetValue(pawn, out int down) && PedestalOf(pawn) != null)
            {
                int since = now - down;
                return since >= flicker || (since % 4) < 4f * 0.66f * since / flicker;
            }
            if (GotUpAt.TryGetValue(pawn, out int up))
            {
                int since = now - up;
                if (since >= flicker)
                {
                    GotUpAt.TryRemove(pawn, out _);
                    return false;
                }
                return (since % 4) < 4f * 0.66f * (1f - (float)since / flicker);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(FleckMaker), nameof(FleckMaker.GetDataThrowMetaIcon))]
    public static class Patch_MetaIcon_Pedestal
    {
        public static void Postfix(IntVec3 cell, Map map, ref FleckCreationData __result)
        {
            if (map == null || !cell.InBounds(map))
            {
                return;
            }
            Building_ThronePedestal pedestal = cell.GetFirstThing<Building_ThronePedestal>(map);
            Pawn sleeper = pedestal?.GetCurOccupant(0);
            if (sleeper == null)
            {
                return;
            }
            ThronePedestalExtension rest = PedestalRest.Settings;
            float head = (FloatingThrone.Has(sleeper) ? rest.thronedHeadOffset : rest.headOffset).z;
            __result.spawnPosition.z += head - 0.25f;
        }
    }

    [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.CanUseBedEver))]
    public static class Patch_CanUseBedEver_Pedestal
    {
        public static void Postfix(Pawn p, ThingDef bedDef, ref bool __result)
        {
            if (!__result || bedDef == null)
            {
                return;
            }
            bool pedestal = bedDef.HasModExtension<ThronePedestalExtension>();
            if ((pedestal && !PedestalRest.CanUse(p)) || (!pedestal && FloatingThrone.Has(p)))
            {
                __result = false;
            }
        }
    }
}
