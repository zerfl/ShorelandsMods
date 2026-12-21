using System;
using System.Collections.Generic;
using Lua;

namespace ShorelandsMods.Core
{
    // The names of the game's menus (windows Escape closes, and the settings menu) as mods see them.
    internal static class MenuNames
    {
        public const string ProfileKoi = "profile_koi",
            Settings = "settings",
            Other = "other";

        // The game's window classes (IMenu) by class name.
        static readonly Dictionary<string, string> ByClass = new Dictionary<string, string>
        {
            ["InventoryUIHandler"] = "inventory",
            ["PlayerProfileUI"] = "profile",
            ["OtherstoneStatueMenu"] = "koi_statue",
            ["PetStatueMenu"] = "pet_statue",
            ["CropsOfferingsUI"] = "offering",
            ["OfferingResultsUI"] = "offering_results",
            ["ShopUI"] = "shop",
            ["TravelUI"] = "travel",
            ["FieldUI"] = "island",
            ["InspectInventoryUI"] = "inspect",
            ["KoiMarketSellUI"] = "koi_market",
            ["TradeUI"] = "trade",
            ["Dialog"] = "dialog",
        };

        public static readonly string[] All =
        {
            "inventory",
            "profile",
            ProfileKoi,
            "koi_statue",
            "pet_statue",
            "offering",
            "offering_results",
            "shop",
            "travel",
            "island",
            "inspect",
            "koi_market",
            "trade",
            "dialog",
            Settings,
            Other,
        };

        // A window's name, or null for one that is not the game's (the host's and other plugins' windows). The profile's
        // CosmiKoi window is the statue's list class, told apart by instance.
        public static string Of(string className, bool gameWindow, bool profileKoiWindow) =>
            !gameWindow ? null
            : profileKoiWindow ? ProfileKoi
            : className != null && ByClass.TryGetValue(className, out var name) ? name
            : Other;
    }

    // The game menus open now, oldest first, one entry per window.
    internal sealed class OpenMenus
    {
        readonly List<(object Menu, string Name)> open = new List<(object, string)>();

        public int Count => open.Count;

        // False when the window was open already; it then moves to the end, as the game's own list does.
        public bool Opened(object menu, string name)
        {
            int i = IndexOf(menu);
            if (i >= 0)
            {
                var entry = open[i];
                open.RemoveAt(i);
                open.Add(entry);
                return false;
            }
            open.Add((menu, name));
            return true;
        }

        // The window's name, or null when it was not open.
        public string Closed(object menu)
        {
            int i = IndexOf(menu);
            if (i < 0)
                return null;
            string name = open[i].Name;
            open.RemoveAt(i);
            return name;
        }

        // Takes out the windows that no longer exist (destroyed without the game saying it closed them).
        public List<string> Sweep(Func<object, bool> exists)
        {
            List<string> gone = null;
            for (int i = 0; i < open.Count; i++)
                if (!exists(open[i].Menu))
                {
                    (gone ??= new List<string>()).Add(open[i].Name);
                    open.RemoveAt(i--);
                }
            return gone;
        }

        public List<string> Clear()
        {
            var names = Names();
            open.Clear();
            return names;
        }

        public List<string> Names() => open.ConvertAll(e => e.Name);

        public bool Has(string name) => open.Exists(e => e.Name == name);

        int IndexOf(object menu) => open.FindIndex(e => ReferenceEquals(e.Menu, menu));
    }

    // A list of koi ids, one entry per koi owned, as counts.
    internal static class KoiCounts
    {
        public static SortedDictionary<int, int> Of(int[] ids)
        {
            var counts = new SortedDictionary<int, int>();
            foreach (int id in ids ?? Array.Empty<int>())
                counts[id] = (counts.TryGetValue(id, out int n) ? n : 0) + 1;
            return counts;
        }

        // { [koi id] = count }, as WalletGetKoiCounts gives.
        public static LuaTable Table(SortedDictionary<int, int> counts)
        {
            var t = new LuaTable(0, counts.Count);
            foreach (var kv in counts)
                t[kv.Key] = kv.Value;
            return t;
        }
    }
}
