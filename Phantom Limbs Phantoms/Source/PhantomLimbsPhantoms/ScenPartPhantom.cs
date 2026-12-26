using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class ScenPart_StartAsPhantom : ScenPart
    {
        public override void Notify_PawnGenerated(Pawn pawn, PawnGenerationContext context, bool redressed)
        {
            if (context != PawnGenerationContext.PlayerStarter || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                return;
            }
            if (!pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_Phantom))
            {
                pawn.health.AddHediff(PLPHDefOf.PLPH_Phantom);
            }
        }
    }
}
