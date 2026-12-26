using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsPhantoms
{
    [StaticConstructorOnStartup]
    public static class OrganIcons
    {
        private const string DrawnFolder = "UI/PLPH/";

        public static readonly Texture2D Generation = ContentFinder<Texture2D>.Get(DrawnFolder + "NeoOrganGeneration");

        private static readonly Texture2D AbilityPlaceholder = ContentFinder<Texture2D>.Get("Things/Item/Health/HealthItem");

        private static readonly Dictionary<AbilityDef, (Texture2D drawn, Color color)> Abilities = new Dictionary<AbilityDef, (Texture2D, Color)>();

        static OrganIcons()
        {
            foreach (HediffDef organ in NeoOrgans.All)
            {
                if (organ.abilities == null)
                {
                    continue;
                }
                Color color = organ.GetModExtension<NeoOrganExtension>()?.iconColor ?? Color.white;
                foreach (AbilityDef ability in organ.abilities)
                {
                    if (ability.iconPath != null && ability.iconPath.StartsWith(DrawnFolder))
                    {
                        Abilities[ability] = (ability.uiIcon, color);
                    }
                }
            }
        }

        public static bool Vanilla => PhantomsMod.Settings?.vanillaIcons ?? false;

        public static Texture2D GenerationIcon => Vanilla ? TexButton.Plus : Generation;

        public static void Apply(Command command, AbilityDef def)
        {
            if (command == null || !Abilities.TryGetValue(def, out (Texture2D drawn, Color color) entry))
            {
                return;
            }
            command.icon = Vanilla ? AbilityPlaceholder : entry.drawn;
            command.defaultIconColor = Vanilla ? entry.color : Color.white;
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.GetGizmos))]
    public static class Patch_AbilityGizmos_OrganIcons
    {
        public static IEnumerable<Command> Postfix(IEnumerable<Command> __result, Ability __instance)
        {
            foreach (Command command in __result)
            {
                OrganIcons.Apply(command, __instance.def);
                yield return command;
            }
        }
    }
}
