using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class Verb_PopBody : Verb_CastAbilityJump
    {
        public override ThingDef JumpFlyerDef => PLPHDefOf.PLPH_PopBodyFlyer ?? base.JumpFlyerDef;

        protected override bool TryCastShot()
        {
            if (currentTarget.Cell == CasterPawn.Position)
            {
                return ability.Activate(currentTarget, currentDestination);
            }
            CasterPawn.Rotation = Rot4.FromAngleFlat((currentTarget.Cell - CasterPawn.Position).AngleFlat);
            return base.TryCastShot();
        }

        public override void OrderForceTarget(LocalTargetInfo target)
        {
            if (ValidateTarget(target, showMessages: false))
            {
                ability.QueueCastingJob(target, LocalTargetInfo.Invalid);
            }
        }

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {
            return root.DistanceToSquared(targ.Cell) <= EffectiveRange * EffectiveRange;
        }

        public override void DrawHighlight(LocalTargetInfo target)
        {
            if (target.IsValid && JumpUtility.ValidJumpTarget(CasterPawn, caster.Map, target.Cell))
            {
                GenDraw.DrawTargetHighlightWithLayer(target.CenterVector3, AltitudeLayer.MetaOverlays);
            }
            GenDraw.DrawRadiusRing(caster.Position, EffectiveRange, Color.white);
        }
    }

    public class CompProperties_AbilityPopBody : CompProperties_AbilityEffect
    {
        public float brainDamagePerTile = 0.2f;
        public float brainDamagePerWall = 2f;
        public float brainDamagePerHit = 2f;
        public float brainDamageChancePerPoint = 0.1f;
        public float psyfocusProtection = 0.75f;

        public float wallDamageFraction = 0.05f;

        public List<float> impactDamagePerLevel;
        public float impactArmorPenetration = 2f;

        public int bloodFilth = 6;
        public float bloodRadius = 1.9f;

        public string launchEffecter = "MeatExplosion";

        public IntRange leatherPiles = new IntRange(2, 3);
        public IntRange leatherPerPile = new IntRange(2, 4);
        public IntRange meatPiles = new IntRange(2, 3);
        public IntRange meatPerPile = new IntRange(3, 6);
        public float remainsRadius = 2.9f;

        public bool fromThrone;

        public CompProperties_AbilityPopBody()
        {
            compClass = typeof(CompAbilityEffect_PopBody);
        }
    }

    public class CompAbilityEffect_PopBody : CompAbilityEffect
    {
        public new CompProperties_AbilityPopBody Props => (CompProperties_AbilityPopBody)props;

        public override bool ShouldHideGizmo => PhantomsMod.SimpleMode
            || (Props.fromThrone ? !FloatingThrone.Has(parent.pawn) : PhantomBody.HasFrame(parent.pawn));

        private static readonly System.Action<Building_Door, int> DoorOpen =
            (System.Action<Building_Door, int>)System.Delegate.CreateDelegate(typeof(System.Action<Building_Door, int>),
                HarmonyLib.AccessTools.Method(typeof(Building_Door), "DoorOpen"));

        private static void GiveWitnessThoughts(Pawn popper)
        {
            if (popper.Map == null)
            {
                return;
            }
            foreach (Pawn witness in popper.Map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (witness == popper || witness.needs?.mood == null || !PawnUtility.ShouldGetThoughtAbout(witness, popper)
                    || !ThoughtUtility.Witnessed(witness, popper))
                {
                    continue;
                }
                bool lodger = witness.Faction == Faction.OfPlayer && popper.IsQuestLodger();
                if (witness.Faction == popper.Faction && !lodger && !popper.IsSlave)
                {
                    Gain(witness, PLPHDefOf.PLPH_WitnessedPopBodyAlly, popper);
                }
                else if (popper.Faction == null || !popper.Faction.HostileTo(witness.Faction) || lodger || popper.IsSlave)
                {
                    Gain(witness, PLPHDefOf.PLPH_WitnessedPopBodyNonAlly, popper);
                }
                if (witness.relations != null && witness.relations.FamilyByBlood.Contains(popper))
                {
                    Gain(witness, PLPHDefOf.PLPH_WitnessedPopBodyFamily, popper);
                }
                Gain(witness, PLPHDefOf.PLPH_WitnessedPopBodyBloodlust, popper);
            }
        }

        private static void Gain(Pawn witness, ThoughtDef def, Pawn popper)
        {
            if (def != null)
            {
                witness.needs.mood.thoughts.memories.TryGainMemory(def, popper);
            }
        }

        private static void DropEquipment(Pawn pawn, IntVec3 at)
        {
            if (pawn.equipment == null)
            {
                return;
            }
            foreach (ThingWithComps eq in pawn.equipment.AllEquipmentListForReading.ToList())
            {
                pawn.equipment.TryDropEquipment(eq, out _, at, forbid: false);
            }
        }

        private void SpawnRemains(Pawn pawn, IntVec3 origin, Map map)
        {
            Scatter(pawn.RaceProps.leatherDef, Props.leatherPiles, Props.leatherPerPile, origin, map);
            Scatter(pawn.RaceProps.meatDef, Props.meatPiles, Props.meatPerPile, origin, map);
        }

        private void Scatter(ThingDef def, IntRange piles, IntRange perPile, IntVec3 origin, Map map)
        {
            if (def == null)
            {
                return;
            }
            int pileCount = piles.RandomInRange;
            for (int i = 0; i < pileCount; i++)
            {
                if (!CellFinder.TryFindRandomCellNear(origin, map, Mathf.CeilToInt(Props.remainsRadius), c => c.Standable(map) && c.InHorDistOf(origin, Props.remainsRadius), out IntVec3 cell))
                {
                    cell = origin;
                }
                Thing thing = ThingMaker.MakeThing(def);
                thing.stackCount = perPile.RandomInRange;
                GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near);
            }
        }

        private static bool WearsHelmet(Pawn pawn)
        {
            ThingCategoryDef helmets = ThingCategoryDefOf.ArmorHeadgear;
            return helmets != null && pawn.apparel != null
                && pawn.apparel.WornApparel.Any(a => a.def.thingCategories != null && a.def.thingCategories.Contains(helmets));
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Map map = pawn.Map;
            IntVec3 origin = pawn.Position;
            IntVec3 cell = target.Cell;

            if (Props.fromThrone)
            {
                Hediff_FloatingThrone throne = FloatingThrone.Of(pawn);
                if (throne != null)
                {
                    throne.StopHum();
                    FloatingThrone.DropDebris(throne, origin, map, pawn.Faction != Faction.OfPlayer);
                    pawn.health.RemoveHediff(throne);
                }
                FloatingThrone.ClearDrain(pawn);
            }

            GiveWitnessThoughts(pawn);

            List<Building> walls = GenSight.PointsOnLineOfSight(origin, cell)
                .Where(c => c != origin && c != cell && c.InBounds(map))
                .Select(c => c.GetEdifice(map))
                .Where(b => b != null && (b.def.passability == Traversability.Impassable || b.def.fillPercent >= 1f))
                .Distinct()
                .ToList();
            foreach (Building wall in walls)
            {
                wall.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Mathf.Max(1f, wall.MaxHitPoints * Props.wallDamageFraction), 0f, -1f, pawn));
                if (wall is Building_Door door && !door.Destroyed)
                {
                    DoorOpen(door, 300);
                }
            }

            float impact = NeoOrganExtension.At(Props.impactDamagePerLevel, pawn.GetPsylinkLevel());
            List<Thing> hits = GenSight.PointsOnLineOfSight(origin, cell)
                .Where(c => c != origin && c.InBounds(map))
                .SelectMany(c => c.GetThingList(map))
                .Where(t => t != pawn && (t is Pawn p && !p.Dead || t is Building && t.def.useHitPoints))
                .Distinct()
                .ToList();
            if (impact > 0f)
            {
                foreach (Thing thing in hits)
                {
                    if (!thing.Destroyed)
                    {
                        thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, impact, Props.impactArmorPenetration, -1f, pawn));
                    }
                }
            }
            int otherHits = hits.Count(t => !(t is Building b && walls.Contains(b)));

            float psyfocus = pawn.psychicEntropy?.CurrentPsyfocus ?? 0f;
            float damage = (origin.DistanceTo(cell) * Props.brainDamagePerTile + walls.Count * Props.brainDamagePerWall + otherHits * Props.brainDamagePerHit)
                * Mathf.Max(0f, 1f - psyfocus * Props.psyfocusProtection);

            if (origin != cell)
            {
                PhantomBody.DropBodyApparel(pawn, origin);
                DropEquipment(pawn, origin);
                if (!Props.fromThrone)
                {
                    SpawnRemains(pawn, origin, map);
                }
                DefDatabase<EffecterDef>.GetNamedSilentFail(Props.launchEffecter ?? "")?.Spawn(origin, map).Cleanup();
            }

            int bloodCells = GenRadial.NumCellsInRadius(Props.bloodRadius);
            for (int i = 0; i < Props.bloodFilth; i++)
            {
                IntVec3 c = origin + GenRadial.RadialPattern[Rand.Range(0, bloodCells)];
                if (c.InBounds(map) && c.Standable(map))
                {
                    FilthMaker.TryMakeFilth(c, map, ThingDefOf.Filth_Blood);
                }
            }
            PhantomBody.Manifest(pawn);

            BodyPartRecord brain = pawn.health.hediffSet.GetBrain();
            if (brain != null && !WearsHelmet(pawn) && Rand.Chance(damage * Props.brainDamageChancePerPoint))
            {
                damage = Mathf.Min(damage, pawn.health.hediffSet.GetPartHealth(brain) - 1f);
                if (damage >= 1f)
                {
                    pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Mathf.Round(damage), 999f, -1f, null, brain));
                }
            }
        }
    }
}
