using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace PhantomLimbsPhantoms
{
    public class RaidLayoutDef : Def
    {
        public IntVec2 size;
        public IntVec2 phantomCell;
        public IntVec2 thrumboCell;
        public IntVec2 pitGateCell;
        public List<string> burrowCells = new List<string>();
        public List<string> guestCells = new List<string>();
        public List<string> corpseCells = new List<string>();
        public List<string> beasts = new List<string>();
        public List<RaidFloor> floors = new List<RaidFloor>();
        public string roofCells = "";
        public List<RaidZone> zones = new List<RaidZone>();
        public List<string> buildings = new List<string>();
        public List<string> items = new List<string>();
        public List<string> crops = new List<string>();
        public List<string> filth = new List<string>();
    }

    public class RaidFloor
    {
        public TerrainDef terrain;
        public string cells = "";
    }

    public class RaidZone
    {
        public bool growing = true;
        public ThingDef plant;
        public string cells = "";
    }

    public class ScenPart_TheRaid : ScenPart
    {
        public RaidLayoutDef layout;
        public HediffDef projector;
        public int psylinkLevel = 1;
        public List<string> thrumboKinds = new List<string>();
        public List<string> roomCorpseKinds = new List<string>();
        public PawnKindDef guestKind;
        public FloatRange burrowPoints = new FloatRange(200f, 300f);
        public IntRange burrowEmergeDelay = new IntRange(3000, 6000);
        public IntRange burrowSpawnDelay = new IntRange(300, 600);
        public float beastClearRadius = 10f;

        public IntRange firstBurrowEmergeDelay = new IntRange(250, 1000);

        public float burrowMtbDays = 4f;
        public float firstBurrowDay = 3f;
        public float burrowPointsFactor = 0.6f;
        public List<RaidStorytellerFactor> storytellerFactors = new List<RaidStorytellerFactor>();

        private List<Pawn> guests = new List<Pawn>();
        private IntVec3 guestPoint = IntVec3.Invalid;
        private bool guestsJoined;

        public static ScenPart_TheRaid Current => Find.Scenario?.AllParts.OfType<ScenPart_TheRaid>().FirstOrDefault();

        public void Notify_FleshbeastKilledByPlayer()
        {
            if (guestsJoined)
            {
                return;
            }
            guestsJoined = true;
            List<Pawn> joining = guests.Where(g => g != null && !g.Dead && !g.Destroyed && g.Faction != Faction.OfPlayer).ToList();
            guests.Clear();
            if (joining.Count == 0)
            {
                return;
            }
            foreach (Pawn g in joining)
            {
                g.SetFaction(Faction.OfPlayer);
            }
            Find.LetterStack.ReceiveLetter("PLPH_Raid_JoinLabel".Translate(), "PLPH_Raid_JoinText".Translate(joining.Count),
                LetterDefOf.PositiveEvent, new LookTargets(joining));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref layout, "layout");
            Scribe_Defs.Look(ref projector, "projector");
            Scribe_Values.Look(ref psylinkLevel, "psylinkLevel", 1);
            Scribe_Collections.Look(ref thrumboKinds, "thrumboKinds", LookMode.Value);
            Scribe_Collections.Look(ref guests, "guests", LookMode.Reference);
            Scribe_Values.Look(ref guestPoint, "guestPoint", IntVec3.Invalid);
            Scribe_Values.Look(ref guestsJoined, "guestsJoined");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                guests ??= new List<Pawn>();
                guests.RemoveAll(g => g == null);
            }
            Scribe_Defs.Look(ref guestKind, "guestKind");
        }

        public override void Notify_PawnGenerated(Pawn pawn, PawnGenerationContext context, bool redressed)
        {
            if (context != PawnGenerationContext.PlayerStarter || pawn.RaceProps == null || !pawn.RaceProps.Humanlike)
            {
                return;
            }
            if (psylinkLevel > 0 && !pawn.HasPsylink)
            {
                pawn.ChangePsylinkLevel(psylinkLevel, sendLetter: false);
            }
            BodyPartRecord brain = pawn.health.hediffSet.GetBrain();
            if (projector != null && brain != null && !pawn.health.hediffSet.HasHediff(projector))
            {
                pawn.health.AddHediff(projector, brain);
            }
        }

        public override void GenerateIntoMap(Map map)
        {
            if (Find.GameInitData == null || layout == null || layout.size.x <= 0)
            {
                return;
            }
            int w = layout.size.x, h = layout.size.z;
            int minX = Mathf(map.Center.x - w / 2, 3, map.Size.x - w - 3);
            int minZ = Mathf(map.Center.z - h / 2, 3, map.Size.z - h - 3);
            CellRect rect = new CellRect(minX, minZ, w, h);
            IntVec3 At(IntVec2 c) => new IntVec3(minX + c.x, 0, minZ + c.z);
            IntVec3 Parse(string s)
            {
                string[] p = s.Split(',');
                return new IntVec3(minX + int.Parse(p[0]), 0, minZ + int.Parse(p[1]));
            }
            IEnumerable<IntVec3> Cells(string list) => (list ?? "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Select(Parse);

            Clear(map, rect);

            foreach (RaidFloor floor in layout.floors)
            {
                if (floor.terrain == null)
                {
                    continue;
                }
                foreach (IntVec3 c in Cells(floor.cells))
                {
                    map.terrainGrid.SetTerrain(c, floor.terrain);
                }
            }
            foreach (IntVec3 c in Cells(layout.roofCells))
            {
                map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
            }

            foreach (string entry in layout.buildings.OrderByDescending(e => e.StartsWith("Wall|")))
            {
                string[] p = entry.Split('|');
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(p[0]);
                if (def == null)
                {
                    continue;
                }
                Thing thing = Make(def, p[1], p.Length > 5 ? p[5] : null);
                if (p.Length > 4 && p[4] == "P" && def.CanHaveFaction)
                {
                    thing.SetFactionDirect(Faction.OfPlayer);
                }
                Rot4 rot = new Rot4(int.Parse(p[3]));
                TrySpawn(thing, Parse(p[2]), map, def.rotatable ? rot : Rot4.North);
            }

            foreach (RaidZone z in layout.zones)
            {
                if (!z.growing)
                {
                    continue;
                }
                Zone_Growing zone = new Zone_Growing(map.zoneManager);
                map.zoneManager.RegisterZone(zone);
                if (z.plant != null)
                {
                    zone.SetPlantDefToGrow(z.plant);
                }
                foreach (IntVec3 c in Cells(z.cells))
                {
                    if (c.InBounds(map) && map.zoneManager.ZoneAt(c) == null && c.GetEdifice(map) == null)
                    {
                        zone.AddCell(c);
                    }
                }
                if (zone.Cells.Count == 0)
                {
                    zone.Delete();
                }
            }
            foreach (string entry in layout.crops)
            {
                string[] p = entry.Split('|');
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(p[0]);
                IntVec3 c = Parse(p[1]);
                if (def == null || !c.InBounds(map) || c.GetPlant(map) != null || c.GetEdifice(map) != null)
                {
                    continue;
                }
                Plant plant = (Plant)ThingMaker.MakeThing(def);
                plant.Growth = float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float g) ? g : 0.2f;
                GenSpawn.Spawn(plant, c, map);
            }

            foreach (string entry in layout.items)
            {
                string[] p = entry.Split('|');
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(p[0]);
                if (def == null)
                {
                    continue;
                }
                Thing thing = Make(def, p[1], p.Length > 4 ? p[4] : null);
                thing.stackCount = System.Math.Max(1, System.Math.Min(int.TryParse(p[3], out int n) ? n : 1, def.stackLimit));
                GenPlace.TryPlaceThing(thing, Parse(p[2]), map, ThingPlaceMode.Near);
            }

            foreach (string entry in layout.filth)
            {
                string[] p = entry.Split('|');
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(p[0]);
                IntVec3 c = Parse(p[1]);
                if (def != null && c.InBounds(map))
                {
                    FilthMaker.TryMakeFilth(c, map, def, int.TryParse(p[2], out int n) ? n : 1);
                }
            }

            MapGenerator.UsedRects.Add(rect);

            IntVec3 pawnCell = At(layout.phantomCell);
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

            SpawnThrumbo(map, At(layout.thrumboCell));
            SpawnRoomCorpses(map, pawnCell, At(layout.thrumboCell));
            Faction guests = GuestFaction();
            SpawnCorpses(map, guests, layout.corpseCells.Select(Parse));
            SpawnGuests(map, guests, layout.guestCells.Select(Parse).ToList());
            SpawnPits(map, Parse, At(layout.pitGateCell));

            stampRect = rect;
            stampOrigin = new IntVec3(minX, 0, minZ);
            phantomCell = pawnCell;
            stamped = new HashSet<Thing>();
            foreach (IntVec3 c in rect.ExpandedBy(2).ClipInsideMap(map))
            {
                stamped.AddRange(map.thingGrid.ThingsListAtFast(c));
            }
        }

        private CellRect stampRect;
        private IntVec3 stampOrigin;
        private IntVec3 phantomCell;
        private HashSet<Thing> stamped;

        public override void PostMapGenerate(Map map)
        {
            if (stamped == null)
            {
                return;
            }
            foreach (IntVec3 c in stampRect.ExpandedBy(2).ClipInsideMap(map))
            {
                List<Thing> list = map.thingGrid.ThingsListAtFast(c);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Thing t = list[i];
                    if (t is Pawn || stamped.Contains(t) || !t.Spawned)
                    {
                        continue;
                    }
                    if (t.def.destroyable)
                    {
                        t.Destroy(DestroyMode.Vanish);
                    }
                    else
                    {
                        t.DeSpawn(DestroyMode.Vanish);
                    }
                }
            }
            SpawnBeasts(map);
            stamped = null;
        }

        private static HashSet<IntVec3> RoomCells(Map map, IntVec3 start)
        {
            HashSet<IntVec3> seen = new HashSet<IntVec3> { start };
            Queue<IntVec3> open = new Queue<IntVec3>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                IntVec3 c = open.Dequeue();
                foreach (IntVec3 d in GenAdj.CardinalDirections)
                {
                    IntVec3 n = c + d;
                    if (!n.InBounds(map) || seen.Contains(n))
                    {
                        continue;
                    }
                    Building edifice = n.GetEdifice(map);
                    if (edifice != null && (edifice.def.passability == Traversability.Impassable || edifice is Building_Door))
                    {
                        continue;
                    }
                    seen.Add(n);
                    if (seen.Count > 600)
                    {
                        return new HashSet<IntVec3>();
                    }
                    open.Enqueue(n);
                }
            }
            return seen;
        }

        private static Thing Make(ThingDef def, string stuffName, string quality)
        {
            ThingDef stuff = stuffName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(stuffName);
            if (def.MadeFromStuff && (stuff == null || !stuff.stuffProps.CanMake(def)))
            {
                stuff = GenStuff.DefaultStuffFor(def);
            }
            Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? stuff : null);
            if (!quality.NullOrEmpty() && System.Enum.TryParse(quality, out QualityCategory q))
            {
                thing.TryGetComp<CompQuality>()?.SetQuality(q, ArtGenerationContext.Colony);
            }
            return thing;
        }

        private static void TrySpawn(Thing thing, IntVec3 pos, Map map, Rot4 rot)
        {
            CellRect occupied = GenAdj.OccupiedRect(pos, rot, thing.def.size);
            if (!occupied.InBounds(map))
            {
                return;
            }
            GenSpawn.Spawn(thing, pos, map, rot, WipeMode.Vanish);
            thing.TryGetComp<CompRefuelable>()?.Refuel(thing.TryGetComp<CompRefuelable>().Props.fuelCapacity);
        }

        private void SpawnThrumbo(Map map, IntVec3 cell)
        {
            PawnKindDef kind = thrumboKinds?.Select(n => DefDatabase<PawnKindDef>.GetNamedSilentFail(n)).FirstOrDefault(k => k != null);
            if (kind == null)
            {
                return;
            }
            Pawn thrumbo = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, PawnGenerationContext.NonPlayer, fixedBiologicalAge: kind.RaceProps.lifeStageAges.Last().minAge + 5f));
            GenSpawn.Spawn(thrumbo, cell, map);
            thrumbo.Kill(null);
        }

        private void SpawnRoomCorpses(Map map, IntVec3 pawnCell, IntVec3 thrumboCell)
        {
            List<IntVec3> room = RoomCells(map, pawnCell).Where(c => c.Standable(map) && c.GetFirstItem(map) == null && c.GetFirstPawn(map) == null).ToList();
            foreach (string name in roomCorpseKinds)
            {
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(name);
                if (kind == null)
                {
                    continue;
                }
                List<IntVec3> spots = room.Where(c => !c.InHorDistOf(thrumboCell, 2.5f) && !c.InHorDistOf(pawnCell, 1.5f)).ToList();
                if (spots.Count == 0)
                {
                    spots = room;
                }
                if (spots.Count == 0)
                {
                    return;
                }
                IntVec3 cell = spots.RandomElement();
                room.Remove(cell);
                Pawn animal = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, PawnGenerationContext.NonPlayer, fixedBiologicalAge: kind.RaceProps.lifeStageAges.Last().minAge + 1f));
                GenSpawn.Spawn(animal, cell, map);
                animal.Kill(null);
            }
        }

        private static Faction GuestFaction()
        {
            List<Faction> all = Find.FactionManager.AllFactionsListForReading;
            Faction f = all.Where(x => !x.IsPlayer && !x.Hidden && !x.defeated && x.def.humanlikeFaction && x.def.techLevel == TechLevel.Neolithic && !x.HostileTo(Faction.OfPlayer)).RandomElementWithFallback()
                ?? all.Where(x => !x.IsPlayer && !x.Hidden && !x.defeated && x.def.humanlikeFaction && !x.def.permanentEnemy && x.def.techLevel == TechLevel.Neolithic).RandomElementWithFallback()
                ?? all.Where(x => !x.IsPlayer && !x.Hidden && !x.defeated && x.def.humanlikeFaction && !x.def.permanentEnemy).RandomElementWithFallback();
            if (f != null && f.HostileTo(Faction.OfPlayer))
            {
                f.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Neutral, canSendHostilityLetter: false);
            }
            return f;
        }

        private PawnKindDef GuestKind(Faction faction)
        {
            return guestKind ?? faction?.def.basicMemberKind ?? PawnKindDefOf.Villager;
        }

        private void SpawnCorpses(Map map, Faction faction, IEnumerable<IntVec3> cells)
        {
            foreach (IntVec3 cell in cells)
            {
                Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(GuestKind(faction), faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                GenSpawn.Spawn(pawn, cell, map);
                HealthUtility.DamageUntilDead(pawn);
                if (!pawn.Dead)
                {
                    pawn.Kill(null);
                }
            }
        }

        private void SpawnGuests(Map map, Faction faction, List<IntVec3> cells)
        {
            if (faction == null || cells.Count == 0)
            {
                return;
            }
            List<Pawn> pawns = new List<Pawn>();
            foreach (IntVec3 cell in cells)
            {
                Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(GuestKind(faction), faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
                GenPlace.TryPlaceThing(pawn, cell, map, ThingPlaceMode.Near);
                pawns.Add(pawn);
            }
            IntVec3 center = cells[cells.Count / 2];
            LordMaker.MakeNewLord(faction, new LordJob_DefendPoint(center, 5f, 12f), map, pawns);
            guests = pawns;
            guestPoint = center;
        }

        public override void Tick()
        {
            int ticks = Find.TickManager.TicksGame;
            if (ticks % 250 != 0 || !ModsConfig.AnomalyActive)
            {
                return;
            }
            Map home = Find.Maps.FirstOrDefault(m => m.IsPlayerHome && !m.IsPocketMap);
            if (home == null)
            {
                return;
            }
            if (ticks % 2500 == 0)
            {
                TryBurrow(home, ticks);
            }
        }

        private void TryBurrow(Map map, int ticks)
        {
            float threat = Find.Storyteller?.difficulty?.threatScale ?? 1f;
            if (threat <= 0f || ticks < firstBurrowDay * GenDate.TicksPerDay)
            {
                return;
            }
            StorytellerDef teller = Find.Storyteller?.def;
            float factor = storytellerFactors.FirstOrDefault(f => f.storyteller == teller)?.factor ?? 1f;
            float mtb = burrowMtbDays * factor / threat;
            if (mtb <= 0f || !Rand.MTBEventOccurs(mtb, GenDate.TicksPerDay, 2500f))
            {
                return;
            }
            IntVec3 center = guestPoint.IsValid ? guestPoint : map.Center;
            if (!CellFinder.TryFindRandomCellNear(center, map, 40, c => c.Standable(map) && !c.Roofed(map) && !c.Fogged(map)
                && c.GetEdifice(map) == null && !c.InHorDistOf(center, 8f) && GenRadial.RadialCellsAround(c, 2f, true).All(n => n.InBounds(map) && n.GetEdifice(map) == null),
                out IntVec3 cell))
            {
                return;
            }
            float points = StorytellerUtility.DefaultThreatPointsNow(map) * burrowPointsFactor;
            Thing spawner = FleshbeastUtility.SpawnFleshbeastsFromPitBurrowEmergence(cell, map, points, burrowEmergeDelay, burrowSpawnDelay);
            if (spawner != null)
            {
                Find.LetterStack.ReceiveLetter("PLPH_Raid_BurrowLabel".Translate(), "PLPH_Raid_BurrowText".Translate(), LetterDefOf.ThreatBig, spawner);
            }
        }

        private void SpawnBeasts(Map map)
        {
            if (!ModsConfig.AnomalyActive)
            {
                return;
            }
            HashSet<IntVec3> room = RoomCells(map, phantomCell);
            List<Pawn> beasts = new List<Pawn>();
            foreach (string entry in layout.beasts)
            {
                string[] p = entry.Split('|');
                string[] xz = p[1].Split(',');
                IntVec3 cell = stampOrigin + new IntVec3(int.Parse(xz[0]), 0, int.Parse(xz[1]));
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(p[0]);
                if (kind == null || room.Contains(cell) || cell.InHorDistOf(phantomCell, beastClearRadius))
                {
                    continue;
                }
                if (!CellFinder.TryFindRandomCellNear(cell, map, 3, c => c.Standable(map) && !room.Contains(c)
                    && !c.InHorDistOf(phantomCell, beastClearRadius), out IntVec3 spot))
                {
                    continue;
                }
                Pawn beast = PawnGenerator.GeneratePawn(kind, Faction.OfEntities);
                GenSpawn.Spawn(beast, spot, map);
                beasts.Add(beast);
            }
            if (beasts.Count > 0)
            {
                LordMaker.MakeNewLord(Faction.OfEntities, new LordJob_FleshbeastAssault(), map, beasts);
            }
        }

        private void SpawnPits(Map map, System.Func<string, IntVec3> parse, IntVec3 gateCell)
        {
            if (!ModsConfig.AnomalyActive)
            {
                return;
            }
            for (int i = 0; i < layout.burrowCells.Count; i++)
            {
                FleshbeastUtility.SpawnFleshbeastsFromPitBurrowEmergence(parse(layout.burrowCells[i]), map, burrowPoints.RandomInRange,
                    i == 0 ? firstBurrowEmergeDelay : burrowEmergeDelay, burrowSpawnDelay);
            }
            if (ThingDefOf.PitGateSpawner != null && gateCell.InBounds(map))
            {
                BuildingGroundSpawner spawner = (BuildingGroundSpawner)ThingMaker.MakeThing(ThingDefOf.PitGateSpawner);
                (spawner.ThingToSpawn as PitGate)?.SetFaction(Faction.OfEntities);
                GenSpawn.Spawn(spawner, gateCell, map, WipeMode.Vanish);
            }
        }

        private static void Clear(Map map, CellRect rect)
        {
            foreach (IntVec3 cell in rect.ExpandedBy(2).ClipInsideMap(map))
            {
                List<Thing> list = cell.GetThingList(map);
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i].def.destroyable && !(list[i] is Pawn))
                    {
                        list[i].Destroy(DestroyMode.Vanish);
                    }
                }
                TerrainDef terrain = cell.GetTerrain(map);
                if (terrain == null || !terrain.affordances.Contains(TerrainAffordanceDefOf.Heavy))
                {
                    map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                }
                map.roofGrid.SetRoof(cell, null);
            }
        }

        private static int Mathf(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        public override int GetHashCode() => base.GetHashCode() ^ (layout?.shortHash ?? 0);
    }

    [HarmonyLib.HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Kill_RaidFleshbeast
    {
        public static void Postfix(Pawn __instance, DamageInfo? dinfo)
        {
            if (!__instance.Dead || !ModsConfig.AnomalyActive || __instance.kindDef == null || !__instance.kindDef.IsFleshBeast())
            {
                return;
            }
            Thing killer = dinfo?.Instigator;
            if (killer == null || killer.Faction != Faction.OfPlayer)
            {
                return;
            }
            ScenPart_TheRaid.Current?.Notify_FleshbeastKilledByPlayer();
        }
    }

    public class RaidStorytellerFactor
    {
        public StorytellerDef storyteller;
        public float factor = 1f;
    }

    public class ScenPart_ColdTile : ScenPart_ForcedMap
    {
        public float maxTemperature = 0f;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref maxTemperature, "maxTemperature", 0f);
        }

        public override void DoEditInterface(Listing_ScenEdit listing)
        {
        }

        public override void PostWorldGenerate()
        {
            PlanetTile tile = TileFinder.RandomSettlementTileFor(Faction.OfPlayer, mustBeAutoChoosable: true,
                t => Find.WorldGrid[t].temperature <= maxTemperature);
            if (!tile.Valid)
            {
                tile = TileFinder.RandomStartingTile();
            }
            Find.GameInitData.startingTile = tile;
            Find.GameInitData.mapGeneratorDef = null;
        }
    }
}
