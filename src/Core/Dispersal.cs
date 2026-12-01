using System;

namespace ForestRegrowth.Core
{
    /// <summary>
    /// Where a seed lands. Real seed shadows are "fat-tailed": most seed falls within a few tree
    /// heights of the parent, but a small share is carried much further by wind gusts, jays,
    /// squirrels and rivers, and those few far seeds are what let a forest jump gaps. Modelled as
    /// a 2D exponential kernel for most seed plus a long-distance share.
    /// </summary>
    public static class Dispersal
    {
        static double Exp(Random rng) => -Math.Log(1 - rng.NextDouble());

        /// <summary>Distance in blocks for one seed.</summary>
        /// <param name="mean">The species' average seed distance.</param>
        /// <param name="longShare">0-1: share of seeds carried far (birds, gusts).</param>
        /// <param name="longFactor">How much further the far seeds go on average.</param>
        /// <param name="max">Nothing lands further than this.</param>
        public static double Distance(Random rng, double mean, double longShare, double longFactor, double max)
        {
            mean = Math.Max(0.5, mean);
            double d = rng.NextDouble() < longShare
                ? mean * longFactor * Exp(rng)
                : mean / 2 * (Exp(rng) + Exp(rng));   // gamma(2): a 2D exponential kernel, mean = `mean`
            return Math.Clamp(d, 1, Math.Max(1, max));
        }

        /// <summary>Offset in whole blocks from the parent's trunk for one seed.</summary>
        public static (int dx, int dz) Offset(Random rng, double mean, double longShare, double longFactor, double max)
        {
            double d = Distance(rng, mean, longShare, longFactor, max);
            double a = rng.NextDouble() * Math.PI * 2;
            int dx = (int)Math.Round(Math.Cos(a) * d), dz = (int)Math.Round(Math.Sin(a) * d);
            if (dx == 0 && dz == 0) dx = rng.Next(2) == 0 ? 1 : -1;   // never onto the trunk itself
            return (dx, dz);
        }
    }
}
