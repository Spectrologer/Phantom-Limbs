using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public class Hediff_FloatingThrone : HediffWithComps
    {
        public ThingDef stuff;
        public ThingDef textile;

        public bool dyed;
        public Color dyeColor = Color.white;
        public bool wantsDye;
        public Color wantedColor = Color.white;

        public QualityCategory quality = QualityCategory.Normal;

        public float Comfort
        {
            get
            {
                ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
                float value = def == null ? 0f : StatDefOf.Comfort.Worker.GetValue(StatRequest.For(def, stuff ?? GenStuff.DefaultStuffFor(def), quality));
                return value > 0f ? value : FloatingThrone.Settings?.fallbackComfort ?? 0.75f;
            }
        }

        public float MoveSpeedFactor
        {
            get
            {
                FloatingThroneExtension ext = FloatingThrone.Settings;
                if (stuff == null || Wooden)
                {
                    return 1f;
                }
                if (MadeOf(StuffCategoryDefOf.Stony))
                {
                    return ext?.stoneThroneMoveSpeedFactor ?? 0.85f;
                }
                return MadeOf(StuffCategoryDefOf.Metallic) ? ext?.metalThroneMoveSpeedFactor ?? 0.93f : 1f;
            }
        }

        public override string TipStringExtra
        {
            get
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder(base.TipStringExtra);
                if (sb.Length > 0)
                {
                    sb.AppendLine();
                }
                string materials = stuff != null ? stuff.LabelCap.Resolve() : "?";
                if (textile != null)
                {
                    materials += ", " + textile.LabelCap.Resolve();
                }
                sb.AppendLine("PLPH_Throne_Materials".Translate(materials));
                sb.AppendLine("PLPH_Throne_HitPoints".Translate(HitPoints, MaxHitPoints));
                sb.AppendLine("PLPH_Throne_MoveSpeed".Translate(MoveSpeedFactor.ToStringPercent()));
                sb.AppendLine("PLPH_Throne_Comfort".Translate(Comfort.ToString("0.##"), quality.GetLabel()));
                sb.AppendLine("PLPH_Throne_Insulation".Translate(InsulationCold.ToStringTemperatureOffset(), InsulationHeat.ToStringTemperatureOffset()));
                if (HeatRecoveryFactor != 1f)
                {
                    sb.AppendLine("PLPH_Throne_HeatRecovery".Translate(HeatRecoveryFactor.ToStringPercent()));
                }
                sb.Append((Wooden ? "PLPH_Throne_Floats" : "PLPH_Throne_Sinks").Translate());
                return sb.ToString();
            }
        }

        public int hitPoints = -1;

        public bool broken;

        public int MaxHitPoints
        {
            get
            {
                ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
                if (def == null)
                {
                    return 100;
                }
                float hp = def.GetStatValueAbstract(StatDefOf.MaxHitPoints, stuff ?? GenStuff.DefaultStuffFor(def));
                FloatingThroneExtension ext = FloatingThrone.Settings;
                if (Of(StuffCategoryDefOf.Stony))
                {
                    hp *= ext?.stoneThroneHitPointFactor ?? 1.5f;
                }
                else if (Of(StuffCategoryDefOf.Metallic))
                {
                    hp *= ext?.metalThroneHitPointFactor ?? 1.25f;
                }
                return Mathf.Max(1, Mathf.RoundToInt(hp));
            }
        }

        public int HitPoints => hitPoints < 0 ? MaxHitPoints : Mathf.Min(hitPoints, MaxHitPoints);

        public void TakeHit(float amount)
        {
            if (broken || amount <= 0f)
            {
                return;
            }
            hitPoints = HitPoints - Mathf.Max(1, Mathf.RoundToInt(amount));
            if (hitPoints <= 0)
            {
                hitPoints = 0;
                broken = true;
            }
        }

        private float repairCarry;

        public void Repair(float amount)
        {
            if (broken || amount <= 0f || HitPoints >= MaxHitPoints)
            {
                return;
            }
            repairCarry += amount;
            int whole = Mathf.FloorToInt(repairCarry);
            if (whole > 0)
            {
                repairCarry -= whole;
                hitPoints = Mathf.Min(MaxHitPoints, HitPoints + whole);
            }
        }

        public bool Wooden => stuff?.stuffProps?.categories != null && stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Woody);

        public bool MadeOf(StuffCategoryDef category) => stuff?.stuffProps?.categories != null && stuff.stuffProps.categories.Contains(category);

        private bool Of(StuffCategoryDef category) => MadeOf(category);

        public float InsulationCold => TextilePower("StuffPower_Insulation_Cold") * (FloatingThrone.Settings?.coldInsulationFactor ?? 0.8f);
        public float InsulationHeat => TextilePower("StuffPower_Insulation_Heat") * (FloatingThrone.Settings?.heatInsulationFactor ?? 0.3f);

        public float HeatRecoveryFactor
        {
            get
            {
                FloatingThroneExtension ext = FloatingThrone.Settings;
                if (stuff == null || ext?.preciousStuff == null || ext.heatRecoveryByMarketValue == null || !ext.preciousStuff.Contains(stuff))
                {
                    return 1f;
                }
                return ext.heatRecoveryByMarketValue.Evaluate(stuff.BaseMarketValue);
            }
        }

        private float TextilePower(string statName)
        {
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statName);
            return textile == null || stat == null ? 0f : textile.GetStatValueAbstract(stat);
        }

        private HediffStage stage;
        private ThingDef stageStuff;
        private ThingDef stageTextile;

        public override HediffStage CurStage
        {
            get
            {
                if (stage == null || stageStuff != stuff || stageTextile != textile)
                {
                    stageStuff = stuff;
                    stageTextile = textile;
                    stage = new HediffStage();
                    List<StatModifier> factors = new List<StatModifier>();
                    float speed = MoveSpeedFactor;
                    if (speed != 1f)
                    {
                        factors.Add(new StatModifier { stat = StatDefOf.MoveSpeed, value = speed });
                    }
                    StatDef heatRecovery = DefDatabase<StatDef>.GetNamedSilentFail("PsychicEntropyRecoveryRate");
                    float recovery = HeatRecoveryFactor;
                    if (heatRecovery != null && recovery != 1f)
                    {
                        factors.Add(new StatModifier { stat = heatRecovery, value = recovery });
                    }
                    if (factors.Count > 0)
                    {
                        stage.statFactors = factors;
                    }
                    float cold = InsulationCold;
                    float heat = InsulationHeat;
                    if (cold != 0f || heat != 0f)
                    {
                        stage.statOffsets = new List<StatModifier>
                        {
                            new StatModifier { stat = StatDefOf.ComfyTemperatureMin, value = -cold },
                            new StatModifier { stat = StatDefOf.ComfyTemperatureMax, value = heat },
                        };
                    }
                }
                return stage;
            }
        }

        public override string LabelInBrackets
        {
            get
            {
                string hp = HitPoints + " / " + MaxHitPoints;
                string baseLabel = base.LabelInBrackets;
                return baseLabel.NullOrEmpty() ? hp : baseLabel + ", " + hp;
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
            if (pawn.Faction == Faction.OfPlayer && !pawn.Dead)
            {
                yield return new Gizmo_ThroneHealth { throne = this };
            }
        }

        private Sustainer hum;

        private bool ShouldHum => pawn.Spawned && !pawn.Dead && !pawn.Downed && pawn.Awake();

        private void UpdateHum()
        {
            if (!ShouldHum)
            {
                StopHum();
                return;
            }
            if (hum != null && !hum.Ended)
            {
                return;
            }
            SoundDef def = DefDatabase<SoundDef>.GetNamedSilentFail(FloatingThrone.Settings?.humSound ?? "BulletShield_Ambience");
            if (def == null)
            {
                return;
            }
            FloatingThroneExtension ext = FloatingThrone.Settings;
            SoundInfo info = SoundInfo.InMap(new TargetInfo(pawn), MaintenanceType.None);
            info.volumeFactor = ext?.humVolume ?? 1f;
            info.pitchFactor = stuff == null || Wooden ? 1f
                : MadeOf(StuffCategoryDefOf.Stony) ? ext?.stoneHumPitch ?? 0.8f
                : ext?.metalHumPitch ?? 0.9f;
            hum = def.TrySpawnSustainer(info);
        }

        public void StopHum()
        {
            if (hum != null && !hum.Ended)
            {
                hum.End();
            }
            hum = null;
        }

        public override void PostRemoved()
        {
            base.PostRemoved();
            StopHum();
        }

        private bool? wasSettled;

        private void CheckSettle()
        {
            if (!pawn.Spawned || pawn.Dead)
            {
                wasSettled = null;
                return;
            }
            bool settled = pawn.GetPosture() != PawnPosture.Standing;
            if (wasSettled.HasValue && wasSettled.Value != settled)
            {
                SettlePuff();
            }
            wasSettled = settled;
        }

        private void SettlePuff()
        {
            Map map = pawn.Map;
            Vector3 at = pawn.DrawPos + new Vector3(0f, 0f, -0.3f);
            FloatingThroneExtension ext = FloatingThrone.Settings;
            int count = ext?.settlePuffCount ?? 3;
            float size = ext?.settlePuffSize ?? 0.6f;
            for (int i = 0; i < count; i++)
            {
                FleckMaker.ThrowDustPuff(at + new Vector3(Rand.Range(-0.25f, 0.25f), 0f, Rand.Range(-0.1f, 0.1f)), map, size * Rand.Range(0.8f, 1.2f));
            }
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.IsHashIntervalTick(5, delta))
            {
                CheckSettle();
            }
            if (pawn.IsHashIntervalTick(30, delta))
            {
                UpdateHum();
            }
            if (pawn.IsHashIntervalTick(250, delta))
            {
                ThroneLife.PassiveMeditation(pawn, 250);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref hitPoints, "throneHitPoints", -1);
            Scribe_Values.Look(ref quality, "throneQuality", QualityCategory.Normal);
            Scribe_Values.Look(ref broken, "throneBroken");
            Scribe_Defs.Look(ref stuff, "throneStuff");
            Scribe_Defs.Look(ref textile, "throneTextile");
            Scribe_Values.Look(ref dyed, "throneDyed");
            Scribe_Values.Look(ref dyeColor, "throneDyeColor", Color.white);
            Scribe_Values.Look(ref wantsDye, "throneWantsDye");
            Scribe_Values.Look(ref wantedColor, "throneWantedColor", Color.white);
        }
    }

    [StaticConstructorOnStartup]
    public class Gizmo_ThroneHealth : Gizmo
    {
        public Hediff_FloatingThrone throne;

        private static readonly Texture2D FullTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.59f, 0.27f, 0.86f));
        private static readonly Texture2D EmptyTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.1f, 0.1f, 0.1f));

        public Gizmo_ThroneHealth()
        {
            Order = -90f;
        }

        public override float GetWidth(float maxWidth)
        {
            return 140f;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), Height);
            Widgets.DrawWindowBackground(rect);
            Rect inner = rect.ContractedBy(6f);
            int hp = throne.HitPoints;
            int max = throne.MaxHitPoints;

            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "PLPH_ThroneHealth".Translate());
            Rect bar = new Rect(inner.x, inner.y + 28f, inner.width, 26f);
            Widgets.FillableBar(bar, hp / (float)max, FullTex, EmptyTex, false);
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(bar, hp + " / " + max);
            Text.Anchor = TextAnchor.UpperLeft;
            TooltipHandler.TipRegion(rect, "PLPH_ThroneHealthDesc".Translate());
            return new GizmoResult(GizmoState.Clear);
        }
    }

    public class PawnRenderNodeProperties_FloatingThrone : PawnRenderNodeProperties
    {
        public float sideScale = 1f;
    }

    public class PawnRenderNodeWorker_FloatingThrone : PawnRenderNodeWorker
    {
        public override Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms)
        {
            Vector3 scale = base.ScaleFor(node, parms);
            if (parms.facing.IsHorizontal && node.Props is PawnRenderNodeProperties_FloatingThrone props)
            {
                scale *= props.sideScale;
            }
            return scale;
        }
    }

    public class PawnRenderNode_FloatingThrone : PawnRenderNode
    {
        public PawnRenderNode_FloatingThrone(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree)
        {
        }

        public override Graphic GraphicFor(Pawn pawn)
        {
            Hediff_FloatingThrone throne = hediff as Hediff_FloatingThrone;
            ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
            Color main = throne?.stuff != null && def != null ? def.GetColorForStuff(throne.stuff) : Color.white;
            Color second = throne != null ? ThroneDye.Current(throne) : Color.white;
            return GraphicDatabase.Get<Graphic_Multi>(props.texPath, ShaderDatabase.CutoutComplex, Vector2.one * props.drawSize.x, main, second);
        }
    }

    public class FloatingThroneExtension : DefModExtension
    {
        public float hoverHeight = 0.03f;
        public int hoverPeriodTicks = 180;

        public float metalHoverPeriodFactor = 1.25f;
        public float metalHoverHeightFactor = 0.8f;
        public float metalHoverTremble = 0.004f;
        public float stoneHoverPeriodFactor = 1.5f;
        public float stoneHoverHeightFactor = 0.6f;
        public float stoneHoverTremble = 0.007f;

        public int settlePuffCount = 3;
        public float settlePuffSize = 0.6f;

        public string humSound = "BulletShield_Ambience";
        public float humVolume = 1f;
        public float metalHumPitch = 0.9f;
        public float stoneHumPitch = 0.8f;

        public float fallbackComfort = 0.75f;


        public float passiveMeditationFactor = 0.5f;

        public float downedDrop = 0.2f;
        public int restLowerTicks = 90;
        public float downedWobbleDegrees = 8f;
        public int downedWobblePeriodTicks = 100;

        public float throneDamageFactor = 1f;

        public float breakDeathChance = 1f;

        public FloatRange destroyedMaterialFraction = new FloatRange(0.25f, 0.5f);

        public float oceanMovementDifficulty = 1f;

        public float metalThroneMoveSpeedFactor = 0.93f;
        public float stoneThroneMoveSpeedFactor = 0.85f;

        public List<ThingDef> preciousStuff;
        public SimpleCurve heatRecoveryByMarketValue;

        public float coldInsulationFactor = 0.8f;
        public float heatInsulationFactor = 0.3f;

        public float metalThroneHitPointFactor = 1.25f;
        public float stoneThroneHitPointFactor = 1.5f;
    }

    public static class FloatingThrone
    {
        public static bool Has(Pawn pawn)
        {
            HediffDef def = PLPHDefOf.PLPH_FloatingThroneInstalled;
            return def != null && pawn?.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(def);
        }

        public static float HoverOffset(Pawn pawn)
        {
            FloatingThroneExtension ext = Settings;
            if (ext == null || ext.hoverPeriodTicks <= 0)
            {
                return 0f;
            }
            float periodFactor = 1f;
            float heightFactor = 1f;
            float tremble = 0f;
            Hediff_FloatingThrone throne = Of(pawn);
            if (throne != null && throne.stuff != null && !throne.Wooden)
            {
                if (throne.MadeOf(StuffCategoryDefOf.Stony))
                {
                    periodFactor = ext.stoneHoverPeriodFactor;
                    heightFactor = ext.stoneHoverHeightFactor;
                    tremble = ext.stoneHoverTremble;
                }
                else if (throne.MadeOf(StuffCategoryDefOf.Metallic))
                {
                    periodFactor = ext.metalHoverPeriodFactor;
                    heightFactor = ext.metalHoverHeightFactor;
                    tremble = ext.metalHoverTremble;
                }
            }
            int period = Mathf.Max(1, Mathf.RoundToInt(ext.hoverPeriodTicks * periodFactor));
            int ticks = (Find.TickManager?.TicksGame ?? 0) + pawn.thingIDNumber * 37;
            float wave = Mathf.Sin(ticks % period / (float)period * 2f * Mathf.PI);
            float offset = wave * ext.hoverHeight * heightFactor;
            if (tremble > 0f && wave > 0f)
            {
                offset += (Mathf.PerlinNoise(ticks * 0.6f, pawn.thingIDNumber * 0.37f) - 0.5f) * 2f * tremble * wave;
            }
            return offset;
        }

        public static FloatingThroneExtension Settings => PLPHDefOf.PLPH_FloatingThroneInstalled?.GetModExtension<FloatingThroneExtension>();

        public static Hediff_FloatingThrone Of(Pawn pawn)
        {
            HediffDef def = PLPHDefOf.PLPH_FloatingThroneInstalled;
            return def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def) as Hediff_FloatingThrone;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Pawn, (bool lying, int tick)> RestState =
            new System.Collections.Concurrent.ConcurrentDictionary<Pawn, (bool, int)>();

        public static void ClearState() => RestState.Clear();

        public static float RestDrop(Pawn pawn, bool lying)
        {
            FloatingThroneExtension ext = Settings;
            float max = ext?.downedDrop ?? 0.2f;
            int span = Mathf.Max(1, ext?.restLowerTicks ?? 90);
            int now = Find.TickManager?.TicksGame ?? 0;
            if (!RestState.TryGetValue(pawn, out var state))
            {
                state = (lying, now - span);
                RestState[pawn] = state;
            }
            else if (state.lying != lying)
            {
                state = (lying, now);
                RestState[pawn] = state;
            }
            float t = Mathf.Clamp01((now - state.tick) / (float)span);
            float drop = state.lying ? t * max : (1f - t) * max;
            if (!lying && t >= 1f)
            {
                RestState.TryRemove(pawn, out _);
            }
            return drop;
        }

        public static float DownedWobble(Pawn pawn)
        {
            FloatingThroneExtension ext = Settings;
            if (ext == null || ext.downedWobblePeriodTicks <= 0)
            {
                return 0f;
            }
            int ticks = (Find.TickManager?.TicksGame ?? 0) + pawn.thingIDNumber * 37;
            return Mathf.Sin(ticks % ext.downedWobblePeriodTicks / (float)ext.downedWobblePeriodTicks * 2f * Mathf.PI) * ext.downedWobbleDegrees;
        }

        private static readonly System.Type SecondaryComp = AccessTools.TypeByName("TwoToneTint.CompSecondaryStuff");

        internal static ThingComp SecondaryOf(Thing thing)
        {
            return SecondaryComp == null ? null : (thing as ThingWithComps)?.AllComps.FirstOrDefault(c => SecondaryComp.IsInstanceOfType(c));
        }

        public static ThingDef TextileOf(Thing thing)
        {
            ThingComp comp = SecondaryOf(thing);
            return comp == null ? null : Traverse.Create(comp).Field("stuff").GetValue<ThingDef>();
        }

        public static void Install(Pawn pawn, Thing item)
        {
            HediffDef bodyDef = PhantomBody.Ext?.bodyHediff;
            Hediff body = bodyDef == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(bodyDef);
            if (body != null)
            {
                pawn.health.RemoveHediff(body);
            }
            Hediff_FloatingThrone throne = (Hediff_FloatingThrone)HediffMaker.MakeHediff(PLPHDefOf.PLPH_FloatingThroneInstalled, pawn);
            throne.stuff = item?.Stuff;
            throne.textile = TextileOf(item);
            CompColorable dye = item?.TryGetComp<CompColorable>();
            if (dye != null && dye.Active)
            {
                throne.dyed = true;
                throne.dyeColor = dye.Color;
            }
            if (item != null && item.TryGetQuality(out QualityCategory q))
            {
                throne.quality = q;
            }
            if (item != null && item.def.useHitPoints && item.HitPoints < item.MaxHitPoints)
            {
                throne.hitPoints = Mathf.Max(1, Mathf.RoundToInt(item.HitPoints / (float)item.MaxHitPoints * throne.MaxHitPoints));
            }
            pawn.health.AddHediff(throne);

            PhantomBody.Absorb(pawn);
            PhantomBody.ProjectNow(pawn);
            PhantomBody.RemoveBelowHead(pawn, h => h is Hediff_Injury || h.CauseDeathNow());
            if (pawn.SpawnedOrAnyParentSpawned && pawn.MapHeld != null)
            {
                PhantomBody.DropBodyApparel(pawn, pawn.PositionHeld);
                PhantomFx.Puff(pawn);
            }
        }

        public static void Remove(Pawn pawn)
        {
            Hediff_FloatingThrone throne = pawn.health.hediffSet.GetFirstHediffOfDef(PLPHDefOf.PLPH_FloatingThroneInstalled) as Hediff_FloatingThrone;
            if (throne == null)
            {
                return;
            }
            pawn.health.RemoveHediff(throne);
            ClearDrain(pawn);
            Thing item = MakeItem(throne);
            if (pawn.MapHeld != null)
            {
                GenPlace.TryPlaceThing(item, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near);
            }
            PhantomBody.Manifest(pawn);
        }

        public static float Upkeep(Pawn pawn)
        {
            float cost = PhantomBody.Ext?.bodyHediff?.GetModExtension<PhantomPartExtension>()?.psyfocusCost ?? 0f;
            return cost * PhantomProjection.UpkeepFactor(pawn);
        }

        public static void CheckDrain(Pawn pawn, PhantomProjection.Status status)
        {
            HediffDef def = PLPHDefOf.PLPH_ThroneDrained;
            if (def == null || pawn.Dead || pawn.Destroyed || !Has(pawn))
            {
                return;
            }
            bool drained = status.upkeep > 0f && status.psyfocus < PhantomBody.DeathLine(pawn, status);
            Hediff current = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (drained == (current != null))
            {
                return;
            }
            LongEventHandler.ExecuteWhenFinished(delegate
            {
                if (pawn.Dead || pawn.Destroyed)
                {
                    return;
                }
                Hediff now = pawn.health.hediffSet.GetFirstHediffOfDef(def);
                if (drained && now == null && Has(pawn))
                {
                    pawn.health.AddHediff(def);
                }
                else if (!drained && now != null)
                {
                    pawn.health.RemoveHediff(now);
                }
            });
        }

        public static void ClearDrain(Pawn pawn)
        {
            Hediff drained = PLPHDefOf.PLPH_ThroneDrained == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(PLPHDefOf.PLPH_ThroneDrained);
            if (drained != null)
            {
                pawn.health.RemoveHediff(drained);
            }
        }

        public static Thing MakeItem(Hediff_FloatingThrone throne)
        {
            ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
            Thing item = ThingMaker.MakeThing(def, throne.stuff ?? GenStuff.DefaultStuffFor(def));
            ThingComp comp = SecondaryOf(item);
            if (comp != null && throne.textile != null)
            {
                Traverse.Create(comp).Field("stuff").SetValue(throne.textile);
            }
            if (throne.dyed)
            {
                item.TryGetComp<CompColorable>()?.SetColor(throne.dyeColor);
            }
            item.TryGetComp<CompQuality>()?.SetQuality(throne.quality, ArtGenerationContext.Colony);
            if (item.def.useHitPoints)
            {
                item.HitPoints = Mathf.Clamp(Mathf.RoundToInt(throne.HitPoints / (float)throne.MaxHitPoints * item.MaxHitPoints), 1, item.MaxHitPoints);
            }
            return item;
        }

        public static void DropDebris(Hediff_FloatingThrone throne, IntVec3 at, Map map, bool forbid)
        {
            ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
            if (throne == null || map == null || def == null)
            {
                return;
            }
            FloatRange share = Settings?.destroyedMaterialFraction ?? new FloatRange(0.25f, 0.5f);
            DropShare(throne.stuff ?? GenStuff.DefaultStuffFor(def), def.CostStuffCount, share, at, map, forbid);
            int textileCost = 0;
            System.Type props = AccessTools.TypeByName("TwoToneTint.CompProperties_SecondaryStuff");
            CompProperties secondary = props == null ? null : def.comps?.FirstOrDefault(c => props.IsInstanceOfType(c));
            if (secondary != null)
            {
                textileCost = Traverse.Create(secondary).Field("costCount").GetValue<int>();
            }
            DropShare(throne.textile, textileCost, share, at, map, forbid);
        }

        private static void DropShare(ThingDef material, int cost, FloatRange share, IntVec3 at, Map map, bool forbid)
        {
            int count = Mathf.RoundToInt(cost * share.RandomInRange);
            while (material != null && count > 0)
            {
                Thing thing = ThingMaker.MakeThing(material);
                thing.stackCount = Mathf.Min(count, material.stackLimit);
                count -= thing.stackCount;
                if (GenPlace.TryPlaceThing(thing, at, map, ThingPlaceMode.Near) && forbid)
                {
                    thing.SetForbidden(true, false);
                }
            }
        }

        public const int DeathBloodFilth = 6;
        public const float DeathBloodRadius = 1.9f;

        public static void LeaveRemains(Pawn pawn, Corpse corpse)
        {
            Hediff_FloatingThrone throne = pawn.health.hediffSet.GetFirstHediffOfDef(PLPHDefOf.PLPH_FloatingThroneInstalled) as Hediff_FloatingThrone;
            Map map = corpse.Map;
            IntVec3 at = corpse.Position;
            bool forbid = pawn.Faction != Faction.OfPlayer;

            corpse.Strip(false);
            corpse.Destroy();

            if (throne != null && throne.broken)
            {
                DropDebris(throne, at, map, forbid);
            }
            Thing item = throne != null && !throne.broken ? MakeItem(throne) : null;
            if (item != null && GenPlace.TryPlaceThing(item, at, map, ThingPlaceMode.Near) && forbid)
            {
                item.SetForbidden(true, false);
            }
            Thing skull = ThingMaker.MakeThing(ThingDefOf.Skull);
            skull.TryGetComp<CompHasSources>()?.AddSource(pawn.LabelShort);
            if (GenPlace.TryPlaceThing(skull, at, map, ThingPlaceMode.Near) && forbid)
            {
                skull.SetForbidden(true, false);
            }

            ThingDef blood = pawn.RaceProps.BloodDef;
            if (blood != null)
            {
                int cells = GenRadial.NumCellsInRadius(DeathBloodRadius);
                for (int i = 0; i < DeathBloodFilth; i++)
                {
                    IntVec3 c = at + GenRadial.RadialPattern[Rand.Range(0, cells)];
                    if (c.InBounds(map) && c.Standable(map))
                    {
                        FilthMaker.TryMakeFilth(c, map, blood);
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(PhantomProjection), nameof(PhantomProjection.GetStatus))]
    public static class Patch_GetStatus_ThroneUpkeep
    {
        public static void Postfix(Pawn pawn, ref PhantomProjection.Status __result)
        {
            if (FloatingThrone.Has(pawn) && !PhantomBody.HasBody(pawn))
            {
                __result.upkeep += FloatingThrone.Upkeep(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(PhantomProjection), nameof(PhantomProjection.Scale))]
    public static class Patch_Scale_ThroneDrain
    {
        public static void Postfix(Pawn pawn, PhantomProjection.Status status)
        {
            FloatingThrone.CheckDrain(pawn, status);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Kill_ThroneRemains
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn __instance)
        {
            if (__instance.Dead)
            {
                FloatingThrone.Of(__instance)?.StopHum();
            }
            if (__instance.Dead && FloatingThrone.Has(__instance) && __instance.Corpse is Corpse corpse && corpse.Spawned)
            {
                FloatingThrone.LeaveRemains(__instance, corpse);
            }
        }
    }

    [HarmonyPatch(typeof(EquipmentUtility), nameof(EquipmentUtility.CanEquip), new[] { typeof(Thing), typeof(Pawn), typeof(string), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    public static class Patch_CanEquip_ThroneHeadOnly
    {
        public static void Postfix(Thing thing, Pawn pawn, ref string cantReason, ref bool __result)
        {
            if (!__result)
            {
                return;
            }
            if (thing is Apparel && !PhantomBody.IsHeadApparel(thing.def) && FloatingThrone.Has(pawn))
            {
                __result = false;
                cantReason = "PLPH_ThroneHeadApparelOnly".Translate();
            }
            else if (AnimalBody.Has(pawn) && (thing.def.IsWeapon || (thing is Apparel && !PhantomBody.IsHeadApparel(thing.def))))
            {
                __result = false;
                cantReason = "PLPH_AnimalBody_CantEquip".Translate();
            }
        }
    }

    [HarmonyPatch(typeof(ApparelUtility), nameof(ApparelUtility.HasPartsToWear))]
    public static class Patch_HasPartsToWear_ThroneHeadOnly
    {
        public static void Postfix(Pawn p, ThingDef apparel, ref bool __result)
        {
            if (__result && !PhantomBody.IsHeadApparel(apparel) && (FloatingThrone.Has(p) || AnimalBody.Has(p)))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(DamageWorker_AddInjury), "GetExactPartFromDamageInfo")]
    public static class Patch_HitPart_Throne
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(DamageInfo dinfo, Pawn pawn, ref BodyPartRecord __result)
        {
            if (__result == null || PhantomPath.InHead(__result))
            {
                return;
            }
            Hediff_FloatingThrone throne = FloatingThrone.Of(pawn);
            if (throne == null)
            {
                return;
            }
            throne.TakeHit(dinfo.Amount * (FloatingThrone.Settings?.throneDamageFactor ?? 1f));
            if (pawn.Spawned)
            {
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
            }
            __result = null;
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.PostApplyDamage))]
    public static class Patch_PostApplyDamage_Throne
    {
        public static void Postfix(Pawn ___pawn, DamageInfo dinfo)
        {
            Hediff_FloatingThrone throne = FloatingThrone.Of(___pawn);
            if (throne == null || !throne.broken || ___pawn.Dead)
            {
                return;
            }
            if (Rand.Chance(FloatingThrone.Settings?.breakDeathChance ?? 1f))
            {
                ___pawn.Kill(dinfo, throne);
            }
            else
            {
                if (___pawn.Spawned)
                {
                    FloatingThrone.DropDebris(throne, ___pawn.Position, ___pawn.Map, ___pawn.Faction != Faction.OfPlayer);
                }
                ___pawn.health.RemoveHediff(throne);
                FloatingThrone.ClearDrain(___pawn);
                PhantomBody.Manifest(___pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.GetPawnCellBaseCostOverride))]
    public static class Patch_CellCost_ThroneHover
    {
        public static void Postfix(Pawn pawn, ref int? __result)
        {
            if (FloatingThrone.Has(pawn))
            {
                __result = 0;
            }
        }
    }

    [HarmonyPatch(typeof(PathFinderCostTuning), nameof(PathFinderCostTuning.For))]
    public static class Patch_PathTuning_ThroneHover
    {
        public static void Postfix(Pawn pawn, ref PathFinderCostTuning __result)
        {
            if (FloatingThrone.Has(pawn))
            {
                __result.costWater = 0;
            }
        }
    }

    public class Recipe_InstallFloatingThrone : Recipe_Surgery
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            return thing is Pawn pawn && PhantomPath.HasPhantomPath(pawn) && !FloatingThrone.Has(pawn) && base.AvailableOnNow(thing, part);
        }

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null)
            {
                if (CheckSurgeryFail(billDoer, pawn, ingredients, part, bill))
                {
                    return;
                }
                TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
            }
            FloatingThrone.Install(pawn, ingredients?.FirstOrDefault(t => t.def == PLPHDefOf.PLPH_FloatingThrone));
        }
    }

    public class Recipe_RemoveFloatingThrone : Recipe_Surgery
    {
        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null)
        {
            return thing is Pawn pawn && FloatingThrone.Has(pawn) && base.AvailableOnNow(thing, part);
        }

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (billDoer != null)
            {
                if (CheckSurgeryFail(billDoer, pawn, ingredients, part, bill))
                {
                    return;
                }
                TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
            }
            FloatingThrone.Remove(pawn);
        }
    }
}
