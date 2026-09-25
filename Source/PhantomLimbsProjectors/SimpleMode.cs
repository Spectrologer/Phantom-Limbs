using System.Collections.Generic;
using HarmonyLib;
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
            var remove = AccessTools.Method(typeof(DefDatabase<ResearchProjectDef>), "Remove");
            if (remove == null)
            {
                Log.Warning("[Phantom Limbs] DefDatabase<ResearchProjectDef>.Remove not found; simple mode leaves its research visible.");
                return;
            }
            // Snapshot: Remove edits the list being read.
            List<ResearchProjectDef> research = new List<ResearchProjectDef>(DefDatabase<ResearchProjectDef>.AllDefsListForReading);
            for (int i = 0; i < research.Count; i++)
            {
                if (research[i].HasModExtension<SimpleModeHidden>())
                {
                    remove.Invoke(null, new object[] { research[i] });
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
            var allRecipesCached = AccessTools.Field(typeof(ThingDef), "allRecipesCached");
            for (int i = 0; i < recipe.recipeUsers.Count; i++)
            {
                allRecipesCached?.SetValue(recipe.recipeUsers[i], null);
            }
            recipe.recipeUsers.Clear();
        }
    }
}
