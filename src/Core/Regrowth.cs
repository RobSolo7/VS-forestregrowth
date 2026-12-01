using System;
using System.Collections.Generic;
using System.Linq;
using ForestRegrowth.Data;

namespace ForestRegrowth.Core
{
    /// <summary>What a world column looks like from above, as far as regrowth cares.</summary>
    public struct Column
    {
        /// <summary>False if the chunk isn't loaded: nothing is read or changed there.</summary>
        public bool Loaded;
        /// <summary>Y of the ground block (the first block below any canopy, trunks and plants).</summary>
        public int GroundY;
        /// <summary>The ground is a block seedlings grow in, and the block above is empty or grass a seedling can push aside.</summary>
        public bool GroundOk;
        /// <summary>The ground is forest floor (land that grew forest at world generation).</summary>
        public bool ForestFloor;
        /// <summary>Leaves or branches are overhead: the spot is shaded.</summary>
        public bool Canopy;
        /// <summary>Wood code of a grown tree whose trunk stands on this ground, or null.</summary>
        public string Trunk;
        /// <summary>A sapling or planted seed is already here.</summary>
        public bool Sapling;
        /// <summary>Inside a land claim (and claims are respected).</summary>
        public bool Claimed;
    }

    /// <summary>The world as regrowth sees it. The game and the offline simulation each implement it.</summary>
    public interface IForestWorld
    {
        Column Probe(int x, int z);

        /// <summary>
        /// Counts trunks and saplings within <paramref name="radius"/> blocks of a ground position
        /// (a circle), and reports whether any is within <paramref name="minSpacing"/>.
        /// </summary>
        int CountWoody(int x, int groundY, int z, int radius, int minSpacing, out bool tooClose);

        ClimateSample ClimateAt(int x, int groundY, int z);

        /// <summary>Plants a seed of the species on top of the ground block. True if it was placed.</summary>
        bool Plant(Species species, int x, int groundY, int z, PlantCause cause);
    }

    public enum PlantCause { Spread, Clearing, Burn, Resprout }

    /// <summary>Counts what happened, for /forest stats and the tests.</summary>
    public class RegrowthStats
    {
        public readonly Dictionary<PlantCause, int> Planted = new Dictionary<PlantCause, int>();
        public readonly Dictionary<string, int> Failed = new Dictionary<string, int>();
        public int SeedsThrown, ColumnsChecked;

        public int TotalPlanted => Planted.Values.Sum();
        internal void Plant(PlantCause c) { Planted.TryGetValue(c, out int n); Planted[c] = n + 1; }
        internal void Fail(string why) { Failed.TryGetValue(why, out int n); Failed[why] = n + 1; }
        public void Reset() { Planted.Clear(); Failed.Clear(); SeedsThrown = 0; ColumnsChecked = 0; }
    }

    /// <summary>
    /// The regrowth rules. Every update, random ground columns around each player are looked at.
    /// A column with a tree trunk is a parent: it throws seed at the rate set per in-game month
    /// (the sampling makes every tree in range equally likely to be picked, so the rate is per
    /// tree whatever the settings). A column of open forest floor far from any tree is a clearing,
    /// which fills slowly from seed in the soil. Burned patches near players get their own extra
    /// regrowth while they recover. A seed only becomes a sapling if the spot passes the same
    /// checks a real seedling faces: room, light, climate and suitable ground.
    /// </summary>
    public class Regrowth
    {
        public RegrowthConfig Config;
        public readonly SpeciesCatalog Catalog;
        public readonly ScarMap Scars;
        public readonly YoungTrees Young;
        public readonly RegrowthStats Stats = new RegrowthStats();
        readonly IForestWorld world;
        double nowDays, daysPerMonth = 9;
        readonly Random rng;
        int plantedThisTick;

