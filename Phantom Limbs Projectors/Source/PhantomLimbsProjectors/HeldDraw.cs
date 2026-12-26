using HarmonyLib;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class HeldDrawExtension : DefModExtension
    {
        public Vector2 heldOffset = Vector2.zero;

        public float fireKickAngle = 0f;

        public int fireKickTicks = 10;

        public float aimAngleOffset = 0f;

        public Vector2 restOffset = Vector2.zero;

        public float restAngleOffset = 0f;
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming))]
    public static class Patch_DrawEquipmentAiming_HeldDraw
    {
        public static void Prefix(Thing eq, ref Vector3 drawLoc, ref float aimAngle)
        {
            HeldDrawExtension ext = eq?.def?.GetModExtension<HeldDrawExtension>();
            if (ext == null)
            {
                return;
            }

            bool flipped = aimAngle > 200f && aimAngle < 340f;
            float sign = flipped ? -1f : 1f;

            bool aiming = IsAiming(eq);
            drawLoc += new Vector3(ext.heldOffset.x * sign, 0f, ext.heldOffset.y);
            if (!aiming)
            {
                drawLoc += new Vector3(ext.restOffset.x * sign, 0f, ext.restOffset.y);
            }

            float delta = 0f;
            if (ext.aimAngleOffset != 0f && aiming)
            {
                delta += ext.aimAngleOffset;
            }
            if (ext.restAngleOffset != 0f && !aiming)
            {
                delta += ext.restAngleOffset;
            }
            if (ext.fireKickAngle != 0f && ext.fireKickTicks > 0)
            {
                Verb verb = eq.TryGetComp<CompEquippable>()?.PrimaryVerb;
                if (verb != null)
                {
                    int elapsed = Find.TickManager.TicksGame - verb.LastShotTick;
                    if (elapsed >= 0 && elapsed < ext.fireKickTicks)
                    {
                        delta += ext.fireKickAngle * (1f - (float)elapsed / ext.fireKickTicks);
                    }
                }
            }
            if (delta == 0f)
            {
                return;
            }
            float angle = aimAngle + delta * sign;

            if (flipped)
            {
                angle = Mathf.Clamp(angle, 200.01f, 339.99f);
            }
            else if (angle > 200f && angle < 340f)
            {
                angle = angle - 200f < 340f - angle ? 200f : 340f;
            }
            aimAngle = angle;
        }

        private static bool IsAiming(Thing eq)
        {
            Pawn pawn = (eq.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            return pawn?.stances?.curStance is Stance_Busy busy && !busy.neverAimWeapon && busy.focusTarg.IsValid;
        }
    }
}
