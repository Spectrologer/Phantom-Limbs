using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class MapComponent_Captor : MapComponent
    {
        public Pawn captor;

        public MapComponent_Captor(Map map) : base(map)
        {
        }

        public bool Holds(Thing t)
        {
            return captor != null && !captor.Dead && captor.Faction != null && t.Faction == captor.Faction;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref captor, "captor", saveDestroyedThings: true);
        }
    }

    [HarmonyPatch(typeof(Building), nameof(Building.ClaimableBy))]
    public static class Patch_Building_ClaimableBy
    {
        public static void Postfix(Building __instance, Faction by, ref AcceptanceReport __result)
        {
            if (!__result.Accepted || by != Faction.OfPlayer || DebugSettings.godMode)
            {
                return;
            }
            MapComponent_Captor comp = __instance.MapHeld?.GetComponent<MapComponent_Captor>();
            if (comp != null && comp.Holds(__instance))
            {
                __result = "PLP_CaptorHoldsBuilding".Translate(comp.captor.Named("CAPTOR"));
            }
        }
    }

    [HarmonyPatch(typeof(Building), nameof(Building.DeconstructibleBy))]
    public static class Patch_Building_DeconstructibleBy
    {
        public static void Postfix(Building __instance, Faction faction, ref AcceptanceReport __result)
        {
            if (!__result.Accepted || faction != Faction.OfPlayer || DebugSettings.godMode)
            {
                return;
            }
            MapComponent_Captor comp = __instance.MapHeld?.GetComponent<MapComponent_Captor>();
            if (comp != null && comp.Holds(__instance))
            {
                __result = "PLP_CaptorHoldsBuilding".Translate(comp.captor.Named("CAPTOR"));
            }
        }
    }
}
