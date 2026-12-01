using System;
using ForestRegrowth.Core;
using ForestRegrowth.Data;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ForestRegrowth.World
{
    /// <summary>The live game world, as the regrowth rules see it. Main-thread only.</summary>
    public class GameForest : IForestWorld
    {
        readonly ICoreServerAPI sapi;
        readonly TreeBlocks blocks;
        readonly Func<RegrowthConfig> config;
        readonly BlockPos pos = new BlockPos(0, 0, 0, 0);
        readonly BlockPos tmp = new BlockPos(0, 0, 0, 0);

        /// <summary>How far below the top of a column to look for the ground (the tallest trees).</summary>
        const int MaxDepth = 64;

        public GameForest(ICoreServerAPI sapi, TreeBlocks blocks, Func<RegrowthConfig> config)
        {
            this.sapi = sapi; this.blocks = blocks; this.config = config;
        }

        IBlockAccessor Ba => sapi.World.BlockAccessor;

        public Column Probe(int x, int z)
        {
            var col = new Column();
            var ba = Ba;
            pos.Set(x, 1, z);
            if (!ba.IsValidPos(pos) || ba.GetMapChunkAtBlockPos(pos) == null) return col;

            int top = Math.Min(ba.GetRainMapHeightAt(pos) + 1, ba.MapSizeY - 1);
            Block above = null;
            string trunkAbove = null;
            for (int y = top; y > Math.Max(0, top - MaxDepth); y--)
            {
                pos.Set(x, y, z);
                if (ba.GetChunkAtBlockPos(pos) == null) return col;   // not loaded: col.Loaded stays false
                var b = ba.GetBlock(pos);
                int id = b.BlockId;

                if (id == 0) { above = b; trunkAbove = null; continue; }
                if (blocks.LeafWood.ContainsKey(id)) { col.Canopy = true; above = b; trunkAbove = null; continue; }
                if (blocks.TrunkWood.TryGetValue(id, out var wood)) { trunkAbove = wood; above = b; continue; }
                if (b.BlockMaterial == EnumBlockMaterial.Plant || b.BlockMaterial == EnumBlockMaterial.Snow && b.Replaceable >= 5000)
                {
                    if (blocks.Saplings.Contains(id)) col.Sapling = true;
                    above = b; trunkAbove = null;
                    continue;
                }

                // The first block that isn't air, foliage or a plant is the ground (or water, a roof, a road...).
                col.Loaded = true;
                col.GroundY = y;
                col.Trunk = trunkAbove;
                if (b.IsLiquid() || b.BlockMaterial == EnumBlockMaterial.Ice) return col;

                col.ForestFloor = blocks.ForestFloor.Contains(id);
                bool aboveFree = above == null || above.BlockId == 0 || blocks.Replaceable.Contains(above.BlockId);
                if (aboveFree)
                {
                    tmp.Set(x, y + 1, z);
                    aboveFree = ba.GetBlock(tmp, BlockLayersAccess.Fluid).BlockId == 0;   // reeds in water, flooded spots
                }
                col.GroundOk = blocks.Ground.Contains(id) && aboveFree && trunkAbove == null && !col.Sapling;
                if (col.GroundOk && config().Ground.RespectLandClaims)
                {
                    var claims = sapi.World.Claims.Get(pos);
                    col.Claimed = claims != null && claims.Length > 0;
                }
                return col;
            }
            return col;
        }

        public int CountWoody(int x, int groundY, int z, int radius, int minSpacing, out bool tooClose)
        {
            tooClose = false;
            int count = 0, r2 = radius * radius, s2 = minSpacing * minSpacing;
            var ba = Ba;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    int d2 = dx * dx + dz * dz;
                    if (d2 > r2) continue;
                    for (int dy = -1; dy <= 3; dy++)
                    {
                        tmp.Set(x + dx, groundY + dy, z + dz);
                        int id = ba.GetBlockId(tmp);
                        if (id == 0 || !(blocks.TrunkWood.ContainsKey(id) || blocks.Saplings.Contains(id))) continue;
                        count++;
                        if (d2 < s2) tooClose = true;
                        break;   // one per column
                    }
                }
            }
            return count;
        }

        public ClimateSample ClimateAt(int x, int groundY, int z)
        {
            tmp.Set(x, groundY + 1, z);
            var c = Ba.GetClimateAt(tmp, EnumGetClimateMode.WorldGenValues);
            if (c == null) return new ClimateSample(15, 128, 128, 128);
            return new ClimateSample(c.Temperature, c.WorldgenRainfall * 255f, c.Fertility * 255f, c.ForestDensity * 255f);
        }

        public bool Plant(Species species, int x, int groundY, int z, PlantCause cause)
        {
            if (!blocks.Plantable.TryGetValue(species.Wood, out var p)) return false;
            var at = new BlockPos(x, groundY + 1, z, 0);
            // Planted as a seed in a dirt mound, exactly as if a player had sown a tree seed: it
            // sprouts into a sapling and grows into a tree on the game's own timer.
            var stack = p.seed != null ? new ItemStack(p.seed) : null;
            Ba.SetBlock(p.sapling.BlockId, at, stack);
            if (config().LogPlanting)
                sapi.Logger.Notification("[forestregrowth] {0} {1} at {2}", cause, species.Wood, at);
            return true;
        }
    }
}
