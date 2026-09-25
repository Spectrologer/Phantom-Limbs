using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class CompProperties_PhantomWeapon : CompProperties
    {
        public float psyfocusPerUse = 0.01f;
        public float heatPerUse = 0f;

        public float bloodLossPerUse = 0f;

        public float upkeep = 0.3f;

        public CompProperties_PhantomWeapon()
        {
            compClass = typeof(CompPhantomWeapon);
        }
    }

    public class CompPhantomWeapon : ThingComp
    {
        public CompProperties_PhantomWeapon Props => (CompProperties_PhantomWeapon)props;

        public bool CanAfford(Pawn pawn)
        {
            if (pawn?.psychicEntropy == null)
            {
                return false;
            }
            if (pawn.psychicEntropy.CurrentPsyfocus < Props.psyfocusPerUse)
            {
                return false;
            }
            return Props.heatPerUse <= 0f || !pawn.psychicEntropy.WouldOverflowEntropy(Props.heatPerUse);
        }

        public override void Notify_UsedWeapon(Pawn pawn)
        {
            base.Notify_UsedWeapon(pawn);
            if (pawn?.psychicEntropy == null)
            {
                return;
            }
            pawn.psychicEntropy.OffsetPsyfocusDirectly(-Props.psyfocusPerUse);
            if (Props.heatPerUse > 0f)
            {
                pawn.psychicEntropy.TryAddEntropy(Props.heatPerUse, parent, scale: true, overLimit: true);
            }
            PhantomBloodCost.Take(pawn, Props.bloodLossPerUse);
            if (!CanAfford(pawn))
            {
                Dissipate(pawn);
            }
        }

        public void Dissipate(Pawn pawn)
        {
            if (parent.Destroyed)
            {
                return;
            }
            if (pawn != null && pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
                Messages.Message("PLP_Weapon_Dissipates".Translate(parent.LabelShort, pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            parent.Destroy();
        }

        public static void DissipatePocketed(Pawn pawn)
        {
            ThingOwner pack = pawn.inventory?.innerContainer;
            if (pack == null)
            {
                return;
            }
            for (int i = pack.Count - 1; i >= 0; i--)
            {
                pack[i].TryGetComp<CompPhantomWeapon>()?.Dissipate(pawn);
            }
        }

        public float Upkeep => Props.upkeep * PhantomLimbsProjectorsMod.UpkeepScale;

        public static float HeldUpkeep(Pawn pawn)
        {
            return pawn.equipment?.Primary?.TryGetComp<CompPhantomWeapon>()?.Upkeep ?? 0f;
        }

        public override string CompInspectStringExtra()
        {
            string tip = "PLP_Weapon_CostTip".Translate(Props.psyfocusPerUse.ToStringPercent(), Props.heatPerUse.ToString("0"), Props.bloodLossPerUse.ToStringPercent());
            if (Upkeep > 0f)
            {
                tip += PhantomProjection.UpkeepLine(Upkeep);
            }
            return tip;
        }
    }
}
