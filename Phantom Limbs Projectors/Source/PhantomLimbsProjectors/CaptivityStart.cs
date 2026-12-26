using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace PhantomLimbsProjectors
{
    public class CaptivityLayoutKey
    {
        public string symbol;
        public TerrainDef terrain;
        public ThingDef thing;
        public ThingDef stuff;
        public Rot4 rot = Rot4.North;
        public bool conduit;
        public bool roofed = true;
    }

    public class CaptivityLayoutThing
    {
        public ThingDef def;
        public string stuff;
        public IntVec2 cell;
        public Rot4 rot = Rot4.North;
        public int count = 1;
    }

    public class CaptivityLayoutAnimal
    {
        public PawnKindDef kind;
        public IntVec2 cell;
        public int count = 1;
        public List<HediffDef> brainHediffs = new List<HediffDef>();
    }

    public class CaptivityLayoutDef : Def
    {
        public List<string> rows = new List<string>();
        public List<CaptivityLayoutKey> key = new List<CaptivityLayoutKey>();
        public List<CaptivityLayoutThing> things = new List<CaptivityLayoutThing>();
        public TerrainDef outsideTerrain;
        public RoofDef roof;

        public IntVec2 pawnCell;

        public IntVec2 captorCell;
        public float captorWanderRadius = 3f;
        public PawnKindDef captorKind;
        public List<FactionDef> captorFactions = new List<FactionDef>();
        public List<ThingDef> captorApparel = new List<ThingDef>();
        public bool captorUnarmed = true;
        public ThingDef captorWeapon;
        public List<CaptivityLayoutAnimal> animals = new List<CaptivityLayoutAnimal>();

        public int Width => rows.Count == 0 ? 0 : rows[0].Length;
        public int Height => rows.Count;

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string e in base.ConfigErrors())
            {
                yield return e;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Length != Width)
                {
                    yield return "row " + i + " has length " + rows[i].Length + ", expected " + Width;
                }
            }
        }
    }

    public class ScenPart_CaptivityStart : ScenPart
    {
        public CaptivityLayoutDef layout;
        public HediffDef projector;
        public HediffDef gauntlet;
        public int gauntletCount = 2;
        public int psylinkLevel = 1;
        public List<string> names = new List<string>();
        public float nameChance = 0.8f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref layout, "layout");
            Scribe_Defs.Look(ref projector, "projector");
            Scribe_Defs.Look(ref gauntlet, "gauntlet");
            Scribe_Values.Look(ref gauntletCount, "gauntletCount", 2);
            Scribe_Values.Look(ref psylinkLevel, "psylinkLevel", 1);
            Scribe_Collections.Look(ref names, "names", LookMode.Value);
            Scribe_Values.Look(ref nameChance, "nameChance", 0.8f);
        }

        public override void Notify_PawnGenerated(Pawn pawn, PawnGenerationContext context, bool redressed)
        {
            if (context != PawnGenerationContext.PlayerStarter || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                return;
            }
            ApplyName(pawn);
            HediffSet set = pawn.health.hediffSet;
            if (psylinkLevel > 0 && !pawn.HasPsylink)
            {
                pawn.ChangePsylinkLevel(psylinkLevel, sendLetter: false);
            }
            if (projector != null && !set.HasHediff(projector))
            {
                BodyPartRecord brain = set.GetBrain();
                if (brain != null)
                {
                    pawn.health.AddHediff(projector, brain);
                }
            }
            if (gauntlet != null)
            {
                int have = set.hediffs.Count(h => h.def == gauntlet);
                List<BodyPartRecord> hands = set.GetNotMissingParts().Where(p => p.def == BodyPartDefOf.Hand && !set.hediffs.Any(h => h.Part == p && h.def == gauntlet)).ToList();
                for (int i = 0; i < hands.Count && have < gauntletCount; i++, have++)
                {
                    pawn.health.AddHediff(gauntlet, hands[i]);
                }
                JadeGauntlets.Update(pawn);
            }
        }

        private void ApplyName(Pawn pawn)
        {
            if (names.NullOrEmpty() || !(pawn.Name is NameTriple n) || !Rand.Chance(nameChance))
            {
                return;
            }
            string pick = names.RandomElement();
            string first = n.First;
            string last = n.Last;
            string nick = n.Nick;
            if (first.NullOrEmpty() && last.NullOrEmpty())
            {
                if (Rand.Bool) { first = pick; last = nick; } else { first = nick; last = pick; }
                nick = first;
            }
            else if (Rand.Bool)
            {
                if (nick == first) nick = pick;
                first = pick;
            }
            else
            {
                if (nick == last) nick = pick;
                last = pick;
            }
            pawn.Name = new NameTriple(first, nick, last);
        }

        public override void GenerateIntoMap(Map map)
        {
            if (Find.GameInitData == null || layout == null || layout.Width == 0)
            {
                return;
            }

            IntVec3 center = MapGenerator.PlayerStartSpotValid ? MapGenerator.PlayerStartSpot : map.Center;
            int w = layout.Width;
            int h = layout.Height;
            int minX = Clamp(center.x - w / 2, 3, map.Size.x - w - 3);
            int minZ = Clamp(center.z - h / 2, 3, map.Size.z - h - 3);
            CellRect rect = new CellRect(minX, minZ, w, h);

            Clear(map, rect);

            Faction captorFaction = FindCaptorFaction();
            Dictionary<char, CaptivityLayoutKey> keys = new Dictionary<char, CaptivityLayoutKey>();
            foreach (CaptivityLayoutKey k in layout.key)
            {
                if (!k.symbol.NullOrEmpty())
                {
                    keys[k.symbol[0]] = k;
                }
            }

            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    IntVec3 cell = ToMap(rect, c, r);
                    bool hasKey = keys.TryGetValue(layout.rows[r][c], out CaptivityLayoutKey k);
                    if (hasKey && k.terrain != null)
                    {
                        map.terrainGrid.SetTerrain(cell, k.terrain);
                    }
                    map.roofGrid.SetRoof(cell, hasKey && k.roofed ? (layout.roof ?? RoofDefOf.RoofConstructed) : null);
                }
            }

            ThingDef conduitDef = DefDatabase<ThingDef>.GetNamedSilentFail("HiddenConduit") ?? ThingDefOf.PowerConduit;
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    if (keys.TryGetValue(layout.rows[r][c], out CaptivityLayoutKey k) && k.conduit)
                    {
                        Place(map, conduitDef, null, ToMap(rect, c, r), Rot4.North, captorFaction);
                    }
                }
            }
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    if (keys.TryGetValue(layout.rows[r][c], out CaptivityLayoutKey k) && k.thing != null)
                    {
                        Place(map, k.thing, k.stuff, ToMap(rect, c, r), k.rot, captorFaction);
                    }
                }
            }
            foreach (CaptivityLayoutThing t in layout.things)
            {
                if (t.def == null)
                {
                    continue;
                }
                IntVec3 topLeft = ToMap(rect, t.cell.x, t.cell.z);
                IntVec3 pos = AnchorFor(t.def, t.rot, topLeft);
                ThingDef stuff = t.stuff.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(t.stuff);
                Thing spawned = Place(map, t.def, stuff, pos, t.rot, captorFaction);
                if (spawned != null && t.count > 1 && spawned.def.stackLimit > 1)
                {
                    spawned.stackCount = System.Math.Min(t.count, spawned.def.stackLimit);
                }
            }

            MapGenerator.UsedRects.Add(rect);

            IntVec3 pawnCell = ToMap(rect, layout.pawnCell.x, layout.pawnCell.z);
            List<Thing> startingThings = new List<Thing>();
            foreach (ScenPart part in Find.Scenario.AllParts)
            {
                startingThings.AddRange(part.PlayerStartingThings());
            }
            foreach (Pawn pawn in Find.GameInitData.startingAndOptionalPawns)
            {
                foreach (ThingDefCount item in Find.GameInitData.startingPossessions[pawn])
                {
                    startingThings.Add(StartingPawnUtility.GenerateStartingPossession(item));
                }
                GenPlace.TryPlaceThing(pawn, pawnCell, map, ThingPlaceMode.Near);
            }
            foreach (Thing thing in startingThings)
            {
                if (thing.def.CanHaveFaction)
                {
                    thing.SetFactionDirect(Faction.OfPlayer);
                }
                GenPlace.TryPlaceThing(thing, pawnCell, map, ThingPlaceMode.Near);
            }
            MapGenerator.PlayerStartSpot = pawnCell;
            MapGenerator.rootsToUnfog.Add(pawnCell);

            SpawnCaptor(map, rect, captorFaction);
            SpawnAnimals(map, rect);
        }

        private void SpawnAnimals(Map map, CellRect rect)
        {
            foreach (CaptivityLayoutAnimal a in layout.animals)
            {
                if (a.kind == null)
                {
                    continue;
                }
                IntVec3 cell = ToMap(rect, a.cell.x, a.cell.z);
                for (int i = 0; i < a.count; i++)
                {
                    Pawn animal = PawnGenerator.GeneratePawn(a.kind);
                    BodyPartRecord brain = animal.health.hediffSet.GetBrain();
                    foreach (HediffDef h in a.brainHediffs)
                    {
                        if (h != null && brain != null && !animal.health.hediffSet.HasHediff(h))
                        {
                            animal.health.AddHediff(h, brain);
                        }
                    }
                    GenSpawn.Spawn(animal, cell, map);
                }
            }
        }

        private void SpawnCaptor(Map map, CellRect rect, Faction faction)
        {
            if (faction == null)
            {
                Log.Warning("[PLP] No hostile humanlike faction for the captor.");
                return;
            }
            PawnKindDef kind = layout.captorKind ?? faction.def.basicMemberKind ?? CombatKindFor(faction);
            if (kind == null)
            {
                Log.Warning("[PLP] No pawn kind for the captor in faction " + faction.def.defName + ".");
                return;
            }
            Pawn captor = PawnGenerator.GeneratePawn(kind, faction);
            if (layout.captorUnarmed || layout.captorWeapon != null)
            {
                captor.equipment?.DestroyAllEquipment();
            }
            if (layout.captorWeapon != null && captor.equipment != null)
            {
                ThingDef w = layout.captorWeapon;
                captor.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(w, w.MadeFromStuff ? GenStuff.DefaultStuffFor(w) : null));
            }
            captor.inventory?.DestroyAll();
            foreach (ThingDef def in layout.captorApparel)
            {
                if (def == null || !def.IsApparel)
                {
                    continue;
                }
                foreach (Apparel worn in captor.apparel.WornApparel.ToList())
                {
                    if (!ApparelUtility.CanWearTogether(worn.def, def, captor.RaceProps.body))
                    {
                        captor.apparel.Remove(worn);
                        worn.Destroy();
                    }
                }
                Apparel ap = (Apparel)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                captor.apparel.Wear(ap, dropReplacedApparel: false);
            }
            IntVec3 cell = ToMap(rect, layout.captorCell.x, layout.captorCell.z);
            GenPlace.TryPlaceThing(captor, cell, map, ThingPlaceMode.Near);
            LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(cell, layout.captorWanderRadius), map, new List<Pawn> { captor });
            MapComponent_Captor hold = map.GetComponent<MapComponent_Captor>();
            if (hold != null)
            {
                hold.captor = captor;
            }
            if (Prefs.DevMode)
            {
                Log.Message("[PLP] Captor " + captor.LabelShort + " (" + faction.Name + ") spawned at " + captor.Position + ".");
            }
        }

        private static PawnKindDef CombatKindFor(Faction faction)
        {
            if (faction.def.pawnGroupMakers == null)
            {
                return null;
            }
            return faction.def.pawnGroupMakers
                .Where(g => g.kindDef == PawnGroupKindDefOf.Combat && g.options != null)
                .SelectMany(g => g.options)
                .Where(o => o.kind != null && o.kind.RaceProps.Humanlike)
                .OrderByDescending(o => o.selectionWeight)
                .Select(o => o.kind)
                .FirstOrDefault();
        }

        private Faction FindCaptorFaction()
        {
            foreach (FactionDef def in layout.captorFactions)
            {
                Faction f = Find.FactionManager.AllFactions.FirstOrDefault(x => x.def == def && !x.defeated && x.HostileTo(Faction.OfPlayer));
                if (f != null)
                {
                    return f;
                }
            }
            Faction pirate = Find.FactionManager.AllFactions
                .Where(x => x.def.permanentEnemy && x.def.humanlikeFaction && !x.Hidden && !x.defeated && x.HostileTo(Faction.OfPlayer))
                .RandomElementWithFallback();
            return pirate ?? Find.FactionManager.RandomEnemyFaction(allowHidden: false, allowDefeated: false, allowNonHumanlike: false);
        }

        private static void Clear(Map map, CellRect rect)
        {
            CellRect outer = rect.ExpandedBy(2).ClipInsideMap(map);
            foreach (IntVec3 cell in outer)
            {
                List<Thing> list = cell.GetThingList(map);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Thing t = list[i];
                    if (t.def.destroyable)
                    {
                        t.Destroy(DestroyMode.Vanish);
                    }
                }
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain == null || !terrain.affordances.Contains(TerrainAffordanceDefOf.Heavy))
                {
                    map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                }
                if (!rect.Contains(cell))
                {
                    map.roofGrid.SetRoof(cell, null);
                }
            }
        }

        private static Thing Place(Map map, ThingDef def, ThingDef stuff, IntVec3 pos, Rot4 rot, Faction faction)
        {
            if (def.MadeFromStuff && stuff == null)
            {
                stuff = GenStuff.DefaultStuffFor(def);
            }
            Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff : null);
            if (faction != null && def.CanHaveFaction)
            {
                thing.SetFaction(faction);
            }
            Thing spawned = GenSpawn.Spawn(thing, pos, map, def.rotatable ? rot : Rot4.North, WipeMode.Vanish);
            spawned.TryGetComp<CompRefuelable>()?.Refuel(spawned.TryGetComp<CompRefuelable>().Props.fuelCapacity);
            CompPowerBattery battery = spawned.TryGetComp<CompPowerBattery>();
            battery?.AddEnergy(battery.Props.storedEnergyMax);
            return spawned;
        }

        private static IntVec3 AnchorFor(ThingDef def, Rot4 rot, IntVec3 topLeft)
        {
            Rot4 r = def.rotatable ? rot : Rot4.North;
            CellRect occ = GenAdj.OccupiedRect(topLeft, r, def.size);
            return topLeft + new IntVec3(topLeft.x - occ.minX, 0, topLeft.z - occ.maxZ);
        }

        private static IntVec3 ToMap(CellRect rect, int col, int row)
        {
            return new IntVec3(rect.minX + col, 0, rect.maxZ - row);
        }

        private static int Clamp(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode() ^ (layout?.shortHash ?? 0);
        }
    }
}
