using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // ---------------------------------------------------------------------------------------
    // Weapon overlay: a Projector holding a jade weapon (the jade bow, or a knife or club made of
    // jade: the same things a Lich can inhabit) lays a phantom over it. The overlay is a hediff
    // on the wielder carrying PhantomPartExtension, so the projector scales it with every other
    // phantom (psyfocus and sensitivity set its severity, it costs upkeep) and its stages carry
    // the combat stats: harder melee blows, quicker aim, faster shots. On top of the ladder,
    // every psylink level above the first pushes the stage up a little. It exists only while a
    // Projector (never a Phantom, Wraith or Lich) has such a weapon in hand.
    // ---------------------------------------------------------------------------------------
    public class WeaponOverlayExtension : DefModExtension
    {
        // Severity added per psylink level above 1 when choosing the stage (0.1 = level 6 reads
        // half a ladder higher than the psyfocus alone would put it).
        public float psylinkLevelSeverity = 0.1f;
    }

    public class Hediff_PhantomWeaponOverlay : HediffWithComps
    {
        private float PsylinkBonus => (def.GetModExtension<WeaponOverlayExtension>()?.psylinkLevelSeverity ?? 0f) * UnityEngine.Mathf.Max(pawn.GetPsylinkLevel() - 1, 0);

        public override int CurStageIndex => def.StageAtSeverity(UnityEngine.Mathf.Min(Severity + PsylinkBonus, def.maxSeverity));

        public override bool ShouldRemove
        {
            get
            {
                if (base.ShouldRemove || pawn.Dead)
                {
                    return true;
                }
                return !PhantomWeaponOverlay.Allowed(pawn, HediffComp_PhantomProjector.For(pawn)?.Props);
            }
        }

        public override string LabelInBrackets
        {
            get
            {
                string label = base.LabelInBrackets;
                Thing weapon = PhantomWeaponOverlay.Weapon(pawn);
                if (weapon != null)
                {
                    string over = "PLP_OverlayOver".Translate(weapon.LabelNoCount);
                    label = label.NullOrEmpty() ? over : label + ", " + over;
                }
                return label;
            }
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            PhantomFx.Puff(pawn);
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            PhantomFx.Puff(pawn);
        }

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra;
                PhantomPartExtension ext = def.GetModExtension<PhantomPartExtension>();
                if (ext != null)
                {
                    float upkeep = ext.psyfocusCost * PhantomProjection.UpkeepFactor(pawn);
                    tip += "\n" + "PLP_PhantomUpkeep".Translate() + ": " + upkeep.ToStringPercent();
                }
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
        // The weapon in hand a phantom can be laid over.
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
            return Weapon(pawn) != null;
        }

        // Lay the overlay when a jade weapon is in a Projector's hand; it removes itself otherwise.
        public static void Update(Pawn pawn, HediffCompProperties_PhantomProjector props)
        {
            if (props?.weaponOverlayHediff == null || !Allowed(pawn, props))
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
