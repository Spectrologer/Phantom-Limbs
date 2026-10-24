using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // A second look for a thing, swapped in by the classic helmet setting. Paths are left as-is when unset.
    public class AlternateGraphicExtension : DefModExtension
    {
        public string texPath;
        public string wornGraphicPath;
    }

    [StaticConstructorOnStartup]
    public static class AlternateGraphics
    {
        private struct Paths
        {
            public string texPath;
            public string wornGraphicPath;
        }

        private static readonly Dictionary<ThingDef, Paths> originals = new Dictionary<ThingDef, Paths>();

        private static readonly FieldInfo cachedGraphic = Reflect.Field(typeof(GraphicData), "cachedGraphic", "the classic helmet shows on the ground only after a restart");
        private static readonly MethodInfo resolveIcon = Reflect.Method(typeof(BuildableDef), "ResolveIcon", "the classic helmet icon updates only after a restart");

        private static bool applied;

        static AlternateGraphics()
        {
            List<ThingDef> things = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].HasModExtension<AlternateGraphicExtension>())
                {
                    originals[things[i]] = new Paths { texPath = things[i].graphicData?.texPath, wornGraphicPath = things[i].apparel?.wornGraphicPath };
                }
            }
            Apply(PhantomLimbsProjectorsMod.ClassicHelmet);
        }

        public static void Apply(bool alternate)
        {
            if (alternate == applied)
            {
                return;
            }
            applied = alternate;
            foreach (KeyValuePair<ThingDef, Paths> entry in originals)
            {
                ThingDef def = entry.Key;
                AlternateGraphicExtension ext = def.GetModExtension<AlternateGraphicExtension>();
                string texPath = alternate && !ext.texPath.NullOrEmpty() ? ext.texPath : entry.Value.texPath;
                string wornPath = alternate && !ext.wornGraphicPath.NullOrEmpty() ? ext.wornGraphicPath : entry.Value.wornGraphicPath;
                if (def.apparel != null)
                {
                    def.apparel.wornGraphicPath = wornPath;
                }
                if (def.graphicData != null && def.graphicData.texPath != texPath)
                {
                    def.graphicData.texPath = texPath;
                    cachedGraphic?.SetValue(def.graphicData, null);
                    def.graphic = def.graphicData.Graphic;
                    resolveIcon?.Invoke(def, null);
                }
                Refresh(def);
            }
        }

        private static void Refresh(ThingDef def)
        {
            if (Current.ProgramState != ProgramState.Playing)
            {
                return;
            }
            List<Map> maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                List<Thing> things = maps[i].listerThings.ThingsOfDef(def);
                for (int j = 0; j < things.Count; j++)
                {
                    things[j].Notify_ColorChanged();
                }
            }
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive;
            for (int i = 0; i < pawns.Count; i++)
            {
                List<Apparel> worn = pawns[i].apparel?.WornApparel;
                if (worn == null)
                {
                    continue;
                }
                for (int j = 0; j < worn.Count; j++)
                {
                    if (worn[j].def == def)
                    {
                        worn[j].Notify_ColorChanged();
                    }
                }
            }
        }
    }
}
