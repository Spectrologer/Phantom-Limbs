using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PhantomLimbsProjectors
{
    public class CompProperties_AbilityHandCannon : CompProperties_AbilityEffect
    {
        public ThingDef projectileDef;

        public ThingDef powder;
        public int powderCount = 2;
        public ThingDef ball;
        public int ballCount = 2;

        public SimpleCurve missRadiusByShooting;
        // Chance the shot is aimed straight at the target; a miss scatters within missRadiusByShooting instead.
        public SimpleCurve hitChanceByShooting;

        public SimpleCurve dudChanceByShooting;
        public SimpleCurve scorchChanceByShooting;
        public SimpleCurve backfireChanceByShooting;

        public float scorchDamage = 6f;
        public float backfireDamage = 12f;
        public float backfireFaceChance = 0.5f;
        public float backfireFaceDamage = 4f;

        public ThingDef recoilFlyer;
        public ThingDef backfireFlyer;
        public IntRange recoilCells = new IntRange(2, 4);
        public float wallSlamDamage = 6f;
        public IntRange wallSlamStunTicks = new IntRange(90, 180);

        public SoundDef fireSound;
        public SoundDef backfireSound;

        public CompProperties_AbilityHandCannon()
        {
            compClass = typeof(CompAbilityEffect_HandCannon);
        }
    }

    public class CompAbilityEffect_HandCannon : CompAbilityEffect
    {
        private static readonly Color MishapColor = new Color(1f, 0.6f, 0.2f);

        public new CompProperties_AbilityHandCannon Props => (CompProperties_AbilityHandCannon)props;

        private enum Mishap
        {
            None,
            Dud,
            Scorch,
            Backfire
        }

        public bool HasAmmo(Pawn pawn)
        {
            ThingOwner pack = pawn.inventory?.innerContainer;
            if (pack == null)
            {
                return false;
            }
            return (Props.powder == null || pack.TotalStackCountOfDef(Props.powder) >= Props.powderCount)
                && (Props.ball == null || pack.TotalStackCountOfDef(Props.ball) >= Props.ballCount);
        }

        private static void Take(ThingOwner pack, ThingDef def, int count)
        {
            for (int i = pack.Count - 1; i >= 0 && count > 0; i--)
            {
                Thing thing = pack[i];
                if (thing.def != def)
                {
                    continue;
                }
                int taken = Mathf.Min(count, thing.stackCount);
                thing.SplitOff(taken).Destroy();
                count -= taken;
            }
        }

        private static int Shooting(Pawn pawn)
        {
            return pawn.skills?.GetSkill(SkillDefOf.Shooting)?.Level ?? 0;
        }

        private static float Chance(SimpleCurve curve, int skill)
        {
            return curve == null ? 0f : Mathf.Clamp01(curve.Evaluate(skill));
        }

        private Mishap Roll(Pawn pawn)
        {
            int skill = Shooting(pawn);
            float roll = Rand.Value;
            float backfire = Chance(Props.backfireChanceByShooting, skill);
            if (roll < backfire)
            {
                return Mishap.Backfire;
            }
            float dud = backfire + Chance(Props.dudChanceByShooting, skill);
            if (roll < dud)
            {
                return Mishap.Dud;
            }
            return roll < dud + Chance(Props.scorchChanceByShooting, skill) ? Mishap.Scorch : Mishap.None;
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (!HasAmmo(parent.pawn))
            {
                reason = "PLP_HandCannon_NoAmmo".Translate(AmmoText());
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        private string AmmoText()
        {
            List<string> parts = new List<string>();
            if (Props.powder != null)
            {
                parts.Add(Props.powderCount + "x " + Props.powder.label);
            }
            if (Props.ball != null)
            {
                parts.Add(Props.ballCount + "x " + Props.ball.label);
            }
            return string.Join(", ", parts);
        }

        public override string ExtraTooltipPart()
        {
            int skill = Shooting(parent.pawn);
            string tip = "PLP_HandCannonImplant_Tip".Translate(
                AmmoText(),
                Chance(Props.dudChanceByShooting, skill).ToStringPercent(),
                Chance(Props.scorchChanceByShooting, skill).ToStringPercent(),
                Chance(Props.backfireChanceByShooting, skill).ToStringPercent());
            if (Props.hitChanceByShooting != null)
            {
                tip += "\n" + "PLP_HandCannon_HitChance".Translate(Chance(Props.hitChanceByShooting, skill).ToStringPercent());
            }
            return tip;
        }

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            Pawn victim = target.Pawn;
            return victim != null && !victim.Downed && victim.HostileTo(parent.pawn) && HasAmmo(parent.pawn);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Map map = pawn.Map;
            if (map == null || !HasAmmo(pawn))
            {
                return;
            }
            ThingOwner pack = pawn.inventory.innerContainer;
            if (Props.powder != null)
            {
                Take(pack, Props.powder, Props.powderCount);
            }
            if (Props.ball != null)
            {
                Take(pack, Props.ball, Props.ballCount);
            }
            FleckMaker.ThrowSmoke(pawn.DrawPos, map, 1.5f);

            Mishap mishap = Roll(pawn);
            if (mishap == Mishap.Dud)
            {
                Float(pawn, "PLP_HandCannon_Dud");
                if (Props.ball != null)
                {
                    Thing ball = ThingMaker.MakeThing(Props.ball);
                    ball.stackCount = Props.ballCount;
                    GenPlace.TryPlaceThing(ball, pawn.Position, map, ThingPlaceMode.Near);
                }
                return;
            }
            if (mishap == Mishap.Backfire)
            {
                Float(pawn, "PLP_HandCannon_Backfire");
                FleckMaker.ThrowFireGlow(pawn.DrawPos, map, 1.5f);
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, map);
                Props.backfireSound?.PlayOneShot(new TargetInfo(pawn.Position, map));
                Hurt(pawn, DamageDefOf.Bomb, Props.backfireDamage, BasinArm(pawn));
                if (Rand.Chance(Props.backfireFaceChance))
                {
                    Hurt(pawn, DamageDefOf.Burn, Props.backfireFaceDamage, Head(pawn));
                }
                Messages.Message("PLP_HandCannon_BackfireMsg".Translate(pawn.Named("PAWN")), pawn, MessageTypeDefOf.NegativeEvent, historical: false);
                Recoil(pawn, target, Props.backfireFlyer ?? Props.recoilFlyer);
                return;
            }

            Fire(pawn, target, map);
            if (mishap == Mishap.Scorch)
            {
                Float(pawn, "PLP_HandCannon_Scorch");
                Hurt(pawn, DamageDefOf.Burn, Props.scorchDamage, BasinArm(pawn));
            }
            Recoil(pawn, target, Props.recoilFlyer);
        }

        private void Fire(Pawn pawn, LocalTargetInfo target, Map map)
        {
            if (Props.projectileDef == null)
            {
                return;
            }
            LocalTargetInfo aim = target;
            int skill = Shooting(pawn);
            float radius = Props.missRadiusByShooting?.Evaluate(skill) ?? 0f;
            bool onTarget = Props.hitChanceByShooting != null ? Rand.Chance(Chance(Props.hitChanceByShooting, skill)) : radius <= 0.5f;
            if (!onTarget && radius > 0.5f)
            {
                // Scatter to a cell near the target, never the target cell itself.
                int cells = GenRadial.NumCellsInRadius(radius);
                for (int i = 0; i < 8; i++)
                {
                    IntVec3 cell = target.Cell + GenRadial.RadialPattern[Rand.Range(1, cells)];
                    if (cell != target.Cell && cell.InBounds(map))
                    {
                        aim = new LocalTargetInfo(cell);
                        break;
                    }
                }
            }
            Projectile projectile = (Projectile)GenSpawn.Spawn(Props.projectileDef, pawn.Position, map);
            projectile.Launch(pawn, pawn.DrawPos, aim, target, aim == target ? ProjectileHitFlags.IntendedTarget : ProjectileHitFlags.All, parent.verb.preventFriendlyFire);
            Props.fireSound?.PlayOneShot(new TargetInfo(pawn.Position, map));
            FleckMaker.ThrowSmoke(pawn.DrawPos, map, 2.5f);
            FleckMaker.ThrowFireGlow(pawn.DrawPos, map, 1f);
        }

        private void Recoil(Pawn pawn, LocalTargetInfo target, ThingDef flyerDef)
        {
            Fling(pawn, target.Cell, flyerDef, Props.recoilCells, Props.wallSlamDamage, Props.wallSlamStunTicks, faceFrom: true);
        }

        // Throws a pawn directly away from 'from'. Used for the firer's recoil and for a ball knocking its target back.
        internal static void Fling(Pawn pawn, IntVec3 from, ThingDef flyerDef, IntRange cellsRange, float wallSlamDamage, IntRange wallSlamStunTicks, bool faceFrom)
        {
            Map map = pawn.Map;
            if (map == null || flyerDef == null || pawn.Dead)
            {
                return;
            }
            Vector3 away = pawn.Position.ToVector3Shifted() - from.ToVector3Shifted();
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
            {
                away = new Vector3(Rand.Range(-1f, 1f), 0f, Rand.Range(-1f, 1f));
            }
            away.Normalize();

            int wanted = cellsRange.RandomInRange;
            int flown = 0;
            IntVec3 landing = pawn.Position;
            for (int i = 1; i <= wanted; i++)
            {
                IntVec3 cell = (pawn.Position.ToVector3Shifted() + away * i).ToIntVec3();
                if (cell == landing)
                {
                    continue;
                }
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetFirstPawn(map) != null || cell.GetDoor(map) != null)
                {
                    break;
                }
                landing = cell;
                flown = i;
            }

            if (flown < wanted)
            {
                Float(pawn, "PLP_HandCannon_WallSlam");
                Hurt(pawn, DamageDefOf.Blunt, wallSlamDamage, null);
            }
            if (landing == pawn.Position)
            {
                pawn.stances?.stunner.StunFor(wallSlamStunTicks.RandomInRange, pawn, addBattleLog: false);
                return;
            }
            if (faceFrom)
            {
                pawn.rotationTracker.FaceCell(from);
            }
            PawnFlyer flyer = PawnFlyer.MakeFlyer(flyerDef, pawn, landing, null, null);
            if (flyer != null)
            {
                GenSpawn.Spawn(flyer, landing, map);
            }
        }

        private BodyPartRecord BasinArm(Pawn pawn)
        {
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i].Part != null && hediffs[i].def.abilities != null && hediffs[i].def.abilities.Contains(parent.def))
                {
                    BodyPartRecord arm = hediffs[i].Part.parent;
                    return arm != null && !pawn.health.hediffSet.PartIsMissing(arm) ? arm : null;
                }
            }
            return null;
        }

        private static BodyPartRecord Head(Pawn pawn)
        {
            foreach (BodyPartRecord part in pawn.health.hediffSet.GetNotMissingParts())
            {
                if (part.def == BodyPartDefOf.Head)
                {
                    return part;
                }
            }
            return null;
        }

        private static void Hurt(Pawn pawn, DamageDef def, float amount, BodyPartRecord part)
        {
            if (amount <= 0f || pawn.Dead)
            {
                return;
            }
            pawn.TakeDamage(new DamageInfo(def, amount, 0f, -1f, pawn, part));
        }

        private static void Float(Pawn pawn, string key)
        {
            if (pawn.Spawned)
            {
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, key.Translate(), MishapColor);
            }
        }
    }
}
