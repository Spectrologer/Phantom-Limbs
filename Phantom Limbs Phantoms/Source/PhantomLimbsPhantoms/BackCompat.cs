using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    [HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.BackCompatibleDefName))]
    public static class Patch_BackCompatibleDefName
    {
        private static readonly Dictionary<(Type, string), string> Renamed = new Dictionary<(Type, string), string>
        {
            { (typeof(HediffDef), "PLPH_Duracube"), "PLPH_Rigidline" },
            { (typeof(HediffDef), "PLPH_Loverglob"), "PLPH_Shadelites" },
            { (typeof(ThoughtDef), "PLPH_LoverglobThought"), "PLPH_ShadelitesThought" },
            { (typeof(HediffDef), "PLPH_Glopgrapes"), "PLPH_Shabrirach" },
            { (typeof(HediffDef), "PLPH_Funklovet"), "PLPH_Indorilite" },
            { (typeof(ThoughtDef), "PLPH_FunklovetThought"), "PLPH_IndoriliteThought" },
        };

        public static void Postfix(Type defType, string defName, ref string __result)
        {
            if (defType != null && defName != null && Renamed.TryGetValue((defType, defName), out string renamed))
            {
                __result = renamed;
            }
        }
    }
}
