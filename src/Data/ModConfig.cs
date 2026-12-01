using System;
using System.Collections.Generic;
using System.Linq;
using ForestRegrowth.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace ForestRegrowth.Data
{
    /// <summary>
    /// User config, saved to VintagestoryData/ModConfig/forestregrowth.json.
    /// Every setting is explained in docs/CONFIG.md. The Species section is filled in from the
    /// mod's own data the first time the game starts, so every tree shows up there ready to edit.
    /// </summary>
    public class RegrowthConfig
    {
        public string _readme = "Forest Regrowth settings. Every option is explained at https://github.com/RobSolo7/VS-forestregrowth/blob/main/docs/CONFIG.md . Restart the server after editing (or use /forest reload). Delete this file to restore all defaults; delete one entry under Species to reset just that tree.";

        /// <summary>Bumped when the layout changes. Don't edit.</summary>
        public int ConfigVersion = 2;

        /// <summary>Master switch.</summary>
        public bool Enabled = true;

        public SpreadSettings Spread = new SpreadSettings();
        public ClearingSettings Clearings = new ClearingSettings();
        public FireSettings Fire = new FireSettings();
        public LightningSettings Lightning = new LightningSettings();
        public GroundSettings Ground = new GroundSettings();
        public PerformanceSettings Performance = new PerformanceSettings();

        /// <summary>Per-tree settings, keyed by wood code. Filled from species.json on first start.</summary>
        public Dictionary<string, JObject> Species = new Dictionary<string, JObject>();

        /// <summary>Write every planting to the server log.</summary>
        public bool LogPlanting = false;

        static readonly JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            Converters = { new StringEnumConverter() },
            ObjectCreationHandling = ObjectCreationHandling.Reuse
        });

        /// <summary>
        /// For each definition: apply the user's entry on top of the mod default, then write the
        /// full, merged entry back so every field (including ones added in later versions) is listed.
        /// Returns the codes in the config that matched nothing (typos, removed entries).
        /// </summary>
        public static List<string> MergeEntries<T>(Dictionary<string, JObject> entries, IEnumerable<T> defs,
            Func<T, string> code, params string[] hiddenFields)
        {
            var seen = new HashSet<string>();
            foreach (var def in defs)
            {
                string key = code(def);
                seen.Add(key);
                if (entries.TryGetValue(key, out var user) && user != null)
                {
                    using (var reader = user.CreateReader()) serializer.Populate(reader, def);
                }
                var full = JObject.FromObject(def, serializer);
                foreach (var f in hiddenFields) full.Remove(f);
                entries[key] = full;
            }
            return entries.Keys.Where(k => !seen.Contains(k)).ToList();
        }
    }

    public class SpreadSettings
    {
        /// <summary>Trees throw seed that grows into new saplings around them, so forest edges creep outwards.</summary>
        public bool Enabled = true;

        /// <summary>Seeds each tree throws per in-game month that try to take root. Most fail (shade, crowding, bad ground). Multiplied by each species' SeedRate.</summary>
        public float SeedsPerTreePerMonth = 0.35f;

        /// <summary>
        /// In-game years before a tree the mod planted starts throwing seed itself. Real trees take
        /// years to decades; without a delay forests would spread exponentially. Trees from
        /// worldgen and ones players plant seed straight away.
        /// </summary>
        public float YearsUntilSeeding = 3f;

        /// <summary>0-1: chance a seed that lands on good, open ground takes root.</summary>
        public float SeedlingSurvival = 0.6f;

        /// <summary>Multiplies every species' SeedDistance.</summary>
        public float DistanceMultiplier = 1f;

        /// <summary>0-1: share of seed carried far by birds, squirrels and gusts.</summary>
        public float LongDistanceShare = 0.05f;

        /// <summary>How many times further than normal that far-carried seed goes on average.</summary>
        public float LongDistanceFactor = 4f;

        /// <summary>No seed lands further than this many blocks from its tree.</summary>
        public int MaxDistance = 48;

        /// <summary>
        /// 0-1: how well seedlings take root where the world's forest map is open (meadow, steppe,
        /// tundra). At 0 forests never spread into land the world generated without trees; at 1
        /// open land fills in as readily as forest land. In between, forest edges creep slowly
        /// into grassland but don't swallow it.
        /// </summary>
        public float OpenLandChance = 0.25f;
    }

    public class ClearingSettings
    {
        /// <summary>Forest floor with no trees near it slowly gets new saplings, even with no parent tree nearby (seed in the soil and from birds).</summary>
        public bool Enabled = true;

        /// <summary>Saplings per forest floor block per in-game month that try to take root.</summary>
        public float SeedsPerBlockPerMonth = 0.004f;

        /// <summary>A spot only counts as a clearing with no tree or sapling within this many blocks; closer to trees, seed from those trees fills it.</summary>
        public int FreeRadius = 6;

        /// <summary>How much more often pioneer trees (birch, pine, larch...) are picked for clearings and burns.</summary>
        public float PioneerBoost = 3f;
    }

    public class FireSettings
    {
        /// <summary>Remember where forest burned so it can recover.</summary>
        public bool Enabled = true;

        /// <summary>In-game months after a fire before the first seedlings appear.</summary>
        public float RegrowAfterMonths = 1f;

        /// <summary>In-game years a burn keeps recovering faster than normal before it is forgotten (normal spread carries on after).</summary>
        public float RecoveryYears = 3f;

        /// <summary>Seedlings that try to take root per 8x8 burned patch per in-game month while it recovers.</summary>
        public float SeedsPerPatchPerMonth = 6f;

        /// <summary>0-1: chance a burned tree of a resprouting species (oak, birch, redwood...) sprouts again from its roots.</summary>
        public float ResproutChance = 0.7f;

        /// <summary>How strongly fire-adapted trees with serotinous cones (most pines) dominate the seed on their own burns.</summary>
        public float SerotinousBoost = 4f;
    }

    public class LightningSettings
    {
        /// <summary>Lightning striking a tree can blast part of its crown and opens a gap that recovers like a small burn.</summary>
        public bool Enabled = true;

        /// <summary>0-1: chance a strike on a tree destroys the leaves around where it hit.</summary>
        public float CrownDamageChance = 0.35f;

        /// <summary>Radius in blocks of the leaves blown off.</summary>
        public float CrownDamageRadius = 2.5f;
    }

    public class GroundSettings
    {
        /// <summary>Block codes seedlings can take root in. Wildcards allowed.</summary>
        public string[] GroundBlocks = { "game:soil-*", "game:forestfloor-*" };

        /// <summary>Plants a seedling may push aside (grass, flowers). Any plant with a high enough Replaceable value counts too.</summary>
        public string[] ReplaceablePlants = { "game:tallgrass-*", "game:flower-*" };

        /// <summary>Never plant inside land claims.</summary>
        public bool RespectLandClaims = true;
    }

    public class PerformanceSettings
    {
        /// <summary>Real seconds between regrowth updates. Rates are per in-game time, so this only changes how smooth it is.</summary>
        public float TickIntervalSeconds = 5f;

        /// <summary>Blocks around each player that regrow. Areas nobody is near don't change.</summary>
        public int ScanRange = 64;

        /// <summary>Random ground columns checked around each player per update.</summary>
        public int SamplesPerPlayer = 48;

        /// <summary>Most in-game days one update catches up on (after sleeping or a time skip).</summary>
        public float MaxCatchUpDays = 2f;

        /// <summary>Most saplings planted in one update.</summary>
        public int MaxPlantingsPerTick = 8;
    }
}
