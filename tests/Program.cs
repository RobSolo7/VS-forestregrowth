using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForestRegrowth.Core;
using ForestRegrowth.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Offline checks for everything that doesn't need a running game. The regrowth rules are the
// mod's own code, run against a simulated grid world (SimForest).
//   dotnet run -c Release                       run the checks
//   dotnet run -c Release -- simulate <out.json>  write the simulation frames for tools/make_mod_images.py
//   dotnet run -c Release -- example-config <out.json>
static class Program
{
    static int failures;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "  PASS " : "  FAIL ") + what); if (!ok) failures++; }

    static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
    static string Assets => Path.Combine(Root, "resources/assets/forestregrowth");

    static List<SpeciesTraits> LoadTraits() =>
        JsonConvert.DeserializeObject<SpeciesFile>(File.ReadAllText(Path.Combine(Assets, "config/species.json"))).Species;

    /// <summary>
    /// Temperate climate ranges in the shape of the game's worldgen table. The real ranges come
    /// from the game at runtime; these are only for the simulated world.
    /// </summary>
    static readonly Dictionary<string, ClimateRange> simClimates = new Dictionary<string, ClimateRange>
    {
        { "oak",   new ClimateRange { MinTemp = 0,   MaxTemp = 25, MinRain = 80,  MaxRain = 255 } },
        { "birch", new ClimateRange { MinTemp = -15, MaxTemp = 20, MinRain = 70,  MaxRain = 255 } },
        { "maple", new ClimateRange { MinTemp = 0,   MaxTemp = 22, MinRain = 110, MaxRain = 255 } },
        { "pine",  new ClimateRange { MinTemp = -20, MaxTemp = 18, MinRain = 50,  MaxRain = 255 } },
        { "acacia", new ClimateRange { MinTemp = 20, MaxTemp = 40, MinRain = 0,   MaxRain = 150 } },
    };

    static SpeciesCatalog SimCatalog()
    {
        var traits = LoadTraits().ToDictionary(t => t.Code);
        var cat = new SpeciesCatalog();
        foreach (var kv in simClimates) cat.Add(new Species(kv.Key, traits[kv.Key], kv.Value));
        return cat;
    }

    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "simulate") return Simulate(args[1]);
        if (args.Length == 2 && args[0] == "example-config")
        {
            var ex = new RegrowthConfig();
            RegrowthConfig.MergeEntries(ex.Species, LoadTraits(), t => t.Code);
            File.WriteAllText(args[1], ConfigLoader.Serialize(ex));
            return 0;
        }

        DataFiles();
        Climate();
        SeedDispersal();
        ConfigFile();
        Scars();
        SeedRates();
        EdgeCreep();
        Protection();
        Shade();
        BurnRecovery();

        Console.WriteLine(failures == 0 ? "\nAll checks passed." : $"\n{failures} check(s) FAILED.");
        return failures == 0 ? 0 : 1;
    }

    static void DataFiles()
    {
        Console.WriteLine("1. Data files");
        var traits = LoadTraits();
        Check(traits.Any(t => t.Code == "default"), "species.json has a default entry");
        Check(traits.Select(t => t.Code).Distinct().Count() == traits.Count, "species codes are unique");
        foreach (var t in traits)
            Check(t.SeedDistance > 0 && t.SeedDistance <= 40 && t.ShadeTolerance >= 0 && t.ShadeTolerance <= 1 && t.SeedRate > 0,
                $"{t.Code}: values in range (seed {t.SeedDistance}, shade {t.ShadeTolerance}, rate {t.SeedRate})");

        var lang = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Assets, "lang/en.json")));
        foreach (var f in Directory.GetFiles(Path.Combine(Assets, "config/handbook"), "*.json"))
        {
            var page = JObject.Parse(File.ReadAllText(f));
            string title = page.Value<string>("title").Split(':')[1], text = page.Value<string>("text").Split(':')[1];
            Check(lang.ContainsKey(title) && lang.ContainsKey(text), $"handbook {Path.GetFileName(f)} has its title and text");
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(lang[text], "handbook://forestregrowth:(\\w+)"))
                Check(lang.ContainsKey("handbook-" + m.Groups[1].Value + "-title"), $"handbook link to {m.Groups[1].Value} goes to a page");
        }
        Check(lang.ContainsKey("game:handbook-category-forests"), "handbook category has a name");

        var modinfo = JObject.Parse(File.ReadAllText(Path.Combine(Root, "resources/modinfo.json")));
        string csproj = File.ReadAllText(Path.Combine(Root, "src/ForestRegrowth.csproj"));
        Check(csproj.Contains("<ModVersion>" + modinfo.Value<string>("version") + "</ModVersion>"), "modinfo.json and the csproj have the same version");
        Check(File.ReadAllText(Path.Combine(Root, "CHANGELOG.md")).Contains("## " + modinfo.Value<string>("version")), "CHANGELOG.md has this version");
    }

    /// <summary>The game's tree worldgen rule (TreeSupplier.GetRandomGenForClimate), copied for comparison.</summary>
    static double VanillaRejectChance(ClimateRange r, ClimateSample s)
    {
        float D(float v, int min, int max) { float mid = (min + max) / 2, range = (max - min) / 2; if (range == 0) range = 1; return Math.Abs(v - mid) / range; }
        double P(float d) => Math.Max(0, 1.2f * d * d - 1);
        return P(D(s.Fert, r.MinFert, r.MaxFert)) + P(D(s.Rain, r.MinRain, r.MaxRain)) + P(D(s.Temp, r.MinTemp, r.MaxTemp)) + P(D(s.Forest, r.MinForest, r.MaxForest));
    }

    static void Climate()
    {
        Console.WriteLine("2. Climate fit");
        var oak = new ClimateRange { MinTemp = 0, MaxTemp = 25, MinRain = 80, MaxRain = 255 };
        Check(ClimateFit.Survival(oak, new ClimateSample(12, 160, 128, 200)) == 1f, "inside the range: always survives");
        Check(ClimateFit.Survival(oak, new ClimateSample(-20, 160, 128, 200)) == 0f, "far too cold: never survives");
        Check(ClimateFit.Survival(null, new ClimateSample(-50, 0, 0, 0)) == 1f, "no range (unknown modded tree): fits anywhere");
        var rng = new Random(1);
        bool same = true;
        for (int i = 0; i < 2000; i++)
        {
            var s = new ClimateSample(rng.Next(-30, 45), rng.Next(0, 256), rng.Next(0, 256), rng.Next(0, 256));
            double expect = Math.Clamp(1 - VanillaRejectChance(oak, s), 0, 1);
            if (Math.Abs(ClimateFit.Survival(oak, s) - expect) > 1e-4) same = false;
        }
        Check(same, "matches the game's worldgen rule on 2000 random climates");
        var cat = SimCatalog();
        var counts = new Dictionary<string, int>();
        for (int i = 0; i < 4000; i++)
        {
            var sp = cat.ChooseForClimate(new ClimateSample(30, 60, 128, 128), rng, 1);
            if (sp != null) counts[sp.Wood] = counts.TryGetValue(sp.Wood, out var n) ? n + 1 : 1;
        }
        Check(counts.Keys.SequenceEqual(new[] { "acacia" }), $"hot and dry picks only acacia ({string.Join(", ", counts.Select(kv => kv.Key + " " + kv.Value))})");
    }

    static void SeedDispersal()
    {
        Console.WriteLine("3. Seed dispersal");
        var rng = new Random(2);
        var d = Enumerable.Range(0, 200000).Select(_ => Dispersal.Distance(rng, 8, 0, 4, 1000)).ToArray();
        Check(Math.Abs(d.Average() - 8) < 0.2, $"average distance matches the species' (8 -> {d.Average():0.00})");
        var withTail = Enumerable.Range(0, 200000).Select(_ => Dispersal.Distance(rng, 8, 0.05, 4, 1000)).ToArray();
        double farShare = withTail.Count(x => x > 40) / (double)withTail.Length;
        Check(farShare > 0.01 && farShare < 0.05, $"long-distance seed: {farShare:P1} beyond 5x the average");
        Check(Enumerable.Range(0, 10000).All(_ => Dispersal.Distance(rng, 30, 0.5, 10, 48) <= 48), "never beyond MaxDistance");
        Check(Enumerable.Range(0, 10000).All(_ => Dispersal.Offset(rng, 0.5, 0, 1, 48) != (0, 0)), "never lands on the parent's trunk");
    }

    static void ConfigFile()
    {
        Console.WriteLine("4. Config");
        var cfg = new RegrowthConfig();
        var back = ConfigLoader.Parse(ConfigLoader.Serialize(cfg));
        Check(ConfigLoader.Serialize(back) == ConfigLoader.Serialize(cfg), "defaults survive a save and load");

        string v1 = "{ \"ClearRadius\": 15, \"SamplesPerTick\": 100, \"TickIntervalSeconds\": 10.0, \"ScanRange\": 80, \"Enabled\": false, \"Verbose\": true }";
        var m = ConfigLoader.Parse(v1);
        Check(m.ConfigVersion == 2, "1.x file is upgraded to version 2");
        Check(m.Performance.SamplesPerPlayer == 100, "1.x setting the player changed is kept (SamplesPerTick 100)");
        Check(m.Performance.ScanRange == new PerformanceSettings().ScanRange && m.Clearings.FreeRadius == new ClearingSettings().FreeRadius, "1.x settings left at their old defaults take the new defaults");
        Check(!m.Enabled && m.LogPlanting, "Enabled kept, Verbose becomes LogPlanting");

        var entries = new Dictionary<string, JObject> { { "birch", JObject.Parse("{ \"SeedDistance\": 30 }") } };
        var traits = LoadTraits();
        var unknown = RegrowthConfig.MergeEntries(entries, traits, t => t.Code);
        Check(traits.First(t => t.Code == "birch").SeedDistance == 30, "a species override in the config is applied");
        Check(entries["birch"].Value<bool>("Pioneer"), "the merged entry lists every field");
        Check(unknown.Count == 0, "no unknown species");
        Check(ConfigLoader.Parse("{ \"Ground\": null, \"Spread\": null }").Ground.GroundBlocks.Length > 0, "missing sections fall back to defaults");
    }

    static void Scars()
    {
        Console.WriteLine("5. Burn scars");
        var map = new ScarMap();
        map.Record(5, 5, "pine", true, new RootSpot { X = 5, Y = 100, Z = 5, Wood = "pine" }, 10, ScarCause.Fire);
        map.Record(6, 7, "pine", false, null, 10.2, ScarCause.Fire);
        map.Record(-3, 20, "oak", true, null, 11, ScarCause.Lightning);
        Check(map.Count == 2, "blocks in the same 8x8 patch share a scar");
        Check(map.At(5, 5).Burned["pine"] == 5 && map.At(5, 5).StartDays == 10.2, "burned amounts add up and the clock starts when burning stops");
        var copy = new ScarMap();
        Check(copy.Load(map.Serialize()) && copy.Count == 2 && copy.At(-3, 20).Burned["oak"] == 4 && copy.At(5, 5).Roots.Count == 1, "scars survive a save and load (negative coordinates too)");
        Check(!copy.Load(new byte[] { 1, 2, 3 }) && copy.Count == 0, "unreadable save data is ignored");
        Check(map.Expire(400, 300) == 2 && map.Count == 0, "old scars are forgotten");
    }

    static Regrowth NewRegrowth(SimForest world, RegrowthConfig cfg, int seed, ScarMap scars = null) =>
        new Regrowth(cfg, SimCatalog(), scars ?? new ScarMap(), world, new Random(seed));

    static void Run(Regrowth r, SimForest world, double days, double step = 0.05, double dpm = 9)
    {
        var centre = new List<(int, int)> { (world.W / 2, world.H / 2) };
        for (double t = 0; t < days; t += step)
        {
            world.Advance(step);
            r.Tick(centre, world.Day, step, dpm);
        }
    }

    static void SeedRates()
    {
        Console.WriteLine("6. Seed rate per tree");
        var world = new SimForest(129, 129);
        world.SetTree(64, 64, "oak");
        world.SetTree(20, 20, "maple");
        var cfg = new RegrowthConfig();
        cfg.Performance.ScanRange = 64;
        cfg.Performance.MaxPlantingsPerTick = 1000;
        world.DaysToTree = 1e9;   // nothing grows up: count only the original two trees' seed
        var r = NewRegrowth(world, cfg, 3);
        double months = 120;
        Run(r, world, months * 9);
        var cat = SimCatalog();
        double expected = cfg.Spread.SeedsPerTreePerMonth * months * (cat.Get("oak").Traits.SeedRate + cat.Get("maple").Traits.SeedRate);
        Check(Math.Abs(r.Stats.SeedsThrown - expected) < expected * 0.15, $"seeds per tree per month as configured, whatever the sampling ({r.Stats.SeedsThrown} thrown, {expected:0} expected)");
    }

    /// <summary>A forest beside a meadow: the edge moves out, and the meadow is never swallowed in a few years.</summary>
    static void EdgeCreep()
    {
        Console.WriteLine("7. Forest edge");
        var world = EdgeWorld(out int edge);
        var cfg = new RegrowthConfig();
        var r = NewRegrowth(world, cfg, 4);
        int before = world.CountTrees((x, z) => x > edge);
        Run(r, world, 3 * 108);
        int after = world.CountTrees((x, z) => x > edge) + world.CountSaplings((x, z) => x > edge);
        int far = world.CountTrees((x, z) => x > edge + 30) + world.CountSaplings((x, z) => x > edge + 30);
        Check(before == 0 && after > 20, $"three years on, trees have crept past the old edge ({after})");
        Check(far < after / 4, $"most new trees are near the edge, a few far out ({far} more than 30 blocks out)");
        Check(after < 400, $"spread is gradual, not exponential: young trees wait {cfg.Spread.YearsUntilSeeding} years before seeding ({after})");

        int crowdedSpots = world.Plantings.Count(p => world.CountWoody(p.x, 0, p.z, 1, 0, out _) > 1);
        Check(crowdedSpots == 0, "no new tree ever grows right beside another");
        Check(r.Stats.Planted.Keys.All(k => k == PlantCause.Spread || k == PlantCause.Clearing), "plantings are spread or clearing");
    }

    static SimForest EdgeWorld(out int edge)
    {
        var world = new SimForest(128, 96);
        edge = 30;
        var rng = new Random(5);
        string[] woods = { "oak", "oak", "birch", "maple", "pine" };
        for (int z = 0; z < world.H; z++)
            for (int x = 0; x < world.W; x++)
            {
                int i = z * world.W + x;
                // The world's forest map fades from full forest to open meadow across the picture.
                world.forestMap[i] = (byte)Math.Clamp(255 - (x - edge) * 4, 30, 255);
                if (x <= edge)
                {
                    world.ground[i] = SimForest.Ground.ForestFloor;
                    if (x % 3 == z % 3 && rng.NextDouble() < 0.8) world.SetTree(x + rng.Next(-1, 1), z, woods[rng.Next(woods.Length)]);
                }
            }
        return world;
    }

    static void Protection()
    {
        Console.WriteLine("8. Land that stays clear");
        var world = EdgeWorld(out int edge);
        for (int z = 40; z < 60; z++) for (int x = edge + 2; x < edge + 22; x++) world.claimed[z * world.W + x] = true;
        for (int x = 0; x < world.W; x++) world.ground[20 * world.W + x] = SimForest.Ground.Path;
        for (int z = 0; z < world.H; z++) world.ground[z * world.W + edge + 26] = SimForest.Ground.Water;
        var r = NewRegrowth(world, new RegrowthConfig(), 6);
        Run(r, world, 3 * 108);
        Check(world.Plantings.All(p => !world.claimed[p.z * world.W + p.x]), "nothing is ever planted in a land claim");
        Check(world.Plantings.All(p => p.z != 20), "nothing grows on the path");
        Check(world.Plantings.All(p => p.x != edge + 26), "nothing grows in water");

        var none = EdgeWorld(out _);
        var cfg = new RegrowthConfig();
        cfg.Spread.OpenLandChance = 0;
        for (int i = 0; i < none.forestMap.Length; i++) if (i % none.W > edge) none.forestMap[i] = 0;
        var r2 = NewRegrowth(none, cfg, 7);
        Run(r2, none, 108);
        Check(none.Plantings.All(p => p.x <= edge), "OpenLandChance 0: forest never spreads onto land the world made treeless");
    }

    static void Shade()
    {
        Console.WriteLine("9. Shade");
        // A closed canopy of mature trees spaced so there is room underneath: which seedlings make it?
        var world = new SimForest(96, 96);
        world.CanopyRadius = 3;
        for (int z = 0; z < world.H; z += 5) for (int x = 0; x < world.W; x += 5) world.SetTree(x, z, (x / 5 + z / 5) % 2 == 0 ? "maple" : "birch");
        world.DaysToTree = 1e9;
        var cfg = new RegrowthConfig();
        cfg.Clearings.Enabled = false;
        var r = NewRegrowth(world, cfg, 8);
        Run(r, world, 2 * 108);
        int maple = world.Plantings.Count(p => p.wood == "maple"), birch = world.Plantings.Count(p => p.wood == "birch");
        Check(maple > birch * 2, $"under a closed canopy, shade-tolerant maple seedlings far outlive light-hungry birch ({maple} maple, {birch} birch)");
    }

    static void BurnRecovery()
    {
        Console.WriteLine("10. After a fire");
        var world = BurnWorld(out var scars, out var burned);
        var cfg = new RegrowthConfig();
        var r = NewRegrowth(world, cfg, 9, scars);
        Run(r, world, 0.9 * 9);
        Check(world.Plantings.Count(p => burned(p.x, p.z) && p.cause != PlantCause.Spread) == 0, "nothing regrows on the burn in the first month");
        Run(r, world, 2 * 108);
        int inBurn = world.CountTrees(burned) + world.CountSaplings(burned);
        Check(inBurn > 40, $"two years later the burn is regrowing ({inBurn} trees and saplings)");
        var resprouts = world.Plantings.Where(p => p.cause == PlantCause.Resprout).ToList();
        Check(resprouts.Count > 0 && resprouts.All(p => p.wood == "oak"), $"burned oaks sprout from their roots, burned pines don't ({resprouts.Count} resprouts)");
        int pine = world.Plantings.Count(p => p.cause == PlantCause.Burn && p.wood == "pine");
        int other = world.Plantings.Count(p => p.cause == PlantCause.Burn && p.wood != "pine");
        Check(pine > other, $"serotinous pine dominates the seed on its own burn ({pine} pine, {other} other)");
        Check(world.Plantings.Where(p => p.cause == PlantCause.Burn).All(p => burned(p.x, p.z)), "burn regrowth stays on the burn");
    }

    /// <summary>A pine and oak wood with a 40x40 burn in the middle, recorded as the fire patch would.</summary>
    static SimForest BurnWorld(out ScarMap scars, out Func<int, int, bool> burned)
    {
        var world = new SimForest(96, 96);
        scars = new ScarMap();
        var rng = new Random(10);
        for (int i = 0; i < world.ground.Length; i++) world.ground[i] = SimForest.Ground.ForestFloor;
        for (int z = 0; z < world.H; z += 3)
            for (int x = 0; x < world.W; x += 3)
                if (rng.NextDouble() < 0.85) world.SetTree(x, z, rng.NextDouble() < 0.65 ? "pine" : "oak");
        int x0 = 32, z0 = 32, size = 40;   // on whole 8x8 scar patches
        burned = (x, z) => x >= x0 && x < x0 + size && z >= z0 && z < z0 + size;
        for (int z = z0; z < z0 + size; z++)
            for (int x = x0; x < x0 + size; x++)
            {
                string wood = world.TreeAt(x, z);
                if (wood == null) continue;
                world.tree[z * world.W + x] = null;
                for (int k = 0; k < 6; k++) scars.Record(x, z, wood, true, k == 0 ? new RootSpot { X = x, Z = z, Wood = wood } : (RootSpot?)null, 0, ScarCause.Fire);
            }
        return world;
    }

    /// <summary>Frames for the mod page pictures: a forest edge over five years, and a burn recovering.</summary>
    static int Simulate(string outPath)
    {
        var frames = new JObject();

        var edgeWorld = EdgeWorld(out int edge);
        for (int z = 62; z < 82; z++) for (int x = edge + 12; x < edge + 34; x++) edgeWorld.claimed[z * edgeWorld.W + x] = true;
        var er = NewRegrowth(edgeWorld, new RegrowthConfig(), 11);
        var edgeFrames = new JArray { Frame(edgeWorld, "Start") };
        foreach (int year in new[] { 1, 3, 5 })
        {
            Run(er, edgeWorld, (year - (edgeFrames.Count == 1 ? 0 : year == 3 ? 1 : 3)) * 108);
            edgeFrames.Add(Frame(edgeWorld, year == 1 ? "1 year" : year + " years"));
        }
        frames["edge"] = new JObject { ["w"] = edgeWorld.W, ["h"] = edgeWorld.H, ["frames"] = edgeFrames };

        var burnWorld = BurnWorld(out var scars, out _);
        var br = NewRegrowth(burnWorld, new RegrowthConfig(), 12, scars);
        var burnFrames = new JArray { Frame(burnWorld, "After the fire") };
        double done = 0;
        foreach (var (days, label) in new[] { (2 * 9.0, "2 months"), (108.0, "1 year"), (3 * 108.0, "3 years") })
        {
            Run(br, burnWorld, days - done);
            done = days;
            burnFrames.Add(Frame(burnWorld, label));
        }
        frames["burn"] = new JObject { ["w"] = burnWorld.W, ["h"] = burnWorld.H, ["frames"] = burnFrames };

        File.WriteAllText(outPath, frames.ToString(Formatting.None));
        Console.WriteLine("Wrote " + outPath);
        return 0;
    }

    static JObject Frame(SimForest w, string label) => new JObject { ["label"] = label, ["cells"] = w.Snapshot() };
}
