using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class Gizmo_PhantomStatus : Gizmo
    {
        // Colours come from the projector comp props; textures are made once per colour.
        private static readonly Dictionary<Color, Texture2D> solidTextures = new Dictionary<Color, Texture2D>();

        private static Texture2D Solid(Color color)
        {
            if (!solidTextures.TryGetValue(color, out Texture2D tex))
            {
                tex = SolidColorMaterials.NewSolidColorTexture(color);
                solidTextures[color] = tex;
            }
            return tex;
        }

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

            HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);
            PhantomProjection.Status status = StatusFor(pawn, comp, props);
            HediffStage stage = PhantomProjection.StageAt(PLPDefOf.PLP_Manifestation, status.severity);

            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 16f), "PLP_GizmoLabel".Translate());
            if (comp != null)
            {
                Rect checkbox = new Rect(inner.xMax - 16f, inner.y, 16f, 16f);
                Rect label = new Rect(checkbox.x - 44f, inner.y, 42f, 16f);
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(label, "PLP_GizmoRegen".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                Widgets.Checkbox(checkbox.position, ref comp.regenerate, 16f);
                TooltipHandler.TipRegion(new Rect(label.x, inner.y, label.width + 18f, 16f), "PLP_GizmoRegenTip".Translate());
            }

            Rect bar = new Rect(inner.x, inner.y + 18f, inner.width, 18f);
            Widgets.FillableBar(bar, Mathf.Clamp01(status.psyfocus), Solid(props.gizmoBarColor), Solid(props.gizmoEmptyColor), doBorder: true);
            float baseUpkeep = status.upkeep - status.reserve;
            if (baseUpkeep > 0f)
            {
                DrawMark(bar, baseUpkeep, Solid(props.gizmoUpkeepMarkColor));
            }
            string upkeepText = baseUpkeep.ToStringPercent();
            if (status.reserve > 0f)
            {
                DrawMark(bar, status.upkeep, Solid(props.gizmoReserveMarkColor));
                upkeepText += " + " + status.reserve.ToStringPercent();
            }
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(bar, status.psyfocus.ToStringPercent() + " / " + upkeepText);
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
            if (status.reserve > 0f && !status.focusFed)
            {
                line += "\n" + "PLP_Focus_Starved".Translate();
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

        private static PhantomProjection.Status StatusFor(Pawn pawn, HediffComp_PhantomProjector comp, HediffCompProperties_PhantomProjector props)
        {
            return comp != null ? comp.Status : PhantomProjection.GetStatus(pawn, props.minSeverity, props.maxSeverity);
        }

        public static string TipString(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);
            PhantomProjection.Status status = StatusFor(pawn, comp, props);
            HediffStage stage = PhantomProjection.StageAt(PLPDefOf.PLP_Manifestation, status.severity);
            HediffStage top = PhantomProjection.StageAt(PLPDefOf.PLP_Manifestation, props.maxSeverity);
            string tip = "PLP_GizmoTip".Translate(
                status.psyfocus.ToStringPercent(),
                status.upkeep.ToStringPercent(),
                stage?.label ?? "",
                Efficiency(stage).ToStringPercent(),
                Efficiency(top).ToStringPercent());
            if (comp != null && comp.Recovering)
            {
                tip += "PLP_GizmoTipRecovering".Translate(
                    PhantomProjection.PsyfocusForSeverity(status, props.recoveryReleaseSeverity).ToStringPercent());
            }
            if (comp != null && status.reserve > 0f)
            {
                tip += "PLP_GizmoTipFocus".Translate(PhantomFocus.LabelFor(comp.focus, pawn), status.reserve.ToStringPercent());
                if (!status.focusFed)
                {
                    tip += " " + "PLP_Focus_Starved".Translate().CapitalizeFirst() + ".";
                }
            }
            return tip;
        }
    }
}
