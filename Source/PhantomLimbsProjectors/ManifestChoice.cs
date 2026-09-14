using System.Collections.Generic;
using RimWorld;
using Verse;

namespace PhantomLimbsProjectors
{
    // ---------------------------------------------------------------------------------------
    // Picking which tier of a manifested weapon to call up. A psylink opens tiers rather than
    // replacing them: a level 5 Projector still knows the level 1 and level 3 finger guns, and
    // the short one is the better tool at times. Right-clicking the gizmo lists everything their
    // psylink has reached; left-clicking manifests whatever is picked, the top tier until they
    // pick otherwise. With only one tier open there is nothing to list and the gizmo behaves as
    // it always did.
    //
    // The choice lives on the ability, not the pawn, so each manifest ability keeps its own.
    // Set as abilityClass on the manifest abilities in Abilities_Gauntlets.xml; it has to derive
    // from Psycast, since Verb_CastPsycast casts to that type every frame while targeting.
    // ---------------------------------------------------------------------------------------
    public class Psycast_ManifestWeapon : Psycast
    {
        // The tier the player picked, or null to follow psylink level.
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

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                CompAbilityEffect_ManifestWeapon comp = manifest.CompOfType<CompAbilityEffect_ManifestWeapon>();
                if (comp == null)
                {
                    yield break;
                }
                List<ThingDef> available = comp.AvailableFor(manifest.pawn);
                if (available.Count < 2)
                {
                    yield break;
                }
                ThingDef current = comp.WeaponFor(manifest.pawn);
                for (int i = 0; i < available.Count; i++)
                {
                    ThingDef def = available[i];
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
