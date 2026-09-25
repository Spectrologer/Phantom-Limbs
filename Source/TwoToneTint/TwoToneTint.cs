using System;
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
            Harmony harmony = new Harmony("Hauntologist.TwoToneTint");
            harmony.PatchAll(typeof(TwoToneTintMod).Assembly);
            int recipes = SecondaryStuffRecipes.Inject();
            Log.Message("[Two Tone Tint] loaded; worn apparel honours DrawColorTwo; dye goes to the second colour on two-material items; secondary-stuff ingredient added to " + recipes + " recipe(s).");
        }
    }

    /// <summary>
    /// Declares that a thing carries a second material alongside its normal stuff.
    /// The normal stuff tints the mask's red channel. The second material tints the green channel.
    ///
    /// When costCount is above zero, the thing's Make_ recipe gains an extra ingredient slot that
    /// accepts any stuff in stuffCategories, and whatever the crafter puts there is recorded on the
    /// product. A thing made any other way gets a random accepted material weighted by commonality,
    /// the same way vanilla randomises the normal stuff, unless randomWhenUnset is false.
    ///
    /// A dye applied at a styling station recolours the second-material regions and never the
    /// normal-stuff regions, so dyeing a steel-and-cloth item recolours the cloth and leaves the steel.
    /// </summary>
    public class CompProperties_SecondaryStuff : CompProperties
    {
        public List<StuffCategoryDef> stuffCategories = new List<StuffCategoryDef>();

        /// <summary>How many of the second material a bill consumes. Zero adds no ingredient.</summary>
        public int costCount = 0;

        /// <summary>Shown before the material name in the inspect pane, e.g. "Cloth: devilstrand".</summary>
        public string label = "Second material";

        /// <summary>Give things made outside a bill a random accepted material instead of none.</summary>
        public bool randomWhenUnset = true;

        public CompProperties_SecondaryStuff()
        {
            compClass = typeof(CompSecondaryStuff);
        }

        public bool Accepts(ThingDef def)
        {
            if (def == null || !def.IsStuff || def.stuffProps == null || def.stuffProps.categories == null)
            {
                return false;
            }
            for (int i = 0; i < def.stuffProps.categories.Count; i++)
            {
                if (stuffCategories.Contains(def.stuffProps.categories[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private List<ThingDef> candidates;

        public List<ThingDef> Candidates
        {
            get
            {
                if (candidates == null)
                {
                    candidates = DefDatabase<ThingDef>.AllDefsListForReading
                        .Where(d => Accepts(d) && d.stuffProps.commonality > 0f)
                        .ToList();
                }
                return candidates;
            }
        }

        public ThingDef RandomStuff()
        {
            List<ThingDef> list = Candidates;
            return list.Count == 0 ? null : list.RandomElementByWeight(d => d.stuffProps.commonality);
        }
    }

    public class CompSecondaryStuff : ThingComp
    {
        public ThingDef stuff;

        public CompProperties_SecondaryStuff Props => (CompProperties_SecondaryStuff)props;

        public bool HasStuff => stuff != null && stuff.stuffProps != null;

        public Color StuffColor => HasStuff ? stuff.stuffProps.color : Color.white;

        public override void PostPostMake()
        {
            // Runs for every creation. A bill's product is overwritten afterwards by the recipe hook.
            if (stuff == null && Props.randomWhenUnset)
            {
                stuff = Props.RandomStuff();
            }
        }

        public override void PostExposeData()
        {
            Scribe_Defs.Look(ref stuff, "secondaryStuff");
        }

        public override string CompInspectStringExtra()
        {
            return HasStuff ? Props.label + ": " + stuff.LabelCap : null;
        }

        public override string GetDescriptionPart()
        {
            return HasStuff ? Props.label + ": " + stuff.LabelCap : null;
        }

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

    /// <summary>Per-def cache of whether a def declares the comp, so the colour getters stay cheap.</summary>
    internal static class TwoToneDefs
    {
        private static readonly Dictionary<ThingDef, bool> cache = new Dictionary<ThingDef, bool>();

        public static bool IsTwoTone(ThingDef def)
        {
            if (def == null)
            {
                return false;
            }
            bool result;
            if (!cache.TryGetValue(def, out result))
            {
                result = def.GetCompProperties<CompProperties_SecondaryStuff>() != null;
                cache[def] = result;
            }
            return result;
        }
    }

    /// <summary>
    /// On a two-material item the first colour is always the normal stuff. Vanilla lets an active
    /// dye (CompColorable) replace the first colour, which would recolour the metal; here the dye is
    /// routed to the second colour instead (see the DrawColorTwo patch), so the first stays the stuff.
    /// Apparel's own override still applies its corpse and statue recolours on top of this.
    /// </summary>
    [HarmonyPatch(typeof(ThingWithComps), nameof(Thing.DrawColor), MethodType.Getter)]
    public static class Patch_DrawColor_SecondaryStuff
    {
        public static bool Prefix(ThingWithComps __instance, ref Color __result)
        {
            if (!TwoToneDefs.IsTwoTone(__instance.def))
            {
                return true;
            }
            if (__instance.Stuff != null)
            {
                __result = __instance.def.GetColorForStuff(__instance.Stuff);
            }
            else if (__instance.def.graphicData != null)
            {
                __result = __instance.def.graphicData.color;
            }
            else
            {
                __result = Color.white;
            }
            return false;
        }
    }

    /// <summary>
    /// The second colour of a two-material item: an active dye first, then the recorded second
    /// material, else whatever the def says. Thing is the only class that declares this getter, so
    /// this covers ground items and, through the worn-graphic patch below, worn apparel.
    /// </summary>
    [HarmonyPatch(typeof(Thing), nameof(Thing.DrawColorTwo), MethodType.Getter)]
    public static class Patch_DrawColorTwo_SecondaryStuff
    {
        public static void Postfix(Thing __instance, ref Color __result)
        {
            ThingWithComps twc = __instance as ThingWithComps;
            if (twc == null || !TwoToneDefs.IsTwoTone(twc.def))
            {
                return;
            }
            CompColorable dye = twc.GetComp<CompColorable>();
            if (dye != null && dye.Active)
            {
                __result = dye.Color;
                return;
            }
            CompSecondaryStuff comp = twc.GetComp<CompSecondaryStuff>();
            if (comp != null && comp.HasStuff)
            {
                __result = comp.StuffColor;
            }
        }
    }

    /// <summary>
    /// Records the second material when a bill produces the thing. The recipe's first slot is the
    /// normal stuff and the game takes the product's material from the first gathered ingredient,
    /// so the second-material slot is always appended last and cannot become the product's stuff.
    /// </summary>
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
            for (int i = 0; i < ingredients.Count; i++)
            {
                ThingDef def = ingredients[i]?.def;
                if (comp.Props.Accepts(def) && def != product.Stuff)
                {
                    comp.stuff = def;
                    break;
                }
            }
            if (product.Stuff != null && comp.Props.Accepts(product.Stuff))
            {
                Log.Warning("[Two Tone Tint] " + product.def.defName + " was made from " + product.Stuff.defName + ", which is a secondary-stuff category. The secondary slot must stay last in the recipe.");
            }
        }
    }

    /// <summary>
    /// Adds the second-material ingredient to every recipe that produces a thing declaring
    /// CompProperties_SecondaryStuff with a costCount. Runs once at startup, after the game has
    /// generated Make_ recipes from recipeMaker, so no hand-written RecipeDef is needed.
    /// </summary>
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
                foreach (RecipeDef recipe in DefDatabase<RecipeDef>.AllDefs)
                {
                    if (recipe.products == null || !recipe.products.Any(p => p.thingDef == def))
                    {
                        continue;
                    }
                    if (recipe.ingredients == null)
                    {
                        recipe.ingredients = new List<IngredientCount>();
                    }

                    IngredientCount slot = new IngredientCount();
                    for (int i = 0; i < props.stuffCategories.Count; i++)
                    {
                        slot.filter.SetAllow(props.stuffCategories[i], true);
                    }
                    slot.SetBaseCount(props.costCount);
                    recipe.ingredients.Add(slot);   // last, so the first slot stays the product's stuff

                    for (int i = 0; i < props.stuffCategories.Count; i++)
                    {
                        recipe.fixedIngredientFilter?.SetAllow(props.stuffCategories[i], true);
                        recipe.defaultIngredientFilter?.SetAllow(props.stuffCategories[i], true);
                    }
                    count++;
                }
            }
            return count;
        }
    }

    /// <summary>
    /// Lets a worn apparel item tint two regions with two different colours.
    ///
    /// ApparelGraphicRecordGetter builds the worn graphic with GraphicDatabase.Get(path, shader,
    /// drawSize, color) and never reads DrawColorTwo, so the green half of a mask can never show
    /// on a pawn. This rebuilds the record's graphic with the apparel's DrawColorTwo.
    ///
    /// Only fires for apparel with a non-white DrawColorTwo and a worn graphic mask, and never for
    /// statues, so everything else keeps vanilla behaviour exactly.
    /// </summary>
    [HarmonyPatch(typeof(ApparelGraphicRecordGetter), nameof(ApparelGraphicRecordGetter.TryGetGraphicApparel))]
    public static class Patch_ApparelGraphic_TwoTone
    {
        private static readonly HashSet<string> logged = new HashSet<string>();

        public static void Postfix(Apparel apparel, bool forStatue, bool __result, ref ApparelGraphicRecord rec)
        {
            if (!__result || forStatue || apparel == null)
            {
                return;
            }

            ThingDef def = apparel.def;
            if (def == null || def.apparel == null || !def.apparel.useWornGraphicMask)
            {
                return;
            }

            Color colorTwo = apparel.DrawColorTwo;
            if (colorTwo == Color.white)
            {
                return;
            }

            Graphic graphic = rec.graphic;
            if (graphic == null || graphic.colorTwo == colorTwo)
            {
                return;
            }

            Graphic tinted = GraphicDatabase.Get(graphic.GetType(), graphic.path, graphic.Shader, graphic.drawSize, graphic.color, colorTwo, graphic.maskPath);
            if (tinted == null)
            {
                return;
            }

            rec = new ApparelGraphicRecord(tinted, rec.sourceApparel);

            if (logged.Add(def.defName))
            {
                Log.Message("[Two Tone Tint] " + def.defName + ": worn graphic rebuilt with colorTwo " + colorTwo + " (path " + graphic.path + ")");
            }
        }
    }
}
