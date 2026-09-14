using System.Text;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // Put on apparel: how much of the wearer's phantom upkeep it removes, by quality.
    public class PhantomMaskExtension : DefModExtension
    {
        // x = QualityCategory (0 awful .. 6 legendary), y = fraction of upkeep removed.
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

    // Lives on the PLP_UpkeepFactor stat: every worn piece with a PhantomMaskExtension
    // multiplies the factor down by its quality-scaled reduction.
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
