using Verse;

namespace PhantomLimbsProjectors
{
    public class PawnRenderNodeWorker_Projector : PawnRenderNodeWorker
    {
        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
        {
            return PhantomLimbsProjectorsMod.ShowProjector && base.CanDrawNow(node, parms);
        }
    }
}
