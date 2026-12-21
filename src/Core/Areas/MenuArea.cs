using System.Collections.Generic;
using Lua;

namespace ShorelandsMods.Core.Areas
{
    // The game side of the game menus (Game/Areas/GameMenus.cs; a fake offline). Its hooks call MenuArea's Opened,
    // Closed and KoiShown from inside the game's own methods.
    internal interface IGameMenus
    {
        // Each patches its part of the game; false (or a throw) when a game update removed it.
        bool HookMenus();
        bool HookSettings();
        bool HookInventory();
        bool HookProfileKoi();

        bool InWorld { get; }
        bool InventoryOpen { get; }

        // A window object the game may destroy without saying that it closed.
        bool Exists(object menu);
    }

    // The game's menus: which are open, their callbacks and sounds, and the CosmiKoi list a profile shows.
    internal sealed class MenuArea : Area
    {
        readonly IGameMenus game;
        readonly OpenMenus open = new OpenMenus();
        GameHook menus,
            settings,
            inventory,
            koi;
        string koiPlayer;
        SortedDictionary<int, int> koiCounts;

        public MenuArea(IGameMenus game)
        {
            this.game = game;
        }

        public override string Name => "Game menus";

        protected internal override void Register(AreaSetup s)
        {
            menus = s.Hook(
                "EscapeMenus.Opened, Closed, PlayerProfileUI.cosmikoiWindow",
                "the game's menus",
                game.HookMenus
            );
            settings = s.Hook("SettingsMenu.Open, Close", "the settings menu as a game menu", game.HookSettings);
            inventory = s.Hook("InventoryUIHandler.IsOpen", "whether your inventory is open", game.HookInventory);
            koi = s.Hook(
                "PlayerProfileUI.OpenCosmiKoiWindow, currentProfile",
                "the CosmiKoi list of a profile",
                game.HookProfileKoi
            );
            s.Function(
                    "InventoryIsOpen() -> open:boolean|nil",
                    "true while your inventory (the bag window) is open; nil when you are not in the world",
                    c => c.Return(game.InWorld ? game.InventoryOpen : LuaValue.Nil)
                )
                .Needs(inventory, LuaValue.Nil);
            s.Function(
                    "MenuIsOpen( name:string ) -> open:boolean|nil",
                    "whether a game menu of that name is open (names as OnMenuOpened gets them); nil when you are not "
                        + "in the world, and for a name that is no menu's",
                    IsOpen
                )
                .Needs(menus, LuaValue.Nil);
            s.Function(
                    "MenuGetOpen() -> names:table|nil",
                    "the game menus open now as a list of names, oldest first (a name twice for two windows of a "
                        + "kind, like two dialogs); {} when none is; nil when you are not in the world",
                    c => c.Return(game.InWorld ? List(open.Names()) : LuaValue.Nil)
                )
                .Needs(menus, LuaValue.Nil);
            s.Function(
                    "ProfileKoiGet() -> player:string|nil, koi:table|nil",
                    "while a profile's CosmiKoi window is open: the name the profile shows and the CosmiKoi that "
                        + "player owns, { [koi id] = how many } as WalletGetKoiCounts gives; nil, nil when no such "
                        + "window is open (it closed, or another profile opened)",
                    c =>
                        koiCounts != null && game.InWorld
                            ? c.Return(koiPlayer, KoiCounts.Table(koiCounts))
                            : c.Return(LuaValue.Nil, LuaValue.Nil)
                )
                .Needs(koi, LuaValue.Nil);
            s.Callback(
                "OnMenuOpened( name:string )",
                "a game menu opened: "
                    + string.Join(", ", MenuNames.All)
                    + " (\"other\": a game window the host does not know yet). Never for a mod's window. Runs in the "
                    + "frame after the game opened it"
            );
            s.Callback(
                "OnMenuClosed( name:string )",
                "a game menu closed, also when it went away with the world (logout): each OnMenuOpened gets one "
                    + "OnMenuClosed with the same name"
            );
            s.Callback(
                "OnProfileKoiShown( player:string, koi:table )",
                "you opened the CosmiKoi window on a profile (also your own) and the game showed the list: the name "
                    + "the profile shows and { [koi id] = how many }, as ProfileKoiGet gives. Not for an answer that "
                    + "came after the profile closed (the game shows none)"
            );
        }

        int IsOpen(ApiCall c)
        {
            string name = c.String(1, "name");
            if (System.Array.IndexOf(MenuNames.All, name) < 0)
            {
                c.Refuse(
                    1,
                    "\""
                        + TextEscape.Clip(name, 40)
                        + "\" is no game menu; the names are "
                        + string.Join(", ", MenuNames.All)
                );
                return c.Return(LuaValue.Nil);
            }
            return c.Return(game.InWorld ? open.Has(name) : LuaValue.Nil);
        }

        static LuaTable List(List<string> names)
        {
            var t = new LuaTable(names.Count, 0);
            for (int i = 0; i < names.Count; i++)
                t[i + 1] = names[i];
            return t;
        }

        // ---- from the game's hooks, inside the game's own calls: no Lua here ----

        public void Opened(object menu, string name)
        {
            if (menu == null || name == null || !game.InWorld || !open.Opened(menu, name))
                return;
            Host.Area<SoundArea>()?.Event("menu_open_" + name, "menu_open");
            Host.Post(() => Host.Fire("OnMenuOpened", name));
        }

        public void Closed(object menu)
        {
            string name = open.Closed(menu);
            if (name == null)
                return;
            Host.Area<SoundArea>()?.Event("menu_close_" + name, "menu_close");
            Gone(name);
        }

        // The profile's CosmiKoi window shows this list (the game opened it in answer to the player's click).
        public void KoiShown(string player, int[] koi)
        {
            if (!game.InWorld || !open.Has(MenuNames.ProfileKoi))
                return;
            var counts = KoiCounts.Of(koi);
            koiPlayer = player ?? "";
            koiCounts = counts;
            string name = koiPlayer;
            Host.Post(() => Host.Fire("OnProfileKoiShown", 2, () => new Args(name, KoiCounts.Table(counts))));
        }

        void Gone(string name)
        {
            if (name == MenuNames.ProfileKoi)
            {
                koiPlayer = null;
                koiCounts = null;
            }
            Host.Post(() => Host.Fire("OnMenuClosed", name));
        }

        protected internal override void Update(double now)
        {
            if (open.Count == 0)
                return;
            var gone = game.InWorld ? open.Sweep(game.Exists) : open.Clear();
            if (gone != null)
                foreach (var name in gone)
                    Gone(name);
        }
    }
}
