using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ReworkedCopium;
using ReworkedCopium.Inventory;
using ReworkedCopium.UI;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

namespace ShorelandsMods.Game.Areas
{
    // The game's menus for MenuArea: postfixes on the game's own bookkeeping, which every window that Escape closes
    // calls, and on the settings menu. They copy what they need and catch everything.
    internal sealed class GameMenus : IGameMenus
    {
        static GameMenus instance;
        readonly Harmony harmony;
        readonly Func<bool> inWorld;
        readonly Action<string> logError;
        Assembly gameAssembly;
        bool failed;

        public MenuArea Area;

        public GameMenus(Harmony harmony, Func<bool> inWorld, Action<string> logError)
        {
            this.harmony = harmony;
            this.inWorld = inWorld;
            this.logError = logError;
            instance = this;
        }

        public bool InWorld => inWorld();

        public bool InventoryOpen => IsInventoryOpen();

        public bool Exists(object menu) => menu is UnityEngine.Object o ? o != null : menu != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool IsInventoryOpen() => InventoryUIHandler.IsOpen;

        void Failed(Exception e)
        {
            if (failed)
                return;
            failed = true;
            logError("game menus failed in a game method (logged once): " + e);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool HookInventory()
        {
            _ = IsInventoryOpen();
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool HookMenus()
        {
            gameAssembly = typeof(IMenu).Assembly;
            G.ProfileWindow = AccessTools.FieldRefAccess<PlayerProfileUI, OtherstoneStatueMenu>("cosmikoiWindow");
            var opened = AccessTools.Method(typeof(EscapeMenus), nameof(EscapeMenus.Opened));
            var closed = AccessTools.Method(typeof(EscapeMenus), nameof(EscapeMenus.Closed));
            if (opened == null || closed == null)
                return false;
            Patches.All(
                harmony,
                (opened, null, new HarmonyMethod(typeof(G), nameof(G.AfterOpened))),
                (closed, null, new HarmonyMethod(typeof(G), nameof(G.AfterClosed)))
            );
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool HookSettings()
        {
            var open = AccessTools.Method(typeof(SettingsMenu), nameof(SettingsMenu.Open));
            var close = AccessTools.Method(typeof(SettingsMenu), nameof(SettingsMenu.Close));
            if (open == null || close == null)
                return false;
            Patches.All(
                harmony,
                (open, null, new HarmonyMethod(typeof(G), nameof(G.AfterSettingsOpen))),
                (close, null, new HarmonyMethod(typeof(G), nameof(G.AfterSettingsClose)))
            );
            return true;
        }

        // Game-typed members live here, so a type a game update removed cannot break loading the plugin.
        static class G
        {
            public static AccessTools.FieldRef<PlayerProfileUI, OtherstoneStatueMenu> ProfileWindow;

            // EscapeMenus.Opened( menu ).
            public static void AfterOpened(IMenu menu)
            {
                try
                {
                    var me = instance;
                    if (me?.Area == null || menu == null)
                        return;
                    var type = menu.GetType();
                    me.Area.Opened(
                        menu,
                        MenuNames.Of(type.Name, type.Assembly == me.gameAssembly, IsProfileWindow(menu))
                    );
                }
                catch (Exception e)
                {
                    instance?.Failed(e);
                }
            }

            // EscapeMenus.Closed( menu ).
            public static void AfterClosed(IMenu menu)
            {
                try
                {
                    instance?.Area?.Closed(menu);
                }
                catch (Exception e)
                {
                    instance?.Failed(e);
                }
            }

            // SettingsMenu.Open(): the game's settings menu, which is no IMenu.
            public static void AfterSettingsOpen(SettingsMenu __instance)
            {
                try
                {
                    instance?.Area?.Opened(__instance, MenuNames.Settings);
                }
                catch (Exception e)
                {
                    instance?.Failed(e);
                }
            }

            // SettingsMenu.Close().
            public static void AfterSettingsClose(SettingsMenu __instance)
            {
                try
                {
                    instance?.Area?.Closed(__instance);
                }
                catch (Exception e)
                {
                    instance?.Failed(e);
                }
            }

            public static bool IsProfileWindow(object menu)
            {
                var profile = PlayerProfileUI.Instance;
                return menu is OtherstoneStatueMenu && profile != null && ReferenceEquals(ProfileWindow(profile), menu);
            }
        }
    }
}
