using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ReworkedCopium;
using ReworkedCopium.Farming;
using ReworkedCopium.Items;
using ReworkedCopium.Messages;
using ReworkedCopium.SystemMessages;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

namespace ShorelandsMods.Game.Areas
{
    // The game's server and info lines: SysMsg.Show formats a SysMsg, drops a throttled repeat, prints it and raises
    // SysMsg.OnShown(entry, text). A prefix on Show hands the arguments over, OnShown delivers, a finalizer ends it.
    sealed class GameMessages : IServerMessages
    {
        static GameMessages instance;
        readonly Harmony harmony;
        readonly Action<string> logError;
        MessageArea area;
        bool failed;

        public GameMessages(Harmony harmony, Action<string> logError)
        {
            this.harmony = harmony;
            this.logError = logError;
            instance = this;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public MessageTable Install(MessageArea area)
        {
            var show = AccessTools.Method(typeof(SysMsg), nameof(SysMsg.Show), new[] { typeof(SysMsg) });
            var game = SysMsgTable.Instance;
            if (show == null || game == null || typeof(SysMsg).GetEvent(nameof(SysMsg.OnShown)) == null)
                return null;
            // Without it koi have no names (KoiName gives null), and the lines still arrive.
            try
            {
                G.KoiDb = AccessTools.FieldRefAccess<Database, Dictionary<int, CosmiKoiData>>("KoiDB");
            }
            catch (Exception) { }
            var table = new MessageTable(
                game.Entries.Where(e => e != null)
                    .Select(e => new MessageEntry
                    {
                        Id = e.id,
                        Key = e.key,
                        Style = MessageTable.StyleOf(e.style.ToString()),
                        Template = e.template ?? "",
                        Params = (e.parameters ?? new List<SysMsgParam>())
                            .Select(p => (p?.name ?? "", p != null ? p.kind.ToString() : ""))
                            .ToArray(),
                    })
            );
            this.area = area;
            G.Subscribe();
            try
            {
                harmony.Patch(
                    show,
                    prefix: new HarmonyMethod(G.Method(nameof(G.ShowPrefix))),
                    finalizer: new HarmonyMethod(G.Method(nameof(G.ShowFinalizer)))
                );
            }
            catch
            {
                G.Unsubscribe();
                throw;
            }
            return table;
        }

        void Failed(Exception e)
        {
            if (failed)
                return;
            failed = true;
            logError("server messages failed in the game's SysMsg.Show (logged once): " + e);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string ItemName(int id, int meta, out string category)
        {
            category = null;
            var def = Database.Instance != null ? Database.GetItem(id) : null;
            if (def == null)
                return null;
            category = InventoryArea.CategoryName(def.category);
            return def is OtherStone ? KoiName(meta) ?? "" : def.displayName ?? "";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string KoiName(int id) =>
            Database.Instance != null && G.KoiDb != null && G.KoiDb(Database.Instance).TryGetValue(id, out var k)
                ? k.name ?? ""
                : null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string CropName(int id)
        {
            if (Database.Instance == null || !Database.IsValidCrop(id))
                return null;
            CropSO c = Database.GetCrop(id);
            return c.produce != null ? c.produce.displayName ?? "" : "";
        }

        // Game-typed members: touched only once Install found the game's types.
        static class G
        {
            public static AccessTools.FieldRef<Database, Dictionary<int, CosmiKoiData>> KoiDb;

            public static MethodInfo Method(string name) =>
                typeof(G).GetMethod(name, BindingFlags.Public | BindingFlags.Static);

            public static void Subscribe() => SysMsg.OnShown += OnShown;

            public static void Unsubscribe() => SysMsg.OnShown -= OnShown;

            public static void ShowPrefix(SysMsg message)
            {
                try
                {
                    var args = message.args ?? Array.Empty<SysArg>();
                    var copy = new MessageArg[Math.Min(args.Length, SysMsg.MAX_ARGS)];
                    for (int i = 0; i < copy.Length; i++)
                        copy[i] = new MessageArg(args[i].kind.ToString(), args[i].number, args[i].meta, args[i].text);
                    instance.area.Showing(message.id, copy);
                }
                catch (Exception e)
                {
                    instance.Failed(e);
                }
            }

            public static void ShowFinalizer()
            {
                try
                {
                    instance.area.Done();
                }
                catch (Exception e)
                {
                    instance.Failed(e);
                }
            }

            static void OnShown(SysMsgEntry entry, string text)
            {
                if (entry != null)
                    instance.area.Shown(entry.id, text);
            }
        }
    }
}
