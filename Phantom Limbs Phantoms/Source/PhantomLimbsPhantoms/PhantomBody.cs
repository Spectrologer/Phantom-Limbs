using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using PhantomLimbsProjectors;

namespace PhantomLimbsPhantoms
{
    public class PhantomPathExtension : DefModExtension
    {
        public List<BodyPartDef> organParts;
        public HediffDef organHediff;
        public HediffDef bodyHediff;

        public Color bodyColor = new Color(0.59f, 0.27f, 0.86f, 0.6f);

        public string bodyTexPath;
        public bool useNoiseBody;

        public bool artNoise = true;
        public Color artNoiseColor = new Color(1f, 1f, 1f, 0.4f);

        public float artOpacity = 1f;

        public float manifestPsyfocus = 1f;

        public float restingPsyfocusFactor = 2f;
        public float downedPsyfocusFactor = 2f;
    }

    [HarmonyPatch(typeof(PawnRenderNodeWorker), "GetMaterial")]
    public static class Patch_BodyMaterial
    {
        private static readonly Dictionary<(Material, Color), Material> materials = new Dictionary<(Material, Color), Material>();
        private static readonly int NoiseTex = Shader.PropertyToID("_NoiseTex");

        public static void Postfix(PawnRenderNode node, PawnDrawParms parms, ref Material __result)
        {
            if (__result == null || parms.Portrait || !(node is PawnRenderNode_Body) || parms.pawn?.health?.hediffSet == null)
            {
                return;
            }
            if (AnimalBody.Has(parms.pawn))
            {
                Color? flash = OverclockCorpse.FlashShown(parms.pawn);
                if (flash.HasValue)
                {
                    __result = PhantomMat(__result, flash.Value);
                }
                return;
            }
            PhantomPathExtension ext = PhantomBody.Ext;
            if (ext?.bodyHediff == null || !parms.pawn.health.hediffSet.HasHediff(ext.bodyHediff))
            {
                return;
            }
            if (PhantomBodyArt.PathFor(parms.pawn) != null)
            {
                return;
            }
            __result = PhantomMat(__result, ext.bodyColor);
        }

        public static Material PhantomMat(Material baseMat, Color color)
        {
            lock (materials)
            {
                if (!materials.TryGetValue((baseMat, color), out Material mat))
                {
                    mat = new Material(baseMat);
                    mat.shader = ShaderDatabase.Invisible;
                    mat.SetTexture(NoiseTex, TexGame.InvisDistortion);
                    mat.color = color;
                    materials.Add((baseMat, color), mat);
                }
                return mat;
            }
        }
    }

    public static class PhantomBodyArt
    {
        private static readonly Dictionary<BodyTypeDef, string> Paths = new Dictionary<BodyTypeDef, string>();

        public static string PathFor(Pawn pawn)
        {
            PhantomPathExtension ext = PhantomBody.Ext;
            BodyTypeDef type = pawn?.story?.bodyType;
            if (ext == null || ext.useNoiseBody || ext.bodyTexPath.NullOrEmpty() || type == null)
            {
                return null;
            }
            lock (Paths)
            {
                if (!Paths.TryGetValue(type, out string path))
                {
                    path = ext.bodyTexPath + "_" + type.defName;
                    if (ContentFinder<Texture2D>.Get(path + "_south", false) == null)
                    {
                        path = null;
                    }
                    Paths[type] = path;
                }
                return path;
            }
        }

        public static void Refresh(Pawn pawn)
        {
            pawn?.Drawer?.renderer?.SetAllGraphicsDirty();
        }
    }

    public class PawnRenderNode_PhantomBodyNoise : PawnRenderNode
    {
        public PawnRenderNode_PhantomBodyNoise(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree)
        {
        }

