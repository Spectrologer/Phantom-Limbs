using System.Reflection;
using CombatExtended;
using HarmonyLib;
using Verse;

namespace PhantomLimbsProjectors.CE
{
    // ---------------------------------------------------------------------------------------
    // Combat Extended patches. This assembly loads only alongside CE (LoadFolders.xml), so the
    // main assembly never references CE types.
    // ---------------------------------------------------------------------------------------
    [StaticConstructorOnStartup]
    public static class HarmonyPatches
    {
        static HarmonyPatches()
        {
            new Harmony("Hauntologist.PhantomLimbsProjectors.CE").PatchAll(Assembly.GetExecutingAssembly());
        }
    }

    // Equipping a magazine weapon with an empty magazine makes CE call TryStartReload, which
    // reads only the pack: CurMagCount is never consulted, so a gun full of psychic rounds still
    // counts as out of ammo. It then calls DoOutOfAmmoAction, which stows or drops the gun. The
    // magazine can't be filled ahead of that — it all happens inside the equip.
    //
    // So the action itself is skipped while a wielder's psychic bullets cover the gun. This also
    // covers the shot path: when the wielder can't pay for the next round the comp empties the
    // magazine deliberately, and CE would otherwise read that as running dry and swap the weapon
    // away instead of leaving it silent until they can pay again.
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

    // The ammo bar's tint is set just before the gizmo grid draws (PsychicAmmoBar).
    [HarmonyPatch(typeof(GizmoGridDrawer), nameof(GizmoGridDrawer.DrawGizmoGrid))]
    public static class Patch_GizmoGridDrawer_DrawGizmoGrid
    {
        public static void Prefix()
        {
            PsychicAmmoBar.Update();
        }
    }
}