        /// <summary>Trunks and saplings within this radius count towards crowding.</summary>
        public const int CrowdingRadius = 4;
        /// <summary>A seedling never takes root closer than this to another trunk or sapling.</summary>
        public const int MinSpacing = 2;
        /// <summary>Most trunks and saplings within <see cref="CrowdingRadius"/> before a spot is too crowded (about a mature forest's density).</summary>
        public const int MaxCrowding = 4;

        public Regrowth(RegrowthConfig config, SpeciesCatalog catalog, ScarMap scars, IForestWorld world, Random rng, YoungTrees young = null)
        {
            Config = config; Catalog = catalog; Scars = scars; this.world = world; this.rng = rng;
            Young = young ?? new YoungTrees();
        }

        /// <summary>In-game days before a tree the mod planted starts seeding.</summary>
        double SeedingAgeDays => Math.Max(0, Config.Spread.YearsUntilSeeding) * 12 * daysPerMonth;

        /// <summary>
        /// One update. <paramref name="centres"/> are the players' positions; <paramref name="dtDays"/>
        /// is in-game days since the last update.
        /// </summary>
        public void Tick(IList<(int x, int z)> centres, double nowDays, double dtDays, double daysPerMonth)
        {
            if (!Config.Enabled || centres.Count == 0 || dtDays <= 0) return;
            this.nowDays = nowDays;
            this.daysPerMonth = Math.Max(1, daysPerMonth);
            var perf = Config.Performance;
            dtDays = Math.Min(dtDays, Math.Max(0.01, perf.MaxCatchUpDays));
            double months = dtDays / Math.Max(1, daysPerMonth);
            int range = Math.Max(8, perf.ScanRange);
            int samples = Math.Max(1, perf.SamplesPerPlayer);
            double side = 2 * range + 1;
            double columnsPerSample = side * side / samples;
            plantedThisTick = 0;

            foreach (var c in centres)
            {
                for (int i = 0; i < samples && plantedThisTick < perf.MaxPlantingsPerTick; i++)
                {
                    int x = c.x + rng.Next(-range, range + 1);
                    int z = c.z + rng.Next(-range, range + 1);
                    // Where players' areas overlap, share the column between them so it isn't sampled twice as often.
                    int covering = centres.Count(o => Math.Abs(o.x - x) <= range && Math.Abs(o.z - z) <= range);
                    if (covering > 1 && rng.NextDouble() * covering >= 1) continue;
                    SampleColumn(x, z, months * columnsPerSample);
                }
            }

            if (Config.Fire.Enabled) TickScars(centres, range, nowDays, months, daysPerMonth);
            Young.Expire(nowDays, SeedingAgeDays);
        }

        /// <summary>Runs <paramref name="expected"/> trials of an event, the fractional part as a chance.</summary>
        int Trials(double expected)
        {
            if (expected <= 0) return 0;
            int n = (int)expected;
            if (rng.NextDouble() < expected - n) n++;
            return n;
        }

        void SampleColumn(int x, int z, double monthsTimesColumns)
        {
            var col = world.Probe(x, z);
            Stats.ColumnsChecked++;
            if (!col.Loaded) return;

            if (col.Trunk != null)
            {
                if (!Config.Spread.Enabled) return;
                var sp = Catalog.Get(col.Trunk);
                if (sp == null) return;
                if (Young.IsYoung(x, z, nowDays, SeedingAgeDays)) return;   // too young to bear seed
                int seeds = Trials(Config.Spread.SeedsPerTreePerMonth * sp.Traits.SeedRate * monthsTimesColumns);
                for (int s = 0; s < seeds; s++) ThrowSeed(sp, x, z);
                return;
            }

            if (Config.Clearings.Enabled && col.ForestFloor && col.GroundOk && !col.Canopy && !col.Sapling && !col.Claimed)
            {
                if (Scars.At(x, z) != null) return;   // a burn regrows on its own schedule
                if (Trials(Config.Clearings.SeedsPerBlockPerMonth * monthsTimesColumns) == 0) return;
                if (world.CountWoody(x, col.GroundY, z, Math.Max(MinSpacing, Config.Clearings.FreeRadius), MinSpacing, out _) > 0) { Stats.Fail("clearing: trees nearby"); return; }
                var climate = world.ClimateAt(x, col.GroundY, z);
                var sp = Catalog.ChooseForClimate(climate, rng, Config.Clearings.PioneerBoost);
                if (sp == null) { Stats.Fail("clearing: no tree suits the climate"); return; }
                Establish(sp, x, z, col, PlantCause.Clearing, climate, openLand: false);
            }
        }