        public override Graphic GraphicFor(Pawn pawn)
        {
            if (PhantomBody.Ext?.artNoise != true || pawn.Drawer.renderer.CurRotDrawMode == RotDrawMode.Dessicated || AnimalBody.Has(pawn))
            {
                return null;
            }
            string path = PhantomBodyArt.PathFor(pawn);
            return path == null ? null : GraphicDatabase.Get<Graphic_Multi>(path, ShaderDatabase.Transparent, Vector2.one, Color.white);
        }
    }

    public class PawnRenderNodeWorker_PhantomBodyNoise : PawnRenderNodeWorker
    {
        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
        {
            return !parms.Portrait && !parms.flags.FlagSet(PawnRenderFlags.Cache) && base.CanDrawNow(node, parms);
        }

        protected override Material GetMaterial(PawnRenderNode node, PawnDrawParms parms)
        {
            Material mat = base.GetMaterial(node, parms);
            PhantomPathExtension ext = PhantomBody.Ext;
            return mat == null || ext == null ? mat : Patch_BodyMaterial.PhantomMat(mat, ext.artNoiseColor);
        }
    }

    [HarmonyPatch(typeof(PawnRenderNode_Body), nameof(PawnRenderNode_Body.GraphicFor))]
    public static class Patch_BodyGraphic_PhantomArt
    {
        public static void Postfix(Pawn pawn, ref Graphic __result)
        {
            if (__result == null || pawn?.health?.hediffSet == null || pawn.Drawer.renderer.CurRotDrawMode == RotDrawMode.Dessicated)
            {
                return;
            }
            HediffDef body = PhantomBody.Ext?.bodyHediff;
            if (body == null || !pawn.health.hediffSet.HasHediff(body))
            {
                return;
            }
            Graphic animal = AnimalBody.Of(pawn)?.BodyGraphic();
            if (animal != null)
            {
                __result = animal;
                return;
            }
            string path = PhantomBodyArt.PathFor(pawn);
            if (path != null)
            {
                float opacity = Mathf.Clamp01(PhantomBody.Ext?.artOpacity ?? 1f);
                __result = GraphicDatabase.Get<Graphic_Multi>(path, ShaderDatabase.Transparent, Vector2.one, new Color(1f, 1f, 1f, opacity));
            }
        }
    }

    public static class PhantomBody
    {
        public static PhantomPathExtension Ext => PLPHDefOf.PLPH_Phantom.GetModExtension<PhantomPathExtension>();

        public static readonly HashSet<Pawn> Pending = new HashSet<Pawn>();

        public static bool HeadIntact(Pawn pawn)
        {
            HediffSet set = pawn.health.hediffSet;
            return set.GetBrain() != null && set.GetNotMissingParts().Any(p => p.def == BodyPartDefOf.Head);
        }

        public static bool LethalCondition(Pawn pawn)
        {
            return pawn.health.hediffSet.hediffs.Any(h => h.CauseDeathNow() && (h.Part == null || PhantomPath.InHead(h.Part)));
        }

        public static bool Survives(Pawn pawn)
        {
            return !pawn.IsMutant && PhantomPath.HasPhantomPath(pawn) && HeadIntact(pawn) && !LethalCondition(pawn);
        }

        private static readonly string[] HeadGroups = { "FullHead", "UpperHead", "Eyes", "Teeth", "Mouth", "Neck" };

        public static bool IsHeadApparel(ThingDef def)
        {
            return def?.apparel != null && !def.apparel.bodyPartGroups.Any(g => !HeadGroups.Contains(g.defName));
        }

        public static void DropBodyApparel(Pawn pawn, IntVec3 at, bool forbid = false)
        {
            if (pawn.apparel == null)
            {
                return;
            }
            foreach (Apparel worn in pawn.apparel.WornApparel.ToList())
            {
                if (!IsHeadApparel(worn.def))
                {
                    pawn.apparel.TryDrop(worn, out _, at, forbid);
                }
            }
        }

        public static bool HasBody(Pawn pawn)
        {
            HediffDef body = Ext?.bodyHediff;
            return body != null && pawn?.health?.hediffSet != null && pawn.health.hediffSet.HasHediff(body);
        }

