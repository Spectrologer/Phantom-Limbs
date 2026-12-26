using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    [HarmonyPatch(typeof(ThoughtUtility), nameof(ThoughtUtility.GiveThoughtsForPawnOrganHarvested))]
    public static class Patch_OrganHarvested_Phantom
    {
        public static bool Prefix(Pawn victim, Pawn billDoer)
        {
            if (victim == null || !PhantomPath.HasPhantomPath(victim))
            {
                return true;
            }
            if (billDoer?.needs?.mood != null && billDoer.story?.traits != null && billDoer.story.traits.HasTrait(TraitDefOf.Bloodlust))
            {
                billDoer.needs.mood.thoughts.memories.TryGainMemory(ThoughtDefOf.HarvestedOrgan_Bloodlust);
            }
            return false;
        }
    }
}
