using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace PhantomLimbsPhantoms
{
    public class CompProperties_AbilityOverclockCorpse : CompProperties_AbilityEffect
    {
        public int injuredParts = 4;
        public FloatRange injurySeverity = new FloatRange(1f, 3f);

        public int bloodFilth = 6;

        public CompProperties_AbilityOverclockCorpse()
        {
            compClass = typeof(CompAbilityEffect_OverclockCorpse);
        }
    }

    public class CompAbilityEffect_OverclockCorpse : CompAbilityEffect
    {
        public new CompProperties_AbilityOverclockCorpse Props => (CompProperties_AbilityOverclockCorpse)props;

        public override bool ShouldHideGizmo => AnimalBody.Of(parent.pawn)?.Animal == null;
        public override bool GizmoDisabled(out string reason)
        {
            if (AnimalBody.Of(parent.pawn)?.Animal == null)
            {
                reason = "PLPH_Overclock_NotInhabiting".Translate();
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Pawn animal = AnimalBody.Of(pawn)?.Animal;
            HediffDef def = PLPHDefOf.PLPH_OverclockedCorpse;
            if (animal == null || def == null)
            {
                return;
            }
            Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (old != null)
            {
                pawn.health.RemoveHediff(old);
            }
            Hediff overclock = HediffMaker.MakeHediff(def, pawn);
            overclock.Severity = UnityEngine.Mathf.Clamp(pawn.GetPsylinkLevel(), 1, 6);
            pawn.health.AddHediff(overclock);
            OverclockCorpse.SyncMarker(AnimalBody.Of(pawn));
            Strain(animal);
            OverclockCorpse.Announce(pawn, animal, Props.bloodFilth);
        }

        private void Strain(Pawn animal)
        {
            HediffDef injury = animal.RaceProps.IsMechanoid ? DamageDefOf.Blunt.hediff : DamageDefOf.Cut.hediff;
            BodyPartRecord head = Hediff_AnimalBody.HeadPart(animal);
            List<BodyPartRecord> parts = animal.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside)
                .Where(p => p != animal.RaceProps.body.corePart && !Hediff_AnimalBody.IsUnder(p, head))
                .ToList();
            for (int i = 0; i < Props.injuredParts && parts.Count > 0; i++)
            {
                BodyPartRecord part = parts.Sum(p => p.coverageAbs) > 0f ? parts.RandomElementByWeight(p => p.coverageAbs) : parts.RandomElement();
                parts.Remove(part);
                float severity = UnityEngine.Mathf.Min(Props.injurySeverity.RandomInRange, animal.health.hediffSet.GetPartHealth(part) - 1f);
                if (severity <= 0f)
                {
                    continue;
                }
                Hediff hurt = HediffMaker.MakeHediff(injury, animal, part);
                hurt.Severity = severity;
                animal.health.AddHediff(hurt, part);
            }
        }

    }


    public class CompProperties_AbilityEjectBody : CompProperties_AbilityEffect
    {
        public CompProperties_AbilityEjectBody()
        {
            compClass = typeof(CompAbilityEffect_EjectBody);
        }
    }

    public class CompAbilityEffect_EjectBody : CompAbilityEffect
    {
        public override bool ShouldHideGizmo => AnimalBody.Of(parent.pawn)?.Animal == null;
        public override bool GizmoDisabled(out string reason)
        {
            if (AnimalBody.Of(parent.pawn)?.Animal == null)
            {
                reason = "PLPH_Overclock_NotInhabiting".Translate();
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Hediff_AnimalBody body = AnimalBody.Of(pawn);
            if (body?.Corpse == null || !pawn.Spawned)
            {
                return;
            }
            AnimalBody.Burst(body.Corpse);
            AnimalBody.DestroyHost(pawn, body, pawn.Position);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }
    }

    public static class OverclockCorpse
    {
        private const int FlashTicks = 60;
        private const int FlashBlink = 4;
        public static readonly UnityEngine.Color FlashColor = new UnityEngine.Color(0.9f, 0.08f, 0.08f, 0.6f);
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Pawn, (int start, UnityEngine.Color color)> Flash =
            new System.Collections.Concurrent.ConcurrentDictionary<Pawn, (int, UnityEngine.Color)>();

        public static void ClearState() => Flash.Clear();

        public static bool Flashing(Pawn pawn)
        {
            if (Flash.IsEmpty || pawn == null || !Flash.TryGetValue(pawn, out var f))
            {
                return false;
            }
            if (Find.TickManager.TicksGame - f.start < FlashTicks)
            {
                return true;
            }
            Flash.TryRemove(pawn, out _);
            return false;
        }

        public static UnityEngine.Color? FlashShown(Pawn pawn)
        {
            if (!Flashing(pawn) || !Flash.TryGetValue(pawn, out var f) || (Find.TickManager.TicksGame - f.start) / FlashBlink % 2 != 0)
            {
                return null;
            }
            return f.color;
        }

        public static void StartFlash(Pawn pawn, UnityEngine.Color color)
        {
            Flash[pawn] = (Find.TickManager.TicksGame, color);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static void Announce(Pawn pawn, Pawn animal, int bloodFilth)
        {
            StartFlash(pawn, FlashColor);
            ThingDef blood = animal.RaceProps.BloodDef;
            if (blood == null || !pawn.Spawned)
            {
                return;
            }
            int cells = GenRadial.NumCellsInRadius(1.9f);
            for (int i = 0; i < bloodFilth; i++)
            {
                IntVec3 c = pawn.Position + GenRadial.RadialPattern[Rand.Range(0, cells)];
                if (c.InBounds(pawn.Map) && c.Standable(pawn.Map))
                {
                    FilthMaker.TryMakeFilth(c, pawn.Map, blood);
                }
            }
        }

        public static void SyncMarker(Hediff_AnimalBody body)
        {
            Pawn animal = body?.Animal;
            HediffDef def = PLPHDefOf.PLPH_OverclockedHost;
            if (animal?.health == null || def == null)
            {
                return;
            }
            bool on = !body.destroyed && body.pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_OverclockedCorpse)
                && body.pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_AnimalBody);
            Hediff marker = animal.health.hediffSet.GetFirstHediffOfDef(def);
            if (on && marker == null)
            {
                animal.health.AddHediff(def);
            }
            else if (!on && marker != null)
            {
                animal.health.RemoveHediff(marker);
            }
        }

        public static Pawn PhantomOf(Pawn animal)
        {
            return ((animal?.ParentHolder as Corpse)?.ParentHolder as Hediff_AnimalBody)?.pawn;
        }
    }

    public class Hediff_OverclockedHost : HediffWithComps
    {
        public override string LabelInBrackets
        {
            get
            {
                Hediff overclock = OverclockCorpse.PhantomOf(pawn)?.health.hediffSet.GetFirstHediffOfDef(PLPHDefOf.PLPH_OverclockedCorpse);
                HediffComp_Disappears left = overclock?.TryGetComp<HediffComp_Disappears>();
                return left == null ? null : left.ticksToDisappear.ToStringTicksToPeriod(shortForm: true);
            }
        }
    }
}