        public static bool HasFrame(Pawn pawn)
        {
            return HasBody(pawn) || FloatingThrone.Has(pawn);
        }

        public static void Absorb(Pawn pawn)
        {
            HediffDef body = Ext?.bodyHediff;
            RemoveBelowHead(pawn, h => h.def != body && !(h is Hediff_PhantomOverlay) && PhantomProjection.IsPhantom(h.def));
            foreach (Hediff_MissingPart missing in pawn.health.hediffSet.GetMissingPartsCommonAncestors().ToList())
            {
                if (missing.Part != null && !PhantomPath.InHead(missing.Part))
                {
                    pawn.health.RestorePart(missing.Part, null, checkStateChange: false);
                }
            }
        }

        public static void RemoveBelowHead(Pawn pawn, Func<Hediff, bool> match)
        {
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(h => h.Part != null && !PhantomPath.InHead(h.Part) && match(h)).ToList())
            {
                pawn.health.RemoveHediff(h);
            }
        }

        public static void ProjectNow(Pawn pawn)
        {
            HediffCompProperties_PhantomProjector props = HediffComp_PhantomProjector.For(pawn)?.Props;
            if (props != null)
            {
                PhantomProjection.ProjectMissing(pawn, props.projectableParts, PLPDefOf.PLP_Manifestation, props.minorParts);
            }
        }

        public static float DeathLine(Pawn pawn, PhantomProjection.Status status)
        {
            return Mathf.Max(0f, status.upkeep - NeoOrgans.DeathLineDrop(pawn));
        }

        public static void CheckUpkeep(Pawn pawn, PhantomProjection.Status status)
        {
            if (pawn.Dead || pawn.Destroyed || pawn.IsMutant || status.upkeep <= 0f || !HasBody(pawn))
            {
                return;
            }
            float line = DeathLine(pawn, status);
            HediffComp_PhantomBody.For(pawn)?.CheckWarning(status.psyfocus, line);
            if (status.psyfocus >= line)
            {
                return;
            }
            Hediff body = pawn.health.hediffSet.GetFirstHediffOfDef(Ext.bodyHediff);
            LongEventHandler.ExecuteWhenFinished(delegate
            {
                if (!pawn.Dead && !pawn.Destroyed)
                {
                    if (pawn.MapHeld != null)
                    {
                        PhantomFx.Puff(pawn);
                    }
                    pawn.Kill(null, body);
                }
            });
        }

        public static bool CheckingRaw;

        public static bool WouldDie(Pawn pawn)
        {
            CheckingRaw = true;
            try
            {
                return pawn.health.ShouldBeDead();
            }
            finally
            {
                CheckingRaw = false;
            }
        }

        public static void Flush(Pawn pawn)
        {
            if (!Pending.Remove(pawn) || pawn.Dead || pawn.Destroyed)
            {
                return;
            }
            if (!HasFrame(pawn))
            {
                ProjectNow(pawn);
                if (!WouldDie(pawn))
                {
                    return;
                }
            }
            Manifest(pawn);
        }

        public static void ManifestPuff(Pawn pawn, Color tint)
        {
            Map map = pawn.MapHeld;
            if (map == null)
            {
                return;
            }
            Vector3 origin = pawn.DrawPos;
            Color color = new Color(tint.r, tint.g, tint.b, 0.85f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 loc = origin + new Vector3(Rand.Range(-0.8f, 0.8f), 0f, Rand.Range(-0.6f, 0.9f));
                FleckMaker.ThrowDustPuffThick(loc, map, Rand.Range(1.8f, 2.8f), color);
            }
            FleckMaker.ThrowLightningGlow(origin, map, 1.6f);
        }

