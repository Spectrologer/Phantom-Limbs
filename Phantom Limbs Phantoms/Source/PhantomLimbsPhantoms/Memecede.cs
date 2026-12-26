using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public static class Memecede
    {
        private static bool busy;

        private static readonly AccessTools.FieldRef<Pawn_StoryTracker, Color> hairColor = AccessTools.FieldRefAccess<Pawn_StoryTracker, Color>("hairColor");
        private static readonly AccessTools.FieldRef<Pawn_StoryTracker, Color?> skinColorBase = AccessTools.FieldRefAccess<Pawn_StoryTracker, Color?>("skinColorBase");
        private static readonly AccessTools.FieldRef<Pawn_StoryTracker, float> melanin = AccessTools.FieldRefAccess<Pawn_StoryTracker, float>("melanin");
        private static readonly AccessTools.FieldRef<TraitSet, Pawn> traitsPawn = AccessTools.FieldRefAccess<TraitSet, Pawn>("pawn");
        private static readonly AccessTools.FieldRef<Pawn_PsychicEntropyTracker, Pawn> entropyPawn = AccessTools.FieldRefAccess<Pawn_PsychicEntropyTracker, Pawn>("pawn");

        public static HediffDef HostDef => PLPHDefOf.PLPH_MemecedeHost;

        public static bool IsHost(Pawn pawn)
        {
            return HostDef != null && pawn?.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(HostDef);
        }

        public static bool TryOverwrite(Pawn holder, DamageInfo? dinfo)
        {
            if (busy || holder.Dead || !holder.Spawned)
            {
                return true;
            }
            Hediff_NeoOrgan organ = NeoOrgans.First(holder, o => o.Ext.overwritesKiller);
            Pawn killer = dinfo?.Instigator as Pawn ?? organ?.lastAttacker;
            if (organ == null || killer == null || killer == holder || killer.Dead || !killer.Spawned || killer.Map != holder.Map)
            {
                return true;
            }
            bool human = killer.RaceProps.Humanlike;
            if (!human && !killer.RaceProps.Animal)
            {
                return true;
            }
            busy = true;
            try
            {
                if (human)
                {
                    SwapBodies(holder, killer);
                    if (PLPHDefOf.PLPH_MemecedeLocked != null && !holder.health.hediffSet.HasHediff(PLPHDefOf.PLPH_MemecedeLocked))
                    {
                        holder.health.AddHediff(PLPHDefOf.PLPH_MemecedeLocked);
                    }
                    holder.health.CheckForStateChange(null, null);
                    DestroyProjectilesFrom(killer, holder.Map);
                    DestroyBody(killer);
                    PhantomFx.Puff(holder);
                    Messages.Message("PLPH_Memecede_Overwrote".Translate(holder.Named("PAWN")), holder, MessageTypeDefOf.NeutralEvent);
                    return false;
                }
                Possess(killer, holder);
                DestroyBody(holder);
                PhantomFx.Puff(killer);
                Messages.Message("PLPH_Memecede_Overwrote".Translate(killer.Named("PAWN")), killer, MessageTypeDefOf.NeutralEvent);
                return false;
            }
            finally
            {
                busy = false;
            }
        }

        private static void DestroyProjectilesFrom(Pawn launcher, Map map)
        {
            if (map == null)
            {
                return;
            }
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile).ToList())
            {
                if (thing is Projectile projectile && projectile.Launcher == launcher && !projectile.Destroyed)
                {
                    projectile.Destroy();
                }
            }
        }

        private static void DestroyBody(Pawn pawn)
        {
            if (!pawn.Dead)
            {
                pawn.Kill(null);
            }
            Corpse corpse = pawn.Corpse;
            if (corpse == null || !corpse.Spawned)
            {
                return;
            }
            corpse.Strip();
            FilthMaker.TryMakeFilth(corpse.Position, corpse.Map, ThingDefOf.Filth_Blood, 4);
            PhantomFx.Puff(corpse.DrawPos, corpse.Map);
            corpse.Destroy();
        }

        private static void Possess(Pawn animal, Pawn holder)
        {
            animal.Name = holder.Name;
            if (animal.Faction != holder.Faction)
            {
                animal.SetFaction(holder.Faction);
            }
            animal.mindState?.mentalStateHandler?.Reset();
            if (HostDef != null && !animal.health.hediffSet.HasHediff(HostDef))
            {
                animal.health.AddHediff(HostDef);
            }
            EnsureDrafter(animal);
        }

        public static void EnsureDrafter(Pawn pawn)
        {
            if (pawn.drafter == null && pawn.Spawned)
            {
                pawn.drafter = new Pawn_DraftController(pawn);
            }
        }

        private static void SwapBodies(Pawn a, Pawn b)
        {
            Map map = a.Map;
            IntVec3 posA = a.Position;
            IntVec3 posB = b.Position;
            Rot4 rotA = a.Rotation;
            Rot4 rotB = b.Rotation;
            a.jobs?.StopAll();
            b.jobs?.StopAll();
            a.pather?.StopDead();
            b.pather?.StopDead();

            (a.gender, b.gender) = (b.gender, a.gender);

            Pawn_StoryTracker sa = a.story;
            Pawn_StoryTracker sb = b.story;
            (sa.headType, sb.headType) = (sb.headType, sa.headType);
            (sa.bodyType, sb.bodyType) = (sb.bodyType, sa.bodyType);
            (sa.hairDef, sb.hairDef) = (sb.hairDef, sa.hairDef);
            (sa.furDef, sb.furDef) = (sb.furDef, sa.furDef);
            (sa.skinColorOverride, sb.skinColorOverride) = (sb.skinColorOverride, sa.skinColorOverride);
            (hairColor(sa), hairColor(sb)) = (hairColor(sb), hairColor(sa));
            (skinColorBase(sa), skinColorBase(sb)) = (skinColorBase(sb), skinColorBase(sa));
            (melanin(sa), melanin(sb)) = (melanin(sb), melanin(sa));

            if (a.style != null && b.style != null)
            {
                (a.style, b.style) = (b.style, a.style);
                a.style.pawn = a;
                b.style.pawn = b;
            }
            if (a.genes != null && b.genes != null)
            {
                (a.genes, b.genes) = (b.genes, a.genes);
                a.genes.pawn = a;
                b.genes.pawn = b;
                foreach (Gene gene in a.genes.GenesListForReading)
                {
                    gene.pawn = a;
                }
                foreach (Gene gene in b.genes.GenesListForReading)
                {
                    gene.pawn = b;
                }
            }
            if (sa.traits != null && sb.traits != null)
            {
                (sa.traits, sb.traits) = (sb.traits, sa.traits);
                traitsPawn(sa.traits) = a;
                traitsPawn(sb.traits) = b;
            }
            if (a.abilities != null && b.abilities != null)
            {
                (a.abilities, b.abilities) = (b.abilities, a.abilities);
                a.abilities.pawn = a;
                b.abilities.pawn = b;
            }
            if (a.psychicEntropy != null && b.psychicEntropy != null)
            {
                (a.psychicEntropy, b.psychicEntropy) = (b.psychicEntropy, a.psychicEntropy);
                entropyPawn(a.psychicEntropy) = a;
                entropyPawn(b.psychicEntropy) = b;
            }

            long ageA = a.ageTracker.AgeBiologicalTicks;
            a.ageTracker.AgeBiologicalTicks = b.ageTracker.AgeBiologicalTicks;
            b.ageTracker.AgeBiologicalTicks = ageA;

            List<Hediff> bodyA = a.health.hediffSet.hediffs.ToList();
            List<Hediff> bodyB = b.health.hediffSet.hediffs.ToList();
            MoveHediffs(bodyA, a, b);
            MoveHediffs(bodyB, b, a);

            SwapGear(a, b);

            a.Position = posB;
            b.Position = posA;
            a.Rotation = rotB;
            b.Rotation = rotA;
            a.Notify_Teleported();
            b.Notify_Teleported();

            Refresh(a);
            Refresh(b);
        }

        private static void MoveHediffs(List<Hediff> hediffs, Pawn from, Pawn to)
        {
            for (int i = 0; i < hediffs.Count; i++)
            {
                from.health.hediffSet.hediffs.Remove(hediffs[i]);
                hediffs[i].pawn = to;
                to.health.hediffSet.hediffs.Add(hediffs[i]);
            }
        }

        private static void SwapGear(Pawn a, Pawn b)
        {
            List<Apparel> wornA = a.apparel?.WornApparel.ToList() ?? new List<Apparel>();
            List<Apparel> wornB = b.apparel?.WornApparel.ToList() ?? new List<Apparel>();
            wornA.ForEach(x => a.apparel.Remove(x));
            wornB.ForEach(x => b.apparel.Remove(x));
            if (b.apparel != null)
            {
                wornA.ForEach(x => b.apparel.Wear(x, dropReplacedApparel: false));
            }
            if (a.apparel != null)
            {
                wornB.ForEach(x => a.apparel.Wear(x, dropReplacedApparel: false));
            }

            ThingWithComps weaponA = a.equipment?.Primary;
            ThingWithComps weaponB = b.equipment?.Primary;
            if (weaponA != null)
            {
                a.equipment.Remove(weaponA);
            }
            if (weaponB != null)
            {
                b.equipment.Remove(weaponB);
            }
            if (weaponA != null && b.equipment != null)
            {
                b.equipment.AddEquipment(weaponA);
            }
            if (weaponB != null && a.equipment != null)
            {
                a.equipment.AddEquipment(weaponB);
            }

            if (a.inventory != null && b.inventory != null)
            {
                List<Thing> carriedA = a.inventory.innerContainer.ToList();
                List<Thing> carriedB = b.inventory.innerContainer.ToList();
                carriedA.ForEach(x => a.inventory.innerContainer.Remove(x));
                carriedB.ForEach(x => b.inventory.innerContainer.Remove(x));
                carriedA.ForEach(x => b.inventory.innerContainer.TryAdd(x));
                carriedB.ForEach(x => a.inventory.innerContainer.TryAdd(x));
            }
        }

        private static void Refresh(Pawn pawn)
        {
            pawn.health.hediffSet.DirtyCache();
            pawn.health.capacities?.Notify_CapacityLevelsDirty();
            pawn.health.summaryHealth?.Notify_HealthChanged();
            pawn.abilities?.Notify_TemporaryAbilitiesChanged();
            pawn.Notify_DisabledWorkTypesChanged();
            pawn.needs?.AddOrRemoveNeedsAsAppropriate();
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            PortraitsCache.SetDirty(pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.PostApplyDamage))]
    public static class Patch_PostApplyDamage_Memecede
    {
        public static void Postfix(Pawn ___pawn, DamageInfo dinfo)
        {
            if (dinfo.Instigator is Pawn attacker && attacker != ___pawn)
            {
                Hediff_NeoOrgan organ = NeoOrgans.First(___pawn, o => o.Ext.overwritesKiller);
                if (organ != null)
                {
                    organ.lastAttacker = attacker;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Kill_Memecede
    {
        public static bool Prefix(Pawn __instance, DamageInfo? dinfo)
        {
            return !NeoOrgans.HasAny(__instance) || Memecede.TryOverwrite(__instance, dinfo);
        }
    }

    public class ThinkNode_ConditionalMemecedeHost : Verse.AI.ThinkNode_Conditional
    {
        protected override bool Satisfied(Pawn pawn) => Memecede.IsHost(pawn);
    }

    [HarmonyPatch(typeof(PawnComponentsUtility), nameof(PawnComponentsUtility.AddAndRemoveDynamicComponents))]
    public static class Patch_DynamicComponents_Memecede
    {
        public static void Postfix(Pawn pawn)
        {
            if (pawn.RaceProps.Animal && Memecede.IsHost(pawn))
            {
                Memecede.EnsureDrafter(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.CanTakeOrder), MethodType.Getter)]
    public static class Patch_CanTakeOrder_Memecede
    {
        public static void Postfix(Pawn __instance, ref bool __result)
        {
            if (!__result && __instance.Spawned && __instance.Faction == Faction.OfPlayer && __instance.RaceProps.Animal
                && Memecede.IsHost(__instance))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_GetGizmos_Memecede
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, Pawn __instance)
        {
            foreach (Gizmo g in gizmos)
            {
                yield return g;
            }
            Pawn pawn = __instance;
            if (pawn.Spawned && pawn.Faction == Faction.OfPlayer && pawn.RaceProps.Animal && Memecede.IsHost(pawn))
            {
                Memecede.EnsureDrafter(pawn);
                if (pawn.drafter != null)
                {
                    yield return new Command_Toggle
                    {
                        defaultLabel = "CommandDraftLabel".Translate(),
                        defaultDesc = "CommandToggleDraftDesc".Translate(),
                        icon = TexCommand.Draft,
                        hotKey = KeyBindingDefOf.Command_ColonistDraft,
                        isActive = () => pawn.Drafted,
                        toggleAction = () => pawn.drafter.Drafted = !pawn.Drafted,
                    };
                }
            }
        }
    }
}
