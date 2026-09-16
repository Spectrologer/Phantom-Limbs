using System.Collections.Generic;
using RimWorld;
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

        public bool showProjector = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref upkeepScale, "upkeepScale", DefaultUpkeepScale);
            Scribe_Values.Look(ref simpleMode, "simpleMode", false);
            Scribe_Values.Look(ref showProjector, "showProjector", true);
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

        public static bool ShowProjector => Settings?.showProjector ?? true;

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
            bool showProjector = Settings.showProjector;
            listing.CheckboxLabeled("PLP_Settings_ShowProjector".Translate(), ref Settings.showProjector);
            if (showProjector != Settings.showProjector)
            {
                RefreshProjectorGraphics();
            }
            listing.Gap();
            listing.CheckboxLabeled("PLP_Settings_SimpleMode".Translate(), ref Settings.simpleMode, "PLP_Settings_SimpleModeDesc".Translate());
            if (Settings.simpleMode != SimpleModeStartup.AppliedSimpleMode)
            {
                listing.Label("PLP_Settings_RestartNeeded".Translate());
            }
            listing.End();
        }

        private static void RefreshProjectorGraphics()
        {
            if (Current.ProgramState != ProgramState.Playing)
            {
                return;
            }
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i].health?.hediffSet?.HasHediff(PLPDefOf.PLP_Projector) ?? false)
                {
                    pawns[i].Drawer.renderer.SetAllGraphicsDirty();
                }
            }
        }
    }
}
