using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class PsylinkTier
    {
        public int minLevel = 1;
        public ThingDef def;
        public bool requiresPair;
    }

    public static class PsylinkTiers
    {
        public static int Level(Pawn pawn, int maxLevel)
        {
            return Mathf.Clamp(pawn.GetPsylinkLevel(), 1, Mathf.Max(1, maxLevel));
        }

        // Highest tier at or below level, optionally filtered by an extra gate. Falls back when nothing qualifies.
        public static ThingDef Pick(List<PsylinkTier> tiers, int level, ThingDef fallback, Func<PsylinkTier, bool> allowed = null)
        {
            ThingDef best = fallback;
            int bestLevel = int.MinValue;
            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    if (tiers[i].def != null && tiers[i].minLevel <= level && tiers[i].minLevel > bestLevel && (allowed == null || allowed(tiers[i])))
                    {
                        best = tiers[i].def;
                        bestLevel = tiers[i].minLevel;
                    }
                }
            }
            return best;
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
}
