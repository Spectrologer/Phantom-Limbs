using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public class AnimalBodyExtension : DefModExtension
    {
        public float minBodySize = 0.75f;

        public Color tint = new Color(0.92f, 0.85f, 1f);

        public float weaponPsyfocusPerUse = 0.01f;
        public float weaponHeatPerUse = 4f;
        public float weaponUpkeep = 0.3f;
        public Color weaponColor = new Color(0.75f, 0.6f, 1f);

        public List<float> damageFactorByLevel;
        public List<float> speedFactorByLevel;

        public FloatRange ejectHeadDamage = new FloatRange(8f, 15f);
        public float ejectBrainDamageChance = 0.35f;
        public FloatRange ejectBrainDamage = new FloatRange(2f, 6f);

        public FloatRange ejectBloodLoss = new FloatRange(0.35f, 0.5f);
        public FloatRange ejectBloodLossBodySize = new FloatRange(1f, 4f);

        public FloatRange destroyedRemainsFraction = new FloatRange(0.15f, 0.3f);

        public int flickerTicks = 60;

        public int attachTicks = 5000;
        public int detachTicks = 2500;

        public int pullTicks = 180;

        public int hostTendDelayTicks = 300;
        public float hostTendQuality = 0.5f;
        public float hostTendPsyfocus = 0.01f;
        public int hostClotTicks = 2500;

        public float hostBloodLossPerDamage = 0.01f;
        public string attachEffecter = "MeatExplosion";
        public int attachBloodFilth = 4;

        public List<AnimalHeadPosition> headPositions;
        public Vector2 defaultSouthFraction = new Vector2(0f, 0.22f);
        public Vector2 defaultEastFraction = new Vector2(0.30f, 0.15f);
        public Vector2 defaultNorthFraction = new Vector2(0f, 0.22f);

        public List<HostPartEquivalent> hostPartEquivalents;
    }

    public class HostPartEquivalent
    {
        public BodyPartDef part;
        public BodyPartDef sameAs;
    }

    public class AnimalHeadPosition
    {
        public ThingDef animal;
        public Vector3 south;
        public Vector3 east;
        public Vector3 north;
    }

    public class Hediff_AnimalBody : HediffWithComps, IThingHolder
    {
        public ThingOwner<Corpse> held;
        public bool destroyed;
        private int builtLevel = -1;

        public Hediff_AnimalBody()
        {
            held = new ThingOwner<Corpse>(this, true);
        }

        public static AnimalBodyExtension Settings => PLPHDefOf.PLPH_AnimalBody?.GetModExtension<AnimalBodyExtension>();

        public Corpse Corpse => held.Count > 0 ? held[0] : null;

        public Pawn Animal => Corpse?.InnerPawn;

        public int Level => Mathf.Clamp(pawn.GetPsylinkLevel(), 1, 6);

        public float DamageFactor => NeoOrganExtension.At(Settings?.damageFactorByLevel, Level) is float f && f > 0f ? f : 1f;

        public float SpeedLevelFactor => NeoOrganExtension.At(Settings?.speedFactorByLevel, Level) is float f && f > 0f ? f : 1f;

        public float SpeedFactor
        {
            get
            {
                Pawn a = Animal;
                if (a == null)
                {
                    return 1f;
                }
                float own = pawn.def.GetStatValueAbstract(StatDefOf.MoveSpeed);
                float animal = a.def.GetStatValueAbstract(StatDefOf.MoveSpeed);
                return own > 0f ? animal / own * SpeedLevelFactor : SpeedLevelFactor;
            }
        }

        public void Injure(DamageInfo dinfo, BodyPartRecord phantomPart)
        {
            Pawn a = Animal;
            if (destroyed || a == null || dinfo.Amount <= 0f)
            {
                return;
            }
            bool onHead = PhantomPath.InHead(phantomPart);
            HediffSet set = a.health.hediffSet;
            BodyPartRecord head = HeadPart(a);
            List<BodyPartRecord> parts = set.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside)
                .Where(p => IsUnder(p, head) == onHead).ToList();
            if (parts.Count == 0)
            {
                parts = set.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside).ToList();
            }
            if (parts.Count == 0)
            {
                destroyed = true;
                return;
            }
            BodyPartRecord part = parts.Sum(p => p.coverageAbs) > 0f ? parts.RandomElementByWeight(p => p.coverageAbs) : parts.RandomElement();

            float amount = dinfo.Amount;
            DamageDef damageDef = dinfo.Def;
            if (!dinfo.InstantPermanentInjury && !dinfo.IgnoreArmor && damageDef != null)
            {
                amount = ArmorUtility.GetPostArmorDamage(pawn, amount, dinfo.ArmorPenetrationInt, phantomPart, ref damageDef, out _, out _);
                amount = ArmorUtility.GetPostArmorDamage(a, amount, dinfo.ArmorPenetrationInt, part, ref damageDef, out _, out _);
            }
            if (damageDef != null && damageDef.ExternalViolenceFor(pawn))
            {
                amount *= pawn.GetStatValue(StatDefOf.IncomingDamageFactor) * a.GetStatValue(StatDefOf.IncomingDamageFactor);
            }
            if (amount <= 0f)
            {
                return;
            }
            dinfo.SetAmount(amount);
            HediffDef injuryDef = damageDef?.hediff ?? DamageDefOf.Blunt.hediff;
            if (HostBlood.CanBleed(a) && (part == a.RaceProps.body.corePart || IsUnder(head, part)))
            {
                float room = set.GetPartHealth(part) - 1f;
                float overflow = amount - Mathf.Max(0f, room);
                if (overflow > 0f)
                {
                    HostBlood.Lose(a, overflow);
                    amount = room;
                }
                if (amount >= 1f)
                {
                    dinfo.SetAmount(amount);
                    Hediff capped = HediffMaker.MakeHediff(injuryDef, a, part);
                    capped.Severity = amount;
                    a.health.AddHediff(capped, part, dinfo);
                }
                if (HostBlood.BledOut(a))
                {
                    destroyed = true;
                }
                return;
            }
            if (dinfo.Amount >= set.GetPartHealth(part))
            {
                Hediff_MissingPart missing = (Hediff_MissingPart)HediffMaker.MakeHediff(HediffDefOf.MissingBodyPart, a, part);
                missing.lastInjury = injuryDef;
                missing.IsFresh = true;
                a.health.AddHediff(missing, part, dinfo);
            }
            else
            {
                Hediff injury = HediffMaker.MakeHediff(injuryDef, a, part);
                injury.Severity = dinfo.Amount;
                a.health.AddHediff(injury, part, dinfo);
            }
            if (Ruined(a))
            {
                destroyed = true;
            }
            else
            {
                HostParts.Project(this);
            }
        }

        public static BodyPartRecord HeadPart(Pawn a)
        {
            BodyDef body = a.RaceProps.body;
            BodyPartRecord brain = body.AllParts.FirstOrDefault(p => p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource));
            return brain?.parent ?? body.AllParts.FirstOrDefault(p => p.def == BodyPartDefOf.Head);
        }

        public static bool IsUnder(BodyPartRecord part, BodyPartRecord ancestor)
        {
            for (BodyPartRecord p = part; p != null && ancestor != null; p = p.parent)
            {
                if (p == ancestor)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool Ruined(Pawn a)
        {
            HediffSet set = a.health.hediffSet;
            BodyPartRecord head = HeadPart(a);
            return set.GetBrain() == null
                || (head != null && set.PartIsMissing(head))
                || set.PartIsMissing(a.RaceProps.body.corePart);
        }

        public void RebuildVerbs()
        {
            HediffComp_AnimalVerbs comp = this.TryGetComp<HediffComp_AnimalVerbs>();
            Pawn a = Animal;
            if (comp == null || a == null)
            {
                return;
            }
            builtLevel = Level;
            float factor = DamageFactor;
            List<Tool> tools = new List<Tool>();
            foreach (Tool tool in a.def.tools ?? Enumerable.Empty<Tool>())
            {
                Tool copy = (Tool)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(tool, null);
                copy.power = tool.power * factor;
                copy.linkedBodyPartsGroup = null;
                copy.ensureLinkedBodyPartsGroupAlwaysUsable = false;
                copy.id = "PLPH_Animal_" + tool.id;
                tools.Add(copy);
            }
            comp.SetTools(tools);
        }

        public Graphic BodyGraphic()
        {
            Pawn a = Animal;
            PawnKindLifeStage stage = a?.ageTracker?.CurKindLifeStage;
            if (stage?.bodyGraphicData == null)
            {
                return null;
            }
            Graphic g = a.TryGetAlternate(out AlternateGraphic alt, out _)
                ? alt.GetGraphic(stage.bodyGraphicData.Graphic)
                : (a.gender == Gender.Female && stage.femaleGraphicData != null ? stage.femaleGraphicData.Graphic : stage.bodyGraphicData.Graphic);
            Color tint = Settings?.tint ?? Color.white;
            return g.GetColoredVersion(g.Shader, a.health.hediffSet.GetSkinColor(g.Color) * tint, a.health.hediffSet.GetSkinColor(g.ColorTwo) * tint);
        }

        public Vector3 HeadOffset(Rot4 rot)
        {
            Pawn a = Animal;
            AnimalBodyExtension ext = Settings;
            AnimalHeadPosition set = ext?.headPositions?.FirstOrDefault(h => h.animal == a?.def);
            Vector3 east;
            Vector3 south;
            Vector3 north;
            if (set != null)
            {
                south = set.south;
                east = set.east;
                north = set.north;
            }
            else
            {
                Vector2 size = BodyGraphic()?.drawSize ?? Vector2.one;
                Vector2 fs = ext?.defaultSouthFraction ?? new Vector2(0f, 0.22f);
                Vector2 fe = ext?.defaultEastFraction ?? new Vector2(0.3f, 0.15f);
                Vector2 fn = ext?.defaultNorthFraction ?? new Vector2(0f, 0.22f);
                south = new Vector3(fs.x * size.x, 0f, fs.y * size.y);
                east = new Vector3(fe.x * size.x, 0f, fe.y * size.y);
                north = new Vector3(fn.x * size.x, 0f, fn.y * size.y);
            }
            switch (rot.AsInt)
            {
                case 0: return north;
                case 1: return east;
                case 3: return new Vector3(-east.x, east.y, east.z);
                default: return south;
            }
        }

        public override string LabelInBrackets
        {
            get
            {
                string animal = Animal?.KindLabel ?? "?";
                return animal;
            }
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta))
            {
                if (builtLevel != Level)
                {
                    RebuildVerbs();
                }
                SetMarker(true);
                if (innateWeapon != null && !innateWeapon.Destroyed && innateWeapon.TryGetComp<CompPhantomWeapon>() == null)
                {
                    ReleaseWeapon();
                }
                if (innateWeapon == null || innateWeapon.Destroyed)
                {
                    GrantWeapon();
                }
                AnimalBodyAbilities.Grant(this);
                HostParts.Project(this);
                OverclockCorpse.SyncMarker(this);
            }
            HostBlood.Tick(this, delta);
        }

        public ThingWithComps innateWeapon;

        public static ThingDef WeaponFor(Pawn a)
        {
            List<string> tags = a?.kindDef?.weaponTags;
            if (tags.NullOrEmpty())
            {
                return null;
            }
            ThingDef source = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => d.IsWeapon && d.weaponTags != null
                && !d.defName.StartsWith(PhantomWeaponDefs.Prefix) && d.weaponTags.Any(tags.Contains));
            return PhantomWeaponDefs.PhantomOf(source);
        }

        public static ThingDef TurretFor(Pawn a)
        {
            ThingDef turret = a?.def?.comps?.OfType<CompProperties_TurretGun>().FirstOrDefault()?.turretDef;
            return PhantomWeaponDefs.PhantomOf(turret);
        }

        public void GrantWeapon()
        {
            ThingDef def = WeaponFor(Animal) ?? TurretFor(Animal);
            if (def == null || pawn.equipment == null || pawn.Dead || pawn.equipment.Primary != null)
            {
                return;
            }
            ThingWithComps weapon = (ThingWithComps)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            CompPhantomWeapon comp = weapon.TryGetComp<CompPhantomWeapon>();
            if (comp != null && !comp.CanAfford(pawn))
            {
                weapon.Destroy();
                return;
            }
            innateWeapon = weapon;
            pawn.equipment.AddEquipment(innateWeapon);
        }

        public void ReleaseWeapon()
        {
            ThingWithComps weapon = innateWeapon;
            innateWeapon = null;
            if (weapon == null || weapon.Destroyed)
            {
                return;
            }
            if (pawn.equipment != null && pawn.equipment.Contains(weapon))
            {
                pawn.equipment.Remove(weapon);
            }
            if (!weapon.Destroyed)
            {
                weapon.Destroy();
            }
        }

        public void ClearBodyMarks()
        {
            SetMarker(false);
            HostParts.Withdraw(Animal);
        }

        public void SetMarker(bool on)
        {
            SetMarker(PLPHDefOf.PLPH_InhabitedBody, on);
            SetMarker(PLPHDefOf.PLPH_PassiveTending, on);
            if (!on)
            {
                SetMarker(PLPHDefOf.PLPH_OverclockedHost, false);
            }
        }

        private void SetMarker(HediffDef def, bool on)
        {
            Pawn a = Animal;
            if (a?.health == null || def == null)
            {
                return;
            }
            Hediff marker = a.health.hediffSet.GetFirstHediffOfDef(def);
            if (on && marker == null)
            {
                a.health.AddHediff(def);
            }
            else if (!on && marker != null)
            {
                a.health.RemoveHediff(marker);
            }
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            ReleaseWeapon();
            ClearBodyMarks();
            AnimalBodyAbilities.Revoke(this);
            Hediff overclock = PLPHDefOf.PLPH_OverclockedCorpse == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(PLPHDefOf.PLPH_OverclockedCorpse);
            if (overclock != null)
            {
                pawn.health.RemoveHediff(overclock);
            }
            AnimalBodyAbilities.KillReleased(this);
            InhabitedBandwidth.Refresh(pawn);
        }

        public List<AbilityDef> grantedAbilities = new List<AbilityDef>();

        public List<Pawn> releasedMechs = new List<Pawn>();
        public int carrierReadyTick;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref held, "animalCorpse", this);
            Scribe_Values.Look(ref destroyed, "animalDestroyed");
            Scribe_References.Look(ref innateWeapon, "innateWeapon");
            Scribe_Collections.Look(ref grantedAbilities, "grantedAbilities", LookMode.Def);
            Scribe_Collections.Look(ref releasedMechs, "releasedMechs", LookMode.Reference);
            Scribe_Values.Look(ref carrierReadyTick, "carrierReadyTick");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (held == null)
                {
                    held = new ThingOwner<Corpse>(this, true);
                }
                grantedAbilities ??= new List<AbilityDef>();
                releasedMechs ??= new List<Pawn>();
                releasedMechs.RemoveAll(p => p == null);
                RebuildVerbs();
            }
        }

        public IThingHolder ParentHolder => pawn;

        public ThingOwner GetDirectlyHeldThings()
        {
            return held;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.ExposeData))]
    public static class Patch_MeleeVerbsSave_AnimalBody
    {
        private static readonly HarmonyLib.AccessTools.FieldRef<Pawn_MeleeVerbs, Verb> CurMeleeVerb =
            HarmonyLib.AccessTools.FieldRefAccess<Pawn_MeleeVerbs, Verb>("curMeleeVerb");

        public static void Prefix(Pawn_MeleeVerbs __instance)
        {
            if (Scribe.mode != LoadSaveMode.Saving)
            {
                return;
            }
            if (CurMeleeVerb(__instance)?.DirectOwner is HediffComp_AnimalVerbs)
            {
                CurMeleeVerb(__instance) = null;
            }
            if (__instance.Pawn?.stances?.curStance is Stance_Cooldown cooldown && cooldown.verb?.DirectOwner is HediffComp_AnimalVerbs)
            {
                cooldown.verb = null;
            }
        }
    }

    public class Hediff_InhabitedBody : HediffWithComps
    {
        public override string LabelInBrackets
        {
            get
            {
                if (pawn == null)
                {
                    return null;
                }
                if (!HostBlood.CanBleed(pawn))
                {
                    return pawn.KindLabel;
                }
                float left = 1f - (HostBlood.BloodLoss(pawn)?.Severity ?? 0f);
                return pawn.KindLabel + ", " + "PLPH_AnimalBody_Blood".Translate(Mathf.Clamp01(left).ToStringPercent());
            }
        }

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra;
                if (HostBlood.CanBleed(pawn))
                {
                    tip += "\n" + "PLPH_AnimalBody_BloodNote".Translate();
                }
                float rate = HostBlood.BleedRate(pawn);
                if (rate <= 0f)
                {
                    return tip;
                }
                tip += "\n" + "PLPH_AnimalBody_Bleeding".Translate(rate.ToStringPercent());
                int ticks = HostBlood.TicksToBleedOut(pawn);
                if (ticks >= 0)
                {
                    tip += "\n" + "PLPH_AnimalBody_BleedOut".Translate(ticks.ToStringTicksToPeriod());
                }
                return tip;
            }
        }
    }

    public class HediffComp_AnimalVerbs : HediffComp_VerbGiver
    {
        public void SetTools(List<Tool> tools)
        {
            HediffCompProperties_VerbGiver own = new HediffCompProperties_VerbGiver { compClass = typeof(HediffComp_AnimalVerbs) };
            own.tools = tools;
            props = own;
            verbTracker = new VerbTracker(this);
        }

        public override void CompExposeData()
        {
        }
    }

    public static class AnimalBody
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Pawn, (int start, bool outward)> Flicker =
            new System.Collections.Concurrent.ConcurrentDictionary<Pawn, (int, bool)>();

        public static void ClearState() => Flicker.Clear();

        public static int FlickerTicks => Mathf.Max(1, Hediff_AnimalBody.Settings?.flickerTicks ?? 60);

        public static void StartFlicker(Pawn pawn, bool outward)
        {
            Flicker[pawn] = (Find.TickManager.TicksGame, outward);
        }

        public static void EndFlicker(Pawn pawn)
        {
            Flicker.TryRemove(pawn, out _);
        }

        public static bool FlickerHidden(Pawn pawn)
        {
            if (pawn?.jobs?.curDriver is JobDriver_InhabitCorpse inhabit && inhabit.FlickerStart >= 0)
            {
                return Blink(Find.TickManager.TicksGame - inhabit.FlickerStart, true);
            }
            if (Flicker.IsEmpty || pawn == null || !Flicker.TryGetValue(pawn, out var f))
            {
                return false;
            }
            return Blink(Find.TickManager.TicksGame - f.start, f.outward);
        }

        private static bool Blink(int since, bool outward)
        {
            int span = FlickerTicks;
            if (since >= span)
            {
                return outward;
            }
            float share = 0.66f * (outward ? (float)since / span : 1f - (float)since / span);
            return (since % 4) < 4f * share;
        }

        public static void DestroyHost(Pawn pawn, Hediff_AnimalBody body, IntVec3 at)
        {
            AnimalBodyExtension ext = Hediff_AnimalBody.Settings;
            Pawn animal = body.Animal;
            Map map = pawn.MapHeld;
            if (animal != null && map != null)
            {
                FloatRange share = ext?.destroyedRemainsFraction ?? new FloatRange(0.15f, 0.3f);
                DropShare(animal.RaceProps.meatDef, animal.GetStatValue(StatDefOf.MeatAmount), share, at, map);
                DropShare(animal.RaceProps.leatherDef, animal.GetStatValue(StatDefOf.LeatherAmount), share, at, map);
                if (animal.RaceProps.IsMechanoid && animal.def.butcherProducts != null)
                {
                    foreach (ThingDefCountClass product in animal.def.butcherProducts)
                    {
                        DropShare(product.thingDef, product.count, share, at, map);
                    }
                }
            }
            if (animal != null && ext != null)
            {
                float t = Mathf.InverseLerp(ext.ejectBloodLossBodySize.min, ext.ejectBloodLossBodySize.max, animal.BodySize);
                HealthUtility.AdjustSeverity(pawn, HediffDefOf.BloodLoss, Mathf.Lerp(ext.ejectBloodLoss.min, ext.ejectBloodLoss.max, t));
            }
            body.destroyed = true;
            body.held.ClearAndDestroyContents();
            pawn.health.RemoveHediff(body);
        }

        public static void Burst(Corpse corpse)
        {
            Map map = corpse?.MapHeld;
            if (map == null)
            {
                return;
            }
            IntVec3 at = corpse.PositionHeld;
            AnimalBodyExtension ext = Hediff_AnimalBody.Settings;
            DefDatabase<EffecterDef>.GetNamedSilentFail(ext?.attachEffecter ?? "")?.Spawn(at, map).Cleanup();
            ThingDef blood = corpse.InnerPawn?.RaceProps?.BloodDef;
            int count = ext?.attachBloodFilth ?? 0;
            for (int i = 0; blood != null && i < count; i++)
            {
                IntVec3 c = at + GenRadial.RadialPattern[Rand.Range(0, GenRadial.NumCellsInRadius(1.9f))];
                if (c.InBounds(map) && c.Standable(map))
                {
                    FilthMaker.TryMakeFilth(c, map, blood);
                }
            }
        }

        public static Hediff_AnimalBody Of(Pawn pawn)
        {
            HediffDef def = PLPHDefOf.PLPH_AnimalBody;
            return def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def) as Hediff_AnimalBody;
        }

        public static bool Has(Pawn pawn) => Of(pawn) != null;

        public static void DropShare(ThingDef def, float full, FloatRange share, IntVec3 at, Map map)
        {
            int count = Mathf.RoundToInt(full * share.RandomInRange);
            while (def != null && count > 0)
            {
                Thing thing = ThingMaker.MakeThing(def);
                thing.stackCount = Mathf.Min(count, def.stackLimit);
                count -= thing.stackCount;
                GenPlace.TryPlaceThing(thing, at, map, ThingPlaceMode.Near);
            }
        }

        public static bool CanInhabitKind(Pawn a) => a != null && (a.RaceProps.Animal || a.RaceProps.IsMechanoid);

        public static string Reason(Pawn pawn, Corpse corpse)
        {
            Pawn a = corpse?.InnerPawn;
            if (!CanInhabitKind(a))
            {
                return "PLPH_AnimalBody_NotAnimal".Translate();
            }
            if (a.RaceProps.IsMechanoid && !MechanitorUtility.IsMechanitor(pawn))
            {
                return "PLPH_AnimalBody_NotMechanitor".Translate();
            }
            if (a.BodySize < (Hediff_AnimalBody.Settings?.minBodySize ?? 0.75f))
            {
                return "PLPH_AnimalBody_TooSmall".Translate();
            }
            if (corpse.GetRotStage() != RotStage.Fresh)
            {
                return "PLPH_AnimalBody_NotFresh".Translate();
            }
            if (Hediff_AnimalBody.Ruined(a))
            {
                return "PLPH_AnimalBody_NotIntact".Translate();
            }
            return null;
        }

        public static void Attach(Pawn pawn, Corpse corpse)
        {
            if (pawn == null || corpse == null || Has(pawn) || !PhantomBody.HasBody(pawn))
            {
                return;
            }
            Hediff_AnimalBody body = (Hediff_AnimalBody)HediffMaker.MakeHediff(PLPHDefOf.PLPH_AnimalBody, pawn);
            if (corpse.Spawned)
            {
                corpse.DeSpawn();
            }
            else
            {
                corpse.holdingOwner?.Remove(corpse);
            }
            body.held.TryAdd(corpse);
            body.RebuildVerbs();
            pawn.health.AddHediff(body);
            if (pawn.Spawned)
            {
                PhantomBody.DropBodyApparel(pawn, pawn.Position);
                pawn.equipment?.DropAllEquipment(pawn.Position, forbid: false);
                PhantomFx.Puff(pawn);
            }
            body.SetMarker(true);
            HostParts.Project(body);
            body.GrantWeapon();
            AnimalBodyAbilities.Grant(body);
            InhabitedBandwidth.Refresh(pawn);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static void Detach(Pawn pawn)
        {
            Hediff_AnimalBody body = Of(pawn);
            if (body == null)
            {
                return;
            }
            Corpse corpse = body.Corpse;
            if (corpse != null && pawn.MapHeld == null)
            {
                return;
            }
            body.ClearBodyMarks();
            if (corpse != null && !body.held.TryDrop(corpse, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near, out _))
            {
                body.SetMarker(true);
                HostParts.Project(body);
                return;
            }
            body.ReleaseWeapon();
            pawn.health.RemoveHediff(body);
            if (pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
            }
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }
    }

    public class JobDriver_InhabitCorpse : JobDriver
    {
        private int probeStart = -1;

        public int ProbeStart => probeStart;

        public bool Probing => probeStart >= 0;

        private int flickerStart = -1;
        private int pullStart = -1;

        public int FlickerStart => flickerStart;

        public static int PullTicks => Mathf.Max(1, Hediff_AnimalBody.Settings?.pullTicks ?? 180);

        public float PullProgress => pullStart < 0 ? 0f : Mathf.Clamp01((float)(Find.TickManager.TicksGame - pullStart) / PullTicks);

        public bool Pulling => pullStart >= 0;

        public Corpse Corpse => job.GetTarget(TargetIndex.A).Thing as Corpse;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref probeStart, "probeStart", -1);
            Scribe_Values.Look(ref flickerStart, "flickerStart", -1);
            Scribe_Values.Look(ref pullStart, "pullStart", -1);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => AnimalBody.Has(pawn) || !PhantomBody.HasBody(pawn) || AnimalBody.Reason(pawn, Corpse) != null);

            Toil merge = Toils_General.Wait(Hediff_AnimalBody.Settings?.attachTicks ?? 5000, TargetIndex.A);
            merge.AddPreInitAction(() => probeStart = Find.TickManager.TicksGame);
            merge.WithProgressBarToilDelay(TargetIndex.A);
            merge.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            Toil gotoCorpse = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            yield return Toils_General.Do(() =>
            {
                IntVec3 north = Corpse.Position + IntVec3.North;
                bool usable = north.InBounds(pawn.Map) && north.Standable(pawn.Map)
                    && pawn.CanReach(north, PathEndMode.OnCell, Danger.Deadly);
                job.SetTarget(TargetIndex.B, usable ? (LocalTargetInfo)north : LocalTargetInfo.Invalid);
            });
            yield return Toils_Jump.JumpIf(gotoCorpse, () => !job.GetTarget(TargetIndex.B).IsValid);
            yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);
            yield return Toils_Jump.Jump(merge);
            yield return gotoCorpse;
            yield return merge;
            Toil flicker = Toils_General.Wait(AnimalBody.FlickerTicks, TargetIndex.A);
            flicker.AddPreInitAction(() => flickerStart = Find.TickManager.TicksGame);
            yield return flicker;
            Toil pull = Toils_General.Wait(PullTicks, TargetIndex.A);
            pull.AddPreInitAction(() => pullStart = Find.TickManager.TicksGame);
            yield return pull;
            yield return Toils_General.Do(() =>
            {
                Corpse corpse = Corpse;
                AnimalBody.Burst(corpse);
                IntVec3 cell = corpse.Position;
                if (cell != pawn.Position && cell.Standable(pawn.Map))
                {
                    pawn.Position = cell;
                    pawn.Notify_Teleported(endCurrentJob: false, resetTweenedPos: true);
                }
                AnimalBody.Attach(pawn, corpse);
                if (AnimalBody.Has(pawn))
                {
                    OverclockCorpse.StartFlash(pawn, PhantomBody.Ext?.bodyColor ?? new Color(0.59f, 0.27f, 0.86f, 0.6f));
                }
            });
        }
    }

    public class JobDriver_LeaveAnimalBody : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddFinishAction(_ => AnimalBody.EndFlicker(pawn));
            Toil leave = Toils_General.Wait(Hediff_AnimalBody.Settings?.detachTicks ?? 2500);
            leave.WithProgressBarToilDelay(TargetIndex.None);
            leave.FailOn(() => !AnimalBody.Has(pawn));
            yield return leave;
            yield return Toils_General.Do(() =>
            {
                AnimalBody.Detach(pawn);
                AnimalBody.StartFlicker(pawn, false);
            });
            yield return Toils_General.Wait(AnimalBody.FlickerTicks);
        }
    }

    [StaticConstructorOnStartup]
    public static class AnimalBodyIcons
    {
        public static readonly Texture2D Leave = ContentFinder<Texture2D>.Get("UI/PLPH/Abilities/LeaveBody", false) ?? BaseContent.BadTex;
        public static readonly Texture2D Inhabit = ContentFinder<Texture2D>.Get("UI/PLPH/Abilities/Inhabit", false) ?? BaseContent.BadTex;
    }

    public static class AnimalBodyGizmos
    {
        public static IEnumerable<Gizmo> For(Pawn pawn)
        {
            if (pawn.Faction != Faction.OfPlayer || !pawn.Spawned || PLPHDefOf.PLPH_AnimalBody == null)
            {
                yield break;
            }
            if (AnimalBody.Has(pawn))
            {
                yield return new Command_Action
                {
                    defaultLabel = "PLPH_AnimalBody_Leave".Translate(),
                    defaultDesc = "PLPH_AnimalBody_LeaveDesc".Translate(),
                    icon = AnimalBodyIcons.Leave,
                    action = () => pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(PLPHDefOf.PLPH_LeaveAnimalBody), JobTag.Misc),
                };
                Gizmo release = AnimalBodyAbilities.CarrierGizmo(AnimalBody.Of(pawn));
                if (release != null)
                {
                    yield return release;
                }
                yield break;
            }
            yield return new Command_Target
            {
                defaultLabel = "PLPH_AnimalBody_Inhabit".Translate(),
                defaultDesc = "PLPH_AnimalBody_InhabitDesc".Translate(),
                icon = AnimalBodyIcons.Inhabit,
                targetingParams = new TargetingParameters
                {
                    canTargetItems = true,
                    canTargetPawns = false,
                    canTargetBuildings = false,
                    mapObjectTargetsMustBeAutoAttackable = false,
                    validator = t => t.Thing is Corpse c && AnimalBody.CanInhabitKind(c.InnerPawn),
                },
                action = target =>
                {
                    Corpse corpse = target.Thing as Corpse;
                    string reason = AnimalBody.Reason(pawn, corpse);
                    if (reason != null)
                    {
                        Messages.Message(reason, corpse, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(PLPHDefOf.PLPH_InhabitCorpse, corpse), JobTag.Misc);
                },
            };
        }
    }

    public class StatPart_AnimalBody : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is Pawn pawn && AnimalBody.Of(pawn) is Hediff_AnimalBody body && body.Animal != null)
            {
                val *= body.SpeedFactor;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.Thing is Pawn pawn && AnimalBody.Of(pawn) is Hediff_AnimalBody body && body.Animal != null)
            {
                return "PLPH_AnimalBody_SpeedPart".Translate(body.Animal.KindLabel) + ": x" + body.SpeedFactor.ToStringPercent();
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(DamageWorker_AddInjury), "GetExactPartFromDamageInfo")]
    public static class Patch_HitPart_AnimalBody
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(DamageInfo dinfo, Pawn pawn, ref BodyPartRecord __result)
        {
            if (__result == null)
            {
                return;
            }
            Hediff_AnimalBody body = AnimalBody.Of(pawn);
            if (body == null)
            {
                return;
            }
            body.Injure(dinfo, __result);
            AnimalBodyLife.ApplyToxins(pawn, dinfo);
            __result = null;
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.PostApplyDamage))]
    public static class Patch_PostApplyDamage_AnimalBody
    {
        public static void Postfix(Pawn ___pawn, DamageInfo dinfo)
        {
            Hediff_AnimalBody body = AnimalBody.Of(___pawn);
            if (body == null || !body.destroyed || ___pawn.Dead)
            {
                return;
            }
            Eject(___pawn, body, dinfo.Instigator);
        }

        public static void Eject(Pawn ___pawn, Hediff_AnimalBody body, Thing instigator)
        {
            AnimalBodyExtension ext = Hediff_AnimalBody.Settings;
            AnimalBody.DestroyHost(___pawn, body, ___pawn.PositionHeld);
            if (___pawn.Faction == Faction.OfPlayer)
            {
                Messages.Message("PLPH_AnimalBody_UsedUp".Translate(___pawn.LabelShort), ___pawn, MessageTypeDefOf.NegativeEvent);
            }
            if (___pawn.Spawned)
            {
                PhantomFx.Puff(___pawn);
            }

            BodyPartRecord head = ___pawn.health.hediffSet.GetNotMissingParts().FirstOrDefault(p => p.def == BodyPartDefOf.Head);
            if (head != null)
            {
                float damage = Mathf.Min(ext?.ejectHeadDamage.RandomInRange ?? 10f, ___pawn.health.hediffSet.GetPartHealth(head) - 1f);
                if (damage >= 1f)
                {
                    Hediff bruise = HediffMaker.MakeHediff(DamageDefOf.Blunt.hediff, ___pawn, head);
                    bruise.Severity = Mathf.Round(damage);
                    ___pawn.health.AddHediff(bruise, head);
                }
            }
            BodyPartRecord brain = ___pawn.health.hediffSet.GetBrain();
            if (brain != null && !___pawn.Dead && Rand.Chance(ext?.ejectBrainDamageChance ?? 0.35f))
            {
                float damage = Mathf.Min(ext?.ejectBrainDamage.RandomInRange ?? 3f, ___pawn.health.hediffSet.GetPartHealth(brain) - 1f);
                if (damage >= 1f)
                {
                    ___pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Mathf.Round(damage), 999f, -1f, instigator, brain));
                }
            }
            if (!___pawn.Dead && PLPHDefOf.PLPH_PsychicComa != null && !___pawn.health.hediffSet.HasHediff(PLPHDefOf.PLPH_PsychicComa))
            {
                ___pawn.health.AddHediff(PLPHDefOf.PLPH_PsychicComa);
            }
            ___pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.TryDropEquipment))]
    public static class Patch_DropInnateWeapon_AnimalBody
    {
        public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps eq, ref ThingWithComps resultingEq, ref bool __result)
        {
            if (eq == null || AnimalBody.Of(__instance.pawn)?.innateWeapon != eq)
            {
                return true;
            }
            resultingEq = null;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Kill_AnimalBody
    {
        public static void Prefix(Pawn __instance, out Hediff_AnimalBody __state)
        {
            __state = AnimalBody.Of(__instance);
        }

        public static void Postfix(Pawn __instance, Hediff_AnimalBody __state)
        {
            if (__state == null || !__instance.Dead || !__instance.health.hediffSet.hediffs.Contains(__state))
            {
                return;
            }
            __state.ReleaseWeapon();
            Map map = __instance.MapHeld;
            if (!__state.destroyed && __state.Corpse != null && map != null)
            {
                __state.ClearBodyMarks();
                __state.held.TryDrop(__state.Corpse, __instance.PositionHeld, map, ThingPlaceMode.Near, out _);
            }
            __state.held.ClearAndDestroyContents();
            __instance.health.RemoveHediff(__state);
        }
    }

    [HarmonyPatch(typeof(PawnRenderNode), nameof(PawnRenderNode.MeshSetFor))]
    public static class Patch_BodyMesh_AnimalBody
    {
        public static void Postfix(PawnRenderNode __instance, Pawn pawn, ref GraphicMeshSet __result)
        {
            if (!(__instance is PawnRenderNode_Body))
            {
                return;
            }
            Graphic graphic = AnimalBody.Of(pawn)?.BodyGraphic();
            if (graphic != null)
            {
                __result = MeshPool.GetMeshSetForSize(graphic.drawSize.x, graphic.drawSize.y);
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker_Head), nameof(PawnRenderNodeWorker_Head.CanDrawNow))]
    public static class Patch_HeadHidden_AnimalBody
    {
        public static void Postfix(PawnDrawParms parms, ref bool __result)
        {
            if (__result && AnimalBody.Has(parms.pawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.CanDrawNow))]
    public static class Patch_BodyChildrenHidden_AnimalBody
    {
        public static void Postfix(PawnRenderNode node, PawnDrawParms parms, ref bool __result)
        {
            if (__result && node?.parent != null && node.parent.Props?.tagDef == PawnRenderNodeTagDefOf.Body
                && AnimalBody.Has(parms.pawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(ITab_Pawn_Health), "PawnForHealth", MethodType.Getter)]
    public static class Patch_HealthTab_AnimalBody
    {
        public static void Postfix(ref Pawn __result)
        {
            Pawn animal = AnimalBody.Of(__result)?.Animal;
            if (animal != null)
            {
                __result = animal;
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.BaseHeadOffsetAt))]
    public static class Patch_HeadOffset_AnimalBody
    {
        public static void Postfix(Pawn ___pawn, Rot4 rotation, ref Vector3 __result)
        {
            Hediff_AnimalBody body = AnimalBody.Of(___pawn);
            if (body != null && body.Animal != null)
            {
                __result = body.HeadOffset(rotation);
            }
        }
    }
}
