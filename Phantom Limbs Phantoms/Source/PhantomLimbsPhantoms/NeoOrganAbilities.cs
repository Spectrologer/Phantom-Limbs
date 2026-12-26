using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public class CompProperties_AbilityPsyfocusCost : CompProperties_AbilityEffect
    {
        public List<float> costPerLevel;

        public CompProperties_AbilityPsyfocusCost()
        {
            compClass = typeof(CompAbilityEffect_PsyfocusCost);
        }
    }

    public class CompAbilityEffect_PsyfocusCost : CompAbilityEffect
    {
        public new CompProperties_AbilityPsyfocusCost Props => (CompProperties_AbilityPsyfocusCost)props;

        public float Cost => NeoOrganExtension.At(Props.costPerLevel, NeoOrgans.Level(parent.pawn));

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            parent.pawn.psychicEntropy?.OffsetPsyfocusDirectly(-Cost);
        }

        public override bool GizmoDisabled(out string reason)
        {
            if ((parent.pawn.psychicEntropy?.CurrentPsyfocus ?? 0f) < Cost)
            {
                reason = "PLPH_Ability_NoPsyfocus".Translate(Cost.ToStringPercent());
                return true;
            }
            reason = null;
            return false;
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
        {
            return "PLPH_Ability_PsyfocusCost".Translate(Cost.ToStringPercent());
        }
    }

    public class CompProperties_AbilityNervejolt : CompProperties_AbilityEffect
    {
        public float radius = 6f;
        public List<float> neuralHeatPerWattPerLevel;

        public CompProperties_AbilityNervejolt()
        {
            compClass = typeof(CompAbilityEffect_Nervejolt);
        }
    }

    public class CompAbilityEffect_Nervejolt : CompAbilityEffect
    {
        public new CompProperties_AbilityNervejolt Props => (CompProperties_AbilityNervejolt)props;

        private static CompPowerTrader Hungriest(PowerNet net)
        {
            CompPowerTrader best = null;
            for (int i = 0; i < net.powerComps.Count; i++)
            {
                CompPowerTrader comp = net.powerComps[i];
                if (comp.PowerOn && comp.PowerOutput < 0f && (best == null || comp.PowerOutput < best.PowerOutput))
                {
                    best = comp;
                }
            }
            return best;
        }

        private CompPowerTrader Target(out Thing plug)
        {
            plug = null;
            Pawn pawn = parent.pawn;
            if (!pawn.Spawned)
            {
                return null;
            }
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(pawn.Position, pawn.Map, Props.radius, true))
            {
                PowerNet net = thing.TryGetComp<CompPower>()?.PowerNet;
                CompPowerTrader device = net == null ? null : Hungriest(net);
                if (device != null)
                {
                    plug = thing;
                    return device;
                }
            }
            return null;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            CompPowerTrader device = Target(out Thing plug);
            if (device == null)
            {
                NervejoltHint.Show(parent.pawn);
                return;
            }
            float watts = -device.PowerOutput;
            ThingWithComps thing = device.parent;
            CompBreakdownable breakdown = thing.GetComp<CompBreakdownable>();
            CompFlickable flick = thing.GetComp<CompFlickable>();
            if (breakdown != null && !breakdown.BrokenDown)
            {
                breakdown.DoBreakdown();
            }
            else if (flick != null)
            {
                flick.SwitchIsOn = false;
            }
            else
            {
                device.PowerOn = false;
            }
            if (thing.Spawned)
            {
                PhantomFx.Puff(thing.DrawPos, thing.Map);
                for (int i = 0; i < 5; i++)
                {
                    FleckMaker.ThrowMetaPuff(thing.Position.ToVector3Shifted(), thing.Map);
                }
            }
            NervejoltHint.ShowHit(parent.pawn, plug, thing);
            float heatPerWatt = NeoOrganExtension.At(Props.neuralHeatPerWattPerLevel, NeoOrgans.Level(parent.pawn), 1f);
            parent.pawn.psychicEntropy?.TryAddEntropy(watts * heatPerWatt, parent.pawn, overLimit: true);
            Messages.Message("PLPH_Nervejolt_Hit".Translate(thing.LabelShort), thing, MessageTypeDefOf.NeutralEvent, historical: false);
        }
    }

    [StaticConstructorOnStartup]
    public static class NervejoltHint
    {
        private const float Seconds = 4f;

        private static readonly List<(Thing from, Thing to)> wires = new List<(Thing, Thing)>();
        private static float until;

        private static bool flicker;

        private const float FlickerRate = 18f;

        private static readonly Color HitStart = new Color(1f, 0.1f, 0.1f);
        private static readonly Color HitEnd = Color.white;
        private const int ColorSteps = 16;
        private static readonly Material[] HitMats = new Material[ColorSteps];
        private static float duration;

        static NervejoltHint()
        {
            for (int i = 0; i < ColorSteps; i++)
            {
                Color color = Color.Lerp(HitStart, HitEnd, i / (float)(ColorSteps - 1));
                HitMats[i] = MaterialPool.MatFrom("Things/Special/Power/OverlayWireAnticipated", ShaderDatabase.MetaOverlay, color);
            }
        }

        public static void Show(Pawn caster)
        {
            Map map = caster.Map;
            Thing conduit = map?.powerNetManager.AllNetsListForReading
                .SelectMany(net => net.transmitters)
                .Select(t => (Thing)t.parent)
                .Where(t => t.Spawned)
                .OrderBy(t => t.Position.DistanceToSquared(caster.Position))
                .FirstOrDefault();
            Set(Seconds, false, (caster, conduit));
            Messages.Message(conduit == null ? "PLPH_Nervejolt_NoConduit".Translate() : "PLPH_Nervejolt_OutOfReach".Translate(),
                caster, MessageTypeDefOf.RejectInput, historical: false);
        }

        private static readonly List<(Vector3 a, Vector3 b)> route = new List<(Vector3, Vector3)>();

        public static void ShowHit(Pawn caster, Thing plug, Thing device)
        {
            CompPower devicePower = device.TryGetComp<CompPower>();
            Thing deviceLink = devicePower?.connectParent?.parent;
            Set(3f, true, (caster, plug), (device, deviceLink));
            FindRoute(devicePower?.PowerNet, plug, deviceLink ?? device);
        }

        private static void FindRoute(PowerNet net, Thing from, Thing to)
        {
            route.Clear();
            if (net == null || from == null || to == null || !from.Spawned || !to.Spawned)
            {
                return;
            }
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            foreach (CompPower transmitter in net.transmitters)
            {
                if (transmitter.parent.Spawned)
                {
                    foreach (IntVec3 cell in transmitter.parent.OccupiedRect())
                    {
                        cells.Add(cell);
                    }
                }
            }
            if (cells.Count == 0)
            {
                return;
            }
            IntVec3 start = Nearest(cells, from.Position);
            IntVec3 goal = Nearest(cells, to.Position);
            Dictionary<IntVec3, IntVec3> cameFrom = new Dictionary<IntVec3, IntVec3> { { start, start } };
            Queue<IntVec3> open = new Queue<IntVec3>();
            open.Enqueue(start);
            while (open.Count > 0 && !cameFrom.ContainsKey(goal))
            {
                IntVec3 cell = open.Dequeue();
                foreach (IntVec3 offset in GenAdj.CardinalDirections)
                {
                    IntVec3 next = cell + offset;
                    if (cells.Contains(next) && !cameFrom.ContainsKey(next))
                    {
                        cameFrom[next] = cell;
                        open.Enqueue(next);
                    }
                }
            }
            if (!cameFrom.ContainsKey(goal))
            {
                return;
            }
            float y = AltitudeLayer.MapDataOverlay.AltitudeFor();
            for (IntVec3 cell = goal; cell != start; cell = cameFrom[cell])
            {
                route.Add((cameFrom[cell].ToVector3ShiftedWithAltitude(y), cell.ToVector3ShiftedWithAltitude(y)));
            }
        }

        private static IntVec3 Nearest(HashSet<IntVec3> cells, IntVec3 to)
        {
            if (cells.Contains(to))
            {
                return to;
            }
            IntVec3 best = to;
            int bestDistance = int.MaxValue;
            foreach (IntVec3 cell in cells)
            {
                int distance = cell.DistanceToSquared(to);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = cell;
                }
            }
            return best;
        }

        private static void Set(float seconds, bool flickering, params (Thing from, Thing to)[] list)
        {
            wires.Clear();
            route.Clear();
            foreach ((Thing from, Thing to) wire in list)
            {
                if (wire.from != null && wire.to != null && wire.from != wire.to)
                {
                    wires.Add(wire);
                }
            }
            until = Time.realtimeSinceStartup + seconds;
            duration = seconds;
            flicker = flickering;
        }

        public static void Draw()
        {
            if (wires.Count == 0 || Time.realtimeSinceStartup > until)
            {
                return;
            }
            if (flicker && (int)(Time.realtimeSinceStartup * FlickerRate) % 2 == 1)
            {
                return;
            }
            Material hitMat = null;
            if (flicker)
            {
                float progress = Mathf.Clamp01(1f - (until - Time.realtimeSinceStartup) / duration);
                hitMat = HitMats[Mathf.RoundToInt(progress * (ColorSteps - 1))];
            }
            if (flicker && route.Count > 0 && Find.CurrentMap == wires[0].from.MapHeld)
            {
                foreach ((Vector3 a, Vector3 b) in route)
                {
                    DrawSegment(a, b, hitMat);
                }
            }
            foreach ((Thing from, Thing to) in wires)
            {
                if (from.Spawned && to.Spawned && from.Map == to.Map && from.Map == Find.CurrentMap)
                {
                    if (flicker)
                    {
                        DrawWire(from, to, hitMat);
                    }
                    else
                    {
                        PowerNetGraphics.RenderAnticipatedWirePieceConnecting(from.Position, from.Rotation, from.def.Size, to);
                    }
                }
            }
        }

        private static void DrawWire(Thing from, Thing to, Material mat)
        {
            float y = AltitudeLayer.MapDataOverlay.AltitudeFor();
            Vector3 a = GenThing.TrueCenter(from.Position, from.Rotation, from.def.Size, y);
            Vector3 b = to.TrueCenter();
            b.y = y;
            if (from.Position == to.Position)
            {
                return;
            }
            DrawSegment(a, b, mat);
        }

        private static void DrawSegment(Vector3 a, Vector3 b, Material mat)
        {
            Matrix4x4 matrix = default(Matrix4x4);
            matrix.SetTRS((a + b) / 2f, Quaternion.LookRotation(b - a), new Vector3(1f, 1f, (b - a).MagnitudeHorizontal()));
            GenDraw.DrawMeshNowOrLater(MeshPool.plane10, matrix, mat, false);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(MapInterface), nameof(MapInterface.MapInterfaceUpdate))]
    public static class Patch_MapInterfaceUpdate_Nervejolt
    {
        public static void Postfix()
        {
            NervejoltHint.Draw();
        }
    }

    public class CompProperties_AbilityEpijaw : CompProperties_AbilityEffect
    {
        public int twoTraitsLevel = 5;

        public CompProperties_AbilityEpijaw()
        {
            compClass = typeof(CompAbilityEffect_Epijaw);
        }
    }

    public class CompAbilityEffect_Epijaw : CompAbilityEffect
    {
        public new CompProperties_AbilityEpijaw Props => (CompProperties_AbilityEpijaw)props;

        private List<Trait> Candidates(Pawn target)
        {
            TraitSet mine = parent.pawn.story?.traits;
            List<Trait> list = new List<Trait>();
            if (mine == null || target?.story?.traits == null)
            {
                return list;
            }
            foreach (Trait trait in target.story.traits.allTraits)
            {
                if (trait.sourceGene == null && !trait.ScenForced && !mine.HasTrait(trait.def)
                    && !mine.allTraits.Any(t => t.def.ConflictsWith(trait)))
                {
                    list.Add(trait);
                }
            }
            return list;
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!(target.Thing is Pawn pawn) || Candidates(pawn).Count == 0)
            {
                if (throwMessages)
                {
                    Messages.Message("PLPH_Epijaw_NoTraits".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Hediff_NeoOrgan organ = NeoOrgans.First(pawn, o => o.def.abilities != null && o.def.abilities.Contains(parent.def));
            if (organ == null || !(target.Thing is Pawn victim))
            {
                return;
            }
            organ.RemoveGainedTraits();
            int count = NeoOrgans.Level(pawn) >= Props.twoTraitsLevel ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                List<Trait> candidates = Candidates(victim);
                if (candidates.Count == 0)
                {
                    break;
                }
                Trait pick = candidates.RandomElement();
                pawn.story.traits.GainTrait(new Trait(pick.def, pick.Degree));
                organ.gainedTraits.Add(pick.def);
            }
            PhantomFx.Puff(pawn);
        }
    }

    public class Ability_NeoOrganInstant : Ability
    {
        public Ability_NeoOrganInstant() { }
        public Ability_NeoOrganInstant(Pawn pawn) : base(pawn) { }
        public Ability_NeoOrganInstant(Pawn pawn, AbilityDef def) : base(pawn, def) { }
        public Ability_NeoOrganInstant(Pawn pawn, Precept sourcePrecept) : base(pawn, sourcePrecept) { }
        public Ability_NeoOrganInstant(Pawn pawn, Precept sourcePrecept, AbilityDef def) : base(pawn, sourcePrecept, def) { }

        public override bool GizmoDisabled(out string reason)
        {
            if (CanCooldown && OnCooldown && (!def.cooldownPerCharge || !UsesCharges))
            {
                reason = "AbilityOnCooldown".Translate(CooldownTicksRemaining.ToStringTicksToPeriod()).Resolve();
                return true;
            }
            if (comps != null)
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i].GizmoDisabled(out reason))
                    {
                        return true;
                    }
                }
            }
            if (pawn.Dead)
            {
                reason = null;
                return true;
            }
            reason = null;
            return false;
        }

        public override void QueueCastingJob(LocalTargetInfo target, LocalTargetInfo destination)
        {
            if (!GizmoDisabled(out _))
            {
                Activate(pawn, LocalTargetInfo.Invalid);
            }
        }
    }

    public class CompProperties_AbilityCementite : CompProperties_AbilityEffect
    {
        public List<int> woundsPerLevel;
        public float tendQuality = 0.5f;

        public CompProperties_AbilityCementite()
        {
            compClass = typeof(CompAbilityEffect_Cementite);
        }
    }

    public class CompAbilityEffect_Cementite : CompAbilityEffect
    {
        public new CompProperties_AbilityCementite Props => (CompProperties_AbilityCementite)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            int count = NeoOrganExtension.At(Props.woundsPerLevel, NeoOrgans.Level(pawn), 1);
            List<Hediff> bleeding = pawn.health.hediffSet.hediffs
                .Where(h => h.Bleeding)
                .OrderByDescending(h => h.BleedRate)
                .Take(count)
                .ToList();
            for (int i = 0; i < bleeding.Count; i++)
            {
                bleeding[i].Tended(Props.tendQuality, Props.tendQuality, i);
            }
            PhantomFx.Puff(pawn);
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (!parent.pawn.health.hediffSet.hediffs.Any(h => h.Bleeding))
            {
                reason = "PLPH_Cementite_NotBleeding".Translate();
                return true;
            }
            reason = null;
            return false;
        }
    }

    public class CompProperties_AbilityKnockback : CompProperties_AbilityEffect
    {
        public List<int> tilesPerLevel;

        public CompProperties_AbilityKnockback()
        {
            compClass = typeof(CompAbilityEffect_Knockback);
        }
    }

    public class CompAbilityEffect_Knockback : CompAbilityEffect
    {
        public new CompProperties_AbilityKnockback Props => (CompProperties_AbilityKnockback)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null)
            {
                return;
            }
            int tiles = NeoOrganExtension.At(Props.tilesPerLevel, NeoOrgans.Level(caster), 1);
            List<Pawn> targets = new List<Pawn>();
            foreach (IntVec3 cell in GenAdj.CellsAdjacent8Way(caster))
            {
                if (cell.InBounds(map))
                {
                    targets.AddRange(cell.GetThingList(map).OfType<Pawn>().Where(p => p != caster && p.Spawned && !p.Dead));
                }
            }
            foreach (Pawn pawn in targets.Distinct())
            {
                IntVec3 step = pawn.Position - caster.Position;
                step = new IntVec3(System.Math.Sign(step.x), 0, System.Math.Sign(step.z));
                IntVec3 landing = pawn.Position;
                for (int i = 0; i < tiles; i++)
                {
                    IntVec3 next = landing + step;
                    if (!next.InBounds(map) || !next.Standable(map))
                    {
                        break;
                    }
                    landing = next;
                }
                if (landing == pawn.Position)
                {
                    continue;
                }
                pawn.rotationTracker?.FaceCell(caster.Position);
                PawnFlyer flyer = PawnFlyer.MakeFlyer(ThingDefOf.PawnFlyer_Stun, pawn, landing, null, null);
                if (flyer != null)
                {
                    GenSpawn.Spawn(flyer, landing, map);
                }
            }
            DustBurst(caster, map, tiles);
        }

        private static void DustBurst(Pawn caster, Map map, int tiles)
        {
            Vector3 center = caster.DrawPos;
            FleckMaker.ThrowDustPuffThick(center, map, 2.2f, new Color(1f, 1f, 1f, 1f));
            int count = 14 + tiles * 2;
            for (int i = 0; i < count; i++)
            {
                float angle = 360f * i / count + Rand.Range(-8f, 8f);
                Vector3 offset = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
                FleckMaker.ThrowDustPuff(center + offset * Rand.Range(0.8f, 1.4f), map, Rand.Range(1.2f, 1.9f));
            }
        }
    }
}
