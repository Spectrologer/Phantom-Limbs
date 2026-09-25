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

        public ThingDef WeaponFor(Pawn pawn)
        {
            int level = PsylinkTiers.Level(pawn, Props.maxLevel);
            ThingDef chosen = (parent as Psycast_ManifestWeapon)?.chosen;
            ThingDef last = null;
            List<PsylinkTier> tiers = AllTiers();
            for (int i = 0; i < tiers.Count; i++)
            {
                if (tiers[i].minLevel > level || !ColonyTech.Allows(pawn, tiers[i].def) || (tiers[i].requiresPair && !JadeGauntlets.Paired(pawn)))
                {
                    continue;
                }
                if (tiers[i].def == chosen)
                {
                    return chosen;
                }
                last = tiers[i].def;
            }
            return last;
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
                ThingDef def = tiers[i].def;
                if (tiers[i].minLevel <= level && !ColonyTech.Allows(pawn, def))
                {
                    string line = "PLP_Manifest_TechLocked".Translate(def.LabelCap, def.techLevel.ToStringHuman()).Resolve();
                    tip = tip.NullOrEmpty() ? line : tip + "\n" + line;
                }
                else if (tiers[i].minLevel <= level && tiers[i].requiresPair && !JadeGauntlets.Paired(pawn))
                {
                    string line = "PLP_Manifest_PairLocked".Translate(def.LabelCap).Resolve();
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
