using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ReworkedCopium;
using ReworkedCopium.Inventory;
using ReworkedCopium.Messages;
using ReworkedCopium.UI;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

namespace ShorelandsMods.Game.Areas
{
    // The game's menus for MenuArea: postfixes on the game's own bookkeeping, which every window that Escape closes
    // calls, on the settings menu and on the profile's CosmiKoi window. They copy what they need and catch everything.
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
            G.ResolveProfileWindow();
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

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool HookProfileKoi()
        {
            G.Profile = AccessTools.FieldRefAccess<PlayerProfileUI, PlayerProfile>("currentProfile");
            G.ResolveProfileWindow();
            var show = AccessTools.Method(
                typeof(PlayerProfileUI),
                "OpenCosmiKoiWindow",
                new[] { typeof(string), typeof(int[]) }
            );
            if (show == null)
                return false;
            Patches.All(harmony, (show, null, new HarmonyMethod(typeof(G), nameof(G.AfterKoiWindow))));
            return true;
        }

        // Game-typed members live here, so a type a game update removed cannot break loading the plugin.
        static class G
        {
            public static AccessTools.FieldRef<PlayerProfileUI, OtherstoneStatueMenu> ProfileWindow;
            public static AccessTools.FieldRef<PlayerProfileUI, PlayerProfile> Profile;

            public static void ResolveProfileWindow() =>
                ProfileWindow ??= AccessTools.FieldRefAccess<PlayerProfileUI, OtherstoneStatueMenu>("cosmikoiWindow");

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

            // PlayerProfileUI.OpenCosmiKoiWindow( playerId, cosmikoi ): ShowOwnedCosmiKoi calls it only while that
            // player's profile is showing, so this is the list the game shows in answer to the player's click.
            public static void AfterKoiWindow(PlayerProfileUI __instance, int[] cosmikoi)
            {
                try
                {
                    var window = ProfileWindow(__instance);
                    if (window == null || !window.gameObject.activeSelf || instance?.Area == null)
                        return;
                    instance.Area.KoiShown(Profile(__instance).username, cosmikoi);
                }
                catch (Exception e)
                {
                    instance?.Failed(e);
                }
            }
        }
    }
}
