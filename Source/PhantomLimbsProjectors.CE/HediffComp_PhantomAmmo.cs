using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PhantomLimbsProjectors.CE
{
    // Psychic bullets. While "Psychic bullets on?" is toggled on, a Projector with two animated
    // jade gauntlets keeps the magazine of their gun full of psychic rounds: the chamber is filled
    // again the moment a round leaves it. Loading costs nothing; every round fired costs psyfocus,
    // neural heat and blood. When the wielder can't pay for the next round the magazine empties
    // and the gun stops, and it fills again once they can. A drained wielder with real ammo in the
    // pack reloads it as usual and fires that before the psychic rounds come back.
    //
    // Toggling on puts any real rounds in the magazine back into the pack. Toggling off, or the
    // gun leaving the Projector's hands, makes the psychic rounds vanish. Psychic rounds unloaded
    // through CE's reload button are taken back out of the pack, so they never become real ammo.
    // Magazine weapons only, never area-of-effect ones (grenades, launchers). While a psychic
    // gun is selected its ammo bar pulses purple (PsychicAmmoBar). Applied to the projector
    // hediff by CE/Patches/PhantomAmmo_CE.xml.
    public class HediffCompProperties_PhantomAmmo : HediffCompProperties
    {
        public float psyfocusPerRound = 0.025f;
        public float heatPerRound = 4f;
        public float bloodLossPerRound = 0.015f;
        public float maxBloodLoss = 0.45f;
        // Per-round costs are multiplied by the round's factor: researchCostFactor at the highest
        // research base cost behind any recipe that crafts that round (0 when none does), times
        // the factor of its ammo class, if listed. Higher research rounds cost more to conjure.
        public SimpleCurve researchCostFactor;
        public List<AmmoClassCostFactor> ammoClassFactors = new List<AmmoClassCostFactor>();
        // How often the magazine is checked (refill after running dry, rounds unloaded, gun changed).
        // Rounds fired are replaced at once, not on this check.
        public int checkTicks = 10;
        public string toggleIconPath = "UI/Commands/FireAtWill";
        // The ammo bar's pulse, between these two colours.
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
        // Highest research base cost behind any recipe that makes each round, found once per def.
        private static readonly Dictionary<ThingDef, float> researchCostCache = new Dictionary<ThingDef, float>();

        // The toggle.
        public bool enabled = true;

        // The magazine of loadedWeapon holds psychic rounds, expected of them (less only when the
        // wielder ran dry).
        private bool psychic;
        private Thing loadedWeapon;
        private int expected;

        // Blood owed for rounds fired. Rounds are paid for from Notify_PawnUsedVerb, which runs
        // while the health tracker walks its hediff list, and drawing blood can add the blood
        // loss hediff to that list mid-walk. So the blood is taken on the next tick instead.
        private float pendingBloodLoss;

        private static Texture2D icon;

        public HediffCompProperties_PhantomAmmo Props => (HediffCompProperties_PhantomAmmo)props;

        // Whether the gun in hand is running on psychic rounds right now (the ammo bar tint).
        public bool PsychicActive => psychic && loadedWeapon != null && loadedWeapon == Pawn.equipment?.Primary;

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
            CompAmmoUser ammo = weapon?.TryGetComp<CompAmmoUser>();
            if (psychic)
            {
                if (weapon != loadedWeapon || ammo == null)
                {
                    Clear();
                }
                else if (ammo.CurMagCount > expected)
                {
                    // Real rounds were loaded over an empty psychic magazine: CE's business now.
                    psychic = false;
                    loadedWeapon = null;
                    expected = 0;
                }
                else
                {
                    if (ammo.CurMagCount < expected)
                    {
                        TakeBackUnloaded(ammo, expected - ammo.CurMagCount);
                    }
                    if (!Eligible(ammo))
                    {
                        Clear();
                    }
                    else if (ammo.SelectedAmmo != null && ammo.CurrentAmmo != ammo.SelectedAmmo && ammo.CurMagCount > 0)
                    {
                        // Switching psychic ammo type is free.
                        ammo.CurrentAmmo = ammo.SelectedAmmo;
                    }
                }
            }
            if (Eligible(ammo) && (psychic ? ammo.CurMagCount < ammo.MagSize : ammo.CurMagCount == 0))
            {
                TryFill(weapon, ammo);
            }
        }

        // Every psychic round fired is paid for, goes up in a purple puff and is replaced.
        public override void Notify_PawnUsedVerb(Verb verb, LocalTargetInfo target)
        {
            base.Notify_PawnUsedVerb(verb, target);
            if (!psychic || loadedWeapon == null || verb == null || verb.IsMeleeAttack || verb.EquipmentSource != loadedWeapon)
            {
                return;
            }
            CompAmmoUser ammo = loadedWeapon.TryGetComp<CompAmmoUser>();
            int spent = ammo == null ? 0 : expected - ammo.CurMagCount;
            if (spent <= 0)
            {
                return;
            }
            AmmoDef type = ammo.CurrentAmmo;
            Charge(spent, loadedWeapon, type);
            PhantomFx.Puff(Pawn);
            // Emptied by us, not by a shot, so CE doesn't go looking for another weapon; the next
            // shot simply doesn't happen.
            ammo.CurMagCount = Affordable(type) >= 1 ? ammo.MagSize : 0;
            expected = ammo.CurMagCount;
            // A one-round magazine is empty for a moment after each shot and CE starts a reload;
            // the round is back, so call it off.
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

        // The toggle shows only on a Projector with two animated gauntlets, the pawns who can make
        // psychic rounds at all. With the wrong gun in hand it still shows, and says why.
        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            if (!Pawn.IsColonistPlayerControlled || !JadeGauntlets.FreeAmmo(Pawn))
            {
                yield break;
            }
            if (icon == null)
            {
                icon = ContentFinder<Texture2D>.Get(Props.toggleIconPath, reportFailure: false) ?? BaseContent.BadTex;
            }
            // Costs quoted for the round the gun in hand would be loaded with.
            AmmoDef type = FillType(Pawn.equipment?.Primary?.TryGetComp<CompAmmoUser>());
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
            // The switch is only a setting: it flips in any state, and says underneath what is
            // stopping it from doing anything right now.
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

        // What is stopping the setting from taking effect, or null when nothing is.
        private string BlockedReason()
        {
            CompAmmoUser ammo = Pawn.equipment?.Primary?.TryGetComp<CompAmmoUser>();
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
                Clear();
                return;
            }
            // On: fill now, putting any real rounds back into the pack first.
            ThingWithComps weapon = Pawn.equipment?.Primary;
            CompAmmoUser ammo = weapon?.TryGetComp<CompAmmoUser>();
            if (!Eligible(ammo) || Affordable(FillType(ammo)) < 1)
            {
                return;
            }
            if (ammo.CurMagCount > 0)
            {
                ammo.TryUnload(forceUnload: true);
            }
            TryFill(weapon, ammo);
        }

        // Whether this pawn's psychic bullets are keeping that weapon loaded, or would be if the
        // magazine were filled. Asked by the Harmony patch that keeps CE from taking the gun away.
        public static bool Covers(Pawn pawn, Thing weapon)
        {
            if (pawn?.health?.hediffSet == null || weapon == null)
            {
                return false;
            }
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_PhantomAmmo comp = hediffs[i].TryGetComp<HediffComp_PhantomAmmo>();
                if (comp == null)
                {
                    continue;
                }
                return weapon == pawn.equipment?.Primary && comp.Eligible(weapon.TryGetComp<CompAmmoUser>());
            }
            return false;
        }

        private bool Eligible(CompAmmoUser ammo)
        {
            return enabled && ammo != null && ammo.UseAmmo && ammo.HasMagazine && !ammo.IsAOEWeapon
                && JadeGauntlets.FreeAmmo(Pawn);
        }

        // The round a fill loads: the one picked in CE's ammo menu, else what's loaded, else the
        // first the gun takes.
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

        // The psychic rounds vanish from the gun they were in.
        private void Clear()
        {
            if (psychic && loadedWeapon != null && !loadedWeapon.Destroyed)
            {
                CompAmmoUser ammo = loadedWeapon.TryGetComp<CompAmmoUser>();
                if (ammo != null && ammo.CurMagCount > 0 && ammo.CurMagCount <= expected)
                {
                    ammo.CurMagCount = 0;
                }
            }
            psychic = false;
            loadedWeapon = null;
            expected = 0;
        }

        // CE's reload button unloads the magazine into the pack before reloading. Psychic rounds
        // must not come out as real ammo: take that many back (from the pack, or the ground
        // beside the wielder when the pack was full) and call off the reload.
        private void TakeBackUnloaded(CompAmmoUser ammo, int count)
        {
            ThingDef def = ammo.CurrentAmmo;
            if (def != null && Pawn.inventory != null)
            {
                ThingOwner pack = Pawn.inventory.innerContainer;
                for (int i = pack.Count - 1; i >= 0 && count > 0; i--)
                {
                    Thing thing = pack[i];
                    if (thing.def != def)
                    {
                        continue;
                    }
                    int take = Mathf.Min(count, thing.stackCount);
                    thing.SplitOff(take).Destroy();
                    count -= take;
                }
                if (count > 0 && Pawn.Spawned)
                {
                    foreach (IntVec3 cell in GenRadial.RadialCellsAround(Pawn.Position, 1.5f, useCenter: true))
                    {
                        if (!cell.InBounds(Pawn.Map))
                        {
                            continue;
                        }
                        List<Thing> things = cell.GetThingList(Pawn.Map);
                        for (int i = things.Count - 1; i >= 0 && count > 0; i--)
                        {
                            if (things[i].def != def)
                            {
                                continue;
                            }
                            int take = Mathf.Min(count, things[i].stackCount);
                            things[i].SplitOff(take).Destroy();
                            count -= take;
                        }
                    }
                }
                Pawn.TryGetComp<CompInventory>()?.UpdateInventory();
            }
            EndReloadJob(loadedWeapon);
            expected = ammo.CurMagCount;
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
            float factor = CostFactor(type);
            Pawn.psychicEntropy.OffsetPsyfocusDirectly(-rounds * Props.psyfocusPerRound * factor);
            if (Props.heatPerRound > 0f)
            {
                Pawn.psychicEntropy.TryAddEntropy(rounds * Props.heatPerRound * factor, weapon, scale: true);
            }
            pendingBloodLoss += rounds * Props.bloodLossPerRound * factor;
        }

        // How many rounds of that type the wielder can pay for right now: psyfocus, heat headroom
        // and blood before the cap, whichever runs out first.
        private int Affordable(AmmoDef type)
        {
            if (Pawn.psychicEntropy == null)
            {
                return 0;
            }
            float factor = CostFactor(type);
            int count = int.MaxValue;
            if (Props.psyfocusPerRound > 0f)
            {
                count = Mathf.Min(count, Mathf.FloorToInt(Pawn.psychicEntropy.CurrentPsyfocus / (Props.psyfocusPerRound * factor)));
            }
            if (Props.heatPerRound > 0f)
            {
                float perRound = Props.heatPerRound * factor * Pawn.GetStatValue(StatDefOf.PsychicEntropyGain);
                float headroom = Pawn.psychicEntropy.MaxEntropy - Pawn.psychicEntropy.EntropyValue;
                count = Mathf.Min(count, perRound > 0f ? Mathf.FloorToInt(headroom / perRound) : count);
            }
            if (Props.bloodLossPerRound > 0f)
            {
                float bloodLoss = (Pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss)?.Severity ?? 0f) + pendingBloodLoss;
                count = Mathf.Min(count, Mathf.FloorToInt((Props.maxBloodLoss - bloodLoss) / (Props.bloodLossPerRound * factor)));
            }
            return count;
        }

        // The per-round cost multiplier for a round (1 for none).
        public float CostFactor(AmmoDef type)
        {
            if (type == null)
            {
                return 1f;
            }
            float factor = Props.researchCostFactor?.Evaluate(ResearchCost(type)) ?? 1f;
            for (int i = 0; i < Props.ammoClassFactors.Count; i++)
            {
                if (Props.ammoClassFactors[i].ammoClass == type.ammoClass)
                {
                    factor *= Props.ammoClassFactors[i].factor;
                }
            }
            return Mathf.Max(factor, 0.01f);
        }

        private static float ResearchCost(ThingDef ammo)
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