        /// <summary>One seed from a parent tree. Public for /forest commands and tests.</summary>
        public bool ThrowSeed(Species sp, int px, int pz)
        {
            Stats.SeedsThrown++;
            var s = Config.Spread;
            var (dx, dz) = Dispersal.Offset(rng, sp.Traits.SeedDistance * s.DistanceMultiplier, s.LongDistanceShare, s.LongDistanceFactor, s.MaxDistance);
            int x = px + dx, z = pz + dz;
            var col = world.Probe(x, z);
            if (!col.Loaded) { Stats.Fail("seed: chunk not loaded"); return false; }
            if (!col.GroundOk) { Stats.Fail("seed: unsuitable ground"); return false; }
            if (col.Trunk != null || col.Sapling) { Stats.Fail("seed: landed on a tree"); return false; }
            if (col.Claimed) { Stats.Fail("seed: land claim"); return false; }
            return Establish(sp, x, z, col, PlantCause.Spread, world.ClimateAt(x, col.GroundY, z), openLand: true);
        }

        /// <summary>The checks a seedling faces: room, light, climate and (for spreading seed) whether the land grows forest at all.</summary>
        bool Establish(Species sp, int x, int z, Column col, PlantCause cause, ClimateSample climate, bool openLand, bool resprout = false)
        {
            if (plantedThisTick >= Config.Performance.MaxPlantingsPerTick) { Stats.Fail("limit per update"); return false; }

            int crowd = world.CountWoody(x, col.GroundY, z, CrowdingRadius, resprout ? 1 : MinSpacing, out bool tooClose);
            if (tooClose) { Stats.Fail("too close to a tree"); return false; }
            if (crowd >= MaxCrowding) { Stats.Fail("too crowded"); return false; }

            double chance = resprout ? 1 : Config.Spread.SeedlingSurvival;

            float survival = ClimateFit.Survival(sp.Climate, climate);
            if (survival <= 0) { Stats.Fail("wrong climate for " + sp.Wood); return false; }
            chance *= survival;

            // Resprouts feed on the old tree's roots and don't need the light a seedling does.
            if (col.Canopy && !resprout) chance *= Math.Clamp(sp.Traits.ShadeTolerance, 0, 1);

            // In full sun among grass, light-loving pioneers win; shade-adapted trees take root there half as often.
            if (!col.Canopy && !resprout && !sp.Traits.Pioneer && cause != PlantCause.Burn) chance *= 0.5;

            if (openLand)
            {
                // The world's forest map: 0 on meadow, steppe and tundra. Full chance from half density up.
                float forest = Math.Clamp(climate.Forest / 255f * 2f, 0f, 1f);
                float open = Math.Clamp(Config.Spread.OpenLandChance, 0f, 1f);
                chance *= open + (1 - open) * forest;
            }

            if (rng.NextDouble() >= chance) { Stats.Fail(col.Canopy && !resprout ? "seedling died (shade)" : "seedling died"); return false; }
            if (!world.Plant(sp, x, col.GroundY, z, cause)) { Stats.Fail("could not place"); return false; }
            Stats.Plant(cause);
            Young.Add(x, z, nowDays);
            plantedThisTick++;
            return true;
        }

