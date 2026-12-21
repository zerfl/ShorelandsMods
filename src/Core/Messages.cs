using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Lua;

namespace ShorelandsMods.Core
{
    // One argument of a message as the game's SysArg holds it; Kind is the name of its SysArgKind.
    internal struct MessageArg
    {
        public string Kind;
        public long Number;
        public int Meta;
        public string Text;

        public MessageArg(string kind, long number, int meta = 0, string text = null)
        {
            Kind = kind;
            Number = number;
            Meta = meta;
            Text = text;
        }
    }

    // One entry of the game's message table (SysMsgTable).
    internal sealed class MessageEntry
    {
        public int Id;
        public string Key;

        // The game's SysMsgStyle in lower case: "info", "success", "warning", "error".
        public string Style;
        public string Template;
        public (string Name, string Kind)[] Params = Array.Empty<(string, string)>();
    }

    // The game's message table as the host knows it: keys, their sounds and their arguments.
    internal sealed class MessageTable
    {
        public static readonly string[] Styles = { "info", "success", "warning", "error" };

        public readonly IReadOnlyList<MessageEntry> Entries;
        readonly Dictionary<int, MessageEntry> byId = new Dictionary<int, MessageEntry>();
        readonly Dictionary<string, MessageEntry> byKey = new Dictionary<string, MessageEntry>(
            StringComparer.OrdinalIgnoreCase
        );
        readonly HashSet<string> sounds = new HashSet<string>(StringComparer.Ordinal);
        public readonly IReadOnlyList<string> SoundNames;

        // Entries without a key and later ones with a key or id already seen are left out.
        public MessageTable(IEnumerable<MessageEntry> entries)
        {
            var kept = new List<MessageEntry>();
            foreach (var e in entries)
            {
                if (string.IsNullOrEmpty(e?.Key) || byId.ContainsKey(e.Id) || byKey.ContainsKey(e.Key))
                    continue;
                byId[e.Id] = e;
                byKey[e.Key] = e;
                kept.Add(e);
            }
            Entries = kept;
            var names = kept.Select(e => SoundOf(e.Key)).Concat(Styles.Select(StyleSound)).ToList();
            foreach (var n in names)
                sounds.Add(n);
            SoundNames = names;
        }

        public MessageEntry ById(int id) => byId.TryGetValue(id, out var e) ? e : null;

        public MessageEntry ByKey(string key) => key != null && byKey.TryGetValue(key, out var e) ? e : null;

        public bool IsSound(string name) => sounds.Contains(name);

        public static string StyleOf(string gameStyle) => (gameStyle ?? "info").ToLowerInvariant();

        public static string SoundOf(string key) => "msg_" + key.ToLowerInvariant();

        public static string StyleSound(string style) => "msg_style_" + style;
    }

    // A message as OnServerMessage gets it: names of items, koi and crops already looked up.
    internal sealed class ServerMessage
    {
        public string Key,
            Style,
            Text;
        public readonly List<(string Name, MessageArg Arg, string ThingName, string Category)> Args =
            new List<(string, MessageArg, string, string)>();

        // A fresh table: { key, style, text, args = { [name] = value } }.
        public LuaTable ToLua()
        {
            var args = new LuaTable(0, Args.Count);
            foreach (var a in Args)
            {
                var v = Value(a.Arg, a.ThingName, a.Category);
                if (v.Type != LuaValueType.Nil)
                    args[a.Name] = v;
            }
            var t = new LuaTable(0, 4);
            t["key"] = Key;
            t["style"] = Style;
            t["text"] = Text ?? "";
            t["args"] = args;
            return t;
        }

        static LuaValue Value(MessageArg a, string name, string category)
        {
            switch (a.Kind)
            {
                case "Player":
                case "Text":
                    return TextEscape.Clip(a.Text ?? "", Limits.ServerMessageChars);
                case "RawText":
                    return TextEscape.StripTags(a.Text, Limits.ServerMessageChars);
                case "Number":
                case "Money":
                case "Duration":
                    return (double)a.Number;
                case "Item":
                    var item = new LuaTable(0, 4);
                    item["id"] = (double)a.Number;
                    item["meta"] = a.Meta;
                    item["name"] = name ?? "";
                    item["category"] = category ?? "none";
                    return item;
                case "Koi":
                case "Crop":
                    var t = new LuaTable(0, 2);
                    t["id"] = (double)a.Number;
                    t["name"] = name ?? "";
                    return t;
                default:
                    return LuaValue.Nil;
            }
        }

        // Lua's way of writing it, for /try's answer.
        public string Show()
        {
            var sb = new StringBuilder("{ key = ").Append(Quote(Key)).Append(", style = ").Append(Quote(Style));
            sb.Append(", text = ").Append(Quote(Text)).Append(", args = {");
            bool first = true;
            foreach (var a in Args)
            {
                string v = ShowValue(a.Arg, a.ThingName);
                if (v == null)
                    continue;
                sb.Append(first ? " " : ", ").Append(a.Name).Append(" = ").Append(v);
                first = false;
            }
            return sb.Append(first ? "} }" : " } }").ToString();
        }