        public static void Manifest(Pawn pawn)
        {
            PhantomPathExtension ext = Ext;
            bool first = false;
            if (ext?.bodyHediff != null && !pawn.health.hediffSet.HasHediff(ext.bodyHediff) && !FloatingThrone.Has(pawn))
            {
                pawn.health.AddHediff(ext.bodyHediff, pawn.RaceProps.body.corePart);
                first = true;
                if (pawn.SpawnedOrAnyParentSpawned && pawn.MapHeld != null)
                {
                    DropBodyApparel(pawn, pawn.PositionHeld, pawn.Faction != Faction.OfPlayer);
                }
                if (pawn.psychicEntropy != null && pawn.psychicEntropy.CurrentPsyfocus < ext.manifestPsyfocus)
                {
                    pawn.psychicEntropy.OffsetPsyfocusDirectly(ext.manifestPsyfocus - pawn.psychicEntropy.CurrentPsyfocus);
                }
            }

            Absorb(pawn);
            ProjectNow(pawn);

            RemoveBelowHead(pawn, h => h is Hediff_Injury || h.CauseDeathNow());

            if (pawn.Spawned)
            {
                if (first)
                {
                    ManifestPuff(pawn, ext.bodyColor);
                }
                else
                {
                    PhantomFx.Puff(pawn);
                }
            }
            if (first && PawnUtility.ShouldSendNotificationAbout(pawn))
            {
                Find.LetterStack.ReceiveLetter(
                    "PLPH_LetterLabelBodyManifested".Translate(),
                    "PLPH_LetterBodyManifested".Translate(pawn.Named("PAWN")),
                    LetterDefOf.NeutralEvent, pawn);
            }
        }
    }

    [HarmonyPatch(typeof(PhantomProjection), nameof(PhantomProjection.RestingRegen))]
    public static class Patch_RestingRegen
    {
        public static void Prefix(Pawn pawn, ref float restingPerDay, ref float downedPerDay)
        {
            PhantomPathExtension ext = PhantomBody.Ext;
            if (ext != null && PhantomPath.HasPhantomPath(pawn))
            {
                restingPerDay *= ext.restingPsyfocusFactor;
                downedPerDay *= ext.downedPsyfocusFactor;
            }
        }
    }

    [HarmonyPatch(typeof(PhantomProjection), nameof(PhantomProjection.Scale))]
    public static class Patch_Scale
    {
        public static void Postfix(Pawn pawn, PhantomProjection.Status status)
        {
            PhantomBody.CheckUpkeep(pawn, status);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.ShouldBeDead))]
    public static class Patch_ShouldBeDead
    {
        public static void Postfix(Pawn_HealthTracker __instance, Pawn ___pawn, ref bool __result)
        {
            if (PhantomBody.CheckingRaw || !__result || __instance.Dead || ___pawn == null || !PhantomBody.Survives(___pawn))
            {
                return;
            }
            __result = false;
            PhantomBody.Pending.Add(___pawn);
        }
    }

    [HarmonyPatch]
    public static class Patch_FlushPhantomBody
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.CheckForStateChange));
            yield return AccessTools.Method(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.PostApplyDamage));
            yield return AccessTools.Method(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.HealthTick));
        }

        public static void Postfix(Pawn ___pawn)
        {
            PhantomBody.Flush(___pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Kill_PhantomBodyApparel
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance.Dead && PhantomBody.HasFrame(__instance) && __instance.Corpse is Corpse corpse && corpse.Spawned)
            {
                PhantomBody.DropBodyApparel(__instance, corpse.Position, __instance.Faction != Faction.OfPlayer);
            }
        }
    }

    [HarmonyPatch(typeof(Recipe_RemoveBodyPart), nameof(Recipe_RemoveBodyPart.GetPartsToApplyOn))]
    public static class Patch_RemoveBodyPart_PhantomBody
    {
        public static System.Collections.Generic.IEnumerable<BodyPartRecord> Postfix(
            System.Collections.Generic.IEnumerable<BodyPartRecord> __result, Pawn pawn)
        {
            bool body = PhantomBody.HasFrame(pawn);
            foreach (BodyPartRecord part in __result)
            {
                if (!body || PhantomPath.InHead(part) || pawn.health.hediffSet.HasDirectlyAddedPartFor(part))
                {
                    yield return part;
                }
            }
        }
    }
}
