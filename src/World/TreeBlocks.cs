using System;
using System.Collections.Generic;
using System.Linq;
using ForestRegrowth.Core;
using ForestRegrowth.Data;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ForestRegrowth.World
{
    /// <summary>
    /// Every block the mod needs to recognise, found once at startup by looking at the loaded
    /// blocks rather than a fixed list, so trees from other mods are picked up when they follow
    /// the vanilla pattern (log-grown-{wood}, leaves-grown-{wood}, sapling-{wood}-free).
    /// </summary>
    public class TreeBlocks
    {
        /// <summary>Grown (natural) log block id -> wood.</summary>
        public readonly Dictionary<int, string> TrunkWood = new Dictionary<int, string>();
        /// <summary>Grown leaves block id -> wood (null if the leaves name no wood).</summary>
        public readonly Dictionary<int, string> LeafWood = new Dictionary<int, string>();
        public readonly HashSet<int> Saplings = new HashSet<int>();
        public readonly HashSet<int> Ground = new HashSet<int>();
        public readonly HashSet<int> ForestFloor = new HashSet<int>();
        public readonly HashSet<int> Replaceable = new HashSet<int>();

        /// <summary>Wood -> the block and seed to plant.</summary>
        public readonly Dictionary<string, (Block sapling, Item seed)> Plantable = new Dictionary<string, (Block, Item)>();

        public static TreeBlocks Build(ICoreServerAPI sapi, RegrowthConfig cfg)
        {
            var tb = new TreeBlocks();
            foreach (var block in sapi.World.Blocks)
            {
                if (block?.Code == null || block.BlockId == 0) continue;
                string domain = block.Code.Domain, path = block.Code.Path;
                string wood = block.Variant?["wood"];
                string type = block.Variant?["type"];

                if (block.BlockMaterial == EnumBlockMaterial.Wood && wood != null && (type == "grown" || path.StartsWith("log-grown-")))
                    tb.TrunkWood[block.BlockId] = wood;
                else if (block.BlockMaterial == EnumBlockMaterial.Leaves && type != "placed" && !path.Contains("-placed"))
                    tb.LeafWood[block.BlockId] = wood;

                if (block.EntityClass == "Sapling" || path.StartsWith("sapling-"))
                {
                    tb.Saplings.Add(block.BlockId);
                    string gen = block.Attributes?["treeGen"]?.AsString(null);
                    if (wood != null && gen != null)
                    {
                        string cover = block.Variant?["cover"];
                        bool preferred = cover == null || cover == "free";
                        if (preferred || !tb.Plantable.ContainsKey(wood))
                        {
                            var seed = sapi.World.GetItem(new AssetLocation(domain, "treeseed-" + wood));
                            tb.Plantable[wood] = (block, seed);
                        }
                    }
                }

                if (Wildcard.MatchAny(cfg.Ground.GroundBlocks, domain, path)) tb.Ground.Add(block.BlockId);
                if (path.StartsWith("forestfloor")) tb.ForestFloor.Add(block.BlockId);
                if (block.BlockMaterial == EnumBlockMaterial.Plant && block.EntityClass == null && !tb.Saplings.Contains(block.BlockId)
                    && (Wildcard.MatchAny(cfg.Ground.ReplaceablePlants, domain, path) || block.Replaceable >= 5000))
                    tb.Replaceable.Add(block.BlockId);
            }
            return tb;
        }

        /// <summary>
        /// Builds the species list: every wood with a sapling, its traits (species.json + config)
        /// and its climate range from the game's tree worldgen table.
        /// </summary>
        public SpeciesCatalog BuildCatalog(ICoreServerAPI sapi, RegrowthConfig cfg, List<SpeciesTraits> defaults, ILogger log)
        {
            var catalog = new SpeciesCatalog();
            var climates = LoadClimates(sapi, log);

            // The player's settings first, so a changed "default" carries over to trees that use it.
            cfg.Species ??= new Dictionary<string, JObject>();
            RegrowthConfig.MergeEntries(cfg.Species, defaults, t => t.Code);

            var byCode = defaults.ToDictionary(t => t.Code);
            byCode.TryGetValue("default", out var fallback);
            // Every entry in species.json is kept, even for trees not in this world, so settings aren't lost when a tree mod is removed.
            var traits = new List<SpeciesTraits>(defaults);
            foreach (var wood in Plantable.Keys.OrderBy(w => w))
                if (!byCode.ContainsKey(wood)) traits.Add(Clone(fallback, wood));
            // Again with the new trees, so each gets its own entry (and any setting the player gave it).
            RegrowthConfig.MergeEntries(cfg.Species, traits, t => t.Code);

            foreach (var t in traits)
            {
                if (!Plantable.TryGetValue(t.Code, out var p)) continue;
                string gen = p.sapling.Attributes?["treeGen"]?.AsString(null);
                catalog.Add(new Species(t.Code, t, ClimateFor(climates, gen, t.Code, p.sapling.Code.Domain)));
            }
            return catalog;
        }

        static SpeciesTraits Clone(SpeciesTraits t, string wood)
        {
            t ??= new SpeciesTraits();
            return new SpeciesTraits
            {
                Code = wood, Enabled = t.Enabled, SeedDistance = t.SeedDistance, SeedRate = t.SeedRate,
                ShadeTolerance = t.ShadeTolerance, Pioneer = t.Pioneer, AfterFire = t.AfterFire,
                Note = "No entry of its own in species.json: starts from the default settings"
            };
        }

        /// <summary>Generator code (domain:path) -> climate range, from worldgen/treengenproperties.json.</summary>
        static Dictionary<string, ClimateRange> LoadClimates(ICoreServerAPI sapi, ILogger log)
        {
            var result = new Dictionary<string, ClimateRange>();
            try
            {
                var asset = sapi.Assets.TryGet(new AssetLocation("game", "worldgen/treengenproperties.json"));
                if (asset == null) { log.Warning("Could not find the game's tree worldgen table; trees will only spread from parents, not into clearings."); return result; }
                var root = asset.ToObject<JObject>();
                var gens = root.Properties().FirstOrDefault(p => p.Name.Equals("treegens", StringComparison.OrdinalIgnoreCase))?.Value as JArray;
                if (gens == null) return result;
                foreach (var g in gens.OfType<JObject>())
                {
                    string gen = Get(g, "generator")?.ToString();
                    if (gen == null) continue;
                    var r = new ClimateRange
                    {
                        MinTemp = Int(g, "minTemp", -40), MaxTemp = Int(g, "maxTemp", 40),
                        MinRain = Int(g, "minRain", 0), MaxRain = Int(g, "maxRain", 255),
                        MinFert = Int(g, "minFert", 0), MaxFert = Int(g, "maxFert", 255),
                        MinForest = Int(g, "minForest", 0), MaxForest = Int(g, "maxForest", 255),
                        Weight = (float)(Get(g, "weight")?.Value<double>() ?? 100)
                    };
                    string key = new AssetLocation(gen).ToString();
                    if (result.TryGetValue(key, out var existing)) existing.Include(r); else result[key] = r;
                }
            }
            catch (Exception e)
            {
                log.Warning("Could not read the game's tree worldgen table ({0}); trees will only spread from parents.", e.Message);
            }
            return result;
        }

        static JToken Get(JObject o, string name) => o.Properties().FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
        static int Int(JObject o, string name, int dflt) => (int)Math.Round(Get(o, name)?.Value<double>() ?? dflt);

        /// <summary>
        /// The climate for a wood: every worldgen tree generator the sapling grows (its treeGen), plus
        /// any generator named after the wood (e.g. "oak-large"), merged into one range.
        /// </summary>
        static ClimateRange ClimateFor(Dictionary<string, ClimateRange> climates, string treeGen, string wood, string domain)
        {
            ClimateRange merged = null;
            string genKey = treeGen == null ? null : new AssetLocation(domain, treeGen).ToString();
            if (treeGen != null && treeGen.Contains(":")) genKey = new AssetLocation(treeGen).ToString();
            foreach (var kv in climates)
            {
                var loc = new AssetLocation(kv.Key);
                bool match = kv.Key == genKey || loc.Path == wood || loc.Path.StartsWith(wood + "-");
                if (!match) continue;
                if (merged == null)
                {
                    var c = kv.Value;
                    merged = new ClimateRange { MinTemp = c.MinTemp, MaxTemp = c.MaxTemp, MinRain = c.MinRain, MaxRain = c.MaxRain, MinFert = c.MinFert, MaxFert = c.MaxFert, MinForest = c.MinForest, MaxForest = c.MaxForest, Weight = c.Weight };
                }
                else merged.Include(kv.Value);
            }
            return merged;
        }
    }
}
