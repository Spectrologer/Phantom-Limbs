using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace PhantomLimbsProjectors
{
    // ---------------------------------------------------------------------------------------
    // Jade gauntlets: hand prostheses on the jade-limb framework (Hediffs_JadeGauntlet.xml), one
    // per hand, Projector-only to install and never removed. Animated by a Projector, they hand
    // out abilities by count: one gauntlet gives the finger gun, the psychic knife and the jeno
    // cannon; two give the far pinch as well, and
    // (under Combat Extended) free ammo for any gun. The manifested
    // weapons are real ThingDefs (so vanilla and Combat Extended both treat them as weapons) that
    // only exist in a hand: they self-destroy when dropped, and every use costs psyfocus and
    // neural heat through the weapon's own comp, which the verb system notifies after each shot
    // or swing. When the wielder can't pay for the next use, the weapon dissipates.
    //
    // A jade arm replaces the whole arm, hand included, so a gauntlet can never sit under one.
    // ---------------------------------------------------------------------------------------

    // On the gauntlet hediff def: what one gauntlet grants, and what two grant on top.
    public class JadeGauntletExtension : DefModExtension
    {
        public List<AbilityDef> abilitiesOne = new List<AbilityDef>();
        public List<AbilityDef> abilitiesTwo = new List<AbilityDef>();
        // Earned at two gauntlets, kept while one remains (the jeno cannon: fire one off, then the
        // other). Gone at none, and not back until both are.
        public List<AbilityDef> abilitiesTwoKept = new List<AbilityDef>();

        // Retired: never granted, and taken off anyone still holding it from an older save.
        public List<AbilityDef> abilitiesShelved = new List<AbilityDef>();
    }

    // On the manifested weapon defs.
    public class CompProperties_PhantomWeapon : CompProperties
    {
        // Charged on every shot or swing.
        public float psyfocusPerUse = 0.01f;
        public float heatPerUse = 0f;

        // Blood loss severity per use (0.01 = one percent of the way to bleeding out).
        public float bloodLossPerUse = 0f;

        public CompProperties_PhantomWeapon()
        {
            compClass = typeof(CompPhantomWeapon);
        }
    }

    public class CompPhantomWeapon : ThingComp
    {
        public CompProperties_PhantomWeapon Props => (CompProperties_PhantomWeapon)props;

        // Whether this pawn can pay for one more use.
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

        // Called by the verb after every shot or melee swing made with this weapon.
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
                Messages.Message("PLP_Weapon_Dissipates".Translate(pawn.Named("PAWN"), parent.LabelShort), pawn, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            parent.Destroy();
        }

        // Phantom weapons that ended up in a pack anyway (saves from before the pocketing patch,
        // or a mod that moves things between containers directly) dissipate on the next check.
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

        public override string CompInspectStringExtra()
        {
            return "PLP_Weapon_CostTip".Translate(Props.psyfocusPerUse.ToStringPercent(), Props.heatPerUse.ToString("0"), Props.bloodLossPerUse.ToStringPercent());
        }
    }

    // ---------------------------------------------------------------------------------------
    // Blood: every gauntlet weapon draws some. Vanilla blood loss stays invisible under fifteen
    // percent, so each draw also floats a red number over the pawn to show it happened.
    // ---------------------------------------------------------------------------------------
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

    // Blood cost on a psycast: the manifests, the far pinch and the jeno cannon.
    public class CompProperties_AbilityBloodCost : CompProperties_AbilityEffect
    {
        // Blood loss severity per cast.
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

    // ---------------------------------------------------------------------------------------
    // Far pinch: the Projector holds a distant target between thumb and forefinger and presses
    // them together. A sniper's reach, the finger gun's hit, one wound wherever the pinch lands.
    // ---------------------------------------------------------------------------------------
    public class CompProperties_AbilityFarPinch : CompProperties_AbilityEffect
    {
        public DamageDef damageDef;
        public float damageAmount = 10f;
        public float armorPenetration = 10f;

        // The part the pinch lands on; a random part if the target has none left.
        public BodyPartDef hitPart;

        // Damage by psylink level (x = level, capped at maxLevel); damageAmount if no curve.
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

    // ---------------------------------------------------------------------------------------
    // A launched shot chosen by psylink level: the hand cannon's three loads.
    // ---------------------------------------------------------------------------------------
    public class CompProperties_AbilityTieredProjectile : CompProperties_AbilityEffect
    {
        public ThingDef projectileDef;
        public List<PsylinkTier> tiers;
        public int maxLevel = 5;

        // The jeno cannon: the shot takes a gauntlet with it. It lands beside the caster and can
        // be installed again; the abilities it earned go until it is.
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

    // ---------------------------------------------------------------------------------------
    // Manifest: put a phantom weapon in the caster's hands. Whatever they held goes to inventory.
    // ---------------------------------------------------------------------------------------
    // A tier of a manifested weapon or a launched shot: what a psylink level reaches.
    public class PsylinkTier
    {
        public int minLevel = 1;
        public ThingDef def;
    }

    public static class PsylinkTiers
    {
        // The caster's psylink level for tier purposes, capped (level 5 is the ceiling of every
        // gauntlet weapon).
        public static int Level(Pawn pawn, int maxLevel)
        {
            return UnityEngine.Mathf.Clamp(pawn.GetPsylinkLevel(), 1, UnityEngine.Mathf.Max(1, maxLevel));
        }

        // The highest tier the level reaches, or the fallback.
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

    public class CompProperties_AbilityManifestWeapon : CompProperties_AbilityEffect
    {
        // The weapon below the first tier (and the only one if no tiers are given).
        public ThingDef weaponDef;

        // Weapons by psylink level; the highest minLevel the caster reaches is manifested.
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

        // The weapon this caster manifests right now: the one they picked off the gizmo's
        // right-click menu, or the highest tier their psylink has reached.
        public ThingDef WeaponFor(Pawn pawn)
        {
            ThingDef chosen = (parent as Psycast_ManifestWeapon)?.chosen;
            if (chosen != null && AvailableFor(pawn).Contains(chosen))
            {
                return chosen;
            }
            return PsylinkTiers.Pick(Props.tiers, PsylinkTiers.Level(pawn, Props.maxLevel), Props.weaponDef);
        }

        // Every tier the caster's psylink has reached, weakest first. One entry means no choice.
        public List<ThingDef> AvailableFor(Pawn pawn)
        {
            int level = PsylinkTiers.Level(pawn, Props.maxLevel);
            List<ThingDef> available = new List<ThingDef>();
            if (Props.weaponDef != null)
            {
                available.Add(Props.weaponDef);
            }
            if (Props.tiers != null)
            {
                List<PsylinkTier> sorted = new List<PsylinkTier>(Props.tiers);
                sorted.Sort((a, b) => a.minLevel.CompareTo(b.minLevel));
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (sorted[i].def != null && sorted[i].minLevel <= level && !available.Contains(sorted[i].def))
                    {
                        available.Add(sorted[i].def);
                    }
                }
            }
            return available;
        }

        public override bool GizmoDisabled(out string reason)
        {
            Pawn pawn = parent.pawn;
            if (pawn.equipment?.Primary != null && pawn.equipment.Primary.def == WeaponFor(pawn))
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
            ThingDef weapon = WeaponFor(parent.pawn);
            return weapon == null ? null : "PLP_Manifest_Tier".Translate(weapon.LabelCap, PsylinkTiers.Level(parent.pawn, Props.maxLevel), Props.maxLevel);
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
                // A phantom weapon can't be pocketed; it just goes.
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

    // ---------------------------------------------------------------------------------------
    // Gauntlet bookkeeping, run from the projector comp every interval.
    // ---------------------------------------------------------------------------------------
    public static class JadeGauntlets
    {
        // Gauntlets in place, and (animatedOnly) held live by a Projector.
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

        // Blow a gauntlet off: the hediff goes, the hand under it is missing (the projector puts a
        // phantom hand there on its next pass), the gauntlet item lands beside the pawn to be
        // installed again where the shot landed, and the projector drops the abilities the lost
        // count no longer earns.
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

        // Two animated gauntlets on a Projector: their guns never run dry (Combat Extended reads this).
        public static bool FreeAmmo(Pawn pawn)
        {
            return !pawn.Dead && PhantomProjection.IsProjectorTier(pawn) && Count(pawn, animatedOnly: true) >= 2;
        }

        // The gauntlet extensions, found once. This runs for every Projector every interval, and
        // walking the whole hediff database each time to find the one def that carries one was
        // most of the cost of the projector's tick.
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

        // Grant the abilities the animated gauntlets earn, take away the rest.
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
            // Abilities are saved by their runtime class, so one granted before its def named a
            // class of its own comes back as the old type. Swap it for the current one.
            else if (wanted && ability.abilityClass != null && has.GetType() != ability.abilityClass)
            {
                pawn.abilities.RemoveAbility(ability);
                pawn.abilities.GainAbility(ability);
            }
        }
    }
}
