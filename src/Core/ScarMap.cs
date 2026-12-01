using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ForestRegrowth.Core
{
    public enum ScarCause { Fire = 0, Lightning = 1 }

    /// <summary>A tree that burned (or was struck) and may sprout again from its roots.</summary>
    public struct RootSpot
    {
        public int X, Y, Z;     // the ground block the trunk stood on
        public string Wood;
    }

    /// <summary>
    /// An 8x8 patch of forest that burned or was struck by lightning, remembered so it can recover
    /// the way real forests do: a flush of pioneers and fire-adapted seed, and burned trees
    /// sprouting from their roots.
    /// </summary>
    public class Scar
    {
        public int CellX, CellZ;
        public ScarCause Cause;
        /// <summary>In-game day the patch last burned.</summary>
        public double StartDays;
        /// <summary>Wood code -> how much of it burned here (logs count 4, leaves 1).</summary>
        public Dictionary<string, int> Burned = new Dictionary<string, int>();
        public List<RootSpot> Roots = new List<RootSpot>();
        public int Planted;

        public int MinX => CellX * ScarMap.CellSize;
        public int MinZ => CellZ * ScarMap.CellSize;
        public int CentreX => MinX + ScarMap.CellSize / 2;
        public int CentreZ => MinZ + ScarMap.CellSize / 2;
    }

    /// <summary>All remembered scars, saved with the world.</summary>
    public class ScarMap
    {
        public const int CellSize = 8;
        public const int MaxRootsPerScar = 16;
        const int FileVersion = 1;

        readonly Dictionary<long, Scar> scars = new Dictionary<long, Scar>();

        public int Count => scars.Count;
        public IEnumerable<Scar> All => scars.Values;

        static long Key(int cx, int cz) => ((long)cx << 32) | (uint)cz;
        static int Cell(int v) => (int)Math.Floor(v / (double)CellSize);

        public Scar At(int x, int z) => scars.TryGetValue(Key(Cell(x), Cell(z)), out var s) ? s : null;

        /// <summary>Records one burned or struck block. <paramref name="root"/> is set for a trunk's bottom log.</summary>
        public Scar Record(int x, int z, string wood, bool isLog, RootSpot? root, double nowDays, ScarCause cause)
        {
            int cx = Cell(x), cz = Cell(z);
            long key = Key(cx, cz);
            if (!scars.TryGetValue(key, out var s))
            {
                scars[key] = s = new Scar { CellX = cx, CellZ = cz, Cause = cause };
            }
            // The clock starts when the burning stops: a fire takes minutes, so every burned block moves it on.
            s.StartDays = Math.Max(s.StartDays, nowDays);
            if (cause == ScarCause.Fire) s.Cause = ScarCause.Fire;
            if (!string.IsNullOrEmpty(wood))
            {
                s.Burned.TryGetValue(wood, out int n);
                s.Burned[wood] = n + (isLog ? 4 : 1);
            }
            if (root != null && s.Roots.Count < MaxRootsPerScar && !s.Roots.Any(r => r.X == root.Value.X && r.Z == root.Value.Z))
                s.Roots.Add(root.Value);
            return s;
        }

        public void Remove(Scar s) => scars.Remove(Key(s.CellX, s.CellZ));
        public void Clear() => scars.Clear();

        /// <summary>Forgets scars older than <paramref name="maxAgeDays"/>.</summary>
        public int Expire(double nowDays, double maxAgeDays)
        {
            var old = scars.Where(kv => nowDays - kv.Value.StartDays > maxAgeDays).Select(kv => kv.Key).ToList();
            foreach (var k in old) scars.Remove(k);
            return old.Count;
        }

        public byte[] Serialize()
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms))
            {
                w.Write(FileVersion);
                w.Write(scars.Count);
                foreach (var s in scars.Values)
                {
                    w.Write(s.CellX); w.Write(s.CellZ); w.Write((int)s.Cause); w.Write(s.StartDays); w.Write(s.Planted);
                    w.Write(s.Burned.Count);
                    foreach (var kv in s.Burned) { w.Write(kv.Key); w.Write(kv.Value); }
                    w.Write(s.Roots.Count);
                    foreach (var r in s.Roots) { w.Write(r.X); w.Write(r.Y); w.Write(r.Z); w.Write(r.Wood ?? ""); }
                }
            }
            return ms.ToArray();
        }

        /// <summary>Replaces the contents with saved data. Unreadable data leaves the map empty and returns false.</summary>
        public bool Load(byte[] data)
        {
            scars.Clear();
            if (data == null || data.Length == 0) return true;
            try
            {
                using var r = new BinaryReader(new MemoryStream(data));
                int version = r.ReadInt32();
                if (version != FileVersion) return false;
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var s = new Scar { CellX = r.ReadInt32(), CellZ = r.ReadInt32(), Cause = (ScarCause)r.ReadInt32(), StartDays = r.ReadDouble(), Planted = r.ReadInt32() };
                    int b = r.ReadInt32();
                    for (int j = 0; j < b; j++) s.Burned[r.ReadString()] = r.ReadInt32();
                    int rc = r.ReadInt32();
                    for (int j = 0; j < rc; j++) s.Roots.Add(new RootSpot { X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(), Wood = r.ReadString() });
                    scars[Key(s.CellX, s.CellZ)] = s;
                }
                return true;
            }
            catch (Exception)
            {
                scars.Clear();
                return false;
            }
        }
    }
}
