using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ForestRegrowth.Core
{
    /// <summary>
    /// Where the mod planted trees, and when. Real trees take years to bear seed (birch about ten,
    /// oak several decades); in the game a sapling is a full-size tree in about ten days. Without
    /// this, every new tree would start seeding at once and forests would spread exponentially.
    /// Players' own plantings aren't tracked, so they seed straight away, like worldgen trees.
    /// </summary>
    public class YoungTrees
    {
        const int FileVersion = 1;
        readonly Dictionary<long, double> planted = new Dictionary<long, double>();

        public int Count => planted.Count;

        static long Key(int x, int z) => ((long)x << 32) | (uint)z;

        public void Add(int x, int z, double day) => planted[Key(x, z)] = day;

        /// <summary>True while the tree at this column is too young to seed.</summary>
        public bool IsYoung(int x, int z, double nowDays, double ageDays) =>
            planted.TryGetValue(Key(x, z), out double day) && nowDays - day < ageDays;

        /// <summary>Forgets trees old enough to seed.</summary>
        public void Expire(double nowDays, double ageDays)
        {
            foreach (var k in planted.Where(kv => nowDays - kv.Value >= ageDays).Select(kv => kv.Key).ToList()) planted.Remove(k);
        }

        public byte[] Serialize()
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms))
            {
                w.Write(FileVersion);
                w.Write(planted.Count);
                foreach (var kv in planted) { w.Write(kv.Key); w.Write(kv.Value); }
            }
            return ms.ToArray();
        }

        public bool Load(byte[] data)
        {
            planted.Clear();
            if (data == null || data.Length == 0) return true;
            try
            {
                using var r = new BinaryReader(new MemoryStream(data));
                if (r.ReadInt32() != FileVersion) return false;
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++) planted[r.ReadInt64()] = r.ReadDouble();
                return true;
            }
            catch (Exception)
            {
                planted.Clear();
                return false;
            }
        }
    }
}
