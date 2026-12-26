using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class ProjectorFitExtension : DefModExtension
    {
        public List<ProjectorHeadFit> headFits = new List<ProjectorHeadFit>();
        public List<ProjectorBodyFit> bodyFits = new List<ProjectorBodyFit>();
        public Vector2 artCentreSouth = new Vector2(0f, 0.263f);
        public Vector2 artCentreSide = new Vector2(0.241f, 0.263f);

        private Dictionary<HeadTypeDef, float> byHead;
        private Dictionary<BodyTypeDef, ProjectorBodyFit> byBody;

        public float SideOffsetFor(HeadTypeDef head)
        {
            if (head == null)
            {
                return 0f;
            }
            if (byHead == null)
            {
                byHead = new Dictionary<HeadTypeDef, float>();
                foreach (ProjectorHeadFit fit in headFits)
                {
                    if (fit.headType != null)
                    {
                        byHead[fit.headType] = fit.side;
                    }
                }
            }
            return byHead.TryGetValue(head, out float side) ? side : 0f;
        }

        public ProjectorBodyFit FitFor(BodyTypeDef body)
        {
            if (body == null)
            {
                return null;
            }
            if (byBody == null)
            {
                byBody = new Dictionary<BodyTypeDef, ProjectorBodyFit>();
                foreach (ProjectorBodyFit fit in bodyFits)
                {
                    if (fit.bodyType != null)
                    {
                        byBody[fit.bodyType] = fit;
                    }
                }
            }
            return byBody.TryGetValue(body, out ProjectorBodyFit found) ? found : null;
        }
    }

    public class ProjectorHeadFit
    {
        public HeadTypeDef headType;
        public float side;
    }

    public class ProjectorBodyFit
    {
        public BodyTypeDef bodyType;
        public float side;
        public float scale = 1f;
        public float scaleSouth = -1f;

        public float ScaleFor(Rot4 facing) => facing == Rot4.South && scaleSouth > 0f ? scaleSouth : scale;
    }

    public static class ProjectorVisibility
    {
        public static System.Func<Pawn, bool> Hidden;

        public static bool Shown(Pawn pawn) => PhantomLimbsProjectorsMod.ShowProjector && !(Hidden?.Invoke(pawn) ?? false);
    }

    [HarmonyLib.HarmonyPatch(typeof(PawnDrawUtility), nameof(PawnDrawUtility.AnchorUsable))]
    public static class Patch_AnchorUsable_ProjectorEyes
    {
        public static void Postfix(Pawn pawn, BodyTypeDef.WoundAnchor anchor, Rot4 pawnRot, ref bool __result)
        {
            if (__result && pawnRot != Rot4.North && (anchor?.tag == "LeftEye" || anchor?.tag == "RightEye")
                && PLPDefOf.PLP_Projector != null && pawn?.health?.hediffSet != null
                && pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector) && ProjectorVisibility.Shown(pawn))
            {
                __result = false;
            }
        }
    }

    public class PawnRenderNodeWorker_Projector : PawnRenderNodeWorker
    {
        private static ProjectorFitExtension Fit => PLPDefOf.PLP_Projector?.GetModExtension<ProjectorFitExtension>();

        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
        {
            return ProjectorVisibility.Shown(parms.pawn)
                && parms.facing != Rot4.North
                && base.CanDrawNow(node, parms);
        }

        public override Vector3 OffsetFor(PawnRenderNode node, PawnDrawParms parms, out Vector3 pivot)
        {
            Vector3 offset = base.OffsetFor(node, parms, out pivot);
            ProjectorFitExtension fit = Fit;
            if (fit == null)
            {
                return offset;
            }
            ProjectorBodyFit body = fit.FitFor(parms.pawn?.story?.bodyType);
            bool side = parms.facing == Rot4.East || parms.facing == Rot4.West;
            float sign = parms.facing == Rot4.West ? -1f : 1f;
            if (side)
            {
                offset.x += sign * (fit.SideOffsetFor(parms.pawn?.story?.headType) + (body?.side ?? 0f));
            }
            if (body != null && body.ScaleFor(parms.facing) != 1f)
            {
                Vector2 c = side ? fit.artCentreSide : fit.artCentreSouth;
                pivot += new Vector3(side ? sign * c.x : c.x, 0f, c.y);
            }
            return offset;
        }

        public override Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms)
        {
            Vector3 scale = base.ScaleFor(node, parms);
            float factor = Fit?.FitFor(parms.pawn?.story?.bodyType)?.ScaleFor(parms.facing) ?? 1f;
            if (factor != 1f)
            {
                scale.x *= factor;
                scale.z *= factor;
            }
            return scale;
        }
    }
}
