using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public class NeoOrganSeverityCap
    {
        public HediffDef hediff;
        public float max;
    }

    public class NeoOrganExtension : DefModExtension
    {
        public string iconPath;
        public Color iconColor = Color.white;
        public Color iconColorB = Color.clear;
        public bool requiresPhantomBody;

        public bool disabledOnThrone;

        public static string UnusableReason(HediffDef def, Pawn pawn)
        {
            NeoOrganExtension ext = def?.GetModExtension<NeoOrganExtension>();
            if (ext == null || pawn == null)
            {
                return null;
            }
            if (ext.requiresPhantomBody && !PhantomBody.HasBody(pawn))
            {
                return "PLPH_NeoOrgans_NeedsBody".Translate();
            }
            if (ext.disabledOnThrone && FloatingThrone.Has(pawn))
            {
                return "PLPH_NeoOrgans_NotOnThrone".Translate();
            }
            return null;
        }

        public static bool Unusable(HediffDef def, Pawn pawn) => Unusable(def?.GetModExtension<NeoOrganExtension>(), pawn);

        public static bool Unusable(NeoOrganExtension ext, Pawn pawn)
        {
            return ext != null && pawn != null
                && ((ext.requiresPhantomBody && !PhantomBody.HasBody(pawn)) || (ext.disabledOnThrone && FloatingThrone.Has(pawn)));
        }

        public bool severityFromMood;

        public int cooldownTicks = 60000;

        public List<float> upkeepPerLevel;
        public List<float> psyfocusStoragePerLevel;

        public List<float> ingestFullnessPerLevel;
        public bool eatsRoughFood;

        public List<QualityCategory> apparelQualityPerLevel;

        public float waterPathCostFactor = 1f;

        public bool preventsNegativeThoughts;

        public bool stopsAging;
        public List<float> mechCombatPerLevel;

        public ThoughtDef overheardThought;
        public float overheardChance;

        public List<HediffDef> blockedHediffs;
        public bool blocksDiseases;
        public List<NeoOrganSeverityCap> severityCaps;

        public ThoughtDef interactionThought;

        public List<float> inspirationChancePerLevel;
        public ThoughtDef ingestThought;

        public bool savesEye;

        public float drawScale = 1f;
        public List<float> hitChanceBonusPerLevel;

        public bool headHitsToTorso;

        public List<float> moveSpeedWhenInjuredPerLevel;
        public float moveSpeedPerPsyfocus;

        public List<InteractionDef> reflectedInteractions;
        public MentalBreakDef forcedMentalBreak;

        public bool hearsPawns;
        public Color hearDotColor = new Color(0.65f, 0.3f, 0.85f, 0.9f);
        public float hearDotSize = 0.45f;
        public bool blocksVomiting;

        public float deathLineDrop;
        public List<float> stressBoostPerLevel;
        public List<float> triggerThresholds;
        public List<Color> triggerColors;

        public string vacuumBubble;

        public bool weatherproof;

        public bool overwritesKiller;

        public bool locked;

        public static float At(List<float> values, int level)
        {
            return values.NullOrEmpty() ? 0f : values[Mathf.Clamp(level, 1, values.Count) - 1];
        }

        public static T At<T>(List<T> values, int level, T fallback)
        {
            return values.NullOrEmpty() ? fallback : values[Mathf.Clamp(level, 1, values.Count) - 1];
        }
    }

    public class Hediff_NeoOrgan : HediffWithComps
    {
        public int readyTick = -1;

        public bool hearing = true;

        public int thresholdIndex;

        private static readonly AccessTools.FieldRef<Hediff, List<Ability>> HediffAbilities =
            AccessTools.FieldRefAccess<Hediff, List<Ability>>("abilities");

        public float stored;

        public Pawn lastAttacker;

        public List<TraitDef> gainedTraits = new List<TraitDef>();

        public void RemoveGainedTraits()
        {
            TraitSet traits = pawn?.story?.traits;
            for (int i = 0; traits != null && i < gainedTraits.Count; i++)
            {
                Trait trait = traits.GetTrait(gainedTraits[i]);
                if (trait != null)
                {
                    traits.RemoveTrait(trait);
                }
            }
            gainedTraits.Clear();
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            RemoveGainedTraits();
        }

        private NeoOrganExtension ext;

        public NeoOrganExtension Ext => ext ?? (ext = def.GetModExtension<NeoOrganExtension>());

        public bool Dormant => NeoOrganExtension.Unusable(Ext, pawn);

        private static readonly HediffStage DormantStage = new HediffStage();

        public override HediffStage CurStage => Dormant ? DormantStage : base.CurStage;

        public int Level => NeoOrgans.Level(pawn);

        public bool Ready => Find.TickManager.TicksGame >= readyTick;

        public void Use()
        {
            readyTick = Find.TickManager.TicksGame + Ext.cooldownTicks;
        }

        public override void PostAdd(DamageInfo? dinfo)
        {
            base.PostAdd(dinfo);
            UpdateSeverity();
            NeoOrgans.Purge(pawn);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(250, delta))
            {
                UpdateSeverity();
            }
            if (pawn.IsHashIntervalTick(60, delta))
            {
                TryTrigger();
            }
        }

        public float Threshold => Ext.triggerThresholds[Mathf.Clamp(thresholdIndex, 0, Ext.triggerThresholds.Count - 1)];

        private void TryTrigger()
        {
            NeoOrganExtension ext = Ext;
            if (ext == null || ext.triggerThresholds.NullOrEmpty() || !Ready || pawn.Dead
                || (ext.requiresPhantomBody && !PhantomBody.HasBody(pawn))
                || pawn.psychicEntropy == null || pawn.psychicEntropy.CurrentPsyfocus >= Threshold)
            {
                return;
            }
            float boost = NeoOrganExtension.At(ext.stressBoostPerLevel, Level);
            Use();
            pawn.psychicEntropy.OffsetPsyfocusDirectly(boost);
            if (pawn.Spawned)
            {
                PhantomFx.Puff(pawn);
            }
            if (PawnUtility.ShouldSendNotificationAbout(pawn))
            {
                Find.LetterStack.ReceiveLetter("PLPH_LetterLabelHellcone".Translate(),
                    "PLPH_LetterHellcone".Translate(pawn.Named("PAWN"), boost.ToStringPercent()),
                    LetterDefOf.PositiveEvent, pawn);
            }
        }

        public void UpdateSeverity()
        {
            float target = Ext?.severityFromMood == true
                ? Mathf.Max(pawn.needs?.mood?.CurLevel ?? 0.5f, 0.01f)
                : Level;
            if (Severity != target)
            {
                Severity = target;
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            IEnumerable<Gizmo> baseGizmos = base.GetGizmos();
            if (baseGizmos != null)
            {
                foreach (Gizmo g in baseGizmos)
                {
                    yield return g;
                }
            }
            if (Ext?.hearsPawns == true && pawn.Faction == Faction.OfPlayer)
            {
                yield return new Command_Toggle
                {
                    defaultLabel = def.LabelCap,
                    defaultDesc = "PLPH_NeoOrgan_HearDesc".Translate(),
                    icon = NeoOrgans.Icon(def),
                    isActive = () => hearing,
                    toggleAction = () => hearing = !hearing,
                };
            }
            NeoOrganExtension ext = Ext;
            if (ext != null && !ext.triggerThresholds.NullOrEmpty() && pawn.Faction == Faction.OfPlayer)
            {
                string desc = "PLPH_Hellcone_ThresholdDesc".Translate(Threshold.ToStringPercent(),
                    NeoOrganExtension.At(ext.stressBoostPerLevel, Level).ToStringPercent());
                if (!Ready)
                {
                    desc += "\n\n" + "PLPH_NeoOrgan_ReadyIn".Translate((readyTick - Find.TickManager.TicksGame).ToStringTicksToPeriod());
                }
                yield return new Command_Action
                {
                    Disabled = Dormant,
                    disabledReason = NeoOrganExtension.UnusableReason(def, pawn),
                    defaultLabel = "PLPH_Hellcone_Threshold".Translate(def.label, Threshold.ToStringPercent()),
                    defaultDesc = desc,
                    icon = NeoOrgans.Icon(def),
                    defaultIconColor = ext.triggerColors.NullOrEmpty()
                        ? Color.white
                        : ext.triggerColors[Mathf.Clamp(thresholdIndex, 0, ext.triggerColors.Count - 1)],
                    action = () =>
                    {
                        thresholdIndex = (thresholdIndex + 1) % ext.triggerThresholds.Count;
                        SoundDefOf.Tick_High.PlayOneShotOnCamera();
                    },
                };
            }
        }

        public override string TipStringExtra
        {
            get
            {
                string tip = base.TipStringExtra;
                NeoOrganExtension ext = Ext;
                if (ext != null && !Ready)
                {
                    tip += "\n" + "PLPH_NeoOrgan_ReadyIn".Translate((readyTick - Find.TickManager.TicksGame).ToStringTicksToPeriod());
                }
                return tip;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref readyTick, "readyTick", -1);
            Scribe_Values.Look(ref hearing, "active", true);
            Scribe_Values.Look(ref thresholdIndex, "thresholdIndex", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && def.abilities.NullOrEmpty() && HediffAbilities(this) != null)
            {
                HediffAbilities(this) = null;
                pawn?.abilities?.Notify_TemporaryAbilitiesChanged();
            }
            Scribe_Values.Look(ref stored, "stored", 0f);
            if (Scribe.mode == LoadSaveMode.Saving && lastAttacker != null && (lastAttacker.Dead || lastAttacker.Discarded))
            {
                lastAttacker = null;
            }
            Scribe_References.Look(ref lastAttacker, "lastAttacker");
            Scribe_Collections.Look(ref gainedTraits, "gainedTraits", LookMode.Def);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && gainedTraits == null)
            {
                gainedTraits = new List<TraitDef>();
            }
        }
    }

    [StaticConstructorOnStartup]
    public static partial class NeoOrgans
    {
        public const int MaxOrgans = 4;
        public const int MaxLevel = 6;
        public const int RemovalCooldownTicks = 60000;

        private static List<HediffDef> all;
        private static HashSet<HediffDef> cappedDefs;

        public static List<HediffDef> All => all ?? (all = DefDatabase<HediffDef>.AllDefsListForReading
            .Where(d => d.HasModExtension<NeoOrganExtension>() && !d.GetModExtension<NeoOrganExtension>().locked).ToList());

        public static HashSet<HediffDef> CappedDefs => cappedDefs ?? (cappedDefs = new HashSet<HediffDef>(All
            .SelectMany(d => d.GetModExtension<NeoOrganExtension>().severityCaps ?? new List<NeoOrganSeverityCap>())
            .Select(c => c.hediff)));

        public static int Level(Pawn pawn)
        {
            return Mathf.Clamp(pawn?.GetPsylinkLevel() ?? 1, 1, MaxLevel);
        }

        public static bool HasAny(Pawn pawn)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i] is Hediff_NeoOrgan)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static List<Hediff_NeoOrgan> Installed(Pawn pawn)
        {
            if (!HasAny(pawn))
            {
                return new List<Hediff_NeoOrgan>();
            }
            return pawn.health.hediffSet.hediffs.OfType<Hediff_NeoOrgan>().Where(o => o.Ext != null).ToList();
        }

        public static Hediff_NeoOrgan First(Pawn pawn, Func<Hediff_NeoOrgan, bool> match)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i] is Hediff_NeoOrgan organ && organ.Ext != null && match(organ) && !organ.Dormant)
                    {
                        return organ;
                    }
                }
            }
            return null;
        }

        public static float Sum(Pawn pawn, Func<Hediff_NeoOrgan, float> value)
        {
            float total = 0f;
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    if (hediffs[i] is Hediff_NeoOrgan organ && organ.Ext != null && !organ.Dormant)
                    {
                        total += value(organ);
                    }
                }
            }
            return total;
        }

        public static bool Blocks(Pawn pawn, HediffDef def)
        {
            return def != null && First(pawn, o => (o.Ext.blockedHediffs != null && o.Ext.blockedHediffs.Contains(def))
                || (o.Ext.blocksDiseases && IsDisease(def))) != null;
        }

        public static bool IsDisease(HediffDef def)
        {
            return def.isInfection || (def.makesSickThought && def.CompProps<HediffCompProperties_Immunizable>() != null);
        }

        public static void Purge(Pawn pawn)
        {
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(h => Blocks(pawn, h.def)).ToList())
            {
                pawn.health.RemoveHediff(h);
            }
        }

        public static float SeverityCap(Pawn pawn, HediffDef def)
        {
            float cap = float.MaxValue;
            foreach (Hediff_NeoOrgan organ in Installed(pawn))
            {
                foreach (NeoOrganSeverityCap c in organ.Ext.severityCaps ?? Enumerable.Empty<NeoOrganSeverityCap>())
                {
                    if (c.hediff == def)
                    {
                        cap = Mathf.Min(cap, c.max);
                    }
                }
            }
            return cap;
        }

        public static float Upkeep(Pawn pawn)
        {
            return Sum(pawn, o => NeoOrganExtension.At(o.Ext.upkeepPerLevel, o.Level));
        }

        public static void GiveThought(Pawn to, ThoughtDef def, int level, Pawn other)
        {
            if (to?.needs?.mood == null || def == null || to.Dead || !(ThoughtMaker.MakeThought(def) is Thought_Memory memory))
            {
                return;
            }
            memory.SetForcedStage(Mathf.Clamp(level - 1, 0, def.stages.Count - 1));
            to.needs.mood.thoughts.memories.TryGainMemory(memory, other);
        }

        public static void OnInteraction(Pawn holder, Pawn other)
        {
            foreach (Hediff_NeoOrgan organ in Installed(holder))
            {
                GiveThought(other, organ.Ext.interactionThought, organ.Level, holder);
                TryInspire(other, NeoOrganExtension.At(organ.Ext.inspirationChancePerLevel, organ.Level));
            }
        }

        public static void TryInspire(Pawn other, float chance)
        {
            InspirationHandler handler = other?.mindState?.inspirationHandler;
            if (chance <= 0f || handler == null || handler.Inspired || other.Dead || !Rand.Chance(chance))
            {
                return;
            }
            InspirationDef def = handler.GetRandomAvailableInspirationDef();
            if (def != null)
            {
                handler.TryStartInspiration(def);
            }
        }

        public static void OnIngested(Pawn eater)
        {
            foreach (Hediff_NeoOrgan organ in Installed(eater))
            {
                GiveThought(eater, organ.Ext.ingestThought, organ.Level, null);
            }
        }

        public static Hediff_NeoOrgan ReadyEyeSaver(Pawn pawn)
        {
            return First(pawn, o => o.Ext.savesEye && o.Ready);
        }

        private static Texture2D defaultIcon;

        public static Texture2D Icon(HediffDef def)
        {
            string path = def.GetModExtension<NeoOrganExtension>()?.iconPath;
            if (!path.NullOrEmpty())
            {
                Texture2D tex = ContentFinder<Texture2D>.Get(path, reportFailure: false);
                if (tex != null && !OrganIcons.Vanilla)
                {
                    return tex;
                }
            }
            if (defaultIcon == null)
            {
                defaultIcon = DefDatabase<ThingDef>.GetNamedSilentFail("Heart")?.uiIcon ?? BaseContent.BadTex;
            }
            return defaultIcon;
        }

        public static void DrawIcon(Rect rect, HediffDef def)
        {
            NeoOrganExtension ext = def.GetModExtension<NeoOrganExtension>();
            Texture2D tex = Icon(def);
            if (tex != defaultIcon || ext == null)
            {
                GUI.DrawTexture(rect, tex);
                return;
            }
            Color old = GUI.color;
            GUI.color = ext.iconColor;
            if (ext.iconColorB.a <= 0f)
            {
                GUI.DrawTexture(rect, tex);
            }
            else
            {
                GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, rect.width / 2f, rect.height), tex, new Rect(0f, 0f, 0.5f, 1f));
                GUI.color = ext.iconColorB;
                GUI.DrawTextureWithTexCoords(new Rect(rect.center.x, rect.y, rect.width / 2f, rect.height), tex, new Rect(0.5f, 0f, 0.5f, 1f));
            }
            GUI.color = old;
        }
    }

    public class HediffCompProperties_NeoOrgans : HediffCompProperties
    {
        public int growTicks = 7500;

        public HediffCompProperties_NeoOrgans()
        {
            compClass = typeof(HediffComp_NeoOrgans);
        }
    }

    public class HediffComp_NeoOrgans : HediffComp
    {
        public int lastRemovalTick = -999999;

        public HediffDef growing;
        public int growProgress;

        public HediffCompProperties_NeoOrgans Props => (HediffCompProperties_NeoOrgans)props;

        public int CooldownTicksLeft => Mathf.Max(0, lastRemovalTick + NeoOrgans.RemovalCooldownTicks - Find.TickManager.TicksGame);

        public float GrowFraction => Props.growTicks <= 0 ? 1f : Mathf.Clamp01((float)growProgress / Props.growTicks);

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref lastRemovalTick, "lastRemovalTick", -999999);
            Scribe_Defs.Look(ref growing, "growing");
            Scribe_Values.Look(ref growProgress, "growProgress", 0);
        }

        public void StartGrowing(HediffDef def)
        {
            growing = def;
            growProgress = 0;
            if (Pawn.Spawned && !Pawn.Downed && !(Pawn.jobs?.curDriver is JobDriver_Meditate))
            {
                Verse.AI.Job job = MeditationUtility.GetMeditationJob(Pawn);
                if (job != null)
                {
                    Pawn.jobs.TryTakeOrderedJob(job, Verse.AI.JobTag.Misc);
                }
            }
        }

        public void CancelGrowing()
        {
            growing = null;
            growProgress = 0;
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            if (Pawn.IsHashIntervalTick(250, delta))
            {
                PhantomLook.GrowEyes(Pawn);
            }
            if (growing == null || PhantomsMod.SimpleMode || !(Pawn.jobs?.curDriver is JobDriver_Meditate))
            {
                return;
            }
            growProgress += delta;
            if (growProgress < Props.growTicks)
            {
                return;
            }
            HediffDef def = growing;
            CancelGrowing();
            if (Pawn.health.hediffSet.HasHediff(def))
            {
                return;
            }
            Pawn.health.AddHediff(def);
            if (Pawn.Spawned)
            {
                PhantomFx.Puff(Pawn);
            }
            if (PawnUtility.ShouldSendNotificationAbout(Pawn))
            {
                Messages.Message("PLPH_NeoOrgans_Grown".Translate(Pawn.Named("PAWN"), def.label), Pawn, MessageTypeDefOf.PositiveEvent, historical: false);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            if (Pawn.Faction != Faction.OfPlayer || Pawn.Dead || PhantomsMod.SimpleMode)
            {
                yield break;
            }
            string desc = "PLPH_NeoOrgans_GizmoDesc".Translate();
            if (growing != null)
            {
                desc += "\n\n" + "PLPH_NeoOrgans_Growing".Translate(growing.label, GrowFraction.ToStringPercent());
            }
            yield return new Command_Action
            {
                defaultLabel = "PLPH_NeoOrgans_Gizmo".Translate(),
                defaultDesc = desc,
                icon = OrganIcons.GenerationIcon,
                action = () => Find.WindowStack.Add(new Dialog_NeoOrgans(Pawn, this)),
            };
        }
    }

    public static class DormantAbilities
    {
        public static Hediff_NeoOrgan Blocker(Ability ability)
        {
            List<Hediff> hediffs = ability?.pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return null;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_NeoOrgan organ && organ.def.abilities != null && organ.def.abilities.Contains(ability.def) && organ.Dormant)
                {
                    return organ;
                }
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.GizmoDisabled))]
    public static class Patch_GizmoDisabled_DormantOrgan
    {
        public static void Postfix(Ability __instance, ref bool __result, ref string reason)
        {
            Hediff_NeoOrgan organ = __result ? null : DormantAbilities.Blocker(__instance);
            if (organ != null)
            {
                __result = true;
                reason = NeoOrganExtension.UnusableReason(organ.def, __instance.pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.CanCast), MethodType.Getter)]
    public static class Patch_CanCast_DormantOrgan
    {
        public static void Postfix(Ability __instance, ref AcceptanceReport __result)
        {
            Hediff_NeoOrgan organ = __result.Accepted ? DormantAbilities.Blocker(__instance) : null;
            if (organ != null)
            {
                __result = NeoOrganExtension.UnusableReason(organ.def, __instance.pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
        new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    public static class Patch_AddHediff_NeoOrgans
    {
        public static bool Prefix(Pawn ___pawn, Hediff hediff)
        {
            return hediff == null || !NeoOrgans.Blocks(___pawn, hediff.def);
        }

        public static void Postfix(Pawn ___pawn, Hediff hediff)
        {
            if (!(hediff is Hediff_MissingPart) || hediff.Part?.def != BodyPartDefOf.Eye
                || !___pawn.health.hediffSet.hediffs.Contains(hediff) || !NeoOrgans.HasAny(___pawn))
            {
                return;
            }
            Hediff_NeoOrgan saver = NeoOrgans.ReadyEyeSaver(___pawn);
            if (saver == null)
            {
                return;
            }
            saver.Use();
            ___pawn.health.RestorePart(hediff.Part, null, checkStateChange: false);
            if (___pawn.Spawned)
            {
                PhantomFx.Puff(___pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Hediff), nameof(Hediff.Severity), MethodType.Setter)]
    public static class Patch_HediffSeverity_NeoOrgans
    {
        private static readonly AccessTools.FieldRef<Hediff, float> severityInt = AccessTools.FieldRefAccess<Hediff, float>("severityInt");

        public static void Postfix(Hediff __instance)
        {
            if (__instance.pawn == null || !NeoOrgans.CappedDefs.Contains(__instance.def))
            {
                return;
            }
            float cap = NeoOrgans.SeverityCap(__instance.pawn, __instance.def);
            if (severityInt(__instance) > cap)
            {
                severityInt(__instance) = cap;
            }
        }
    }

    [HarmonyPatch(typeof(PhantomProjection), nameof(PhantomProjection.GetStatus))]
    public static class Patch_GetStatus_NeoOrgans
    {
        public static void Postfix(Pawn pawn, ref PhantomProjection.Status __result)
        {
            if (NeoOrgans.HasAny(pawn))
            {
                __result.upkeep += NeoOrgans.Upkeep(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_InteractionsTracker), nameof(Pawn_InteractionsTracker.TryInteractWith))]
    public static class Patch_TryInteractWith_NeoOrgans
    {
        public static void Postfix(bool __result, Pawn ___pawn, Pawn recipient, InteractionDef intDef)
        {
            if (!__result || recipient == null)
            {
                return;
            }
            NeoOrgans.Reflect(___pawn, recipient, intDef);
            NeoOrgans.Overhear(___pawn, recipient);
            NeoOrgans.OnInteraction(___pawn, recipient);
            NeoOrgans.OnInteraction(recipient, ___pawn);
        }
    }

    public class StatPart_NeoOrganApparel : StatPart
    {
        private static readonly Dictionary<QualityCategory, float> Factors = new Dictionary<QualityCategory, float>
        {
            { QualityCategory.Awful, 0.8f }, { QualityCategory.Poor, 0.9f }, { QualityCategory.Normal, 1f },
            { QualityCategory.Good, 1.1f }, { QualityCategory.Excellent, 1.2f }, { QualityCategory.Masterwork, 1.5f },
            { QualityCategory.Legendary, 1.8f },
        };

        private static float Factor(StatRequest req, out Hediff_NeoOrgan organ)
        {
            organ = null;
            if (!(req.Thing is Apparel apparel) || apparel.Wearer == null || !apparel.TryGetQuality(out QualityCategory actual))
            {
                return 1f;
            }
            organ = NeoOrgans.First(apparel.Wearer, o => !o.Ext.apparelQualityPerLevel.NullOrEmpty());
            if (organ == null)
            {
                return 1f;
            }
            QualityCategory felt = NeoOrganExtension.At(organ.Ext.apparelQualityPerLevel, organ.Level, actual);
            return felt > actual ? Factors[felt] / Factors[actual] : 1f;
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            val *= Factor(req, out _);
        }

        public override string ExplanationPart(StatRequest req)
        {
            float factor = Factor(req, out Hediff_NeoOrgan organ);
            return factor == 1f ? null : organ.def.LabelCap + ": x" + factor.ToStringPercent();
        }
    }
}
