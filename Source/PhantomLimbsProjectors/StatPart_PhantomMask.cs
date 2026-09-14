using System.Text;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class PhantomMaskExtension : DefModExtension
    {
        public SimpleCurve reductionByQuality;

        public float Reduction(Thing apparel)
        {
            if (reductionByQuality == null)
            {
                return 0f;
            }
            if (!apparel.TryGetQuality(out QualityCategory quality))
            {
                quality = QualityCategory.Normal;
            }
            return UnityEngine.Mathf.Clamp01(reductionByQuality.Evaluate((int)quality));
        }
    }

    public class StatPart_PhantomMask : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!(req.Thing is Pawn pawn) || pawn.apparel == null)
            {
                return;
            }
            var worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                PhantomMaskExtension ext = worn[i].def.GetModExtension<PhantomMaskExtension>();
                if (ext != null)
                {
                    val *= 1f - ext.Reduction(worn[i]);
                }
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(req.Thing is Pawn pawn) || pawn.apparel == null)
            {
                return null;
            }
            StringBuilder sb = null;
            var worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                PhantomMaskExtension ext = worn[i].def.GetModExtension<PhantomMaskExtension>();
                if (ext == null)
                {
                    continue;
                }
                sb = sb ?? new StringBuilder();
                sb.AppendLine("PLP_MaskStatExplanation".Translate(worn[i].LabelCap, (-ext.Reduction(worn[i])).ToStringPercent()));
            }
            return sb?.ToString().TrimEndNewlines();
        }
    }
}
