using System;
using ForestRegrowth.Core;
using ForestRegrowth.Data;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ForestRegrowth.World
{
    /// <summary>
    /// Watches for fire and lightning in forests and records the damage as scars, so the patch can
    /// recover. The game deletes a log or leaf block when fire finishes burning it, leaving no trace;
    /// this remembers what grew there.
    /// </summary>
    public class Disturbances
    {
        readonly ICoreServerAPI sapi;
        readonly TreeBlocks blocks;
        readonly ScarMap scars;
        readonly Func<RegrowthConfig> config;
        WeatherSystemServer weather;

        public int BurnedBlocks, Strikes, CrownsDamaged;

        public Disturbances(ICoreServerAPI sapi, TreeBlocks blocks, ScarMap scars, Func<RegrowthConfig> config)
        {
            this.sapi = sapi; this.blocks = blocks; this.scars = scars; this.config = config;
        }

        public void Start()
        {
            weather = sapi.ModLoader.GetModSystem<WeatherSystemServer>();
            if (weather != null) weather.OnLightningImpactEnd += OnLightning;
        }

        public void Stop()
        {
            if (weather != null) weather.OnLightningImpactEnd -= OnLightning;
            weather = null;
        }

        /// <summary>Called (via the fire patch) just before fire deletes the block it was burning.</summary>
        public void OnBurnedOut(BlockPos fuelPos)
        {
            var cfg = config();
            if (!cfg.Enabled || !cfg.Fire.Enabled || fuelPos == null || fuelPos.dimension != 0) return;
            var ba = sapi.World.BlockAccessor;
            int id = ba.GetBlockId(fuelPos);
            bool isLog = blocks.TrunkWood.TryGetValue(id, out var wood);
            if (!isLog && !blocks.LeafWood.TryGetValue(id, out wood)) return;

            RootSpot? root = null;
            if (isLog)
            {
                // The bottom log of a trunk: its roots are in the ground below.
                var below = fuelPos.DownCopy();
                int belowId = ba.GetBlockId(below);
                if (blocks.Ground.Contains(belowId)) root = new RootSpot { X = below.X, Y = below.Y, Z = below.Z, Wood = wood };
            }
            scars.Record(fuelPos.X, fuelPos.Z, wood, isLog, root, sapi.World.Calendar.TotalDays, ScarCause.Fire);
            BurnedBlocks++;
        }

        /// <summary>
        /// A strike on a tree can blast the leaves around where it hit, opening a gap in the canopy.
        /// If the world has lightning fires turned on, the game may also set it alight, and the fire
        /// is then recorded as it burns.
        /// </summary>
        void OnLightning(ref Vec3d impactPos, ref EnumHandling handling)
        {
            if (handling != EnumHandling.PassThrough) return;   // a lightning rod took it
            var cfg = config();
            if (!cfg.Enabled || !cfg.Lightning.Enabled) return;
            var hit = impactPos.AsBlockPos.Down();   // the impact point is one above the top block
            if (hit.dimension != 0) return;
            Strikes++;
            var ba = sapi.World.BlockAccessor;
            int id = ba.GetBlockId(hit);
            string wood;
            if (!blocks.LeafWood.TryGetValue(id, out wood) && !blocks.TrunkWood.TryGetValue(id, out wood)) return;
            if (sapi.World.Rand.NextDouble() >= cfg.Lightning.CrownDamageChance) return;
            if (cfg.Ground.RespectLandClaims && sapi.World.Claims.Get(hit)?.Length > 0) return;

            float r = Math.Clamp(cfg.Lightning.CrownDamageRadius, 0.5f, 5f);
            int ri = (int)Math.Ceiling(r);
            var p = new BlockPos(0, 0, 0, 0);
            int removed = 0;
            for (int dx = -ri; dx <= ri; dx++)
                for (int dy = -ri; dy <= ri; dy++)
                    for (int dz = -ri; dz <= ri; dz++)
                    {
                        if (dx * dx + dy * dy + dz * dz > r * r) continue;
                        p.Set(hit.X + dx, hit.Y + dy, hit.Z + dz);
                        if (!blocks.LeafWood.ContainsKey(ba.GetBlockId(p))) continue;
                        ba.SetBlock(0, p);
                        removed++;
                    }
            if (removed == 0) return;
            CrownsDamaged++;
            scars.Record(hit.X, hit.Z, wood, false, null, sapi.World.Calendar.TotalDays, ScarCause.Lightning);
            if (cfg.LogPlanting) sapi.Logger.Notification("[forestregrowth] Lightning blasted {0} leaves off a {1} at {2}", removed, wood, hit);
        }
    }
}
