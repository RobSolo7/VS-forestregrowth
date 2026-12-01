using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace ForestRegrowth.Core
{
    /// <summary>What a tree species does after a fire.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum FireResponse
    {
        /// <summary>Only comes back from seed blown or carried in from living trees.</summary>
        Seed,
        /// <summary>Sprouts again from the roots of the burned tree (oak, birch, redwood...).</summary>
        Resprout,
        /// <summary>Cones open in the heat and drop a flush of seed onto the burn (many pines).</summary>
        Serotinous
    }

    /// <summary>
    /// How one species spreads and recovers. Defaults come from config/species.json; players can
    /// override any field under Species in the config.
    /// </summary>
    public class SpeciesTraits
    {
        /// <summary>Wood code, as in the block codes (sapling-oak-free, log-grown-oak-ud). "default" applies to woods with no entry.</summary>
        public string Code;

        /// <summary>If false this species never spreads or regrows on its own.</summary>
        public bool Enabled = true;

        /// <summary>Average distance in blocks a seed travels from its parent tree.</summary>
        public float SeedDistance = 6f;

        /// <summary>Multiplies how many seedlings each tree of this species throws.</summary>
        public float SeedRate = 1f;

        /// <summary>0-1: how well seedlings survive under a canopy. 0 = needs open sky (birch, larch), 1 = grows happily in shade (maple).</summary>
        public float ShadeTolerance = 0.5f;

        /// <summary>Pioneers are first to colonise open ground, clearings and burns.</summary>
        public bool Pioneer;

        /// <summary>What it does after a fire.</summary>
        public FireResponse AfterFire = FireResponse.Seed;

        /// <summary>Short note on the real tree, shown in /forest species. Not used by the rules.</summary>
        public string Note;
    }

    /// <summary>
    /// A species' climate range from the game's own tree worldgen table (worldgen/treengenproperties.json),
    /// in the same units worldgen uses: temperature in °C, rain, fertility and forest 0-255.
    /// </summary>
    public class ClimateRange
    {
        public int MinTemp = -40, MaxTemp = 40;
        public int MinRain = 0, MaxRain = 255;
        public int MinFert = 0, MaxFert = 255;
        public int MinForest = 0, MaxForest = 255;
        public float Weight = 100f;

        /// <summary>Widens this range to also cover another (a species with several tree generators).</summary>
        public void Include(ClimateRange o)
        {
            MinTemp = Math.Min(MinTemp, o.MinTemp); MaxTemp = Math.Max(MaxTemp, o.MaxTemp);
            MinRain = Math.Min(MinRain, o.MinRain); MaxRain = Math.Max(MaxRain, o.MaxRain);
            MinFert = Math.Min(MinFert, o.MinFert); MaxFert = Math.Max(MaxFert, o.MaxFert);
            MinForest = Math.Min(MinForest, o.MinForest); MaxForest = Math.Max(MaxForest, o.MaxForest);
            Weight = Math.Max(Weight, o.Weight);
        }
    }

    /// <summary>The climate at one spot, in worldgen units.</summary>
    public struct ClimateSample
    {
        public float Temp;    // °C
        public float Rain;    // 0-255
        public float Fert;    // 0-255
        public float Forest;  // 0-255, the world's forest map

        public ClimateSample(float temp, float rain, float fert, float forest)
        {
            Temp = temp; Rain = rain; Fert = fert; Forest = forest;
        }
    }

    /// <summary>A species the mod can plant: its traits, climate and the blocks that make it.</summary>
    public class Species
    {
        public string Wood;
        public SpeciesTraits Traits;
        /// <summary>Null when the game's worldgen table doesn't list this tree: it is then allowed anywhere its parents grow.</summary>
        public ClimateRange Climate;

        public Species(string wood, SpeciesTraits traits, ClimateRange climate)
        {
            Wood = wood; Traits = traits; Climate = climate;
        }

        public override string ToString() => Wood;
    }

    /// <summary>The species.json file shipped with the mod.</summary>
    public class SpeciesFile
    {
        public List<SpeciesTraits> Species = new List<SpeciesTraits>();
    }
}
