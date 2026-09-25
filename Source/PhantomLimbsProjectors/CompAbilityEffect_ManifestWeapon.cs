using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.Sound;

namespace PhantomLimbsProjectors
{
    public class CompProperties_AbilityManifestWeapon : CompProperties_AbilityEffect
    {
        public ThingDef weaponDef;

        public List<PsylinkTier> tiers;
        public int maxLevel = 5;

        public CompProperties_AbilityManifestWeapon()
        {
            compClass = typeof(CompAbilityEffect_ManifestWeapon);
        }
    }

    public class CompAbilityEffect_ManifestWeapon : CompAbilityEffect
    {
        public new CompProperties_AbilityManifestWeapon Props => (CompProperties_AbilityManifestWeapon)props;

        private List<PsylinkTier> allTiers;

        // The chosen tier if unlocked, else the highest unlocked tier.
        public ThingDef WeaponFor(Pawn pawn)
        {
            ThingDef chosen = (parent as Psycast_ManifestWeapon)?.chosen;
            List<PsylinkTier> tiers = AllTiers();
            if (chosen != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    if (tiers[i].def == chosen && Unlocked(pawn, tiers[i]))
                    {
                        return chosen;
                    }
                }
            }
            return PsylinkTiers.Pick(tiers, PsylinkTiers.Level(pawn, Props.maxLevel), null, t => Unlocked(pawn, t));
        }

        public List<PsylinkTier> AllTiers()
        {
            if (allTiers != null)
            {
                return allTiers;
            }
            allTiers = new List<PsylinkTier>();
            if (Props.weaponDef != null)
            {
                allTiers.Add(new PsylinkTier { minLevel = 1, def = Props.weaponDef });
            }
            if (Props.tiers != null)
            {
                List<PsylinkTier> sorted = new List<PsylinkTier>(Props.tiers);
                sorted.Sort((a, b) => a.minLevel.CompareTo(b.minLevel));
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (sorted[i].def != null && !allTiers.Any(t => t.def == sorted[i].def))
                    {
                        allTiers.Add(sorted[i]);
                    }
                }
            }
            return allTiers;
        }

        private bool Unlocked(Pawn pawn, PsylinkTier tier)
        {
            return LockedReason(pawn, tier) == null;
        }

        // The one place the gate rules live: psylink level, then colony tech, then paired gauntlets.
        public string LockedReason(Pawn pawn, PsylinkTier tier)
        {
            if (tier.minLevel > PsylinkTiers.Level(pawn, Props.maxLevel))
            {
                return "PLP_Manifest_LevelLocked".Translate(tier.def.LabelCap, tier.minLevel).Resolve();
            }
            if (!ColonyTech.Allows(pawn, tier.def))
            {
                return "PLP_Manifest_TechLocked".Translate(tier.def.LabelCap, tier.def.techLevel.ToStringHuman()).Resolve();
            }
            if (tier.requiresPair && !JadeGauntlets.Paired(pawn))
            {
                return "PLP_Manifest_PairLocked".Translate(tier.def.LabelCap).Resolve();
            }
            return null;
        }

        public override bool GizmoDisabled(out string reason)
        {
            Pawn pawn = parent.pawn;
            ThingDef weapon = WeaponFor(pawn);
            if (weapon == null)
            {
                reason = "PLP_Manifest_NoTech".Translate(ColonyTech.For(pawn).ToStringHuman());
                return true;
            }
            if (pawn.equipment?.Primary != null && pawn.equipment.Primary.def == weapon)
            {
                reason = "PLP_Manifest_Already".Translate();
                return true;
            }
            if (pawn.equipment == null || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                reason = "PLP_Manifest_NoHands".Translate();
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override string ExtraTooltipPart()
        {
            Pawn pawn = parent.pawn;
            ThingDef weapon = WeaponFor(pawn);
            int level = PsylinkTiers.Level(pawn, Props.maxLevel);
            string tip = weapon == null ? null : "PLP_Manifest_Tier".Translate(weapon.LabelCap, level, Props.maxLevel).Resolve();
            List<PsylinkTier> tiers = AllTiers();
            for (int i = 0; i < tiers.Count; i++)
            {
                // Level locks are implied by the tier line; only list what else blocks a reachable tier.
                if (tiers[i].minLevel > level)
                {
                    continue;
                }
                string line = LockedReason(pawn, tiers[i]);
                if (line != null)
                {
                    tip = tip.NullOrEmpty() ? line : tip + "\n" + line;
                }
            }
            return tip;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            ThingDef weaponDef = WeaponFor(pawn);
            if (weaponDef == null || pawn.equipment == null)
            {
                return;
            }
            ThingWithComps held = pawn.equipment.Primary;
            if (held != null)
            {
                if (held.def == weaponDef)
                {
                    return;
                }
                if (held.TryGetComp<CompPhantomWeapon>() != null)
                {
                    held.Destroy();
                }
                else if (pawn.inventory == null || !pawn.equipment.TryTransferEquipmentToContainer(held, pawn.inventory.innerContainer))
                {
                    pawn.equipment.TryDropEquipment(held, out ThingWithComps _, pawn.Position, forbid: false);
                }
            }
            ThingWithComps weapon = (ThingWithComps)ThingMaker.MakeThing(weaponDef);
            pawn.equipment.AddEquipment(weapon);
            if (pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
                SoundDefOf.PsycastPsychicEffect.PlayOneShot(SoundInfo.InMap(pawn));
            }
        }
    }
}
