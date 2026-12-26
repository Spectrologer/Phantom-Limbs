using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    [StaticConstructorOnStartup]
    public class Dialog_NeoOrgans : Window
    {
        private readonly Pawn pawn;
        private readonly HediffComp_NeoOrgans comp;
        private Vector2 readoutScroll;

        private HediffDef selected;

        private const float TileWidth = 92f;
        private const float TileHeight = 104f;
        private const float TileGap = 6f;
        private const float ReadoutWidth = 300f;
        private const float HeaderHeight = 26f;

        private const float TopHeight = 64f;
        private const float SectionPadding = 6f;
        private const float SectionGap = 10f;
        private const float ColumnGap = 12f;

        private static Texture2D backgroundNormal;
        private static Texture2D backgroundPhantomBody;

        public Dialog_NeoOrgans(Pawn pawn, HediffComp_NeoOrgans comp)
        {
            this.pawn = pawn;
            this.comp = comp;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
        }

        private const float WindowWidth = 960f;

        private static int GridColumns(float leftWidth)
        {
            return Mathf.Max(1, Mathf.FloorToInt((leftWidth - SectionPadding * 2f + TileGap) / (TileWidth + TileGap)));
        }

        public override Vector2 InitialSize
        {
            get
            {
                float leftWidth = WindowWidth - Margin * 2f - ReadoutWidth - ColumnGap;
                int rows = Mathf.CeilToInt(NeoOrgans.All.Count / (float)GridColumns(leftWidth));
                float height = TopHeight + HeaderHeight + TileHeight + SectionPadding * 2f + SectionGap + HeaderHeight
                    + rows * (TileHeight + TileGap) - TileGap + SectionPadding * 2f + Margin * 2f;
                return new Vector2(WindowWidth, Mathf.Min(height, UI.screenHeight - 40f));
            }
        }

        public static string Summary(HediffDef def)
        {
            string key = "PLPH_Summary_" + (def.defName.StartsWith("PLPH_") ? def.defName.Substring(5) : def.defName);
            return key.CanTranslate() ? key.Translate().Resolve() : null;
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (pawn.Dead || !PhantomPath.HasPhantomPath(pawn))
            {
                Close();
                return;
            }
            List<Hediff_NeoOrgan> installed = NeoOrgans.Installed(pawn).Where(o => !o.Ext.locked).ToList();
            int used = installed.Count + (comp.growing != null ? 1 : 0);
            int cooldown = comp.CooldownTicksLeft;
            List<HediffDef> organs = NeoOrgans.All;
            selected = selected ?? organs.FirstOrDefault();

            Rect left = new Rect(inRect.x, inRect.y, inRect.width - ReadoutWidth - ColumnGap, inRect.height);
            DrawReadout(new Rect(left.xMax + ColumnGap, inRect.y, ReadoutWidth, inRect.height), installed, used, cooldown);

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(left.x, left.y, left.width, 34f), "PLPH_NeoOrgans_Gizmo".Translate());
            Text.Font = GameFont.Small;
            string status = "PLPH_NeoOrgans_Slots".Translate(used, NeoOrgans.MaxOrgans);
            if (cooldown > 0)
            {
                status += "   " + "PLPH_NeoOrgans_Cooldown".Translate(cooldown.ToStringTicksToPeriod());
            }
            GUI.color = ColoredText.SubtleGrayColor;
            Widgets.Label(new Rect(left.x, left.y + 36f, left.width, 24f), status);
            GUI.color = Color.white;

            float y = left.y + TopHeight;
            Widgets.Label(new Rect(left.x, y, left.width, HeaderHeight), "PLPH_NeoOrgans_InstalledHeader".Translate());
            y += HeaderHeight;
            Rect strip = new Rect(left.x, y, left.width, TileHeight + SectionPadding * 2f);
            Widgets.DrawRectFast(strip, Widgets.MenuSectionBGFillColor);
            for (int i = 0; i < NeoOrgans.MaxOrgans; i++)
            {
                Rect tile = new Rect(strip.x + SectionPadding + i * (TileWidth + TileGap), strip.y + SectionPadding, TileWidth, TileHeight);
                if (i < installed.Count)
                {
                    DrawTile(tile, installed[i].def, true, false);
                }
                else if (i == installed.Count && comp.growing != null)
                {
                    DrawTile(tile, comp.growing, false, true);
                }
                else
                {
                    DrawEmptySlot(tile);
                }
            }
            y = strip.yMax + SectionGap;

            List<HediffDef> available = organs.Where(d => d != comp.growing && !installed.Any(o => o.def == d)).ToList();
            Widgets.Label(new Rect(left.x, y, left.width, HeaderHeight), "PLPH_NeoOrgans_AvailableHeader".Translate());
            y += HeaderHeight;
            Rect outRect = new Rect(left.x, y, left.width, left.yMax - y);
            Widgets.DrawRectFast(outRect, Widgets.MenuSectionBGFillColor);
            Rect inner = outRect.ContractedBy(SectionPadding);
            int columns = GridColumns(left.width);
            GUI.BeginGroup(inner);
            for (int i = 0; i < available.Count; i++)
            {
                Rect tile = new Rect((i % columns) * (TileWidth + TileGap), (i / columns) * (TileHeight + TileGap), TileWidth, TileHeight);
                DrawTile(tile, available[i], false, false);
            }
            GUI.EndGroup();
            if (available.Count == 0)
            {
                GUI.color = ColoredText.SubtleGrayColor;
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(inner, "(" + "NoneLower".Translate() + ")");
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }
        }

        private void DrawTile(Rect rect, HediffDef def, bool isInstalled, bool isGrowing)
        {
            if (backgroundNormal == null)
            {
                backgroundNormal = ContentFinder<Texture2D>.Get("UI/Icons/Genes/GeneBackground_Endogene", reportFailure: false) ?? BaseContent.ClearTex;
                backgroundPhantomBody = ContentFinder<Texture2D>.Get("UI/Icons/Genes/GeneBackground_Xenogene", reportFailure: false) ?? BaseContent.ClearTex;
            }
            Widgets.DrawHighlight(rect);
            GUI.color = new Color(1f, 1f, 1f, 0.05f);
            Widgets.DrawBox(rect);
            GUI.color = Color.white;

            Text.Font = GameFont.Tiny;
            float labelHeight = Text.CalcHeight(def.LabelCap, rect.width);
            float iconSize = Mathf.Min(rect.width, rect.height - labelHeight) - 8f;
            Rect icon = new Rect(rect.center.x - iconSize / 2f, rect.y + 4f, iconSize, iconSize);
            bool needsBody = def.GetModExtension<NeoOrganExtension>()?.requiresPhantomBody == true;
            bool greyed = NeoOrganExtension.Unusable(def, pawn);
            if (greyed)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.4f);
            }
            GUI.DrawTexture(icon, needsBody ? backgroundPhantomBody : backgroundNormal);
            NeoOrgans.DrawIcon(icon.ContractedBy(iconSize * 0.08f), def);
            GUI.color = Color.white;

            Rect label = new Rect(rect.x, rect.yMax - labelHeight, rect.width, labelHeight);
            GUI.DrawTexture(label, TexUI.GrayTextBG);
            Text.Anchor = TextAnchor.LowerCenter;
            string labelText = isInstalled && !greyed ? def.LabelCap.Colorize(def.defaultLabelColor) : def.LabelCap.Resolve();
            Widgets.Label(label, greyed ? labelText.Colorize(ColoredText.SubtleGrayColor) : labelText);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            if (isGrowing)
            {
                Widgets.FillableBar(new Rect(icon.x, icon.yMax - 6f, icon.width, 5f), comp.GrowFraction);
            }
            if (selected == def)
            {
                Widgets.DrawHighlightSelected(rect);
            }
            if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
                TooltipHandler.TipRegion(rect, () => Tooltip(def), def.shortHash);
            }
            if (Widgets.ButtonInvisible(rect))
            {
                selected = def;
                readoutScroll = Vector2.zero;
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }
        }

        private static void DrawEmptySlot(Rect rect)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            Widgets.DrawBox(rect);
            GUI.color = ColoredText.SubtleGrayColor;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(rect, "PLPH_NeoOrgans_EmptySlot".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
        }

        private static string Tooltip(HediffDef def)
        {
            string text = def.LabelCap.Colorize(ColoredText.TipSectionTitleColor);
            string summary = Summary(def);
            if (!summary.NullOrEmpty())
            {
                text += "\n\n" + summary;
            }
            return text + "\n\n" + def.description;
        }

        private void DrawReadout(Rect rect, List<Hediff_NeoOrgan> installed, int used, int cooldown)
        {
            Widgets.DrawMenuSection(rect);
            if (selected == null)
            {
                return;
            }
            Rect inner = rect.ContractedBy(12f);
            Rect icon = new Rect(inner.center.x - 48f, inner.y, 96f, 96f);
            NeoOrgans.DrawIcon(icon, selected);

            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.UpperCenter;
            Widgets.Label(new Rect(inner.x, icon.yMax + 6f, inner.width, 34f), selected.LabelCap);
            Text.Font = GameFont.Small;

            Hediff_NeoOrgan current = installed.FirstOrDefault(o => o.def == selected);
            string state = null;
            if (comp.growing == selected)
            {
                state = "PLPH_NeoOrgans_Growing".Translate(selected.label, comp.GrowFraction.ToStringPercent());
            }
            else if (current != null)
            {
                state = "PLPH_NeoOrgans_Installed".Translate();
                if (current.Dormant)
                {
                    state += " (" + NeoOrganExtension.UnusableReason(current.def, pawn) + ")";
                }
            }
            float y = icon.yMax + 42f;
            if (state != null)
            {
                float h = Text.CalcHeight(state, inner.width);
                Widgets.Label(new Rect(inner.x, y, inner.width, h), state.Colorize(selected.defaultLabelColor));
                y += h + 4f;
            }
            Text.Anchor = TextAnchor.UpperLeft;

            string summary = Summary(selected);
            if (!summary.NullOrEmpty())
            {
                float h = Text.CalcHeight(summary, inner.width - 8f);
                Rect summaryRect = new Rect(inner.x, y, inner.width, h + 8f);
                Widgets.DrawRectFast(summaryRect, new Color(1f, 1f, 1f, 0.05f));
                Widgets.Label(summaryRect.ContractedBy(4f, 4f), summary);
                y += summaryRect.height + 8f;
            }

            DrawAction(new Rect(inner.x, y, inner.width, 30f), selected, current, used, cooldown);
            y += 38f;

            Widgets.DrawLineHorizontal(inner.x, y - 4f, inner.width);
            Rect textOut = new Rect(inner.x, y + 4f, inner.width, inner.yMax - y - 4f);
            float textHeight = Text.CalcHeight(selected.description, textOut.width - 16f);
            Rect textView = new Rect(0f, 0f, textOut.width - 16f, textHeight);
            Widgets.BeginScrollView(textOut, ref readoutScroll, textView);
            Widgets.Label(textView, selected.description);
            Widgets.EndScrollView();
        }

        private void DrawAction(Rect button, HediffDef def, Hediff_NeoOrgan current, int used, int cooldown)
        {
            if (comp.growing == def)
            {
                if (Widgets.ButtonText(button, "PLPH_NeoOrgans_Cancel".Translate()))
                {
                    comp.CancelGrowing();
                }
                return;
            }
            if (current != null)
            {
                bool can = cooldown <= 0;
                if (Widgets.ButtonText(button, "PLPH_NeoOrgans_Remove".Translate(), active: can) && can)
                {
                    pawn.health.RemoveHediff(current);
                    comp.lastRemovalTick = Find.TickManager.TicksGame;
                }
                if (!can)
                {
                    TooltipHandler.TipRegion(button, "PLPH_NeoOrgans_Cooldown".Translate(cooldown.ToStringTicksToPeriod()));
                }
                return;
            }

            NeoOrganExtension ext = def.GetModExtension<NeoOrganExtension>();
            string reason = null;
            if (comp.growing != null)
            {
                reason = "PLPH_NeoOrgans_Busy".Translate(comp.growing.label);
            }
            else if (used >= NeoOrgans.MaxOrgans)
            {
                reason = "PLPH_NeoOrgans_Full".Translate(NeoOrgans.MaxOrgans);
            }
            else if (NeoOrganExtension.Unusable(def, pawn))
            {
                reason = NeoOrganExtension.UnusableReason(def, pawn);
            }
            if (Widgets.ButtonText(button, "PLPH_NeoOrgans_Grow".Translate(), active: reason == null) && reason == null)
            {
                comp.StartGrowing(def);
            }
            TooltipHandler.TipRegion(button, reason ?? "PLPH_NeoOrgans_GrowDesc".Translate());
        }
    }
}
