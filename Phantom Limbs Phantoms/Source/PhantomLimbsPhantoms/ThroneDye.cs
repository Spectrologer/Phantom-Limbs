using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace PhantomLimbsPhantoms
{
    public static class ThroneDye
    {
        public static Hediff_FloatingThrone Of(Pawn pawn)
        {
            HediffDef def = PLPHDefOf.PLPH_FloatingThroneInstalled;
            return def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def) as Hediff_FloatingThrone;
        }

        public static Color Current(Hediff_FloatingThrone throne)
        {
            if (throne.dyed)
            {
                return throne.dyeColor;
            }
            return throne.textile?.stuffProps != null ? throne.textile.stuffProps.color : Color.white;
        }

        public static void SetDye(Pawn pawn, Hediff_FloatingThrone throne, Color color)
        {
            throne.dyed = true;
            throne.dyeColor = color;
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static void Queue(Pawn pawn, Thing station, Color color)
        {
            Hediff_FloatingThrone throne = Of(pawn);
            if (throne == null || station == null || !pawn.Spawned || ThingDefOf.Dye == null)
            {
                return;
            }
            Thing dye = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map, ThingRequest.ForDef(ThingDefOf.Dye),
                PathEndMode.ClosestTouch, TraverseParms.For(pawn), 9999f, t => !t.IsForbidden(pawn) && pawn.CanReserve(t));
            if (dye == null)
            {
                Messages.Message("NotEnoughDye".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            throne.wantsDye = true;
            throne.wantedColor = color;
            Job job = JobMaker.MakeJob(PLPHDefOf.PLPH_DyeThrone, dye, null, station);
            job.count = 1;
            if (pawn.CurJobDef == JobDefOf.UseStylingStation)
            {
                pawn.jobs.jobQueue.EnqueueLast(job);
            }
            else
            {
                pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            }
        }
    }

    public class JobDriver_DyeThrone : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetC, job, 1, -1, null, errorOnFailed)
                && pawn.Reserve(job.targetA, job, 1, 1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.C);
            this.FailOn(() => ThroneDye.Of(pawn)?.wantsDye != true);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch).FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Haul.StartCarryThing(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.C, PathEndMode.InteractionCell);
            Toil work = Toils_General.WaitWith(TargetIndex.C, JobDriver_RecolorApparel.WorkTimeTicks, true, false, false, TargetIndex.C);
            work.PlaySustainerOrSound(SoundDefOf.Interact_RecolorApparel);
            yield return work;
            yield return Toils_General.Do(delegate
            {
                Thing carried = pawn.carryTracker.CarriedThing;
                if (carried != null && carried.def == ThingDefOf.Dye)
                {
                    if (carried.stackCount > 1)
                    {
                        carried.SplitOff(1).Destroy();
                    }
                    else
                    {
                        carried.Destroy();
                    }
                }
                Hediff_FloatingThrone throne = ThroneDye.Of(pawn);
                if (throne != null && throne.wantsDye)
                {
                    throne.wantsDye = false;
                    ThroneDye.SetDye(pawn, throne, throne.wantedColor);
                }
            });
        }
    }

    public class ThroneDyeChoice
    {
        public Hediff_FloatingThrone throne;
        public Color color;
    }

    public static class StylingThrone
    {
        public static readonly ConditionalWeakTable<Dialog_StylingStation, ThroneDyeChoice> Choices =
            new ConditionalWeakTable<Dialog_StylingStation, ThroneDyeChoice>();

        public static Color Start(Hediff_FloatingThrone throne)
        {
            return throne.wantsDye ? throne.wantedColor : ThroneDye.Current(throne);
        }

        public static Material PreviewMaterial(Hediff_FloatingThrone throne, Color textileColor)
        {
            ThingDef def = PLPHDefOf.PLPH_FloatingThrone;
            if (def?.graphicData == null)
            {
                return null;
            }
            Color main = throne.stuff != null ? def.GetColorForStuff(throne.stuff) : Color.white;
            return GraphicDatabase.Get<Graphic_Single>(def.graphicData.texPath, ShaderDatabase.CutoutComplex, Vector2.one, main, textileColor).MatSingle;
        }
    }

    [HarmonyPatch(typeof(Dialog_StylingStation), MethodType.Constructor, typeof(Pawn), typeof(Thing))]
    public static class Patch_StylingStation_Ctor
    {
        public static void Postfix(Dialog_StylingStation __instance, Pawn pawn)
        {
            Hediff_FloatingThrone throne = ThroneDye.Of(pawn);
            if (throne != null)
            {
                StylingThrone.Choices.Add(__instance, new ThroneDyeChoice { throne = throne, color = StylingThrone.Start(throne) });
            }
        }
    }

    [HarmonyPatch(typeof(Dialog_StylingStation), "DrawApparelColor")]
    public static class Patch_StylingStation_DrawThroneColor
    {
        public static void Prefix(Dialog_StylingStation __instance, ref Rect rect, Pawn ___pawn)
        {
            if (!StylingThrone.Choices.TryGetValue(__instance, out ThroneDyeChoice choice))
            {
                return;
            }
            List<Color> colors = Traverse.Create(__instance).Property("AllColors").GetValue<List<Color>>();
            if (colors == null)
            {
                return;
            }
            Hediff_FloatingThrone throne = choice.throne;
            float y = rect.y;
            Rect row = new Rect(rect.x, y, rect.width - 16f, 92f);
            Widgets.ColorSelector(row, ref choice.color, colors, out _, BaseContent.ClearTex);
            const int swatch = 22;
            Material preview = StylingThrone.PreviewMaterial(throne, choice.color);
            if (preview != null)
            {
                GenUI.DrawTextureWithMaterial(new Rect(row.x + 5f, row.y + 5f, swatch * 4, swatch * 4), preview.mainTexture, preview);
            }
            y = row.yMax + 10f;
            float x = rect.x;
            if (___pawn.Ideo != null && !Find.IdeoManager.classicMode)
            {
                if (Widgets.ButtonText(new Rect(x, y, 200f, 24f), "SetIdeoColor".Translate()))
                {
                    choice.color = ___pawn.Ideo.ApparelColor;
                }
                x += 210f;
            }
            if (___pawn.story?.favoriteColor != null && Widgets.ButtonText(new Rect(x, y, 200f, 24f), "SetFavoriteColor".Translate()))
            {
                choice.color = ___pawn.story.favoriteColor.color;
            }
            y += 34f;
            if (!choice.color.IndistinguishableFrom(ThroneDye.Current(throne)) && ThingDefOf.Dye != null)
            {
                Widgets.Label(new Rect(rect.x, y, rect.width - 16f, Text.LineHeight),
                    "Required".Translate() + ": 1 " + ThingDefOf.Dye.label);
                y += Text.LineHeight + 4f;
            }
            rect.yMin = y + 10f;
        }
    }

    [HarmonyPatch(typeof(Dialog_StylingStation), "ApplyApparelColors")]
    public static class Patch_StylingStation_ApplyThroneColor
    {
        public static void Postfix(Dialog_StylingStation __instance, Pawn ___pawn, Thing ___stylingStation)
        {
            if (!StylingThrone.Choices.TryGetValue(__instance, out ThroneDyeChoice choice))
            {
                return;
            }
            Hediff_FloatingThrone throne = choice.throne;
            if (choice.color.IndistinguishableFrom(ThroneDye.Current(throne)))
            {
                throne.wantsDye = false;
                return;
            }
            if (___stylingStation == null)
            {
                ThroneDye.SetDye(___pawn, throne, choice.color);
            }
            else
            {
                ThroneDye.Queue(___pawn, ___stylingStation, choice.color);
            }
        }
    }

    [HarmonyPatch(typeof(Dialog_StylingStation), "Reset")]
    public static class Patch_StylingStation_ResetThroneColor
    {
        public static void Postfix(Dialog_StylingStation __instance, bool resetColors)
        {
            if (resetColors && StylingThrone.Choices.TryGetValue(__instance, out ThroneDyeChoice choice))
            {
                choice.color = StylingThrone.Start(choice.throne);
            }
        }
    }
}
