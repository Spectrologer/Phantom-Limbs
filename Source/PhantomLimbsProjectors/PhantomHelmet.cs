using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // ---------------------------------------------------------------------------------------
    // Phantom helmet (PLP_Helmet.xml): on a wearer with a psy projector, a hit that
    // would land on the head or torso (anything outside the limbs) can be pulled into a limb
    // instead, where a phantom takes it; the chance follows the helmet's quality.
    //
    // Engine notes: only the pawn's own comps get the DamageInfo by reference (worn apparel sees
    // a copy), so the redirect is a comp patched onto the human race
    // (Patches/Core_PhantomHelmet.xml) that looks for a worn helmet on each hit. Where a hit
    // lands is normally rolled later by the damage worker; the comp rolls it first with that same
    // worker (so the odds are vanilla's, or Combat Extended's), then either keeps that part or
    // moves the hit to a limb.
    // ---------------------------------------------------------------------------------------
    public class PhantomHelmetExtension : DefModExtension
    {
        // x = quality (0 awful .. 6 legendary), y = chance a head or torso hit is diverted.
        public SimpleCurve divertChanceByQuality;

        // The limbs a hit can be moved into: any part of these, or further down them.
        public List<BodyPartDef> divertTo;

        // Only a psy projector can pull a blow into a limb.
        public bool requiresProjector = true;

        public float Chance(Thing helmet)
        {
            if (divertChanceByQuality == null)
            {
                return 0f;
            }
            if (!helmet.TryGetQuality(out QualityCategory quality))
            {
                quality = QualityCategory.Normal;
            }
            return UnityEngine.Mathf.Clamp01(divertChanceByQuality.Evaluate((int)quality));
        }

        public bool InLimb(BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                if (divertTo.Contains(p.def))
                {
                    return true;
                }
            }
            return false;
        }
    }

    public class CompProperties_PhantomHelmetDivert : CompProperties
    {
        public CompProperties_PhantomHelmetDivert()
        {
            compClass = typeof(CompPhantomHelmetDivert);
        }
    }

    public class CompPhantomHelmetDivert : ThingComp
    {
        private static readonly MethodInfo ChooseHitPartMethod =
            typeof(DamageWorker_AddInjury).GetMethod("ChooseHitPart", BindingFlags.NonPublic | BindingFlags.Instance);

        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            Pawn pawn = parent as Pawn;
            if (pawn == null || pawn.Dead || pawn.apparel == null || dinfo.Def == null || !dinfo.Def.harmsHealth || !dinfo.Def.ExternalViolenceFor(pawn))
            {
                return;
            }
            Apparel helmet = null;
            PhantomHelmetExtension ext = null;
            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                ext = worn[i].def.GetModExtension<PhantomHelmetExtension>();
                if (ext != null)
                {
                    helmet = worn[i];
                    break;
                }
            }
            if (helmet == null || ext.divertTo.NullOrEmpty())
            {
                return;
            }
            if (ext.requiresProjector && !pawn.health.hediffSet.HasHediff(PLPDefOf.PLP_Projector))
            {
                return;
            }
            BodyPartRecord part = dinfo.HitPart ?? RollHitPart(dinfo, pawn);
            if (part == null)
            {
                return;
            }
            if (!ext.InLimb(part) && Rand.Chance(ext.Chance(helmet)))
            {
                BodyPartRecord limb = RandomLimbPart(pawn, ext);
                if (limb != null)
                {
                    part = limb;
                    if (pawn.Spawned)
                    {
                        PhantomFx.Puff(pawn);
                    }
                }
            }
            dinfo.SetHitPart(part);
        }

        // Where the damage worker itself would put this hit.
        private static BodyPartRecord RollHitPart(DamageInfo dinfo, Pawn pawn)
        {
            if (ChooseHitPartMethod != null && dinfo.Def.Worker is DamageWorker_AddInjury worker)
            {
                return ChooseHitPartMethod.Invoke(worker, new object[] { dinfo, pawn }) as BodyPartRecord;
            }
            return null;
        }

        // An outer part of a limb, the bigger ones likelier, the way vanilla weighs a hit.
        private static BodyPartRecord RandomLimbPart(Pawn pawn, PhantomHelmetExtension ext)
        {
            List<BodyPartRecord> limbs = new List<BodyPartRecord>();
            foreach (BodyPartRecord p in pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside))
            {
                if (ext.InLimb(p))
                {
                    limbs.Add(p);
                }
            }
            return limbs.Count == 0 ? null : limbs.RandomElementByWeight(p => p.coverageAbs);
        }
    }

    // On the helmet: its divert chance on the info card.
    public class CompProperties_PhantomHelmetInfo : CompProperties
    {
        public CompProperties_PhantomHelmetInfo()
        {
            compClass = typeof(CompPhantomHelmetInfo);
        }
    }

    public class CompPhantomHelmetInfo : ThingComp
    {
        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            PhantomHelmetExtension ext = parent.def.GetModExtension<PhantomHelmetExtension>();
            if (ext != null)
            {
                yield return new StatDrawEntry(StatCategoryDefOf.Apparel, "PLP_Helmet_DivertStat".Translate(), ext.Chance(parent).ToStringPercent(), "PLP_Helmet_DivertStatDesc".Translate(), 4000);
            }
        }
    }
}
