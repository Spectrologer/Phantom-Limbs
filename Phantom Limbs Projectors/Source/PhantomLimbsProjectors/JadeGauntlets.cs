using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    public class JadeGauntletExtension : DefModExtension
    {
        public List<AbilityDef> abilitiesOne = new List<AbilityDef>();
        public List<AbilityDef> abilitiesTwo = new List<AbilityDef>();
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

        public static ThingDef Detach(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return null;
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
                return null;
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
            if (pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
                Messages.Message("PLP_JenoCannon_Detached".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            Update(pawn);
            return item;
        }

        public static void Drop(ThingDef item, IntVec3 cell, Map map)
        {
            if (item == null || map == null || !cell.InBounds(map))
            {
                return;
            }
            ThingDef stuff = item.MadeFromStuff ? GenStuff.DefaultStuffFor(item) : null;
            GenPlace.TryPlaceThing(ThingMaker.MakeThing(item, stuff), cell, map, ThingPlaceMode.Near);
        }

        public static bool Paired(Pawn pawn)
        {
            return PhantomProjection.IsProjectorTier(pawn) && Count(pawn, animatedOnly: true) >= 2;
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
                Set(pawn, exts[i].abilitiesOne, count >= 1);
                Set(pawn, exts[i].abilitiesTwo, count >= 2);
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
