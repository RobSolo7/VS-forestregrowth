using System;
using System.Collections.Generic;
using System.Linq;

namespace ForestRegrowth.Core
{
    /// <summary>Every species the mod can plant, keyed by wood code.</summary>
    public class SpeciesCatalog
    {
        readonly Dictionary<string, Species> byWood = new Dictionary<string, Species>();

        public IEnumerable<Species> All => byWood.Values.OrderBy(s => s.Wood);
        public int Count => byWood.Count;

        public void Add(Species s) => byWood[s.Wood] = s;

        /// <summary>The species for a wood code, or null if the mod doesn't know it or it is turned off.</summary>
        public Species Get(string wood)
        {
            if (wood == null || !byWood.TryGetValue(wood, out var s) || !s.Traits.Enabled) return null;
            return s;
        }

        /// <summary>
        /// Picks a species for a spot with no parent tree to copy (a clearing, or a burn after its own
        /// trees' seed). Weighted as worldgen would weight them here, with pioneers boosted.
        /// </summary>
        public Species ChooseForClimate(ClimateSample climate, Random rng, float pioneerBoost, bool climateKnownOnly = true)
        {
            double total = 0;
            var weights = new List<(Species, double)>();
            foreach (var s in byWood.Values)
            {
                if (!s.Traits.Enabled) continue;
                if (climateKnownOnly && s.Climate == null) continue;   // unknown modded trees only spread from their own parents
                double w = ClimateFit.PickWeight(s.Climate, climate);
                if (s.Traits.Pioneer) w *= pioneerBoost;
                if (w <= 0) continue;
                weights.Add((s, w));
                total += w;
            }
            if (total <= 0) return null;
            double pick = rng.NextDouble() * total;
            foreach (var (s, w) in weights)
            {
                pick -= w;
                if (pick <= 0) return s;
            }
            return weights[weights.Count - 1].Item1;
        }
    }
}
