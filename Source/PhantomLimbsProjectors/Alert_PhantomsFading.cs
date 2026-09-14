using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // Fires when a colonist's psyfocus has dropped below what their phantoms cost to hold.
    public class Alert_PhantomsFading : Alert
    {
        private readonly List<Pawn> culprits = new List<Pawn>();

        public Alert_PhantomsFading()
        {
            defaultLabel = "PLP_AlertFadingLabel".Translate();
            defaultExplanation = "PLP_AlertFadingDesc".Translate();
            defaultPriority = AlertPriority.High;
        }

        public override AlertReport GetReport()
        {
            culprits.Clear();
            HediffCompProperties_PhantomProjector props = PLPDefOf.PLP_Projector.CompProps<HediffCompProperties_PhantomProjector>();
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.Dead || pawn.health?.hediffSet == null || !pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector))
                {
                    continue;
                }
                PhantomProjection.Status status = PhantomProjection.GetStatus(pawn, props.minSeverity, props.maxSeverity);
                if (status.phantomCount > 0 && status.severity < 1f)
                {
                    culprits.Add(pawn);
                }
            }
            return AlertReport.CulpritsAre(culprits);
        }
    }
}
