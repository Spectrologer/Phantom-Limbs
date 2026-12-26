using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace PhantomLimbsPhantoms
{
    [StaticConstructorOnStartup]
    public static class JungushmoreFood
    {
        public const FoodTypeFlags Leather = (FoodTypeFlags)0x4000;

        public const float LeatherNutrition = 0.05f;

        static JungushmoreFood()
        {
            SoundDef sound = DefDatabase<SoundDef>.GetNamedSilentFail("RawMeat_Eat");
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (!def.IsLeather || def.ingestible != null)
                {
                    continue;
                }
                def.ingestible = new IngestibleProperties
                {
                    parent = def,
                    foodType = Leather,
                    preferability = FoodPreferability.DesperateOnlyForHumanlikes,
                    tasteThought = ThoughtDefOf.AteRawFood,
                    ingestEffect = EffecterDefOf.EatMeat,
                    ingestSound = sound,
                };
                def.SetStatBaseValue(StatDefOf.Nutrition, LeatherNutrition);
            }
        }

        public static bool Grazes(Pawn pawn)
        {
            return NeoOrgans.First(pawn, o => o.Ext.eatsRoughFood) != null;
        }

        public static FoodTypeFlags SearchFoodType(FoodTypeFlags raceFoodType, Pawn eater)
        {
            FoodTypeFlags type = AnimalBodyLife.Diet(eater)?.foodType ?? raceFoodType;
            return Grazes(eater) ? type | FoodTypeFlags.Plant : type;
        }

        public static bool ExtraEdible(Pawn pawn, ThingDef food)
        {
            return food?.ingestible != null && (food.category == ThingCategory.Item || food.category == ThingCategory.Plant)
                && food.ingestible.preferability != FoodPreferability.Undefined
                && (food.ingestible.foodType & (FoodTypeFlags.Plant | Leather)) != 0
                && Grazes(pawn);
        }
    }

    [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.FoodIsSuitable))]
    public static class Patch_FoodIsSuitable_Jungushmore
    {
        public static void Postfix(Pawn p, ThingDef food, ref bool __result)
        {
            RaceProperties diet = AnimalBodyLife.Diet(p);
            if (diet != null && p.needs?.food != null && !p.DevelopmentalStage.Baby())
            {
                __result = diet.CanEverEat(food) || JungushmoreFood.ExtraEdible(p, food);
                return;
            }
            if (!__result && p?.needs?.food != null && !p.DevelopmentalStage.Baby() && JungushmoreFood.ExtraEdible(p, food))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_IngestOption_Jungushmore
    {
        [System.ThreadStatic]
        public static Pawn Current;

        private static MethodBase Target => AccessTools.Method(typeof(FloatMenuOptionProvider_Ingest), "GetSingleOptionFor", new[] { typeof(Thing), typeof(FloatMenuContext) });

        public static bool Prepare() => Target != null;

        public static MethodBase TargetMethod() => Target;

        public static void Prefix(FloatMenuContext context)
        {
            Current = context?.FirstSelectedPawn;
        }

        public static void Finalizer()
        {
            Current = null;
        }
    }

    [HarmonyPatch(typeof(RaceProperties), nameof(RaceProperties.CanEverEat), new[] { typeof(ThingDef) })]
    public static class Patch_CanEverEat_Jungushmore
    {
        public static void Postfix(RaceProperties __instance, ThingDef t, ref bool __result)
        {
            Pawn pawn = Patch_IngestOption_Jungushmore.Current;
            RaceProperties diet = AnimalBodyLife.Diet(pawn);
            if (diet != null && pawn.RaceProps == __instance)
            {
                __result = diet.CanEverEat(t) || JungushmoreFood.ExtraEdible(pawn, t);
                return;
            }
            if (!__result && pawn != null && pawn.RaceProps == __instance && JungushmoreFood.ExtraEdible(pawn, t))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.BestFoodSourceOnMap))]
    public static class Patch_BestFoodSource_Jungushmore
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            FieldInfo foodType = AccessTools.Field(typeof(RaceProperties), nameof(RaceProperties.foodType));
            MethodInfo widen = AccessTools.Method(typeof(JungushmoreFood), nameof(JungushmoreFood.SearchFoodType));
            bool found = false;
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.LoadsField(foodType))
                {
                    found = true;
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Call, widen);
                }
            }
            if (!found)
            {
                Log.Warning("[Phantom Limbs: Phantoms] Jungushmore grazing: food search changed, holders won't look for plants on their own.");
            }
        }
    }

    [HarmonyPatch(typeof(JobDriver_Ingest), "PrepareToIngestToils")]
    public static class Patch_IngestToils_Graze
    {
        private static readonly MethodInfo NonToolUser = AccessTools.Method(typeof(JobDriver_Ingest), "PrepareToIngestToils_NonToolUser");

        public static bool Prepare() => NonToolUser != null;

        public static bool Prefix(JobDriver_Ingest __instance, ref IEnumerable<Toil> __result)
        {
            Thing food = __instance.job?.GetTarget(TargetIndex.A).Thing;
            if (!(food is Plant) || !food.Spawned || !__instance.pawn.RaceProps.ToolUser)
            {
                return true;
            }
            __result = (IEnumerable<Toil>)NonToolUser.Invoke(__instance, null);
            return false;
        }
    }

    [HarmonyPatch(typeof(FoodUtility), nameof(FoodUtility.WillEat), new[] { typeof(Pawn), typeof(Thing), typeof(Pawn), typeof(bool), typeof(bool) })]
    public static class Patch_WillEat_JungushmoreCrops
    {
        public static void Postfix(Pawn p, Thing food, ref bool __result)
        {
            if (__result && food is Plant plant && plant.Spawned && p != null && !p.RaceProps.Eats(FoodTypeFlags.Plant) && plant.IsCrop)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.Ingested))]
    public static class Patch_Ingested_NeoOrgans
    {
        private static readonly string[] AcceptingPrecepts =
            { "Cannibalism_Acceptable", "Cannibalism_Preferred", "Cannibalism_RequiredStrong", "Cannibalism_RequiredRavenous" };

        private static bool AcceptsCannibalism(Pawn pawn)
        {
            return pawn.story?.traits != null && (pawn.story.traits.allTraits.Any(t => t.def.defName == "Cannibal" || t.def == TraitDefOf.Psychopath))
                || pawn.Ideo != null && pawn.Ideo.PreceptsListForReading.Any(p => AcceptingPrecepts.Contains(p.def.defName));
        }

        public static void Postfix(Thing __instance, Pawn ingester)
        {
            if (ingester == null || !__instance.def.IsNutritionGivingIngestible || !NeoOrgans.HasAny(ingester)
                || FoodUtility.IsHumanlikeCorpseOrHumanlikeMeatOrIngredient(__instance) && !AcceptsCannibalism(ingester))
            {
                return;
            }
            NeoOrgans.OnIngested(ingester);
            Need_Food food = ingester.needs?.food;
            float fullness = NeoOrgans.Sum(ingester, o => NeoOrganExtension.At(o.Ext.ingestFullnessPerLevel, o.Level));
            if (food != null && fullness > 0f)
            {
                food.CurLevel += food.MaxLevel * fullness;
            }
        }
    }
}
