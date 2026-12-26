using System.Collections.Generic;
using PhantomLimbsProjectors;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class CompUseEffect_BecomePhantom : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (p == null || !p.RaceProps.Humanlike || p.Dead)
            {
                return false;
            }
            if (PhantomPath.HasPhantomPath(p))
            {
                return "PLPH_PhantomBlood_AlreadyPhantom".Translate(p.Named("PAWN"));
            }
            if (p.health.hediffSet.GetBrain() == null)
            {
                return false;
            }
            return base.CanBeUsedBy(p);
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            if (!usedBy.HasPsylink)
            {
                usedBy.ChangePsylinkLevel(1, sendLetter: false);
            }
            if (PLPDefOf.PLP_Projector != null && !usedBy.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector))
            {
                usedBy.health.AddHediff(PLPDefOf.PLP_Projector, usedBy.health.hediffSet.GetBrain());
            }
            PhantomConversion.MakePhantom(usedBy, dropProjector: false);
        }
    }

    public class StockGenerator_PhantomBlood : StockGenerator_SingleDef
    {
        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            if (!PhantomsMod.EasyMode)
            {
                yield break;
            }
            foreach (Thing thing in base.GenerateThings(forTile, faction))
            {
                yield return thing;
            }
        }
    }
}
