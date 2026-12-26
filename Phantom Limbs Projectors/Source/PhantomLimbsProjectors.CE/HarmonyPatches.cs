using System.Reflection;
using CombatExtended;
using HarmonyLib;
using Verse;

namespace PhantomLimbsProjectors.CE
{
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            new Harmony("Hauntologist.PhantomLimbsProjectors.CE").PatchAll(Assembly.GetExecutingAssembly());
        }
    }

    [HarmonyPatch]
    public static class Patch_CompAmmoUser_DoOutOfAmmoAction
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(CompAmmoUser), "DoOutOfAmmoAction");
        }

        public static bool Prepare(MethodBase original)
        {
            if (original != null || TargetMethod() != null)
            {
                return true;
            }
            Log.Warning("[Phantom Limbs: Projectors] CompAmmoUser.DoOutOfAmmoAction is gone; a psychic gun with no real ammo will be unequipped on the spot.");
            return false;
        }

        public static bool Prefix(CompAmmoUser __instance)
        {
            return !HediffComp_PhantomAmmo.Covers(__instance.Wielder, __instance.parent);
        }
    }

    [HarmonyPatch]
    public static class Patch_CompAmmoUser_TryUnload
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(CompAmmoUser), "TryUnload", new[] { typeof(Thing).MakeByRefType(), typeof(bool) });
        }

        public static bool Prepare(MethodBase original)
        {
            if (original != null || TargetMethod() != null)
            {
                return true;
            }
            Log.Warning("[Phantom Limbs: Projectors] CompAmmoUser.TryUnload(out Thing, bool) is gone; unloading a psychic magazine yields real ammo.");
            return false;
        }

        public static bool Prefix(CompAmmoUser __instance, ref Thing droppedAmmo, ref bool __result)
        {
            HediffComp_PhantomAmmo comp = HediffComp_PhantomAmmo.For(__instance.Holder);
            if (comp == null || !comp.VanishOnUnload(__instance))
            {
                return true;
            }
            droppedAmmo = null;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(CompAmmoUser), nameof(CompAmmoUser.LoadAmmo))]
    public static class Patch_CompAmmoUser_LoadAmmo
    {
        public static bool Prefix(CompAmmoUser __instance)
        {
            HediffComp_PhantomAmmo comp = HediffComp_PhantomAmmo.For(__instance.Holder);
            return comp == null || !comp.BlocksLoad(__instance);
        }
    }

    [HarmonyPatch(typeof(GizmoGridDrawer), nameof(GizmoGridDrawer.DrawGizmoGrid))]
    public static class Patch_GizmoGridDrawer_DrawGizmoGrid
    {
        public static void Prefix()
        {
            PsychicAmmoBar.Update();
        }
    }
}
