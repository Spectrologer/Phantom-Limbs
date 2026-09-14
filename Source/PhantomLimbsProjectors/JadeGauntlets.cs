using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.Sound;

namespace PhantomLimbsProjectors
{
    public class JadeGauntletExtension : DefModExtension
    {
        public List<AbilityDef> abilitiesOne = new List<AbilityDef>();
        public List<AbilityDef> abilitiesTwo = new List<AbilityDef>();
        public List<AbilityDef> abilitiesTwoKept = new List<AbilityDef>();

        public List<AbilityDef> abilitiesShelved = new List<AbilityDef>();
    }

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
                tip += "\n" + "PLP_PhantomUpkeep".Translate() + ": " + Upkeep.ToStringPercent();
            }
            return tip;
        }
    }

    public static class PhantomBloodCost
    {
        private static readonly UnityEngine.Color BloodRed = new UnityEngine.Color(0.85f, 0.15f, 0.15f);

        public static void Take(Pawn pawn, float amount)
        {
            if (amount <= 0f || pawn == null || pawn.Dead)
            {
                return;
            }
            HealthUtility.AdjustSeverity(pawn, HediffDefOf.BloodLoss, amount);
            if (pawn.Spawned)
            {
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, "PLP_Blood_Float".Translate(amount.ToStringPercent()), BloodRed);
            }
        }
    }

    public class CompProperties_AbilityBloodCost : CompProperties_AbilityEffect
    {
        public float bloodLoss = 0.08f;

        public CompProperties_AbilityBloodCost()
        {
            compClass = typeof(CompAbilityEffect_BloodCost);
        }
    }

    public class CompAbilityEffect_BloodCost : CompAbilityEffect
    {
        public new CompProperties_AbilityBloodCost Props => (CompProperties_AbilityBloodCost)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            PhantomBloodCost.Take(parent.pawn, Props.bloodLoss);
        }

        public override string ExtraTooltipPart()
        {
            return "PLP_Ability_BloodCost".Translate(Props.bloodLoss.ToStringPercent());
        }
    }

    public class CompProperties_AbilityFarPinch : CompProperties_AbilityEffect
    {
        public DamageDef damageDef;
        public float damageAmount = 10f;
        public float armorPenetration = 10f;

        public BodyPartDef hitPart;

        public SimpleCurve damageByLevel;
        public int maxLevel = 5;

        public CompProperties_AbilityFarPinch()
        {
            compClass = typeof(CompAbilityEffect_FarPinch);
        }
    }

    public class CompAbilityEffect_FarPinch : CompAbilityEffect
    {
        public new CompProperties_AbilityFarPinch Props => (CompProperties_AbilityFarPinch)props;

        public float DamageFor(Pawn pawn)
        {
            if (Props.damageByLevel == null)
            {
                return Props.damageAmount;
            }
            return Props.damageByLevel.Evaluate(PsylinkTiers.Level(pawn, Props.maxLevel));
        }

        public override string ExtraTooltipPart()
        {
            return "PLP_FarPinch_Tip".Translate(DamageFor(parent.pawn).ToString("0"), PsylinkTiers.Level(parent.pawn, Props.maxLevel), Props.maxLevel);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!base.Valid(target, throwMessages))
            {
                return false;
            }
            return target.Pawn != null && target.Pawn != parent.pawn;
        }

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            Pawn victim = target.Pawn;
            return victim != null && victim != parent.pawn && !victim.Dead && !victim.Downed && victim.HostileTo(parent.pawn);
        }

        private BodyPartRecord PartToHit(Pawn victim)
        {
            if (Props.hitPart == null)
            {
                return null;
            }
            foreach (BodyPartRecord part in victim.health.hediffSet.GetNotMissingParts())
            {
                if (part.def == Props.hitPart)
                {
                    return part;
                }
            }
            return null;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Pawn victim = target.Pawn;
            if (victim == null || victim.Dead || Props.damageDef == null)
            {
                return;
            }
            Map map = victim.MapHeld;
            if (map != null)
            {
                PhantomFx.Puff(victim);
            }
            float angle = (victim.Position - caster.Position).AngleFlat;
            DamageInfo dinfo = new DamageInfo(Props.damageDef, DamageFor(caster), Props.armorPenetration, angle, caster, PartToHit(victim), null, DamageInfo.SourceCategory.ThingOrUnknown, victim);
            victim.TakeDamage(dinfo);
            if (map != null)
            {
                SoundDefOf.Pawn_Melee_Punch_HitPawn.PlayOneShot(new TargetInfo(victim.Position, map));
            }
        }
    }

    public class CompProperties_AbilityTieredProjectile : CompProperties_AbilityEffect
    {
        public ThingDef projectileDef;
        public List<PsylinkTier> tiers;
        public int maxLevel = 5;

        public bool detachGauntlet;

        public CompProperties_AbilityTieredProjectile()
        {
            compClass = typeof(CompAbilityEffect_TieredProjectile);
        }
    }

    public class CompAbilityEffect_TieredProjectile : CompAbilityEffect
    {
        public new CompProperties_AbilityTieredProjectile Props => (CompProperties_AbilityTieredProjectile)props;

        public ThingDef ProjectileFor(Pawn pawn)
        {
            return PsylinkTiers.Pick(Props.tiers, PsylinkTiers.Level(pawn, Props.maxLevel), Props.projectileDef);
        }

        public override string ExtraTooltipPart()
        {
            ThingDef shot = ProjectileFor(parent.pawn);
            if (shot?.projectile == null)
            {
                return null;
            }
            return "PLP_HandCannon_Tip".Translate(shot.projectile.GetDamageAmount((Thing)null).ToString("0"), shot.projectile.explosionRadius.ToString("0.0"), PsylinkTiers.Level(parent.pawn, Props.maxLevel), Props.maxLevel);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            ThingDef shot = ProjectileFor(pawn);
            if (shot == null || pawn.Map == null)
            {
                return;
            }
            Projectile projectile = (Projectile)GenSpawn.Spawn(shot, pawn.Position, pawn.Map);
            projectile.Launch(pawn, pawn.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, parent.verb.preventFriendlyFire);
            if (Props.detachGauntlet)
            {
                JadeGauntlets.Detach(pawn, target.Cell);
            }
        }

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            return target.Pawn != null;
        }
    }

    public class PsylinkTier
    {
        public int minLevel = 1;
        public ThingDef def;
    }

    public static class PsylinkTiers
    {
        public static int Level(Pawn pawn, int maxLevel)
        {
            return UnityEngine.Mathf.Clamp(pawn.GetPsylinkLevel(), 1, UnityEngine.Mathf.Max(1, maxLevel));
        }

        public static ThingDef Pick(List<PsylinkTier> tiers, int level, ThingDef fallback)
        {
            ThingDef best = fallback;
            int bestLevel = int.MinValue;
            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    if (tiers[i].def != null && tiers[i].minLevel <= level && tiers[i].minLevel > bestLevel)
                    {
                        best = tiers[i].def;
                        bestLevel = tiers[i].minLevel;
                    }
                }
            }
            return best;
        }

        public static bool IsTier(List<PsylinkTier> tiers, ThingDef def, ThingDef fallback)
        {
            if (def == null)
            {
                return false;
            }
            if (def == fallback)
            {
                return true;
            }
            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    if (tiers[i].def == def)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }

    public static class ColonyTech
    {
        private static TechLevel cached = TechLevel.Undefined;
        private static int cachedTick = -1;
        private static Game cachedGame;

        public static TechLevel For(Pawn pawn)
        {
            if (pawn?.Faction != null && !pawn.Faction.IsPlayer)
            {
                return pawn.Faction.def.techLevel > TechLevel.Neolithic ? pawn.Faction.def.techLevel : TechLevel.Neolithic;
            }
            int tick = Find.TickManager?.TicksGame ?? -1;
            if (cached == TechLevel.Undefined || tick != cachedTick || Current.Game != cachedGame)
            {
                TechLevel best = TechLevel.Neolithic;
                List<ResearchProjectDef> research = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
                for (int i = 0; i < research.Count; i++)
                {
                    if (research[i].techLevel > best && research[i].IsFinished)
                    {
                        best = research[i].techLevel;
                    }
                }
                cached = best;
                cachedTick = tick;
                cachedGame = Current.Game;
            }
            return cached;
        }

        public static bool Allows(Pawn pawn, ThingDef def)
        {
            return def != null && def.techLevel <= For(pawn);
        }
    }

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

        public ThingDef WeaponFor(Pawn pawn)
        {
            List<ThingDef> available = AvailableFor(pawn);
            ThingDef chosen = (parent as Psycast_ManifestWeapon)?.chosen;
            if (chosen != null && available.Contains(chosen))
            {
                return chosen;
            }
            return available.Count > 0 ? available[available.Count - 1] : null;
        }

        public List<ThingDef> AvailableFor(Pawn pawn)
        {
            List<ThingDef> available = new List<ThingDef>();
            foreach (ThingDef def in ReachedFor(pawn))
            {
                if (ColonyTech.Allows(pawn, def))
                {
                    available.Add(def);
                }
            }
            return available;
        }

        private List<ThingDef> ReachedFor(Pawn pawn)
        {
            int level = PsylinkTiers.Level(pawn, Props.maxLevel);
            List<ThingDef> reached = new List<ThingDef>();
            foreach (PsylinkTier tier in AllTiers())
            {
                if (tier.minLevel <= level)
                {
                    reached.Add(tier.def);
                }
            }
            return reached;
        }

        public List<PsylinkTier> AllTiers()
        {
            List<PsylinkTier> all = new List<PsylinkTier>();
            if (Props.weaponDef != null)
            {
                all.Add(new PsylinkTier { minLevel = 1, def = Props.weaponDef });
            }
            if (Props.tiers != null)
            {
                List<PsylinkTier> sorted = new List<PsylinkTier>(Props.tiers);
                sorted.Sort((a, b) => a.minLevel.CompareTo(b.minLevel));
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (sorted[i].def != null && !all.Any(t => t.def == sorted[i].def))
                    {
                        all.Add(sorted[i]);
                    }
                }
            }
            return all;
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
            string tip = weapon == null ? null : "PLP_Manifest_Tier".Translate(weapon.LabelCap, PsylinkTiers.Level(pawn, Props.maxLevel), Props.maxLevel).Resolve();
            foreach (ThingDef def in ReachedFor(pawn))
            {
                if (!ColonyTech.Allows(pawn, def))
                {
                    string line = "PLP_Manifest_TechLocked".Translate(def.LabelCap, def.techLevel.ToStringHuman()).Resolve();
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

    public static class JadeGauntlets
    {
        public static int Count(Pawn pawn, bool animatedOnly)
        {
            int count = 0;
            List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return 0;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (!hediffs[i].def.HasModExtension<JadeGauntletExtension>())
                {
                    continue;
                }
                if (animatedOnly && JadeLimbUtility.IsInert(hediffs[i]))
                {
                    continue;
                }
                count++;
            }
            return count;
        }

        public static void Detach(Pawn pawn, IntVec3 landing)
        {
            List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return;
            }
            Hediff gauntlet = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].def.HasModExtension<JadeGauntletExtension>() && (gauntlet == null || !JadeLimbUtility.IsInert(hediffs[i])))
                {
                    gauntlet = hediffs[i];
                }
            }
            if (gauntlet == null)
            {
                return;
            }
            BodyPartRecord part = gauntlet.Part;
            ThingDef item = gauntlet.def.spawnThingOnRemoved;
            pawn.health.RemoveHediff(gauntlet);
            if (part != null && !pawn.health.hediffSet.PartIsMissing(part))
            {
                Hediff_MissingPart lost = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, pawn, part);
                lost.IsFresh = false;
                lost.lastInjury = HediffDefOf.Cut;
                pawn.health.AddHediff(lost, part);
            }
            if (item != null && pawn.Spawned)
            {
                ThingDef stuff = item.MadeFromStuff ? GenStuff.DefaultStuffFor(item) : null;
                IntVec3 cell = landing.IsValid && landing.InBounds(pawn.Map) ? landing : pawn.Position;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(item, stuff), cell, pawn.Map, ThingPlaceMode.Near);
            }
            if (pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
                Messages.Message("PLP_JenoCannon_Detached".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            Update(pawn);
        }

        public static bool FreeAmmo(Pawn pawn)
        {
            return !pawn.Dead && PhantomProjection.IsProjectorTier(pawn) && Count(pawn, animatedOnly: true) >= 2;
        }

        private static List<JadeGauntletExtension> cachedExtensions;

        private static List<JadeGauntletExtension> Extensions
        {
            get
            {
                if (cachedExtensions == null)
                {
                    cachedExtensions = new List<JadeGauntletExtension>();
                    List<HediffDef> defs = DefDatabase<HediffDef>.AllDefsListForReading;
                    for (int i = 0; i < defs.Count; i++)
                    {
                        JadeGauntletExtension ext = defs[i].GetModExtension<JadeGauntletExtension>();
                        if (ext != null)
                        {
                            cachedExtensions.Add(ext);
                        }
                    }
                }
                return cachedExtensions;
            }
        }

        public static void Update(Pawn pawn)
        {
            if (pawn.abilities == null)
            {
                return;
            }
            int count = pawn.Faction != Faction.OfPlayer ? 0 : Count(pawn, animatedOnly: true);
            List<JadeGauntletExtension> exts = Extensions;
            for (int i = 0; i < exts.Count; i++)
            {
                JadeGauntletExtension ext = exts[i];
                Set(pawn, ext.abilitiesOne, count >= 1);
                Set(pawn, ext.abilitiesTwo, count >= 2);
                Set(pawn, ext.abilitiesShelved, false);
                for (int j = 0; j < ext.abilitiesTwoKept.Count; j++)
                {
                    bool has = pawn.abilities.GetAbility(ext.abilitiesTwoKept[j]) != null;
                    Set(pawn, ext.abilitiesTwoKept[j], count >= 2 || (count >= 1 && has));
                }
            }
        }

        private static void Set(Pawn pawn, List<AbilityDef> abilities, bool wanted)
        {
            for (int i = 0; i < abilities.Count; i++)
            {
                Set(pawn, abilities[i], wanted);
            }
        }

        private static void Set(Pawn pawn, AbilityDef ability, bool wanted)
        {
            Ability has = pawn.abilities.GetAbility(ability);
            if (wanted && has == null)
            {
                pawn.abilities.GainAbility(ability);
            }
            else if (!wanted && has != null)
            {
                pawn.abilities.RemoveAbility(ability);
            }
            else if (wanted && ability.abilityClass != null && has.GetType() != ability.abilityClass)
            {
                pawn.abilities.RemoveAbility(ability);
                pawn.abilities.GainAbility(ability);
            }
        }
    }
}