        void TickScars(IList<(int x, int z)> centres, int range, double nowDays, double months, double daysPerMonth)
        {
            var fire = Config.Fire;
            double startAfter = fire.RegrowAfterMonths * daysPerMonth;
            double lifetime = fire.RecoveryYears * 12 * daysPerMonth;
            Scars.Expire(nowDays, lifetime);

            foreach (var scar in Scars.All.ToList())
            {
                if (nowDays - scar.StartDays < startAfter) continue;
                if (!centres.Any(c => Math.Abs(c.x - scar.CentreX) <= range && Math.Abs(c.z - scar.CentreZ) <= range)) continue;
                int tries = Trials(fire.SeedsPerPatchPerMonth * months);
                for (int i = 0; i < tries && plantedThisTick < Config.Performance.MaxPlantingsPerTick; i++) RegrowScar(scar);
            }
        }

        /// <summary>One regrowth attempt on a burned patch: a root sprouting, or a seedling of the burned trees or pioneers.</summary>
        public bool RegrowScar(Scar scar)
        {
            var fire = Config.Fire;

            // Burned trees of resprouting species come back from the roots, on the same spot.
            if (scar.Roots.Count > 0 && rng.NextDouble() < 0.5)
            {
                int i = rng.Next(scar.Roots.Count);
                var root = scar.Roots[i];
                scar.Roots.RemoveAt(i);
                var rsp = Catalog.Get(root.Wood);
                if (rsp == null || rsp.Traits.AfterFire != FireResponse.Resprout) { Stats.Fail("burn: roots died"); return false; }
                if (rng.NextDouble() >= fire.ResproutChance) { Stats.Fail("burn: roots died"); return false; }
                var rcol = world.Probe(root.X, root.Z);
                if (!rcol.Loaded || !rcol.GroundOk || rcol.Trunk != null || rcol.Sapling) { Stats.Fail("burn: root spot taken"); return false; }
                if (Establish(rsp, root.X, root.Z, rcol, PlantCause.Resprout, world.ClimateAt(root.X, rcol.GroundY, root.Z), openLand: false, resprout: true))
                {
                    scar.Planted++;
                    return true;
                }
                return false;
            }

            int x = scar.MinX + rng.Next(ScarMap.CellSize), z = scar.MinZ + rng.Next(ScarMap.CellSize);
            var col = world.Probe(x, z);
            if (!col.Loaded || !col.GroundOk || col.Trunk != null || col.Sapling || col.Claimed) { Stats.Fail("burn: unsuitable spot"); return false; }
            var climate = world.ClimateAt(x, col.GroundY, z);

            Species sp = rng.NextDouble() < 0.5 ? PickBurnedSpecies(scar) : null;
            sp ??= Catalog.ChooseForClimate(climate, rng, Config.Clearings.PioneerBoost);
            if (sp == null) { Stats.Fail("burn: no tree suits the climate"); return false; }
            if (Establish(sp, x, z, col, PlantCause.Burn, climate, openLand: false))
            {
                scar.Planted++;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Seed from the trees that burned here. Serotinous pines dump their seed onto their own
        /// burn; other trees' seed mostly blows in from the unburned edge (weaker); resprouters
        /// mostly come back from roots instead.
        /// </summary>
        Species PickBurnedSpecies(Scar scar)
        {
            double total = 0;
            var weights = new List<(Species, double)>();
            foreach (var kv in scar.Burned)
            {
                var sp = Catalog.Get(kv.Key);
                if (sp == null) continue;
                double w = kv.Value * sp.Traits.AfterFire switch
                {
                    FireResponse.Serotinous => Config.Fire.SerotinousBoost,
                    FireResponse.Resprout => 0.5,
                    _ => 1.0
                };
                if (w <= 0) continue;
                weights.Add((sp, w));
                total += w;
            }
            if (total <= 0) return null;
            double pick = rng.NextDouble() * total;
            foreach (var (sp, w) in weights)
            {
                pick -= w;
                if (pick <= 0) return sp;
            }
            return weights[weights.Count - 1].Item1;
        }
    }
}
