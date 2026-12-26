using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class PhantomsSettings : ModSettings
    {
        public bool allowAllInstalls;

        public bool simpleMode;

        public bool vanillaIcons;

        public bool easyMode;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref allowAllInstalls, "allowAllInstalls", false);
            Scribe_Values.Look(ref simpleMode, "simpleMode", false);
            Scribe_Values.Look(ref vanillaIcons, "vanillaIcons", false);
            Scribe_Values.Look(ref easyMode, "easyMode", false);
        }
    }

    public class PhantomsMod : Mod
    {
        public static PhantomsSettings Settings;

        public static bool SimpleMode => Settings?.simpleMode ?? false;

        public static bool EasyMode => Settings?.easyMode ?? false;

        public PhantomsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<PhantomsSettings>();
            PhantomWeaponDefs.PatchEarly(new HarmonyLib.Harmony("Hauntologist.PhantomLimbsPhantoms.Early"));
        }

        public override string SettingsCategory()
        {
            return Content.Name;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard list = new Listing_Standard();
            list.Begin(inRect);
            list.CheckboxLabeled("PLPH_Setting_AllowAllInstalls".Translate(), ref Settings.allowAllInstalls,
                "PLPH_Setting_AllowAllInstallsDesc".Translate());
            list.CheckboxLabeled("PLPH_Setting_SimpleMode".Translate(), ref Settings.simpleMode,
                "PLPH_Setting_SimpleModeDesc".Translate());
            list.CheckboxLabeled("PLPH_Setting_VanillaIcons".Translate(), ref Settings.vanillaIcons,
                "PLPH_Setting_VanillaIconsDesc".Translate());
            list.CheckboxLabeled("PLPH_Setting_EasyMode".Translate(), ref Settings.easyMode,
                "PLPH_Setting_EasyModeDesc".Translate());
            list.End();
        }
    }
}
