using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PhantomLimbsPhantoms
{
    public class FloatMenuOptionProvider_LoadCarrier : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;

        protected override bool Undrafted => true;

        protected override bool Multiselect => false;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            Pawn pawn = context.FirstSelectedPawn;
            Hediff_AnimalBody body = AnimalBody.Of(pawn);
            CompMechCarrier carrier = AnimalBodyAbilities.Carrier(body);
            if (carrier == null || clickedThing.def != carrier.Props.fixedIngredient)
            {
                return null;
            }
            string label = "PLPH_AnimalBody_LoadCarrier".Translate(clickedThing.LabelShort, body.Animal.KindLabel);
            if (AnimalBodyAbilities.Room(carrier) <= 0)
            {
                return new FloatMenuOption(label + ": " + "PLPH_AnimalBody_CarrierFull".Translate(), null);
            }
            if (!pawn.CanReserveAndReach(clickedThing, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
            }
            return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label,
                () => pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(PLPHDefOf.PLPH_LoadCarrier, clickedThing), JobTag.Misc)), pawn, clickedThing);
        }
    }

    public static class InhabitedBandwidth
    {
        public static float Cost(Pawn mechanitor)
        {
            Pawn body = AnimalBody.Of(mechanitor)?.Animal;
            return body != null && body.RaceProps.IsMechanoid ? body.GetStatValue(StatDefOf.BandwidthCost) : 0f;
        }

        public static float CostOf(Pawn_MechanitorTracker tracker) => Cost(tracker.Pawn);

        public static void Refresh(Pawn pawn)
        {
            pawn?.mechanitor?.Notify_BandwidthChanged();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.UsedBandwidthFromSubjects), HarmonyLib.MethodType.Getter)]
    public static class Patch_UsedBandwidth_Inhabited
    {
        public static void Postfix(Pawn_MechanitorTracker __instance, ref int __result)
        {
            __result += (int)InhabitedBandwidth.CostOf(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Pawn_MechanitorTracker), nameof(Pawn_MechanitorTracker.Notify_BandwidthChanged))]
    public static class Patch_BandwidthControl_Inhabited
    {
        public static IEnumerable<HarmonyLib.CodeInstruction> Transpiler(IEnumerable<HarmonyLib.CodeInstruction> instructions)
        {
            bool done = false;
            foreach (HarmonyLib.CodeInstruction instruction in instructions)
            {
                if (!done && instruction.opcode == System.Reflection.Emit.OpCodes.Ldc_R4 && instruction.operand is float f && f == 0f)
                {
                    done = true;
                    yield return new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0) { labels = instruction.labels, blocks = instruction.blocks };
                    yield return new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Call,
                        HarmonyLib.AccessTools.Method(typeof(InhabitedBandwidth), nameof(InhabitedBandwidth.CostOf)));
                    continue;
                }
                yield return instruction;
            }
            if (!done)
            {
                Log.Warning("[Phantom Limbs: Phantoms] Mechanitor bandwidth check changed; an inhabited mech won't push others out of control.");
            }
        }
    }

    public class JobDriver_LoadCarrier : JobDriver
    {
        private Thing Ingredient => job.GetTarget(TargetIndex.A).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Ingredient, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() =>
            {
                CompMechCarrier carrier = AnimalBodyAbilities.Carrier(AnimalBody.Of(pawn));
                return carrier == null || AnimalBodyAbilities.Room(carrier) <= 0;
            });
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            Toil take = Toils_General.Wait(60, TargetIndex.A);
            take.WithProgressBarToilDelay(TargetIndex.A);
            yield return take;
            yield return Toils_General.Do(() => AnimalBodyAbilities.Load(AnimalBody.Of(pawn), Ingredient));
        }
    }

    public static class AnimalBodyAbilities
    {
        public static void Grant(Hediff_AnimalBody body)
        {
            Pawn pawn = body.pawn;
            if (pawn?.abilities == null || body.Animal == null)
            {
                return;
            }
            foreach (AbilityDef own in new[] { PLPHDefOf.PLPH_OverclockCorpse, PLPHDefOf.PLPH_EjectBody })
            {
                if (own != null && pawn.abilities.GetAbility(own, true) == null)
                {
                    pawn.abilities.GainAbility(own);
                }
            }
            IEnumerable<AbilityDef> abilities = body.Animal.kindDef?.abilities ?? Enumerable.Empty<AbilityDef>();
            foreach (AbilityDef def in abilities)
            {
                if (def != null && pawn.abilities.GetAbility(def, true) == null)
                {
                    pawn.abilities.GainAbility(def);
                    body.grantedAbilities.Add(def);
                }
            }
        }

        public static void Revoke(Hediff_AnimalBody body)
        {
            Pawn pawn = body.pawn;
            if (pawn?.abilities != null)
            {
                foreach (AbilityDef def in body.grantedAbilities)
                {
                    pawn.abilities.RemoveAbility(def);
                }
            }
            body.grantedAbilities.Clear();
        }

        public static void KillReleased(Hediff_AnimalBody body)
        {
            foreach (Pawn mech in body.releasedMechs.ToList())
            {
                if (mech != null && !mech.Dead && !mech.Destroyed)
                {
                    mech.Kill(null);
                }
            }
            body.releasedMechs.Clear();
        }

        public static CompMechCarrier Carrier(Hediff_AnimalBody body) => body?.Animal?.TryGetComp<CompMechCarrier>();

        public static int Room(CompMechCarrier carrier) => Mathf.Max(0, carrier.Props.maxIngredientCount - carrier.IngredientCount);

        public static Gizmo CarrierGizmo(Hediff_AnimalBody body)
        {
            CompMechCarrier carrier = Carrier(body);
            if (carrier == null)
            {
                return null;
            }
            Pawn pawn = body.pawn;
            CompProperties_MechCarrier props = carrier.Props;
            int cooldownLeft = body.carrierReadyTick - Find.TickManager.TicksGame;
            Command_ActionWithCooldown command = new Command_ActionWithCooldown
            {
                cooldownPercentGetter = () => props.cooldownTicks <= 0 ? 1f
                    : Mathf.InverseLerp(props.cooldownTicks, 0f, body.carrierReadyTick - Find.TickManager.TicksGame),
                action = () => Release(body),
                icon = ContentFinder<Texture2D>.Get("UI/Gizmos/ReleaseWarUrchins", false) ?? BaseContent.BadTex,
                defaultLabel = "MechCarrierRelease".Translate(props.spawnPawnKind.labelPlural),
                defaultDesc = "MechCarrierDesc".Translate(props.maxPawnsToSpawn, props.spawnPawnKind.labelPlural, props.spawnPawnKind.label,
                    props.costPerPawn, props.fixedIngredient.label) + "\n\n" + "CasketContains".Translate() + ": " + carrier.IngredientCount + " " + props.fixedIngredient.label,
            };
            if (pawn.Downed || !pawn.Awake())
            {
                command.Disable();
            }
            else if (carrier.MaxCanSpawn <= 0)
            {
                command.Disable("MechCarrierNotEnoughResources".Translate());
            }
            else if (cooldownLeft > 0)
            {
                command.Disable("CooldownTime".Translate() + " " + cooldownLeft.ToStringSecondsFromTicks());
            }
            return command;
        }

        public static void Load(Hediff_AnimalBody body, Thing thing)
        {
            CompMechCarrier carrier = Carrier(body);
            int count = carrier == null ? 0 : Mathf.Min(thing.stackCount, Room(carrier));
            if (count <= 0)
            {
                return;
            }
            Thing taken = thing.SplitOff(count);
            if (!carrier.GetDirectlyHeldThings().TryAdd(taken))
            {
                GenPlace.TryPlaceThing(taken, body.pawn.Position, body.pawn.Map, ThingPlaceMode.Near);
            }
        }

        private static void Release(Hediff_AnimalBody body)
        {
            Pawn pawn = body.pawn;
            CompMechCarrier carrier = Carrier(body);
            if (carrier == null || !pawn.Spawned)
            {
                return;
            }
            CompProperties_MechCarrier props = carrier.Props;
            ThingOwner inside = carrier.GetDirectlyHeldThings();
            int count = carrier.MaxCanSpawn;
            body.carrierReadyTick = Find.TickManager.TicksGame + props.cooldownTicks;
            for (int i = 0; i < count; i++)
            {
                int cost = props.costPerPawn;
                foreach (Thing thing in inside.ToList())
                {
                    if (cost <= 0)
                    {
                        break;
                    }
                    Thing taken = inside.Take(thing, Mathf.Min(thing.stackCount, cost));
                    cost -= taken.stackCount;
                    taken.Destroy();
                }
                Pawn mech = PawnGenerator.GeneratePawn(new PawnGenerationRequest(props.spawnPawnKind, pawn.Faction, forceGenerateNewPawn: true));
                GenSpawn.Spawn(mech, pawn.Position, pawn.Map);
                body.releasedMechs.Add(mech);
                if (props.spawnedMechEffecter != null)
                {
                    Effecter effecter = new Effecter(props.spawnedMechEffecter);
                    effecter.Trigger(props.attachSpawnedMechEffecter ? (TargetInfo)mech : new TargetInfo(mech.Position, mech.Map), TargetInfo.Invalid);
                    effecter.Cleanup();
                }
            }
            if (props.spawnEffecter != null)
            {
                Effecter effecter = new Effecter(props.spawnEffecter);
                effecter.Trigger(props.attachSpawnedEffecter ? (TargetInfo)pawn : new TargetInfo(pawn.Position, pawn.Map), TargetInfo.Invalid);
                effecter.Cleanup();
            }
        }
    }
}
