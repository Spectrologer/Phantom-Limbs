using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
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
            List<Pawn> pawns = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_Colonists;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn.Dead || pawn.health?.hediffSet == null)
                {
                    continue;
                }
                HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);
                if (comp == null)
                {
                    continue;
                }
                PhantomProjection.Status status = comp.Status;
                if (status.phantomCount > 0 && status.severity < 1f && HasPartPhantom(pawn))
                {
                    culprits.Add(pawn);
                }
            }
            return AlertReport.CulpritsAre(culprits);
        }

        private static bool HasPartPhantom(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!(hediffs[i] is Hediff_PhantomWeaponOverlay) && PhantomProjection.IsPhantom(hediffs[i].def))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
