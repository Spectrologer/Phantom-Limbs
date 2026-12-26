using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class WeaponOverlayExtension : DefModExtension
    {
        public float psylinkLevelSeverity = 0.1f;
    }

    public class Hediff_PhantomWeaponOverlay : HediffWithComps
    {
        private float PsylinkBonus => (def.GetModExtension<WeaponOverlayExtension>()?.psylinkLevelSeverity ?? 0f) * Mathf.Max(pawn.GetPsylinkLevel() - 1, 0);

        public override int CurStageIndex => def.StageAtSeverity(Mathf.Min(Severity + PsylinkBonus, def.maxSeverity));

        private readonly TickThrottle removeCheck = new TickThrottle(TickThrottle.RemoveCheckInterval);

        public override bool ShouldRemove
        {
            get
            {
                if (base.ShouldRemove || pawn.Dead)
                {
                    return true;
                }
                if (removeCheck.Fresh(out bool cached))
                {
                    return cached;
                }
                return removeCheck.Set(!PhantomWeaponOverlay.Allowed(pawn, HediffComp_PhantomProjector.For(pawn)?.Props));
            }
        }

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra + PhantomProjection.UpkeepLine(this);
                float bonus = PsylinkBonus;
                if (bonus > 0f)
                {
                    tip += "\n" + "PLP_WeaponOverlayPsylink".Translate(pawn.GetPsylinkLevel(), ("+" + bonus.ToString("0.00")));
                }
                return tip;
            }
        }
    }

    public static class PhantomWeaponOverlay
    {
        public static Thing Weapon(Pawn pawn)
        {
            return pawn.equipment?.Primary;
        }

        public static bool Allowed(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            if (props?.weaponOverlayHediff == null || !PhantomProjection.CanOverlay(pawn, props))
            {
                return false;
            }
            Thing weapon = Weapon(pawn);
            return weapon != null && weapon.TryGetComp<CompPhantomWeapon>() == null;
        }

        public static void Update(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            if (!Allowed(pawn, props))
            {
                return;
            }
            if (!pawn.health.hediffSet.HasHediff(props.weaponOverlayHediff))
            {
                pawn.health.AddHediff(props.weaponOverlayHediff);
            }
        }
    }
}
