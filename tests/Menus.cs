using System.Collections.Generic;
using System.Linq;
using Lua;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

// The game's menus in memory: the test opens and closes them as the game's hooks would.
sealed class FakeMenus : IGameMenus
{
    public bool InWorld { get; set; } = true;
    public bool InventoryOpen { get; set; }
    public readonly HashSet<object> Destroyed = new HashSet<object>();

    public bool HookMenus() => true;

    public bool HookSettings() => true;

    public bool HookInventory() => true;

    public bool HookProfileKoi() => true;

    public bool Exists(object menu) => !Destroyed.Contains(menu);
}

// Game menus (InventoryIsOpen, MenuGetOpen, OnMenuOpened/Closed, menu sounds) and a profile's CosmiKoi.
static partial class Program
{
    const string MenuSpy =
        @"
function OnMenuOpened(name)
  Out('opened', name, InventoryIsOpen(), MenuIsOpen(name), table.concat(MenuGetOpen(), ','))
end
function OnMenuClosed(name) Out('closed', name, MenuIsOpen(name), table.concat(MenuGetOpen() or { 'nil' }, ',')) end
";

    static void MenuNaming()
    {
        Check(
            MenuNames.Of("InventoryUIHandler", true, false) == "inventory"
                && MenuNames.Of("FieldUI", true, false) == "island"
                && MenuNames.Of("Dialog", true, false) == "dialog",
            "the game's window classes by name"
        );
        Check(
            MenuNames.Of("OtherstoneStatueMenu", true, false) == "koi_statue"
                && MenuNames.Of("OtherstoneStatueMenu", true, true) == "profile_koi",
            "the statue's list class is profile_koi when it is the profile's window"
        );
        Check(MenuNames.Of("NewWindowUI", true, false) == "other", "an unknown game window is other");
        Check(
            MenuNames.Of("ModWindowView", false, false) == null && MenuNames.Of("Dialog", false, false) == null,
            "a window that is not the game's is no game menu"
        );
        var counts = KoiCounts.Of(new[] { 160, 69, 69 });
        Check(
            string.Join(",", counts.Select(kv => kv.Key + "x" + kv.Value)) == "69x2,160x1"
                && KoiCounts.Of(null).Count == 0,
            "one koi id per koi owned becomes counts"
        );
    }

