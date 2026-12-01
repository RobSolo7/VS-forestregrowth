using System;
using System.Collections.Generic;
using System.Text;
using ForestRegrowth.Core;

/// <summary>
/// A flat grid world for the offline checks and the simulation pictures: one ground block per
/// cell, trees as single trunks with a canopy around them, saplings that grow into trees on the
/// game's timer. Runs the mod's own regrowth rules unchanged.
/// </summary>
public class SimForest : IForestWorld
{
    public enum Ground : byte { Grass, ForestFloor, Path, Water }

    public readonly int W, H;
    public readonly Ground[] ground;
    public readonly string[] tree;          // grown tree trunk
    public readonly string[] sapling;       // seed or sapling
    public readonly double[] plantedDay;
    public readonly bool[] claimed;
    public readonly byte[] forestMap;       // the world's forest density, 0-255
    public float Temp = 12, Rain = 160, Fert = 160;
    public double Day;
    /// <summary>Days from a seed being planted to it being a grown tree (1.5 sprout + ~8 sapling in vanilla).</summary>
    public double DaysToTree = 10;
    /// <summary>Canopy reach of a grown tree, in blocks.</summary>
    public int CanopyRadius = 2;
    public readonly List<(int x, int z, string wood, PlantCause cause)> Plantings = new List<(int, int, string, PlantCause)>();

    public SimForest(int w, int h)
    {
        W = w; H = h;
        ground = new Ground[w * h];
        tree = new string[w * h];
        sapling = new string[w * h];
        plantedDay = new double[w * h];
        claimed = new bool[w * h];
        forestMap = new byte[w * h];
        for (int i = 0; i < forestMap.Length; i++) forestMap[i] = 255;
    }

    bool In(int x, int z) => x >= 0 && z >= 0 && x < W && z < H;
    int I(int x, int z) => z * W + x;

    public bool Shaded(int x, int z)
    {
        for (int dx = -CanopyRadius; dx <= CanopyRadius; dx++)
            for (int dz = -CanopyRadius; dz <= CanopyRadius; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                int ax = x + dx, az = z + dz;
                if (In(ax, az) && tree[I(ax, az)] != null) return true;
            }
        return false;
    }

    public Column Probe(int x, int z)
    {
        var c = new Column();
        if (!In(x, z)) return c;
        int i = I(x, z);
        c.Loaded = true;
        c.GroundY = 0;
        c.Trunk = tree[i];
        c.Sapling = sapling[i] != null;
        c.Canopy = Shaded(x, z);
        c.ForestFloor = ground[i] == Ground.ForestFloor;
        c.GroundOk = (ground[i] == Ground.Grass || ground[i] == Ground.ForestFloor) && c.Trunk == null && !c.Sapling;
        c.Claimed = claimed[i];
        return c;
    }

    public int CountWoody(int x, int groundY, int z, int radius, int minSpacing, out bool tooClose)
    {
        tooClose = false;
        int n = 0;
        for (int dx = -radius; dx <= radius; dx++)
            for (int dz = -radius; dz <= radius; dz++)
            {
                int d2 = dx * dx + dz * dz;
                if (d2 > radius * radius) continue;
                int ax = x + dx, az = z + dz;
                if (!In(ax, az)) continue;
                int i = I(ax, az);
                if (tree[i] == null && sapling[i] == null) continue;
                n++;
                if (d2 < minSpacing * minSpacing) tooClose = true;
            }
        return n;
    }

    public ClimateSample ClimateAt(int x, int groundY, int z) =>
        new ClimateSample(Temp, Rain, Fert, In(x, z) ? forestMap[I(x, z)] : 0);

    public bool Plant(Species species, int x, int groundY, int z, PlantCause cause)
    {
        if (!In(x, z)) return false;
        int i = I(x, z);
        if (tree[i] != null || sapling[i] != null) return false;
        sapling[i] = species.Wood;
        plantedDay[i] = Day;
        Plantings.Add((x, z, species.Wood, cause));
        return true;
    }

    public void SetTree(int x, int z, string wood) { if (In(x, z)) { tree[I(x, z)] = wood; sapling[I(x, z)] = null; } }
    public string TreeAt(int x, int z) => In(x, z) ? tree[I(x, z)] : null;
    public string SaplingAt(int x, int z) => In(x, z) ? sapling[I(x, z)] : null;

    /// <summary>Advances time: saplings old enough become trees.</summary>
    public void Advance(double days)
    {
        Day += days;
        for (int i = 0; i < sapling.Length; i++)
        {
            if (sapling[i] == null || Day - plantedDay[i] < DaysToTree) continue;
            tree[i] = sapling[i];
            sapling[i] = null;
        }
    }

    public int CountTrees(Func<int, int, bool> where = null)
    {
        int n = 0;
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
            if (tree[I(x, z)] != null && (where == null || where(x, z))) n++;
        return n;
    }

    public int CountSaplings(Func<int, int, bool> where = null)
    {
        int n = 0;
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
            if (sapling[I(x, z)] != null && (where == null || where(x, z))) n++;
        return n;
    }

    /// <summary>One character per cell, for the simulation pictures: tree = species letter, sapling = lowercase.</summary>
    public string Snapshot()
    {
        var sb = new StringBuilder(W * H);
        for (int z = 0; z < H; z++)
            for (int x = 0; x < W; x++)
            {
                int i = I(x, z);
                if (tree[i] != null) sb.Append(char.ToUpperInvariant(tree[i][0]));
                else if (sapling[i] != null) sb.Append(char.ToLowerInvariant(sapling[i][0]));
                else if (ground[i] == Ground.Path) sb.Append('=');
                else if (ground[i] == Ground.Water) sb.Append('~');
                else if (claimed[i]) sb.Append('#');
                else if (ground[i] == Ground.ForestFloor) sb.Append(',');
                else sb.Append('.');
            }
        return sb.ToString();
    }
}
