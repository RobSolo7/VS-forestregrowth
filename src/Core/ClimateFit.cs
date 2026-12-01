using System;

namespace ForestRegrowth.Core
{
    /// <summary>
    /// How well a species suits a spot's climate, using the same rule the game uses to choose trees
    /// at world generation (TreeSupplier.GetRandomGenForClimate): each of temperature, rain,
    /// fertility and forest density is measured against the species' range; inside the range costs
    /// nothing, and a spot well outside it is rejected. Regrowth therefore puts back the trees the
    /// world would have grown there in the first place.
    /// </summary>
    public static class ClimateFit
    {
        static float Dist(float value, int min, int max)
        {
            float mid = (min + max) / 2;          // integer midpoint, like worldgen
            float range = (max - min) / 2;
            if (range == 0) range = 1;
            return Math.Abs(value - mid) / range;
        }

        static double Penalty(float d) => Math.Max(0, 1.2f * d * d - 1);

        /// <summary>
        /// 0-1: the chance worldgen would accept this species here. 1 anywhere inside its range,
        /// falling to 0 a little way outside it. A species with no climate range fits everywhere.
        /// </summary>
        public static float Survival(ClimateRange r, ClimateSample s)
        {
            if (r == null) return 1f;
            double distSq =
                Penalty(Dist(s.Temp, r.MinTemp, r.MaxTemp)) +
                Penalty(Dist(s.Rain, r.MinRain, r.MaxRain)) +
                Penalty(Dist(s.Fert, r.MinFert, r.MaxFert)) +
                Penalty(Dist(s.Forest, r.MinForest, r.MaxForest));
            return (float)Math.Clamp(1 - distSq, 0, 1);
        }

        /// <summary>
        /// The weight worldgen would give this species here when picking which tree to grow:
        /// higher near the middle of its range and for common trees. Used to choose a species for
        /// clearings and burns with no parent tree to copy.
        /// </summary>
        public static float PickWeight(ClimateRange r, ClimateSample s)
        {
            if (r == null) return 0.25f;
            float survival = Survival(r, s);
            if (survival <= 0) return 0;
            float centre = 1 - (Dist(s.Temp, r.MinTemp, r.MaxTemp) + Dist(s.Rain, r.MinRain, r.MaxRain)
                              + Dist(s.Fert, r.MinFert, r.MaxFert) + Dist(s.Forest, r.MinForest, r.MaxForest)) / 4f;
            return survival * Math.Clamp(centre, 0.05f, 1f) * r.Weight / 100f;
        }
    }
}
