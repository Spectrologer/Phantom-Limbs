using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class PLPSettings : ModSettings
    {
        public const float DefaultUpkeepScale = 1f;
        public const float MinUpkeepScale = 0f;
        public const float MaxUpkeepScale = 2f;

        public float upkeepScale = DefaultUpkeepScale;

        public bool simpleMode;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref upkeepScale, "upkeepScale", DefaultUpkeepScale);
            Scribe_Values.Look(ref simpleMode, "simpleMode", false);
        }
    }

    public class PhantomLimbsProjectorsMod : Mod
    {
        public static PLPSettings Settings;

        public PhantomLimbsProjectorsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<PLPSettings>();
        }

        public static float UpkeepScale => Settings?.upkeepScale ?? PLPSettings.DefaultUpkeepScale;

        public static bool SimpleMode => Settings?.simpleMode ?? false;

        public override string SettingsCategory()
        {
            return Content.Name;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.Label("PLP_Settings_UpkeepScale".Translate(Settings.upkeepScale.ToStringPercent()), tooltip: "PLP_Settings_UpkeepScaleDesc".Translate());
            Settings.upkeepScale = GenMath.RoundTo(listing.Slider(Settings.upkeepScale, PLPSettings.MinUpkeepScale, PLPSettings.MaxUpkeepScale), 0.05f);
            if (listing.ButtonText("PLP_Settings_Reset".Translate()))
            {
                Settings.upkeepScale = PLPSettings.DefaultUpkeepScale;
            }
            listing.Gap();
            listing.CheckboxLabeled("PLP_Settings_SimpleMode".Translate(), ref Settings.simpleMode, "PLP_Settings_SimpleModeDesc".Translate());
            if (Settings.simpleMode != SimpleModeStartup.AppliedSimpleMode)
            {
                listing.Label("PLP_Settings_RestartNeeded".Translate());
            }
            listing.End();
        }
    }
}
