using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PhantomLimbsProjectors
{
    public class Psycast_ManifestWeapon : Psycast
    {
        public ThingDef chosen;

        public Psycast_ManifestWeapon(Pawn pawn) : base(pawn)
        {
        }

        public Psycast_ManifestWeapon(Pawn pawn, AbilityDef def) : base(pawn, def)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref chosen, "phantomManifestChoice");
        }

        public override IEnumerable<Command> GetGizmos()
        {
            if (!ModLister.RoyaltyInstalled)
            {
                yield break;
            }
            if (gizmo == null)
            {
                gizmo = new Command_ManifestPsycast(this, pawn);
            }
            yield return gizmo;
        }
    }

    public class Command_ManifestPsycast : Command_Psycast
    {
        private readonly Psycast_ManifestWeapon manifest;

        public Command_ManifestPsycast(Psycast_ManifestWeapon ability, Pawn pawn) : base(ability, pawn)
        {
            manifest = ability;
        }

        private bool HasMenu => (manifest.CompOfType<CompAbilityEffect_ManifestWeapon>()?.AllTiers().Count ?? 0) >= 2;

        protected override GizmoResult GizmoOnGUIInt(Rect butRect, GizmoRenderParms parms)
        {
            GizmoResult result = base.GizmoOnGUIInt(butRect, parms);
            if (!parms.shrunk && HasMenu)
            {
                float y = butRect.y + 3f;
                string topRight = TopRightLabel;
                if (!topRight.NullOrEmpty())
                {
                    GameFont font = Text.Font;
                    Text.Font = GameFont.Tiny;
                    y += Text.CalcSize(topRight).y + 1f;
                    Text.Font = font;
                }
                GUI.DrawTexture(new Rect(butRect.xMax - 19f, y, 16f, 16f), TexButton.ReorderDown);
            }
            return result;
        }

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                CompAbilityEffect_ManifestWeapon comp = manifest.CompOfType<CompAbilityEffect_ManifestWeapon>();
                if (comp == null)
                {
                    yield break;
                }
                List<PsylinkTier> tiers = comp.AllTiers();
                if (tiers.Count < 2)
                {
                    yield break;
                }
                ThingDef current = comp.WeaponFor(manifest.pawn);
                for (int i = 0; i < tiers.Count; i++)
                {
                    ThingDef def = tiers[i].def;
                    string locked = comp.LockedReason(manifest.pawn, tiers[i]);
                    if (locked != null)
                    {
                        yield return new FloatMenuOption(locked, null, def);
                        continue;
                    }
                    string label = def == current
                        ? "PLP_Manifest_PickCurrent".Translate(def.LabelCap).Resolve()
                        : def.LabelCap.Resolve();
                    yield return new FloatMenuOption(label, delegate
                    {
                        manifest.chosen = def;
                    }, def);
                }
            }
        }
    }
}
