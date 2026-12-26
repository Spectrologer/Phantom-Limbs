using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class SimpleModeHidden : DefModExtension
    {
    }

    public class BetaArmorHidden : DefModExtension
    {
    }

    [StaticConstructorOnStartup]
    public static class SimpleModeStartup
    {
        public static readonly bool AppliedSimpleMode;

        public static readonly bool AppliedBetaArmors;

        private static bool IsHidden(Def def)
        {
            return (AppliedSimpleMode && def.HasModExtension<SimpleModeHidden>())
                || (!AppliedBetaArmors && def.HasModExtension<BetaArmorHidden>());
        }

        static SimpleModeStartup()
        {
            AppliedSimpleMode = PhantomLimbsProjectorsMod.SimpleMode;
            AppliedBetaArmors = PhantomLimbsProjectorsMod.BetaArmors;
            if (!AppliedSimpleMode && AppliedBetaArmors)
            {
                return;
            }
            HashSet<ThingDef> hiddenThings = new HashSet<ThingDef>();
            List<ThingDef> things = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < things.Count; i++)
            {
                if (IsHidden(things[i]))
                {
                    things[i].tradeability = Tradeability.None;
                    hiddenThings.Add(things[i]);
                }
            }
            List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (IsHidden(recipes[i]) || MakesHidden(recipes[i], hiddenThings))
                {
                    HideRecipe(recipes[i]);
                }
            }
            Action<ResearchProjectDef> remove = Reflect.Delegate<Action<ResearchProjectDef>>(
                Reflect.Method(typeof(DefDatabase<ResearchProjectDef>), "Remove", "simple mode leaves its research visible"));
            if (remove == null)
            {
                return;
            }
            List<ResearchProjectDef> research = new List<ResearchProjectDef>(DefDatabase<ResearchProjectDef>.AllDefsListForReading);
            for (int i = 0; i < research.Count; i++)
            {
                if (IsHidden(research[i]))
                {
                    remove(research[i]);
                }
            }
        }

        private static bool MakesHidden(RecipeDef recipe, HashSet<ThingDef> hiddenThings)
        {
            if (recipe.products == null)
            {
                return false;
            }
            for (int i = 0; i < recipe.products.Count; i++)
            {
                if (hiddenThings.Contains(recipe.products[i].thingDef))
                {
                    return true;
                }
            }
            return false;
        }

        private static void HideRecipe(RecipeDef recipe)
        {
            if (recipe.recipeUsers == null)
            {
                return;
            }
            for (int i = 0; i < recipe.recipeUsers.Count; i++)
            {
                AllRecipesCached?.SetValue(recipe.recipeUsers[i], null);
            }
            recipe.recipeUsers.Clear();
        }

        private static readonly FieldInfo AllRecipesCached =
            Reflect.Field(typeof(ThingDef), "allRecipesCached", "hidden recipes may stay listed on workbenches that were already built");
    }
}
