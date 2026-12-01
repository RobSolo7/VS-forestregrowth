using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ForestRegrowth.Data
{
    /// <summary>Reads the config text, moving settings from older layouts into the current one.</summary>
    public static class ConfigLoader
    {
        /// <summary>
        /// 1.x flat keys -> (section, new key, old default). A 1.x file always lists every key,
        /// so a value still at its old default is dropped and the new default used instead; a value
        /// the player changed is carried over.
        /// </summary>
        static readonly Dictionary<string, (string section, string key, double oldDefault)> v1Keys = new Dictionary<string, (string, string, double)>
        {
            { "ClearRadius", ("Clearings", "FreeRadius", 15) },
            { "SamplesPerTick", ("Performance", "SamplesPerPlayer", 64) },
            { "TickIntervalSeconds", ("Performance", "TickIntervalSeconds", 10) },
            { "ScanRange", ("Performance", "ScanRange", 80) },
        };

        public static RegrowthConfig Parse(string json)
        {
            var root = JObject.Parse(json);
            int version = root.Value<int?>("ConfigVersion") ?? 1;
            if (version < 2) MigrateV1(root);
            var cfg = root.ToObject<RegrowthConfig>(JsonSerializer.Create(new JsonSerializerSettings
            {
                ObjectCreationHandling = ObjectCreationHandling.Replace
            })) ?? new RegrowthConfig();
            cfg.ConfigVersion = new RegrowthConfig().ConfigVersion;
            cfg.Spread ??= new SpreadSettings();
            cfg.Clearings ??= new ClearingSettings();
            cfg.Fire ??= new FireSettings();
            cfg.Lightning ??= new LightningSettings();
            cfg.Ground ??= new GroundSettings();
            cfg.Performance ??= new PerformanceSettings();
            cfg.Species ??= new Dictionary<string, JObject>();
            cfg.Ground.GroundBlocks ??= new GroundSettings().GroundBlocks;
            cfg.Ground.ReplaceablePlants ??= new string[0];
            return cfg;
        }

        /// <summary>1.x (one flat list) -> 2.0 sections. Verbose became LogPlanting.</summary>
        static void MigrateV1(JObject root)
        {
            foreach (var kv in v1Keys)
            {
                var token = root[kv.Key];
                if (token == null) continue;
                root.Remove(kv.Key);
                if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float) continue;
                if (System.Math.Abs(token.Value<double>() - kv.Value.oldDefault) < 1e-6) continue;
                if (!(root[kv.Value.section] is JObject sec)) root[kv.Value.section] = sec = new JObject();
                sec[kv.Value.key] = token;
            }
            if (root["Verbose"] is JToken verbose)
            {
                root.Remove("Verbose");
                root["LogPlanting"] = verbose;
            }
        }

        public static string Serialize(RegrowthConfig cfg) => JsonConvert.SerializeObject(cfg, Formatting.Indented);
    }
}
