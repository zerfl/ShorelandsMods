using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ShorelandsMods.Core.Areas
{
    // /try <mod> msg <KEY> [name=value ...] for TryCommand. Values not given are the game's own samples
    // (SysMsgFormatter.SampleArgs).
    internal static class TryMessage
    {
        // Null with a sentence when the words make no message.
        public static (ServerMessage Msg, string Problem) Make(MessageArea area, IReadOnlyList<string> words)
        {
            var table = area?.Table;
            if (table == null)
                return (null, "the game's list of messages is not known, so no message can be tried");
            if (words.Count == 0)
                return (null, "msg needs a message's key, like msg INVENTORY_FULL (_names.txt lists them)");
            var entry = table.ByKey(words[0]);
            if (entry == null)
            {
                string near = ErrorText.Suggest(words[0], table.Entries.Select(e => e.Key));
                return (
                    null,
                    "there is no message \""
                        + TextEscape.Clip(words[0], 40)
                        + "\""
                        + (near != null ? " (did you mean " + near + "?)" : "")
                        + "; _names.txt lists them under [messages]"
                );
            }
            var args = entry.Params.Select(p => Sample(p.Kind)).ToArray();
            foreach (var word in words.Skip(1))
            {
                int eq = word.IndexOf('=');
                int i = eq > 0 ? Array.FindIndex(entry.Params, p => p.Name == word.Substring(0, eq)) : -1;
                if (i < 0)
                    return (
                        null,
                        entry.Params.Length == 0 ? entry.Key + " has no values"
                        : eq <= 0 ? "write each value as name=value, like " + entry.Params[0].Name + "=..."
                        : entry.Key
                            + " has no value \""
                            + TextEscape.Clip(word.Substring(0, eq), 40)
                            + "\"; its values: "
                            + string.Join(", ", entry.Params.Select(p => p.Name))
                    );
                var (name, kind) = entry.Params[i];
                var (arg, problem) = Typed(name, kind, word.Substring(eq + 1));
                if (problem != null)
                    return (null, problem);
                args[i] = arg;
            }
            var msg = area.Build(entry, args, "");
            foreach (var a in msg.Args)
                if (a.ThingName == null && (a.Arg.Kind == "Item" || a.Arg.Kind == "Koi" || a.Arg.Kind == "Crop"))
                    return (
                        null,
                        "there is no " + a.Arg.Kind.ToLowerInvariant() + " " + a.Arg.Number + " (_names.txt lists them)"
                    );
            msg.Text = MessageText.Render(entry.Template, name => ArgNamed(msg, name));
            return (msg, null);
        }

        static (MessageArg, string)? ArgNamed(ServerMessage msg, string name)
        {
            foreach (var a in msg.Args)
                if (a.Name == name)
                    return (a.Arg, a.ThingName);
            return null;
        }

        static MessageArg Sample(string kind)
        {
            switch (kind)
            {
                case "RawText":
                    return new MessageArg(kind, 0, 0, "Server text");
                case "Text":
                    return new MessageArg(kind, 0, 0, "Sample");
                case "Player":
                    return new MessageArg(kind, 0, 0, "Player");
                case "Number":
                    return new MessageArg(kind, 1234);
                case "Money":
                    return new MessageArg(kind, 1500);
                case "Duration":
                    return new MessageArg(kind, 7200);
                default:
                    return new MessageArg(kind, 1);
            }
        }

        static (MessageArg, string) Typed(string name, string kind, string value)
        {
            switch (kind)
            {
                case "Player":
                case "Text":
                case "RawText":
                    return (new MessageArg(kind, 0, 0, value), null);
                case "Item":
                    int colon = value.IndexOf(':');
                    if (
                        Whole(colon < 0 ? value : value.Substring(0, colon), out long item)
                        && (colon < 0 || Whole(value.Substring(colon + 1), out _))
                    )
                        return (
                            new MessageArg(kind, item, colon < 0 ? 0 : int.Parse(value.Substring(colon + 1))),
                            null
                        );
                    return (default, name + " is an item id, like " + name + "=100 (a koi: " + name + "=9999:69)");
                default:
                    if (Whole(value, out long n))
                        return (new MessageArg(kind, n), null);
                    return (
                        default,
                        name
                            + (
                                kind == "Koi" ? " is a koi id, like " + name + "=69"
                                : kind == "Crop" ? " is a crop id, like " + name + "=1"
                                : kind == "Duration" ? " is a whole number of seconds, like " + name + "=300"
                                : " is a whole number, like " + name + "=500"
                            )
                    );
            }
        }

        static bool Whole(string s, out long n) =>
            long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n)
            && n >= int.MinValue
            && n <= int.MaxValue;
    }
}
