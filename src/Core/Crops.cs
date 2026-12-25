using System.Collections.Generic;
using Lua;

namespace ShorelandsMods.Core
{
    // One planted crop. Mods never learn where it stands: with the place, an outside tool could harvest by itself.
    internal struct Planted
    {
        public (int X, int Y) Cell;
        public int Crop,
            Item,
            Stage,
            Stages;
        public string Name;
        public bool Watered;

        public bool Ready => Stages > 0 && Stage >= Stages;

        public LuaTable ToLua()
        {
            var t = new LuaTable(0, 7);
            t["crop"] = Crop;
            t["item"] = Item;
            t["name"] = Name ?? "";
            t["stage"] = Stage;
            t["stages"] = Stages;
            t["ready"] = Ready;
            t["watered"] = Watered;
            return t;
        }

        public static LuaTable List(IReadOnlyList<Planted> crops)
        {
            var t = new LuaTable(crops.Count, 0);
            for (int i = 0; i < crops.Count; i++)
                t[i + 1] = crops[i].ToLua();
            return t;
        }
    }

    // Fires OnCropsChanged for every change of the own field, and OnCropsRipened for crops seen growing before. What
    // ripens within GatherSeconds is one call.
    internal sealed class CropWatch
    {
        public const double GatherSeconds = 0.5;

        Dictionary<(int, int), (int Crop, bool Ready)> last;
        readonly List<Planted> ripe = new List<Planted>();
        double firstRipe;

        // crops: the field after a change, null while the own field is not loaded.
        public void Changed(ModHost host, double now, IReadOnlyList<Planted> crops)
        {
            if (crops == null && last == null)
                return;
            if (crops == null)
            {
                last = null;
                ripe.Clear();
            }
            else
            {
                var next = new Dictionary<(int, int), (int, bool)>(crops.Count);
                foreach (var c in crops)
                {
                    if (
                        c.Ready
                        && last != null
                        && last.TryGetValue(c.Cell, out var was)
                        && was.Crop == c.Crop
                        && !was.Ready
                    )
                    {
                        if (ripe.Count == 0)
                            firstRipe = now;
                        ripe.Add(c);
                    }
                    next[c.Cell] = (c.Crop, c.Ready);
                }
                last = next;
            }
            host.Fire("OnCropsChanged");
        }

        public void Update(ModHost host, double now)
        {
            if (ripe.Count == 0 || now - firstRipe < GatherSeconds)
                return;
            var crops = ripe.ToArray();
            ripe.Clear();
            host.Fire("OnCropsRipened", () => Planted.List(crops));
        }
    }
}