        static string ShowValue(MessageArg a, string name)
        {
            switch (a.Kind)
            {
                case "Player":
                case "Text":
                case "RawText":
                    return Quote(a.Text);
                case "Number":
                case "Money":
                case "Duration":
                    return a.Number.ToString(CultureInfo.InvariantCulture);
                case "Item":
                    return "{ id = " + a.Number + ", meta = " + a.Meta + ", name = " + Quote(name) + " }";
                case "Koi":
                case "Crop":
                    return "{ id = " + a.Number + ", name = " + Quote(name) + " }";
                default:
                    return null;
            }
        }

        static string Quote(string s) => "\"" + (s ?? "") + "\"";
    }

    // SysMsg.Show raises OnShown(entry, text) without the arguments: a prefix on Show hands them over (Showing),
    // OnShown takes them (Shown) and a finalizer drops them (Done). A throttled repeat or an unknown id never raises
    // OnShown, so it delivers nothing. A stack, for a Show inside another.
    internal sealed class MessagePairing
    {
        const int MaxDepth = 16;
        readonly List<(int Id, MessageArg[] Args)> open = new List<(int, MessageArg[])>();

        public void Showing(int id, MessageArg[] args)
        {
            if (open.Count >= MaxDepth)
                open.Clear();
            open.Add((id, args ?? Array.Empty<MessageArg>()));
        }

        // The arguments of the innermost Show if it is for this id, else null.
        public MessageArg[] Shown(int id) =>
            open.Count > 0 && open[open.Count - 1].Id == id ? open[open.Count - 1].Args : null;

        public void Done()
        {
            if (open.Count > 0)
                open.RemoveAt(open.Count - 1);
        }
    }

    // The line as the game writes it from a template (SysMsgFormatter.Format), for /try.
    internal static class MessageText
    {
        static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;

        // arg(name): the argument and the name of its item, koi or crop; null when the entry has no such argument.
        public static string Render(string template, Func<string, (MessageArg, string)?> arg)
        {
            var sb = new StringBuilder();
            string t = template ?? "";
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if ((c == '{' || c == '}') && i + 1 < t.Length && t[i + 1] == c)
                {
                    sb.Append(c);
                    i++;
                    continue;
                }
                int close = c == '{' ? t.IndexOf('}', i + 1) : -1;
                if (close < 0)
                {
                    sb.Append(c);
                    continue;
                }
                string inner = t.Substring(i + 1, close - i - 1);
                i = close;
                string name = inner,
                    modifier = null,
                    forms = null;
                int at = inner.IndexOf('@');
                if (at >= 0)
                {
                    name = inner.Substring(0, at);
                    modifier = inner.Substring(at + 1);
                    int colon = modifier.IndexOf(':');
                    if (colon >= 0)
                    {
                        forms = modifier.Substring(colon + 1);
                        modifier = modifier.Substring(0, colon);
                    }
                }
                var a = arg(name);
                if (a == null)
                    sb.Append('{').Append(name).Append('}');
                else
                    sb.Append(Value(a.Value.Item1, a.Value.Item2, modifier, forms));
            }
            return TextEscape.StripTags(sb.ToString(), Limits.ServerMessageChars);
        }

        static string Value(MessageArg a, string name, string modifier, string forms)
        {
            if (modifier == "n0")
                return a.Number.ToString("N0", Numbers);
            if (modifier == "plural" && forms != null && forms.Split('|').Length == 2)
                return forms.Split('|')[a.Number != 1 ? 1 : 0].Replace("#", a.Number.ToString("N0", Numbers));
            switch (a.Kind)
            {
                case "RawText":
                case "Text":
                case "Player":
                    return a.Text ?? "";
                case "Number":
                case "Money":
                    return a.Number.ToString("N0", Numbers);
                case "Duration":
                    return modifier == "exact" ? ExactDuration(a.Number) : Duration(a.Number);
                case "Item":
                    return modifier == "plain" ? name : "[" + name + "]";
                default:
                    return name ?? "";
            }
        }

        // SysMsgFormatter.DurationText: rounded up to the largest unit.
        public static string Duration(long seconds)
        {
            seconds = Math.Max(0, seconds);
            if (seconds < 60)
                return Units(seconds, "second");
            if (seconds < 3600)
                return Units((seconds + 59) / 60, "minute");
            if (seconds < 86400)
                return Units((seconds + 3599) / 3600, "hour");
            return Units((seconds + 86399) / 86400, "day");
        }

        // SysMsgFormatter.ExactDurationText: "1d 2h 3m", seconds only under 10 minutes.
        public static string ExactDuration(long seconds)
        {
            seconds = Math.Max(0, seconds);
            var sb = new StringBuilder();
            if (seconds / 86400 > 0)
                sb.Append(seconds / 86400).Append("d ");
            if (seconds / 3600 % 24 > 0)
                sb.Append(seconds / 3600 % 24).Append("h ");
            if (seconds / 60 % 60 > 0)
                sb.Append(seconds / 60 % 60).Append("m ");
            if (sb.Length == 0 || (seconds % 60 > 0 && seconds < 600))
                sb.Append(seconds % 60).Append("s ");
            return sb.ToString().TrimEnd();
        }

        static string Units(long n, string unit) => n.ToString("N0", Numbers) + " " + unit + (n == 1 ? "" : "s");
    }
}
