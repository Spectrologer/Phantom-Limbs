using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public class HediffCompProperties_PhantomBody : HediffCompProperties
    {
        public float fadeWarningMargin = 0.1f;

        public float fadeWarningRearm = 0.05f;

        public Color lethalMarkColor = new Color(0.9f, 0.15f, 0.15f);

        public HediffCompProperties_PhantomBody()
        {
            compClass = typeof(HediffComp_PhantomBody);
        }
    }

    public class HediffComp_PhantomBody : HediffComp
    {
        public bool warned;

        public HediffCompProperties_PhantomBody Props => (HediffCompProperties_PhantomBody)props;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref warned, "warned", defaultValue: false);
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            foreach (Gizmo g in AnimalBodyGizmos.For(Pawn))
            {
                yield return g;
            }
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            PhantomBodyArt.Refresh(Pawn);
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            PhantomBodyArt.Refresh(Pawn);
        }

        public static HediffComp_PhantomBody For(Pawn pawn)
        {
            HediffDef body = PhantomBody.Ext?.bodyHediff;
            if (body == null || pawn?.health?.hediffSet == null)
            {
                return null;
            }
            return (pawn.health.hediffSet.GetFirstHediffOfDef(body) as HediffWithComps)?.TryGetComp<HediffComp_PhantomBody>();
        }

        public void CheckWarning(float psyfocus, float deathLine)
        {
            float warnAt = deathLine + Props.fadeWarningMargin;
            if (!warned && psyfocus < warnAt)
            {
                warned = true;
                if (PawnUtility.ShouldSendNotificationAbout(Pawn))
                {
                    Find.LetterStack.ReceiveLetter(
                        "PLPH_LetterLabelBodyFading".Translate(),
                        "PLPH_LetterBodyFading".Translate(Pawn.Named("PAWN")),
                        LetterDefOf.ThreatBig, Pawn);
                }
            }
            else if (warned && psyfocus >= warnAt + Props.fadeWarningRearm)
            {
                warned = false;
            }
        }
    }

    [StaticConstructorOnStartup]
    [HarmonyPatch(typeof(Gizmo_PhantomStatus), nameof(Gizmo_PhantomStatus.GizmoOnGUI))]
    public static class Patch_PhantomStatusGizmo
    {
        private static Texture2D markTex;
        private static Color markColor;
        private static Texture2D lungTex;

        public static void Postfix(Gizmo_PhantomStatus __instance, Vector2 topLeft, float maxWidth, Pawn ___pawn)
        {
            HediffComp_PhantomProjector projector = HediffComp_PhantomProjector.For(___pawn);
            if (projector == null)
            {
                return;
            }
            Rect inner = new Rect(topLeft.x, topLeft.y, __instance.GetWidth(maxWidth), 75f).ContractedBy(6f);
            Rect bar = new Rect(inner.x, inner.y + 18f, inner.width, 18f);

            Hediff_NeoOrgan lung = NeoOrgans.Lung(___pawn);
            if (lung != null && lung.stored > 0f)
            {
                lungTex = lungTex ?? SolidColorMaterials.NewSolidColorTexture(new Color(0.35f, 0.9f, 0.45f));
                GUI.DrawTexture(new Rect(bar.x, bar.yMax - 4f, bar.width * Mathf.Clamp01(lung.stored), 4f), lungTex);
            }

            HediffComp_PhantomBody body = HediffComp_PhantomBody.For(___pawn);
            float lethal = body == null ? 0f : PhantomBody.DeathLine(___pawn, projector.Status);
            if (lethal <= 0f)
            {
                return;
            }
            if (markTex == null || markColor != body.Props.lethalMarkColor)
            {
                markColor = body.Props.lethalMarkColor;
                markTex = SolidColorMaterials.NewSolidColorTexture(markColor);
            }
            float x = bar.x + bar.width * Mathf.Clamp01(lethal);
            GUI.DrawTexture(new Rect(x - 1f, bar.y, 2f, bar.height), markTex);
        }
    }
}
