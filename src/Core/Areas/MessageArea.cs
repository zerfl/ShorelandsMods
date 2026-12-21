using System;

namespace ShorelandsMods.Core.Areas
{
    // The game's server and info lines (SysMsg): Game/Areas/GameMessages.cs, a fake offline.
    internal interface IServerMessages
    {
        // Hooks SysMsg.Show for the area (Showing, Shown, Done) and returns the game's message table; null when the
        // game lacks what the host needs.
        MessageTable Install(MessageArea area);

        // Names as the game's tables give them; null for an unknown id or before the world's tables are loaded.
        string ItemName(int id, int meta, out string category);
        string KoiName(int id);
        string CropName(int id);
    }

    // OnServerMessage and the msg_ sounds: every server or info line the game showed, by key with its arguments.
    internal sealed class MessageArea : Area
    {
        readonly IServerMessages game;
        readonly MessagePairing pairing = new MessagePairing();

        public MessageArea(IServerMessages game)
        {
            this.game = game;
        }

        public override string Name => "Server messages";

        // Null when the game's table could not be read: no message reaches a mod and no msg_ sound plays.
        public MessageTable Table { get; private set; }

        protected internal override void Register(AreaSetup s)
        {
            s.Hook(
                "SysMsg.Show, SysMsg.OnShown, SysMsgTable",
                "server and info lines (OnServerMessage, msg_ sounds)",
                () => (Table = game.Install(this)) != null
            );
            s.Callback(
                "OnServerMessage( msg:table )",
                "a server or info line was shown in your chat (\"Your inventory is full.\", \"Bob bought your Golden "
                    + "Koi for 500.\", announcements): { key, style, text, args }. key as the game names the message "
                    + "(\"MARKET_SOLD\"; _names.txt lists every key with its args under [messages]); style \"info\", "
                    + "\"success\", \"warning\" or \"error\"; text the line without its colours and links (an item as "
                    + "[name]); args by the message's names: texts and player names as text, numbers, money and "
                    + "durations (seconds) as numbers, an item as { id, meta, name, category }, a koi or crop as "
                    + "{ id, name }. Called in the next frame, once per line shown: not for a repeat the game does not "
                    + "show, not for player chat (OnChatMessage) or what NPCs say"
            );
        }

        // ---- from the game's SysMsg.Show (MessagePairing) ----

        public void Showing(int id, MessageArg[] args) => pairing.Showing(id, args);

        public void Done() => pairing.Done();

        // The game's SysMsg.OnShown event: the line as the game shows it (rich text).
        public void Shown(int id, string text) =>
            InGameEvent(() =>
            {
                var args = pairing.Shown(id);
                var entry = Table?.ById(id);
                if (args == null || entry == null)
                    return;
                var msg = Build(entry, args, TextEscape.StripTags(text, Limits.ServerMessageChars));
                Host.Area<SoundArea>()?.Message(entry.Key, entry.Style);
                Host.Post(() => Host.Fire("OnServerMessage", () => msg.ToLua()));
            });

        // Arguments by the entry's parameter names; one the entry does not name is left out.
        public ServerMessage Build(MessageEntry entry, MessageArg[] args, string text)
        {
            var msg = new ServerMessage
            {
                Key = entry.Key,
                Style = entry.Style,
                Text = text,
            };
            int n = Math.Min(entry.Params.Length, args.Length);
            for (int i = 0; i < n; i++)
            {
                var a = args[i];
                string name = null,
                    category = null;
                if (a.Kind == "Item")
                    name = game.ItemName((int)a.Number, a.Meta, out category);
                else if (a.Kind == "Koi")
                    name = game.KoiName((int)a.Number);
                else if (a.Kind == "Crop")
                    name = game.CropName((int)a.Number);
                msg.Args.Add((entry.Params[i].Name, a, name, category));
            }
            return msg;
        }
    }
}
