using System.Collections.Generic;
using System.Reflection;
using CombatExtended;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors.CE
{
    // While a gun running on psychic bullets is selected, its ammo bar is a pulsing purple.
    //
    // CE's ammo bar is a vanilla slider gizmo, rebuilt every frame, and every slider without its
    // own colour paints from one shared vanilla texture. The bar can't be given a colour of its
    // own, so the shared texture is recoloured instead: each frame, just before the gizmo grid
    // draws (Patch_GizmoGridDrawer_DrawGizmoGrid), it is tinted if every selected pawn that shows
    // an ammo bar is firing psychic rounds, and put back to vanilla's colour otherwise. Mixed
    // selections stay vanilla.
    [StaticConstructorOnStartup]
    public static class PsychicAmmoBar
    {
        private static readonly Texture2D BarTex;
        private static readonly Texture2D BarHighlightTex;
        // The opportunistic-reload marker on the bar: vanilla's pale green, which stood out
        // against the purple.
        private static readonly Texture2D DragBarTex;
        private static readonly Color BarOriginal;
        private static readonly Color BarHighlightOriginal;
        private static readonly Color DragBarOriginal;
        private static readonly Color[] Pixels = new Color[4];
        private static bool tinted;
        private static bool ready;
        private static int lastFrame = -1;

        static PsychicAmmoBar()
        {
            BarTex = SliderTexture("BarTex");
            BarHighlightTex = SliderTexture("BarHighlightTex");
            DragBarTex = SliderTexture("DragBarTex");
            if (BarTex == null || BarHighlightTex == null)
            {
                Log.Warning("[Phantom Limbs: Projectors] Couldn't find the slider bar textures; the psychic ammo bar stays uncoloured.");
                return;
            }
            BarOriginal = BarTex.GetPixel(0, 0);
            BarHighlightOriginal = BarHighlightTex.GetPixel(0, 0);
            if (DragBarTex != null)
            {
                DragBarOriginal = DragBarTex.GetPixel(0, 0);
            }
            ready = true;
        }

        private static Texture2D SliderTexture(string name)
        {
            FieldInfo field = typeof(Gizmo_Slider).GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            Texture2D tex = field?.GetValue(null) as Texture2D;
            return tex != null && tex.isReadable ? tex : null;
        }

        public static void Update()
        {
            if (!ready || Time.frameCount == lastFrame)
            {
                return;
            }
            lastFrame = Time.frameCount;
            HediffComp_PhantomAmmo comp = SelectedPsychic();
            if (comp == null)
            {
                if (tinted)
                {
                    Paint(BarTex, BarOriginal);
                    Paint(BarHighlightTex, BarHighlightOriginal);
                    if (DragBarTex != null)
                    {
                        Paint(DragBarTex, DragBarOriginal);
                    }
                    tinted = false;
                }
                return;
            }
            HediffCompProperties_PhantomAmmo props = comp.Props;
            float period = Mathf.Max(0.1f, props.pulseSeconds);
            float t = 0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 2f * Mathf.PI / period);
            Color color = Color.Lerp(props.barColor, props.barPulseColor, t);
            Paint(BarTex, color);
            Paint(BarHighlightTex, Color.Lerp(color, Color.white, 0.2f));
            // The marker has to stay readable against the bar it sits on, so it takes the pulse
            // colour lightened rather than the bar colour itself.
            if (DragBarTex != null)
            {
                Paint(DragBarTex, Color.Lerp(props.barPulseColor, Color.white, 0.45f));
            }
            tinted = true;
        }

        // The psychic ammo comp of a selected pawn, when every selected pawn with an ammo bar is
        // firing psychic rounds; null otherwise.
        private static HediffComp_PhantomAmmo SelectedPsychic()
        {
            if (Find.Selector == null || WorldRendererUtility.WorldSelected)
            {
                return null;
            }
            HediffComp_PhantomAmmo found = null;
            List<object> selected = Find.Selector.SelectedObjects;
            for (int i = 0; i < selected.Count; i++)
            {
                if (!(selected[i] is Pawn pawn))
                {
                    continue;
                }
                HediffComp_PhantomAmmo comp = CompOf(pawn);
                if (comp != null && comp.PsychicActive)
                {
                    found = found ?? comp;
                }
                else if (pawn.equipment?.Primary?.TryGetComp<CompAmmoUser>() != null)
                {
                    return null;
                }
            }
            return found;
        }

        private static HediffComp_PhantomAmmo CompOf(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return null;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_PhantomAmmo comp = hediffs[i].TryGetComp<HediffComp_PhantomAmmo>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        private static void Paint(Texture2D tex, Color color)
        {
            for (int i = 0; i < Pixels.Length; i++)
            {
                Pixels[i] = color;
            }
            tex.SetPixels(Pixels);
            tex.Apply();
        }
    }
}
