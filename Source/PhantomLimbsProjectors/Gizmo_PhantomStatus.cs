using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    // Sits next to the vanilla psyfocus gizmo and says what that psyfocus is holding up:
    // a bar of current psyfocus with the upkeep line and anchor line marked on it, the
    // projection state, and a full breakdown on hover.
    [StaticConstructorOnStartup]
    public class Gizmo_PhantomStatus : Gizmo
    {
        private static readonly Texture2D BarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.45f, 0.3f, 0.7f));
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.03f, 0.035f, 0.05f));
        private static readonly Texture2D UpkeepMarkTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.95f, 0.95f, 0.95f));
        private static readonly Texture2D AnchorMarkTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.95f, 0.6f, 0.2f));
        private static readonly Texture2D DeathMarkTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.9f, 0.15f, 0.15f));
        // A ceiling, not a death line: the Wraith's and the Lich's psyfocus caps.
        private static readonly Texture2D CapMarkTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.45f, 0.75f, 1f));
        private static readonly Texture2D TulpaMarkTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.4f, 0.85f, 0.55f));

        private readonly Pawn pawn;
        private readonly HediffCompProperties_PhantomProjector props;

        public Gizmo_PhantomStatus(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            this.pawn = pawn;
            this.props = props;
            Order = -99f;
        }

        public override float GetWidth(float maxWidth)
        {
            return 170f;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Widgets.DrawWindowBackground(rect);
            Rect inner = rect.ContractedBy(6f);

            PhantomProjection.Status status = PhantomProjection.GetStatus(pawn, props.minSeverity, props.maxSeverity);
            HediffStage stage = PhantomProjection.StageAt(PLPDefOf.PLP_Manifestation, status.severity);

            HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);

            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 16f), "PLP_GizmoLabel".Translate());
            if (comp != null)
            {
                // "Regen [x]" in the top-right corner.
                Rect checkbox = new Rect(inner.xMax - 16f, inner.y, 16f, 16f);
                Rect label = new Rect(checkbox.x - 44f, inner.y, 42f, 16f);
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(label, "PLP_GizmoRegen".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                bool on = comp.regenerate;
                Widgets.Checkbox(checkbox.position, ref on, 16f);
                if (on != comp.regenerate)
                {
                    comp.regenerate = on;
                }
                TooltipHandler.TipRegion(new Rect(label.x, inner.y, label.width + 18f, 16f), "PLP_GizmoRegenTip".Translate());
            }

            Rect bar = new Rect(inner.x, inner.y + 18f, inner.width, 18f);
            Widgets.FillableBar(bar, Mathf.Clamp01(status.psyfocus), BarTex, EmptyBarTex, doBorder: true);
            if (status.upkeep > 0f)
            {
                DrawMark(bar, status.upkeep, UpkeepMarkTex);
            }
            bool vital = PhantomProjection.VitalPhantomsLethal(pawn);
            float diesBelow = vital ? PhantomProjection.PsyfocusForSeverity(status, props.recoveryLatchSeverity) : 0f;
            if (vital)
            {
                DrawMark(bar, diesBelow, DeathMarkTex);
            }
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(bar, status.psyfocus.ToStringPercent() + " / " + status.upkeep.ToStringPercent());
            Text.Anchor = TextAnchor.UpperLeft;

            string line;
            if (status.phantomCount == 0)
            {
                line = "PLP_GizmoNoPhantoms".Translate();
            }
            else if (comp != null && comp.Recovering)
            {
                float standsAt = PhantomProjection.PsyfocusForSeverity(status, props.recoveryReleaseSeverity);
                line = "PLP_GizmoRecovering".Translate(standsAt.ToStringPercent());
            }
            else
            {
                line = "PLP_GizmoState".Translate(stage?.label ?? "", Efficiency(stage).ToStringPercent());
            }
            if (vital)
            {
                line += "\n" + "PLP_GizmoDiesBelow".Translate(diesBelow.ToStringPercent());
            }
            Widgets.Label(new Rect(inner.x, inner.y + 38f, inner.width, 30f), line);
            Text.Font = GameFont.Small;

            TooltipHandler.TipRegion(rect, () => TipString(pawn, props), Gen.HashCombineInt(pawn.thingIDNumber, 0x2F1A));
            return new GizmoResult(GizmoState.Clear);
        }

        private static void DrawMark(Rect bar, float fraction, Texture2D tex)
        {
            float x = bar.x + bar.width * Mathf.Clamp01(fraction);
            GUI.DrawTexture(new Rect(x - 1f, bar.y, 2f, bar.height), tex);
        }

        public static float Efficiency(HediffStage stage)
        {
            return PLPDefOf.PLP_Manifestation.addedPartProps.partEfficiency + (stage?.partEfficiencyOffset ?? 0f);
        }

        public static string TipString(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            PhantomProjection.Status status = PhantomProjection.GetStatus(pawn, props.minSeverity, props.maxSeverity);
            HediffStage stage = PhantomProjection.StageAt(PLPDefOf.PLP_Manifestation, status.severity);
            HediffStage top = PhantomProjection.StageAt(PLPDefOf.PLP_Manifestation, props.maxSeverity);
            string tip = "PLP_GizmoTip".Translate(
                status.psyfocus.ToStringPercent(),
                status.upkeep.ToStringPercent(),
                stage?.label ?? "",
                Efficiency(stage).ToStringPercent(),
                Efficiency(top).ToStringPercent());
            HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);
            if (comp != null && comp.Recovering)
            {
                tip += "PLP_GizmoTipRecovering".Translate(
                    PhantomProjection.PsyfocusForSeverity(status, props.recoveryReleaseSeverity).ToStringPercent());
            }
            if (PhantomProjection.VitalPhantomsLethal(pawn))
            {
                tip += "PLP_GizmoTipDiesBelow".Translate(
                    PhantomProjection.PsyfocusForSeverity(status, props.recoveryLatchSeverity).ToStringPercent());
            }
            return tip;
        }
    }
}
