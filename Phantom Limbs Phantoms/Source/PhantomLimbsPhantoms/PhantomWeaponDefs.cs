using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public static class PhantomWeaponDefs
    {
        public const string Prefix = "PLPH_Phantom_";

        public static void PatchEarly(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(DefGenerator), nameof(DefGenerator.GenerateImpliedDefs_PreResolve)),
                postfix: new HarmonyMethod(typeof(PhantomWeaponDefs), nameof(Generate)));
        }

        public static ThingDef PhantomOf(ThingDef weapon)
        {
            return weapon == null ? null : DefDatabase<ThingDef>.GetNamedSilentFail(Prefix + weapon.defName);
        }

        private static void Generate(bool hotReload)
        {
            try
            {
                AnimalBodyExtension ext = DefDatabase<HediffDef>.GetNamedSilentFail("PLPH_AnimalBody")?.GetModExtension<AnimalBodyExtension>()
                    ?? new AnimalBodyExtension();
                HashSet<string> tags = new HashSet<string>();
                foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefsListForReading)
                {
                    if (kind.weaponTags != null && kind.race?.race != null && kind.race.race.intelligence != Intelligence.Humanlike)
                    {
                        tags.AddRange(kind.weaponTags);
                    }
                }
                List<ThingDef> sources = DefDatabase<ThingDef>.AllDefsListForReading
                    .Where(d => d.equipmentType == EquipmentType.Primary && d.weaponTags != null && d.weaponTags.Any(tags.Contains)
                        && !d.defName.StartsWith(Prefix))
                    .ToList();
                foreach (ThingDef race in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (race.race == null || race.race.intelligence == Intelligence.Humanlike || race.comps == null)
                    {
                        continue;
                    }
                    foreach (CompProperties_TurretGun turret in race.comps.OfType<CompProperties_TurretGun>())
                    {
                        if (turret.turretDef != null && !sources.Contains(turret.turretDef))
                        {
                            sources.Add(turret.turretDef);
                        }
                    }
                }
                foreach (ThingDef source in sources)
                {
                    if (hotReload && DefDatabase<ThingDef>.GetNamedSilentFail(Prefix + source.defName) != null)
                    {
                        continue;
                    }
                    DefGenerator.AddImpliedDef(Make(source, ext), hotReload);
                }
            }
            catch (System.Exception e)
            {
                Log.Error("[Phantom Limbs: Phantoms] Phantom weapon defs failed: " + e);
            }
        }

        private static ThingDef Make(ThingDef source, AnimalBodyExtension ext)
        {
            ThingDef def = new ThingDef();
            for (System.Type t = typeof(ThingDef); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    f.SetValue(def, f.GetValue(source));
                }
            }

            def.defName = Prefix + source.defName;
            def.shortHash = 0;
            def.index = ushort.MaxValue;
            def.defNameHash = 0;
            def.generated = true;
            def.fileName = null;
            def.modContentPack = LoadedModManager.GetMod<PhantomsMod>()?.Content;
            Traverse tr = Traverse.Create(def);
            tr.Field("cachedLabelCap").SetValue(default(TaggedString));
            foreach (string cache in new[] { "descriptionDetailedCached", "isNaturalOrganCached", "hasSunShadowsCached",
                "cachedRelevantStyleCategories", "allRecipesCached", "concreteExamplesInt", "placeWorkersInstantiatedInt" })
            {
                tr.Field(cache).SetValue(null);
            }
            def.inspectorTabsResolved = null;
            def.graphic = BaseContent.BadGraphic;
            def.uiIcon = BaseContent.BadTex;
            def.uiIconMaterial = null;
            def.stuffUiIcons = null;

            def.label = "phantom " + source.label;
            def.description = "A phantom " + source.label + ". Each shot costs psyfocus. Dissipates when it leaves the hand or when the bearer can no longer pay.";

            def.destroyOnDrop = true;
            def.equipmentType = EquipmentType.Primary;
            def.tradeability = Tradeability.None;
            def.smeltable = false;
            def.burnableByRecipe = false;
            def.relicChance = 0f;
            def.recipeMaker = null;
            def.costList = null;
            def.costStuffCount = 0;
            def.stuffCategories = null;
            def.smeltProducts = null;
            def.weaponTags = null;
            def.tradeTags = null;
            def.thingSetMakerTags = null;
            def.thingCategories = null;
            def.techHediffsTags = null;
            def.statBases = source.statBases?.Select(s => new StatModifier { stat = s.stat, value = s.value }).ToList() ?? new List<StatModifier>();
            def.SetStatBaseValue(StatDefOf.MarketValue, 0f);
            def.SetStatBaseValue(StatDefOf.Mass, 0f);
            def.SetStatBaseValue(StatDefOf.Flammability, 0f);

            if (source.graphicData != null)
            {
                def.graphicData = new GraphicData();
                def.graphicData.CopyFrom(source.graphicData);
                def.graphicData.color = source.graphicData.color * ext.weaponColor;
            }

            int burst = Mathf.Max(1, source.Verbs?.FirstOrDefault()?.burstShotCount ?? 1);
            def.comps = new List<CompProperties>(source.comps ?? new List<CompProperties>())
            {
                new CompProperties_PhantomWeapon
                {
                    psyfocusPerUse = ext.weaponPsyfocusPerUse / burst,
                    heatPerUse = ext.weaponHeatPerUse / burst,
                    upkeep = ext.weaponUpkeep,
                },
            };
            return def;
        }
    }
}
