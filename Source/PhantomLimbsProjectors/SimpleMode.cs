using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    [StaticConstructorOnStartup]
    public static class SimpleModeStartup
    {
        public static readonly bool AppliedSimpleMode;

        private static readonly string[] HiddenResearch = { "PLP_BallisticProjection", "PLP_BodyCasings", "PLP_Masks" };
        private static readonly string[] HiddenThings = { "PLP_JadeGauntlet", "PLP_BodyCage", "PLP_Helmet", "PLP_Mask", "PLP_HandCannon" };
        private static readonly string[] HiddenRecipes = { "PLP_InstallJadeGauntlet", "PLP_InstallHandCannon" };

        static SimpleModeStartup()
        {
            AppliedSimpleMode = PhantomLimbsProjectorsMod.SimpleMode;
            if (!AppliedSimpleMode)
            {
                return;
            }
            HashSet<ThingDef> hiddenThings = new HashSet<ThingDef>();
            for (int i = 0; i < HiddenThings.Length; i++)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(HiddenThings[i]);
                if (def != null)
                {
                    def.tradeability = Tradeability.None;
                    hiddenThings.Add(def);
                }
            }
            List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (System.Array.IndexOf(HiddenRecipes, recipes[i].defName) >= 0 || MakesHidden(recipes[i], hiddenThings))
                {
                    HideRecipe(recipes[i]);
                }
            }
            var remove = AccessTools.Method(typeof(DefDatabase<ResearchProjectDef>), "Remove");
            if (remove == null)
            {
                Log.Warning("[Phantom Limbs] DefDatabase<ResearchProjectDef>.Remove not found; simple mode leaves its research visible.");
            }
            else
            {
                for (int i = 0; i < HiddenResearch.Length; i++)
                {
                    ResearchProjectDef def = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(HiddenResearch[i]);
                    if (def != null)
                    {
                        remove.Invoke(null, new object[] { def });
                    }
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