    static void GameMenus()
    {
        var spy = new SpyArea();
        var audio = new FakeAudio();
        var game = new FakeMenus();
        var menus = new MenuArea(game);
        using var rig = new Rig(spy, new SoundArea(audio), menus);
        rig.Mod("m", MenuSpy);
        rig.Mod("snd", null);
        foreach (var n in new[] { "menu_open_inventory", "menu_open", "menu_close" })
            rig.WriteBytes("snd", "sounds/" + n + ".wav", Files.Wav(0.2));
        rig.Start();
        audio.ReadyAll();
        rig.Run(0.05);
        object inventory = new object(),
            shop = new object(),
            modWindow = new object();

        game.InventoryOpen = true;
        menus.Opened(inventory, MenuNames.Of("InventoryUIHandler", true, false));
        Check(spy.Out.Count == 0, "no Lua runs inside the game's call");
        Check(
            audio.Plays.SingleOrDefault() == "menu_open_inventory.wav@1 pack",
            "the menu's own sound plays",
            string.Join("|", audio.Plays)
        );
        rig.Run(0.05);
        Check(
            spy.Out.SingleOrDefault() == "opened\tinventory\ttrue\ttrue\tinventory",
            "OnMenuOpened in the next frame; InventoryIsOpen, MenuIsOpen and MenuGetOpen agree",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();
        audio.Plays.Clear();

        menus.Opened(shop, MenuNames.Of("ShopUI", true, false));
        menus.Opened(inventory, "inventory");
        rig.Run(0.05);
        Check(
            spy.Out.SingleOrDefault() == "opened\tshop\ttrue\ttrue\tshop,inventory" && audio.Plays.Count == 1,
            "a window opened again is no new menu; it moves to the end, as in the game's list",
            string.Join("|", spy.Out)
        );
        Check(audio.Plays.SingleOrDefault() == "menu_open.wav@1 pack", "a menu without its own file: menu_open");
        spy.Out.Clear();
        audio.Plays.Clear();

        menus.Opened(modWindow, MenuNames.Of("ModWindowView", false, false));
        menus.Closed(modWindow);
        rig.Run(0.05);
        Check(spy.Out.Count == 0 && audio.Plays.Count == 0, "a mod's window is no game menu");

        game.InventoryOpen = false;
        menus.Closed(inventory);
        menus.Closed(inventory);
        rig.Run(0.05);
        Check(
            spy.Out.SingleOrDefault() == "closed\tinventory\tfalse\tshop"
                && audio.Plays.SingleOrDefault() == "menu_close.wav@1 pack",
            "OnMenuClosed once, with the close sound",
            string.Join("|", spy.Out) + " / " + string.Join("|", audio.Plays)
        );
        spy.Out.Clear();
        audio.Plays.Clear();

        object first = new object(),
            second = new object();
        menus.Opened(first, "dialog");
        menus.Opened(second, "dialog");
        rig.Run(0.05);
        Check(
            spy.Out.Count == 2 && spy.Out[1] == "opened\tdialog\tfalse\ttrue\tshop,dialog,dialog",
            "two dialogs are two menus, oldest first",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();
        audio.Plays.Clear();

        game.Destroyed.Add(first);
        rig.Run(0.1);
        Check(
            spy.Out.SingleOrDefault() == "closed\tdialog\ttrue\tshop,dialog" && audio.Plays.Count == 0,
            "a window destroyed without closing is closed, without a sound",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();

        game.InWorld = false;
        rig.Run(0.1);
        Check(
            string.Join("|", spy.Out) == "closed\tshop\tnil\tnil|closed\tdialog\tnil\tnil",
            "leaving the world closes every menu",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();
        menus.Opened(new object(), MenuNames.Settings);
        rig.Run(0.1);
        Check(spy.Out.Count == 0 && audio.Plays.Count == 0, "a menu outside the world (the main menu) is none");
        var lua = rig["m"].Lua;
        Check(
            lua.Call(lua.Global("InventoryIsOpen"), Limits.Callback).Type == LuaValueType.Nil
                && lua.Call(lua.Global("MenuGetOpen"), Limits.Callback).Type == LuaValueType.Nil,
            "reads are nil outside the world"
        );
    }

    static void MenuNameRefused()
    {
        var game = new FakeMenus();
        using var rig = new Rig(new SpyArea(), new MenuArea(game));
        rig.Mod("m", "Out(tostring(MenuIsOpen('invetory')), tostring(MenuIsOpen('inventory')))");
        rig.Start();
        Check(
            rig["m"].Status == ModStatus.Loaded && rig.Env.ChatRead.Contains("\"invetory\" is no game menu"),
            "an unknown menu name is told, not an error",
            rig.Env.ChatRead
        );
    }

    static void ProfileKoi()
    {
        var spy = new SpyArea();
        var game = new FakeMenus();
        var menus = new MenuArea(game);
        using var rig = new Rig(spy, menus);
        rig.Mod(
            "k",
            MenuSpy
                + @"
local function list(koi)
  if not koi then return 'nil' end
  local ids = {}
  for id, n in pairs(koi) do ids[#ids + 1] = id .. 'x' .. n end
  table.sort(ids)
  return table.concat(ids, ',')
end
function OnProfileKoiShown(player, koi)
  local p, now = ProfileKoiGet()
  Out('koi', player, list(koi), p, list(now))
  koi[69] = 99
end
function Get()
  local p, koi = ProfileKoiGet()
  Out('get', tostring(p), list(koi))
end
"
        );
        rig.Mod("k2", "function OnProfileKoiShown(player, koi) Out('k2', koi[69]) end");
        rig.Start();
        var lua = rig["k"].Lua;
        void Get() => lua.Call(lua.Global("Get"), Limits.Callback);
        object profile = new object(),
            window = new object();

        menus.Opened(profile, MenuNames.Of("PlayerProfileUI", true, false));
        menus.KoiShown("Bob", new[] { 69, 69, 160 });
        rig.Run(0.05);
        Check(
            spy.Out.SingleOrDefault() == "opened\tprofile\tfalse\ttrue\tprofile",
            "a list without the profile's CosmiKoi window open reaches no mod",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();

        menus.Opened(window, MenuNames.Of("OtherstoneStatueMenu", true, true));
        menus.KoiShown("Bob", new[] { 69, 69, 160 });
        Check(spy.Out.Count == 0, "no Lua runs inside the game's call");
        rig.Run(0.05);
        Check(
            string.Join("|", spy.Out)
                == "opened\tprofile_koi\tfalse\ttrue\tprofile,profile_koi|koi\tBob\t160x1,69x2\tBob\t160x1,69x2|k2\t2",
            "OnMenuOpened, then OnProfileKoiShown once with the counts; each mod its own table",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();
        Get();
        Check(spy.Out.Single() == "get\tBob\t160x1,69x2", "ProfileKoiGet while the window is open", spy.Out.Single());
        spy.Out.Clear();

        menus.Closed(window);
        rig.Run(0.05);
        Get();
        Check(
            string.Join("|", spy.Out) == "closed\tprofile_koi\tfalse\tprofile|get\tnil\tnil",
            "closed: OnMenuClosed, and ProfileKoiGet gives nil, nil",
            string.Join("|", spy.Out)
        );
        spy.Out.Clear();

        menus.Opened(window, "profile_koi");
        menus.KoiShown("Bob", new[] { 1 });
        game.Destroyed.Add(window);
        rig.Run(0.05);
        spy.Out.Clear();
        Get();
        Check(spy.Out.Single() == "get\tnil\tnil", "a window gone without closing drops its list", spy.Out.Single());
    }

    static void TryMenus()
    {
        var spy = new SpyArea();
        using var rig = new Rig(spy, new ToolsArea(new FakeTools()));
        rig.Mod(
            "t",
            @"
function OnMenuOpened(name) Out('opened', name) end
function OnMenuClosed(name) Out('closed', name) end
function OnProfileKoiShown(player, koi)
  local ids = {}
  for id, n in pairs(koi) do ids[#ids + 1] = id .. 'x' .. n end
  table.sort(ids)
  Out('koi', player, table.concat(ids, ','))
end
"
        );
        rig.Start();
        rig.Try("t menu shop");
        Check(spy.Out.LastOrDefault() == "opened\tshop", "menu <name>: OnMenuOpened");
        rig.Try("t menu shop closed");
        Check(spy.Out.LastOrDefault() == "closed\tshop", "menu <name> closed: OnMenuClosed");
        string said = rig.Try("t profilekoi Bob 69x2 160");
        Check(
            spy.Out.LastOrDefault() == "koi\tBob\t160x1,69x2"
                && said.Contains("OnProfileKoiShown(\"Bob\", { [69] = 2, [160] = 1 }) ran ("),
            "profilekoi: the name and the counts, shown as Lua writes them",
            said
        );
        rig.Try("t profilekoi Bob 160 160x3");
        Check(spy.Out.LastOrDefault() == "koi\tBob\t160x4", "the same koi twice adds up", spy.Out.LastOrDefault());
        int calls = spy.Out.Count;
        said = rig.Try("t menu shopp");
        Check(
            said.Contains("the names are inventory, profile") && spy.Out.Count == calls,
            "an unknown menu lists the names and calls nothing",
            said
        );
        said = rig.Try("t profilekoi Bob 69x0");
        Check(
            said.Contains("\"69x0\" is no koi id with a count") && spy.Out.Count == calls,
            "a bad koi word calls nothing",
            said
        );
        said = rig.Try("t");
        Check(
            said.Contains("menu <name> (OnMenuOpened)")
                && said.Contains("menu <name> closed (OnMenuClosed)")
                && said.Contains("profilekoi <name> <koi id>[x<count>] ... (OnProfileKoiShown)"),
            "/try <mod> lists them",
            said
        );
    }
}
