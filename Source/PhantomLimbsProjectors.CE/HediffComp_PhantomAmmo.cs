using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PhantomLimbsProjectors.CE
{
    public class HediffCompProperties_PhantomAmmo : HediffCompProperties
    {
        public float psyfocusPerRound = 0.025f;
        public float heatPerRound = 4f;
        public float bloodLossPerRound = 0.015f;
        public float maxBloodLoss = 0.45f;
        public SimpleCurve researchCostFactor;
        public List<AmmoClassCostFactor> ammoClassFactors = new List<AmmoClassCostFactor>();
        public int checkTicks = 10;
        public float toggleDelaySeconds = 1.2f;
        public string toggleIconPath = "UI/Commands/FireAtWill";
        public Color barColor = new Color(0.42f, 0.22f, 0.62f);
        public Color barPulseColor = new Color(0.72f, 0.45f, 0.95f);
        public float pulseSeconds = 1.6f;

        public HediffCompProperties_PhantomAmmo()
        {
            compClass = typeof(HediffComp_PhantomAmmo);
        }
    }

    public class AmmoClassCostFactor
    {
        public AmmoCategoryDef ammoClass;
        public float factor = 1f;
    }

    [StaticConstructorOnStartup]
    public class HediffComp_PhantomAmmo : HediffComp
    {
        public bool enabled = true;

        private bool psychic;
        private Thing loadedWeapon;
        private int expected;

        private float pendingBloodLoss;

        private static Texture2D icon;

        public HediffCompProperties_PhantomAmmo Props => (HediffCompProperties_PhantomAmmo)props;

        public bool PsychicActive => psychic && loadedWeapon != null && loadedWeapon == Pawn.equipment?.Primary;

        public static HediffComp_PhantomAmmo For(Pawn pawn)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return null;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_PhantomAmmo comp = hediffs[i].TryGetComp<HediffComp_PhantomAmmo>();
                if (comp != null)
                {
                    return comp;
                }
            }
            return null;
        }

        private bool HoldsPsychic(CompAmmoUser ammo)
        {
            return psychic && loadedWeapon != null && loadedWeapon == ammo.parent && ammo.CurMagCount > 0 && ammo.CurMagCount <= expected;
        }

        public bool VanishOnUnload(CompAmmoUser ammo)
        {
            if (!HoldsPsychic(ammo))
            {
                return false;
            }
            ammo.CurMagCount = 0;
            expected = 0;
            return true;
        }

        public bool BlocksLoad(CompAmmoUser ammo)
        {
            if (!psychic || loadedWeapon != ammo.parent)
            {
                return false;
            }
            if (HoldsPsychic(ammo))
            {
                return true;
            }
            Reset();
            return false;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref enabled, "psychicAmmoEnabled", defaultValue: true);
            Scribe_Values.Look(ref psychic, "psychicAmmoLoaded", false);
            Scribe_References.Look(ref loadedWeapon, "psychicAmmoWeapon");
            Scribe_Values.Look(ref expected, "psychicAmmoCount", 0);
            Scribe_Values.Look(ref pendingBloodLoss, "psychicAmmoBloodOwed", 0f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && loadedWeapon == null)
            {
                psychic = false;
            }
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            if (pendingBloodLoss > 0f && !Pawn.Dead)
            {
                float owed = pendingBloodLoss;
                pendingBloodLoss = 0f;
                PhantomBloodCost.Take(Pawn, owed);
            }
            if (Pawn.Dead || Pawn.psychicEntropy == null || !Pawn.IsHashIntervalTick(Props.checkTicks, delta))
            {
                return;
            }
            ThingWithComps weapon = Pawn.equipment?.Primary;
            CompAmmoUser ammo = AmmoUserOf(weapon);
            if (psychic)
            {
                if (weapon != loadedWeapon || ammo == null)
                {
                    Clear();
                }
                else if (ammo.CurMagCount > expected)
                {
                    Reset();
                }
                else
                {
                    if (ammo.CurMagCount < expected)
                    {
                        Charge(expected - ammo.CurMagCount, loadedWeapon, ammo.CurrentAmmo);
                        expected = ammo.CurMagCount;
                    }
                    if (!Eligible(ammo))
                    {
                        Clear();
                    }
                    else if (ammo.SelectedAmmo != null && ammo.CurrentAmmo != ammo.SelectedAmmo && ammo.CurMagCount > 0)
                    {
                        ammo.CurrentAmmo = ammo.SelectedAmmo;
                    }
                }
            }
            if (Eligible(ammo) && (psychic ? ammo.CurMagCount < ammo.MagSize : ammo.CurMagCount == 0))
            {
                TryFill(weapon, ammo);
            }
        }

        public override void Notify_PawnUsedVerb(Verb verb, LocalTargetInfo target)
        {
            base.Notify_PawnUsedVerb(verb, target);
            if (!psychic || loadedWeapon == null || verb == null || verb.IsMeleeAttack || verb.EquipmentSource != loadedWeapon)
            {
                return;
            }
            CompAmmoUser ammo = AmmoUserOf(loadedWeapon);
            int spent = ammo == null ? 0 : expected - ammo.CurMagCount;
            if (spent <= 0)
            {
                return;
            }
            AmmoDef type = ammo.CurrentAmmo;
            Charge(spent, loadedWeapon, type);
            PhantomFx.Puff(Pawn);
            ammo.CurMagCount = Affordable(type) >= 1 ? ammo.MagSize : 0;
            expected = ammo.CurMagCount;
            if (expected > 0)
            {
                EndReloadJob(loadedWeapon);
            }
        }

        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            Clear();
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            Clear();
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            if (!Pawn.IsColonistPlayerControlled || !JadeGauntlets.Paired(Pawn))
            {
                yield break;
            }
            if (icon == null)
            {
                icon = ContentFinder<Texture2D>.Get(Props.toggleIconPath, reportFailure: false) ?? BaseContent.BadTex;
            }
            AmmoDef type = FillType(HeldAmmoUser(Pawn));
            float factor = CostFactor(type);
            string desc = "PLP_PsychicAmmo_ToggleDesc".Translate(
                (Props.psyfocusPerRound * factor).ToStringPercent("0.#"),
                (Props.heatPerRound * factor).ToString("0.#"),
                (Props.bloodLossPerRound * factor).ToStringPercent("0.#"),
                Props.maxBloodLoss.ToStringPercent()).Resolve();
            if (type != null && factor != 1f)
            {
                desc = desc + "\n\n" + "PLP_PsychicAmmo_CostFactor".Translate(type.ammoClass?.LabelCap ?? type.LabelCap, factor.ToString("0.##")).Resolve();
            }
            string reason = BlockedReason();
            if (reason != null)
            {
                desc = desc + "\n\n" + reason;
            }
            yield return new Command_Toggle
            {
                defaultLabel = "PLP_PsychicAmmo_Toggle".Translate(),
                defaultDesc = desc,
                icon = icon,
                isActive = () => enabled,
                toggleAction = Toggle
            };
        }

        private string BlockedReason()
        {
            CompAmmoUser ammo = HeldAmmoUser(Pawn);
            if (ammo == null || !ammo.UseAmmo || !ammo.HasMagazine || ammo.IsAOEWeapon)
            {
                return "PLP_PsychicAmmo_BadWeapon".Translate().Resolve();
            }
            return null;
        }

        private void Toggle()
        {
            enabled = !enabled;
            if (!enabled)
            {
                bool hadPsychic = PsychicActive;
                Clear();
                if (hadPsychic)
                {
                    HoldFire();
                }
                return;
            }
            ThingWithComps weapon = Pawn.equipment?.Primary;
            CompAmmoUser ammo = AmmoUserOf(weapon);
            if (!Eligible(ammo) || Affordable(FillType(ammo)) < 1)
            {
                return;
            }
            if (ammo.CurMagCount > 0)
            {
                ammo.TryUnload(forceUnload: true);
            }
            TryFill(weapon, ammo);
            if (PsychicActive)
            {
                HoldFire();
            }
        }

        private void HoldFire()
        {
            int ticks = Props.toggleDelaySeconds.SecondsToTicks();
            if (ticks > 0 && Pawn.Spawned && Pawn.stances != null)
            {
                Pawn.stances.SetStance(new Stance_Cooldown(ticks, LocalTargetInfo.Invalid, Pawn.equipment?.PrimaryEq?.PrimaryVerb));
            }
        }

        public static bool Covers(Pawn pawn, Thing weapon)
        {
            HediffComp_PhantomAmmo comp = For(pawn);
            return comp != null && weapon != null && weapon == pawn.equipment?.Primary && comp.Eligible(AmmoUserOf(weapon));
        }

        private bool Eligible(CompAmmoUser ammo)
        {
            return enabled && ammo != null && ammo.UseAmmo && ammo.HasMagazine && !ammo.IsAOEWeapon
                && JadeGauntlets.Paired(Pawn);
        }

        private static AmmoDef FillType(CompAmmoUser ammo)
        {
            return ammo == null ? null : ammo.SelectedAmmo ?? ammo.CurrentAmmo ?? ammo.CurAmmoSet?.ammoTypes?.FirstOrDefault()?.ammo;
        }

        private void TryFill(ThingWithComps weapon, CompAmmoUser ammo)
        {
            AmmoDef type = FillType(ammo);
            if (type == null || Affordable(type) < 1)
            {
                return;
            }
            bool fresh = !psychic || expected == 0;
            EndReloadJob(weapon);
            ammo.CurrentAmmo = type;
            ammo.CurMagCount = ammo.MagSize;
            psychic = true;
            loadedWeapon = weapon;
            expected = ammo.CurMagCount;
            if (fresh && Pawn.Spawned)
            {
                PhantomFx.Puff(Pawn);
            }
        }

        private void Clear()
        {
            if (psychic && loadedWeapon != null && !loadedWeapon.Destroyed)
            {
                CompAmmoUser ammo = AmmoUserOf(loadedWeapon);
                if (ammo != null && ammo.CurMagCount > 0 && ammo.CurMagCount <= expected)
                {
                    ammo.CurMagCount = 0;
                }
            }
            Reset();
        }

        private void Reset()
        {
            psychic = false;
            loadedWeapon = null;
            expected = 0;
        }

        private void EndReloadJob(Thing weapon)
        {
            Job job = Pawn.CurJob;
            if (job != null && job.def == CE_JobDefOf.ReloadWeapon && job.targetB.Thing == weapon)
            {
                Pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
        }

        private void Charge(int rounds, Thing weapon, AmmoDef type)
        {
            pendingBloodLoss += PhantomAmmoCost.Charge(Pawn, Props, rounds, weapon, type);
        }

        private int Affordable(AmmoDef type)
        {
            return PhantomAmmoCost.Affordable(Pawn, Props, type, pendingBloodLoss);
        }

        public float CostFactor(AmmoDef type)
        {
            return PhantomAmmoCost.Factor(Props, type);
        }

        private static CompAmmoUser AmmoUserOf(Thing weapon)
        {
            return weapon?.TryGetComp<CompAmmoUser>();
        }

        public static CompAmmoUser HeldAmmoUser(Pawn pawn)
        {
            return AmmoUserOf(pawn.equipment?.Primary);
        }
    }

    // Psyfocus, heat and blood per round. Pure functions of the props, the pawn and the ammo type.
    public static class PhantomAmmoCost
    {
        private static readonly Dictionary<ThingDef, float> researchCostCache = new Dictionary<ThingDef, float>();

        // Takes psyfocus and heat now; returns the blood loss owed, which the comp settles on its next tick.
        public static float Charge(Pawn pawn, HediffCompProperties_PhantomAmmo props, int rounds, Thing weapon, AmmoDef type)
        {
            float factor = Factor(props, type);
            pawn.psychicEntropy.OffsetPsyfocusDirectly(-rounds * props.psyfocusPerRound * factor);
            if (props.heatPerRound > 0f)
            {
                pawn.psychicEntropy.TryAddEntropy(rounds * props.heatPerRound * factor, weapon, scale: true, overLimit: true);
            }
            return rounds * props.bloodLossPerRound * factor;
        }

        public static int Affordable(Pawn pawn, HediffCompProperties_PhantomAmmo props, AmmoDef type, float bloodOwed)
        {
            if (pawn.psychicEntropy == null)
            {
                return 0;
            }
            float factor = Factor(props, type);
            int count = int.MaxValue;
            if (props.psyfocusPerRound > 0f)
            {
                count = Mathf.Min(count, Mathf.FloorToInt(pawn.psychicEntropy.CurrentPsyfocus / (props.psyfocusPerRound * factor)));
            }
            if (props.heatPerRound > 0f && pawn.psychicEntropy.limitEntropyAmount)
            {
                float perRound = props.heatPerRound * factor * pawn.GetStatValue(StatDefOf.PsychicEntropyGain);
                float headroom = pawn.psychicEntropy.MaxEntropy - pawn.psychicEntropy.EntropyValue;
                count = Mathf.Min(count, perRound > 0f ? Mathf.FloorToInt(headroom / perRound) : count);
            }
            if (props.bloodLossPerRound > 0f)
            {
                float bloodLoss = (pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss)?.Severity ?? 0f) + bloodOwed;
                count = Mathf.Min(count, Mathf.FloorToInt((props.maxBloodLoss - bloodLoss) / (props.bloodLossPerRound * factor)));
            }
            return count;
        }

        public static float Factor(HediffCompProperties_PhantomAmmo props, AmmoDef type)
        {
            if (type == null)
            {
                return 1f;
            }
            float factor = props.researchCostFactor?.Evaluate(ResearchCost(type)) ?? 1f;
            for (int i = 0; i < props.ammoClassFactors.Count; i++)
            {
                if (props.ammoClassFactors[i].ammoClass == type.ammoClass)
                {
                    factor *= props.ammoClassFactors[i].factor;
                }
            }
            return Mathf.Max(factor, 0.01f);
        }

        public static float ResearchCost(ThingDef ammo)
        {
            if (researchCostCache.TryGetValue(ammo, out float cached))
            {
                return cached;
            }
            float cost = 0f;
            List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            for (int i = 0; i < recipes.Count; i++)
            {
                RecipeDef recipe = recipes[i];
                if (recipe.products == null || !recipe.products.Any(p => p.thingDef == ammo))
                {
                    continue;
                }
                if (recipe.researchPrerequisite != null)
                {
                    cost = Mathf.Max(cost, recipe.researchPrerequisite.baseCost);
                }
                if (recipe.researchPrerequisites != null)
                {
                    for (int j = 0; j < recipe.researchPrerequisites.Count; j++)
                    {
                        cost = Mathf.Max(cost, recipe.researchPrerequisites[j].baseCost);
                    }
                }
            }
            researchCostCache[ammo] = cost;
            return cost;
        }
    }
}
