using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwoToneTint
{
    [StaticConstructorOnStartup]
    public static class TwoToneTintMod
    {
        static TwoToneTintMod()
        {
            new Harmony("Hauntologist.TwoToneTint").PatchAll(typeof(TwoToneTintMod).Assembly);
            int recipes = SecondaryStuffRecipes.Inject();
            Log.Message("[Two Tone Tint] loaded; worn apparel honours DrawColorTwo; dye goes to the cloth on two-material items; secondary-stuff ingredient added to " + recipes + " recipe(s).");
        }
    }

    public class CompProperties_SecondaryStuff : CompProperties
    {
        public List<StuffCategoryDef> stuffCategories = new List<StuffCategoryDef>();

        public int costCount = 0;

        public string label = "Second material";

        public bool randomWhenUnset = true;

        public string dyedPartTexPath;

        public CompProperties_SecondaryStuff()
        {
            compClass = typeof(CompSecondaryStuff);
        }

        public bool Accepts(ThingDef def)
        {
            return def != null && def.IsStuff && def.stuffProps?.categories != null
                && def.stuffProps.categories.Any(c => stuffCategories.Contains(c));
        }

        private List<ThingDef> candidates;

        public ThingDef RandomStuff()
        {
            candidates ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(d => Accepts(d) && d.stuffProps.commonality > 0f).ToList();
            return candidates.Count == 0 ? null : candidates.RandomElementByWeight(d => d.stuffProps.commonality);
        }
    }

    public class CompSecondaryStuff : ThingComp
    {
        public ThingDef stuff;

        public CompProperties_SecondaryStuff Props => (CompProperties_SecondaryStuff)props;

        public bool HasStuff => stuff?.stuffProps != null;

        public Color StuffColor => HasStuff ? stuff.stuffProps.color : Color.white;

        public override void PostPostMake()
        {
            if (stuff == null && Props.randomWhenUnset)
            {
                stuff = Props.RandomStuff();
            }
        }

        public override void PostExposeData()
        {
            Scribe_Defs.Look(ref stuff, "secondaryStuff");
        }

        private string MaterialLine => HasStuff ? Props.label + ": " + stuff.LabelCap : null;

        public override string CompInspectStringExtra() => MaterialLine;

        public override string GetDescriptionPart() => MaterialLine;

        public override bool AllowStackWith(Thing other)
        {
            CompSecondaryStuff o = (other as ThingWithComps)?.GetComp<CompSecondaryStuff>();
            return o != null && o.stuff == stuff;
        }

        public override void PostSplitOff(Thing piece)
        {
            CompSecondaryStuff p = (piece as ThingWithComps)?.GetComp<CompSecondaryStuff>();
            if (p != null)
            {
                p.stuff = stuff;
            }
        }
    }

    internal static class TwoTone
    {
        private static readonly Dictionary<ThingDef, bool> isTwoTone = new Dictionary<ThingDef, bool>();

        public static bool Is(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }
            lock (isTwoTone)
            {
                if (!isTwoTone.TryGetValue(def, out bool result))
                {
                    result = def.GetCompProperties<CompProperties_SecondaryStuff>() != null;
                    isTwoTone[def] = result;
                }
                return result;
            }
        }

        private static bool IsCloth(ThingDef stuff)
        {
            List<StuffCategoryDef> cats = stuff?.stuffProps?.categories;
            return cats != null && (cats.Contains(StuffCategoryDefOf.Fabric) || cats.Contains(StuffCategoryDefOf.Leathery));
        }

        public static bool DyesSecond(Thing thing)
        {
            return thing != null && Is(thing.def) && !IsCloth(thing.Stuff);
        }

        public static Color StuffColor(Thing thing)
        {
            if (thing.Stuff != null)
            {
                return thing.def.GetColorForStuff(thing.Stuff);
            }
            return thing.def.graphicData?.color ?? Color.white;
        }

        public static Color SecondColor(ThingWithComps thing)
        {
            CompSecondaryStuff comp = thing.GetComp<CompSecondaryStuff>();
            if (comp != null && comp.HasStuff)
            {
                return comp.StuffColor;
            }
            return thing.def.graphicData?.colorTwo ?? Color.white;
        }
    }

    [HarmonyPatch(typeof(ThingWithComps), nameof(Thing.DrawColor), MethodType.Getter)]
    public static class Patch_DrawColor_SecondaryStuff
    {
        public static bool Prefix(ThingWithComps __instance, ref Color __result)
        {
            if (!TwoTone.DyesSecond(__instance))
            {
                return true;
            }
            __result = TwoTone.StuffColor(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.DrawColorTwo), MethodType.Getter)]
    public static class Patch_DrawColorTwo_SecondaryStuff
    {
        public static void Postfix(Thing __instance, ref Color __result)
        {
            if (!(__instance is ThingWithComps twc) || !TwoTone.Is(twc.def))
            {
                return;
            }
            CompColorable dye = twc.GetComp<CompColorable>();
            __result = TwoTone.DyesSecond(twc) && dye != null && dye.Active ? dye.Color : TwoTone.SecondColor(twc);
        }
    }

    [HarmonyPatch(typeof(Apparel), nameof(Apparel.GetColorIgnoringTainted))]
    public static class Patch_ColorIgnoringTainted_SecondaryStuff
    {
        public static void Postfix(Apparel __instance, ref Color __result)
        {
            if (TwoTone.DyesSecond(__instance) && (__instance.StyleDef == null || __instance.StyleDef.color == default(Color)))
            {
                CompColorable dye = __instance.GetComp<CompColorable>();
                __result = dye != null && dye.Active ? dye.Color : TwoTone.SecondColor(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(CompColorable), nameof(CompColorable.Recolor))]
    public static class Patch_Recolor_ClearRequest
    {
        public static void Postfix(CompColorable __instance)
        {
            if (TwoTone.Is(__instance.parent?.def))
            {
                __instance.DesiredColor = null;
            }
        }
    }

    [HarmonyPatch(typeof(Widgets), nameof(Widgets.ColorSelectorIcon))]
    public static class Patch_ColorSelectorIcon_DyedPart
    {
        private static Dictionary<Texture, Texture2D> parts;

        private static Texture2D PartFor(Texture icon)
        {
            if (parts == null)
            {
                parts = new Dictionary<Texture, Texture2D>();
                foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    string path = def.GetCompProperties<CompProperties_SecondaryStuff>()?.dyedPartTexPath;
                    Texture2D part = path.NullOrEmpty() ? null : ContentFinder<Texture2D>.Get(path, false);
                    if (part != null && def.uiIcon != null)
                    {
                        parts[def.uiIcon] = part;
                    }
                }
            }
            return icon != null && parts.TryGetValue(icon, out Texture2D found) ? found : null;
        }

        public static bool Prefix(Rect rect, Texture icon, Color color)
        {
            Texture2D part = PartFor(icon);
            if (part == null)
            {
                return true;
            }
            GUI.color = Color.white;
            GUI.DrawTexture(rect, icon);
            GUI.color = color;
            GUI.DrawTexture(rect, part);
            GUI.color = Color.white;
            return false;
        }
    }

    [HarmonyPatch(typeof(GenRecipe), nameof(GenRecipe.MakeRecipeProducts))]
    public static class Patch_MakeRecipeProducts_SecondaryStuff
    {
        public static IEnumerable<Thing> Postfix(IEnumerable<Thing> __result, List<Thing> ingredients)
        {
            foreach (Thing product in __result)
            {
                Assign(product, ingredients);
                yield return product;
            }
        }

        private static void Assign(Thing product, List<Thing> ingredients)
        {
            CompSecondaryStuff comp = (product as ThingWithComps)?.GetComp<CompSecondaryStuff>();
            if (comp == null || ingredients.NullOrEmpty())
            {
                return;
            }
            ThingDef second = ingredients.Select(i => i?.def).FirstOrDefault(d => comp.Props.Accepts(d) && d != product.Stuff);
            if (second != null)
            {
                comp.stuff = second;
            }
            if (product.Stuff != null && comp.Props.Accepts(product.Stuff))
            {
                Log.Warning("[Two Tone Tint] " + product.def.defName + " was made from " + product.Stuff.defName + ", which is a secondary-stuff category. The secondary slot must stay last in the recipe.");
            }
        }
    }

    public static class SecondaryStuffRecipes
    {
        public static int Inject()
        {
            int count = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                CompProperties_SecondaryStuff props = def.GetCompProperties<CompProperties_SecondaryStuff>();
                if (props == null || props.costCount <= 0 || props.stuffCategories.NullOrEmpty())
                {
                    continue;
                }
                foreach (RecipeDef recipe in DefDatabase<RecipeDef>.AllDefs.Where(r => r.products != null && r.products.Any(p => p.thingDef == def)))
                {
                    recipe.ingredients ??= new List<IngredientCount>();
                    IngredientCount slot = new IngredientCount();
                    foreach (StuffCategoryDef cat in props.stuffCategories)
                    {
                        slot.filter.SetAllow(cat, true);
                        recipe.fixedIngredientFilter?.SetAllow(cat, true);
                        recipe.defaultIngredientFilter?.SetAllow(cat, true);
                    }
                    slot.SetBaseCount(props.costCount);
                    recipe.ingredients.Add(slot);
                    count++;
                }
            }
            return count;
        }
    }

    [HarmonyPatch(typeof(ApparelGraphicRecordGetter), nameof(ApparelGraphicRecordGetter.TryGetGraphicApparel))]
    public static class Patch_ApparelGraphic_TwoTone
    {
        public static void Postfix(Apparel apparel, bool forStatue, bool __result, ref ApparelGraphicRecord rec)
        {
            if (!__result || forStatue || apparel?.def?.apparel == null || !apparel.def.apparel.useWornGraphicMask)
            {
                return;
            }
            Color colorTwo = apparel.DrawColorTwo;
            Graphic graphic = rec.graphic;
            if (colorTwo == Color.white || graphic == null || graphic.colorTwo == colorTwo)
            {
                return;
            }
            Graphic tinted = GraphicDatabase.Get(graphic.GetType(), graphic.path, graphic.Shader, graphic.drawSize, graphic.color, colorTwo, graphic.maskPath);
            if (tinted != null)
            {
                rec = new ApparelGraphicRecord(tinted, rec.sourceApparel);
            }
        }
    }
}
