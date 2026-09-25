using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class PhantomFocusOption
    {
        public HediffDef hediff;
        public string iconPath;
    }

    public class PhantomFocusExtension : DefModExtension
    {
        public string meleeLabel;

        public float rangeFactor;

        /// <summary>Index of a stage used instead of the fed stage while the pawn holds a melee weapon (or nothing). -1 for none.</summary>
        public int meleeStage = -1;
    }

    [HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.AdjustedRange))]
    public static class Patch_VerbProperties_AdjustedRange
    {
        public static void Postfix(VerbProperties __instance, Verb ownerVerb, ref float __result)
        {
            // Called for every ranged verb on every pawn; bail before touching hediffs whenever possible.
            if (__instance.IsMeleeAttack || ownerVerb?.EquipmentSource == null || !PhantomFocus.AnyRangeFocus)
            {
                return;
            }
            Pawn pawn = ownerVerb.CasterPawn;
            if (pawn == null || !pawn.RaceProps.Humanlike)
            {
                return;
            }
            List<Hediff> hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs == null)
            {
                return;
            }
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_PhantomFocus focus && focus.Severity >= 1f)
                {
                    if (focus.RangeFactor > 0f)
                    {
                        __result *= focus.RangeFactor;
                    }
                    return;
                }
            }
        }
    }

    public class Hediff_PhantomFocus : HediffWithComps
    {
        private float rangeFactor = -1f;

        private readonly TickThrottle removeCheck = new TickThrottle(TickThrottle.RemoveCheckInterval);

        public float RangeFactor
        {
            get
            {
                if (rangeFactor < 0f)
                {
                    rangeFactor = def.GetModExtension<PhantomFocusExtension>()?.rangeFactor ?? 0f;
                }
                return rangeFactor;
            }
        }

        public override string LabelBase => PhantomFocus.LabelFor(def, pawn);

        public override int CurStageIndex
        {
            get
            {
                int index = base.CurStageIndex;
                if (index == 0 || Severity < 1f)
                {
                    return index;
                }
                int melee = def.GetModExtension<PhantomFocusExtension>()?.meleeStage ?? -1;
                if (melee >= 0 && melee < def.stages.Count && PhantomFocus.IsMelee(pawn))
                {
                    return melee;
                }
                return index;
            }
        }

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
                HediffComp_PhantomProjector comp = HediffComp_PhantomProjector.For(pawn);
                return removeCheck.Set(comp == null || comp.focus != def || !JadeGauntlets.Paired(pawn));
            }
        }
    }

    public static class PhantomFocus
    {
        public const string NoneIconPath = "UI/Commands/Halt";

        private static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        private static bool? anyRangeFocus;

        // Whether any focus def can change range at all; false lets the range patch skip every pawn.
        public static bool AnyRangeFocus
        {
            get
            {
                if (anyRangeFocus == null)
                {
                    bool any = false;
                    List<HediffDef> defs = DefDatabase<HediffDef>.AllDefsListForReading;
                    for (int i = 0; i < defs.Count && !any; i++)
                    {
                        any = typeof(Hediff_PhantomFocus).IsAssignableFrom(defs[i].hediffClass)
                            && (defs[i].GetModExtension<PhantomFocusExtension>()?.rangeFactor ?? 0f) > 0f;
                    }
                    anyRangeFocus = any;
                }
                return anyRangeFocus.Value;
            }
        }

        public static string LabelFor(HediffDef def, Pawn pawn)
        {
            if (def == null)
            {
                return "PLP_Focus_None".Translate();
            }
            string melee = def.GetModExtension<PhantomFocusExtension>()?.meleeLabel;
            return melee.NullOrEmpty() || !IsMelee(pawn) ? def.label : melee;
        }

        public static bool IsMelee(Pawn pawn)
        {
            ThingWithComps weapon = pawn.equipment?.Primary;
            return weapon == null || weapon.def.IsMeleeWeapon;
        }

        public static void Update(Pawn pawn, HediffComp_PhantomProjector comp, PhantomProjection.Status status)
        {
            List<PhantomFocusOption> options = comp.Props.focusOptions;
            if (options == null)
            {
                return;
            }
            HediffDef wanted = JadeGauntlets.Paired(pawn) ? comp.focus : null;
            for (int i = 0; i < options.Count; i++)
            {
                HediffDef def = options[i].hediff;
                if (def == null)
                {
                    continue;
                }
                Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(def);
                if (def != wanted)
                {
                    if (hediff != null)
                    {
                        pawn.health.RemoveHediff(hediff);
                    }
                    continue;
                }
                if (hediff == null)
                {
                    hediff = pawn.health.AddHediff(def);
                }
                hediff.Severity = status.focusFed ? 1f : 0.5f;
            }
        }

        public static void Set(Pawn pawn, HediffComp_PhantomProjector comp, HediffDef def)
        {
            comp.focus = def;
            Update(pawn, comp, comp.RefreshStatus());
        }

        public static Gizmo Gizmo(Pawn pawn, HediffComp_PhantomProjector comp)
        {
            if (!pawn.IsColonistPlayerControlled || comp.Props.focusOptions.NullOrEmpty() || !JadeGauntlets.Paired(pawn))
            {
                return null;
            }
            return new Command_PhantomFocus(pawn, comp);
        }

        public static Texture2D Icon(string path)
        {
            if (!icons.TryGetValue(path, out Texture2D tex))
            {
                tex = ContentFinder<Texture2D>.Get(path, reportFailure: false) ?? BaseContent.BadTex;
                icons[path] = tex;
            }
            return tex;
        }
    }

    public class Command_PhantomFocus : Command_Action
    {
        private readonly Pawn pawn;
        private readonly HediffComp_PhantomProjector comp;

        public Command_PhantomFocus(Pawn pawn, HediffComp_PhantomProjector comp)
        {
            this.pawn = pawn;
            this.comp = comp;
            List<PhantomFocusOption> options = comp.Props.focusOptions;
            int current = options.FindIndex(o => o.hediff == comp.focus);
            defaultLabel = "PLP_Focus_Label".Translate(PhantomFocus.LabelFor(comp.focus, pawn));
            defaultDesc = "PLP_Focus_Desc".Translate(comp.Props.focusReserve.ToStringPercent());
            if (comp.focus != null)
            {
                defaultDesc += "\n\n" + comp.focus.description;
            }
            icon = PhantomFocus.Icon(current >= 0 ? options[current].iconPath ?? PhantomFocus.NoneIconPath : PhantomFocus.NoneIconPath);
            action = delegate
            {
                int next = current + 1;
                PhantomFocus.Set(pawn, comp, next < options.Count ? options[next].hediff : null);
            };
        }

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                List<PhantomFocusOption> options = comp.Props.focusOptions;
                yield return new FloatMenuOption("PLP_Focus_None".Translate().CapitalizeFirst(), delegate { PhantomFocus.Set(pawn, comp, null); });
                for (int i = 0; i < options.Count; i++)
                {
                    HediffDef def = options[i].hediff;
                    yield return new FloatMenuOption(PhantomFocus.LabelFor(def, pawn).CapitalizeFirst(), delegate { PhantomFocus.Set(pawn, comp, def); });
                }
            }
        }
    }
}
