using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // Marks a def that simple mode hides: things go untradeable and lose their recipes, recipes lose their users, research is removed.
    public class SimpleModeHidden : DefModExtension
    {
    }

    [StaticConstructorOnStartup]
    public static class SimpleModeStartup
    {
        public static readonly bool AppliedSimpleMode;

        static SimpleModeStartup()
        {
            AppliedSimpleMode = PhantomLimbsProjectorsMod.SimpleMode;
            if (!AppliedSimpleMode)
            {
                return;
            }
            HashSet<ThingDef> hiddenThings = new HashSet<ThingDef>();
            List<ThingDef> things = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].HasModExtension<SimpleModeHidden>())
                {
                    things[i].tradeability = Tradeability.None;
                    hiddenThings.Add(things[i]);
                }
            }
            List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (recipes[i].HasModExtension<SimpleModeHidden>() || MakesHidden(recipes[i], hiddenThings))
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
            // Snapshot: Remove edits the list being read.
            List<ResearchProjectDef> research = new List<ResearchProjectDef>(DefDatabase<ResearchProjectDef>.AllDefsListForReading);
            for (int i = 0; i < research.Count; i++)
            {
                if (research[i].HasModExtension<SimpleModeHidden>())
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
