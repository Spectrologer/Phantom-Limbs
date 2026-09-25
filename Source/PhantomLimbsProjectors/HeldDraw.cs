using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    /// <summary>
    /// Per-def tweaks to how a held weapon is drawn: a screen-space nudge, an aiming-only tilt, and a swing when a shot fires.
    /// </summary>
    public class HeldDrawExtension : DefModExtension
    {
        /// <summary>Screen-space nudge in cells for the south/east pose. X is mirrored when the pawn faces west.</summary>
        public Vector2 heldOffset = Vector2.zero;

        /// <summary>Degrees the weapon swings the moment a shot fires. Negative is counter-clockwise (muzzle up when facing east). Mirrored when facing west.</summary>
        public float fireKickAngle = 0f;

        /// <summary>Ticks the weapon takes to swing back to rest after a shot.</summary>
        public int fireKickTicks = 10;

        /// <summary>Extra degrees, clockwise positive, applied only while the holder is aiming at a target. Mirrored when facing west.</summary>
        public float aimAngleOffset = 0f;

        /// <summary>Screen-space nudge in cells applied only while the weapon is at rest (not aiming). X is mirrored when the pawn faces west.</summary>
        public Vector2 restOffset = Vector2.zero;

        /// <summary>Extra degrees, clockwise positive, applied only while the weapon is at rest (not aiming). Mirrored when facing west.</summary>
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

            // Vanilla draws the sprite mirrored for this range of aim angles (pawn facing west).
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

            // Keep the angle on the same side of vanilla's mirror threshold so the sprite does not flip mid-swing.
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

        /// <summary>Same test vanilla uses to pick the aiming pose over the resting one.</summary>
        private static bool IsAiming(Thing eq)
        {
            Pawn pawn = (eq.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            return pawn?.stances?.curStance is Stance_Busy busy && !busy.neverAimWeapon && busy.focusTarg.IsValid;
        }
    }
}
