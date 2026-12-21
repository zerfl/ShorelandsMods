using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ShorelandsMods.Core;
using ShorelandsMods.Core.Areas;

// The game's side of server and info lines: a table of a few real entries and the names of a few things. Show does
// what SysMsg.Show does around a line it shows; a throttled repeat or an unknown id only runs the prefix and finalizer.
sealed class FakeMessages : IServerMessages
{
    public MessageArea Area;
    readonly bool known;

    public FakeMessages(bool known = true) => this.known = known;

    static MessageEntry E(int id, string key, string style, string template, params (string, string)[] ps) =>
        new MessageEntry
        {
            Id = id,
            Key = key,
            Style = style,
            Template = template,
            Params = ps,
        };

    public static readonly MessageEntry[] Entries =
    {
        E(1, "RAW_TEXT", "info", "{text}", ("text", "RawText")),
        E(10, "FISH_GOT_AWAY", "info", "The fish got away."),
        E(12, "INVENTORY_FULL", "info", "Your inventory is full."),
        E(
            35,
            "MARKET_SOLD",
            "info",
            "{buyer} bought your {koi} for {price}.",
            ("buyer", "Player"),
            ("koi", "Koi"),
            ("price", "Money")
        ),
        E(
            146,
            "SERVER_CLOSING_IN",
            "info",
            "Server will close in {minutes@plural:# minute|# minutes}",
            ("minutes", "Number")
        ),
        E(147, "ANNOUNCEMENT", "info", "Announcement: {message}", ("message", "Text")),
        E(150, "ITEM_ACQUIRED", "info", "You got {item}{amount@plural:| x#}.", ("item", "Item"), ("amount", "Number")),
        E(
            162,
            "OFFERING_HELD",
            "warning",
            "Your inventory is full: the gods are holding {count@plural:# item|# items} for you until the next offering.",
            ("count", "Number")
        ),
        E(205, "UNSTUCK_COOLDOWN", "info", "You can use /unstuck again in {left@exact}.", ("left", "Duration")),
        E(900, "CROP_FAILED", "error", "Your {crop} {{withered}}.", ("crop", "Crop")),
    };

    public MessageTable Install(MessageArea area)
    {
        Area = area;
        return known ? new MessageTable(Entries) : null;
    }

    public string ItemName(int id, int meta, out string category)
    {
        category = id == 100 ? "tool" : "stone";
        return id == 100 ? "Hoe"
            : id == 9999 ? KoiName(meta)
            : null;
    }

    public string KoiName(int id) =>
        id == 69 ? "Golden Koi"
        : id == 1 ? "Plain Koi"
        : null;

    public string CropName(int id) => id == 1 ? "Carrot" : null;

    // A line the game shows: SysMsg.Show's prefix, OnShown, finalizer.
    public void Show(int id, string text, params MessageArg[] args)
    {
        Area.Showing(id, args);
        Area.Shown(id, text);
        Area.Done();
    }

    // A line SysMsg.Show does not show (a throttled repeat, an unknown id): no OnShown.
    public void Dropped(int id, params MessageArg[] args)
    {
        Area.Showing(id, args);
        Area.Done();
    }
}

static partial class Program
{
    static MessageArg Player(string name) => new MessageArg("Player", 0, 0, name);

    static MessageArg Koi(int id) => new MessageArg("Koi", id);

    static MessageArg Money(long n) => new MessageArg("Money", n);

    // Prints every OnServerMessage as key, style, text and the args with sorted keys.
    const string DumpMessages =
        @"
local function dump(v)
  if type(v) ~= 'table' then return tostring(v) end
  local ks = {}
  for k in pairs(v) do ks[#ks + 1] = k end
  table.sort(ks)
  local p = {}
  for _, k in ipairs(ks) do p[#p + 1] = k .. '=' .. dump(v[k]) end
  return '{' .. table.concat(p, ',') .. '}'
end
function OnServerMessage(m) Out(m.key, m.style, m.text, dump(m.args)) end
";

    static void MessageDelivery()
    {
        var spy = new SpyArea();
        var game = new FakeMessages();
        using var rig = new Rig(spy, new MessageArea(game));
        rig.Mod("m", DumpMessages);
        rig.Start();
        rig.Run(0.05);
        game.Show(35, "Bob bought your Golden Koi for 500.", Player("Bob"), Koi(69), Money(500));
        Check(spy.Out.Count == 0, "no Lua runs inside the game's call");
        rig.Run(0.05);
        Check(
            spy.Out.SingleOrDefault()
                == "MARKET_SOLD\tinfo\tBob bought your Golden Koi for 500.\t{buyer=Bob,koi={id=69,name=Golden Koi},price=500}",
            "MARKET_SOLD reaches the mod in the next frame with its args by name",
            string.Join("|", spy.Out)
        );
        rig.Run(0.5);
        Check(spy.Out.Count == 1, "once");

        string Got(int id, string text, params MessageArg[] args)
        {
            spy.Out.Clear();
            game.Show(id, text, args);
            rig.Run(0.05);
            return string.Join("|", spy.Out);
        }
        var cases = new (string What, string Got, string Want)[]
        {
            (
                "an item as { id, meta, name, category }, a count as a number, the link as [name]",
                Got(
                    150,
                    "You got <link=item:100:0>[Hoe]</link> x2.",
                    new MessageArg("Item", 100),
                    new MessageArg("Number", 2)
                ),
                "ITEM_ACQUIRED\tinfo\tYou got [Hoe] x2.\t{amount=2,item={category=tool,id=100,meta=0,name=Hoe}}"
            ),
            (
                "a koi item named after its koi",
                Got(150, "You got [Golden Koi].", new MessageArg("Item", 9999, 69), new MessageArg("Number", 1)),
                "ITEM_ACQUIRED\tinfo\tYou got [Golden Koi].\t{amount=1,item={category=stone,id=9999,meta=69,name=Golden Koi}}"
            ),
            (
                "the server's raw text without its tags",
                Got(
                    1,
                    "<color=#FFD27F>Stuck? Type <b>/unstuck</b></color>",
                    new MessageArg("RawText", 0, 0, "<color=#FFD27F>Stuck? Type <b>/unstuck</b></color>")
                ),
                "RAW_TEXT\tinfo\tStuck? Type /unstuck\t{text=Stuck? Type /unstuck}"
            ),
            (
                "a duration in seconds",
                Got(205, "You can use /unstuck again in 5m 30s.", new MessageArg("Duration", 330)),
                "UNSTUCK_COOLDOWN\tinfo\tYou can use /unstuck again in 5m 30s.\t{left=330}"
            ),
            (
                "a warning without its colour",
                Got(
                    162,
                    "<color=#F2C14E>Your inventory is full: the gods are holding 3 items for you.</color>",
                    new MessageArg("Number", 3)
                ),
                "OFFERING_HELD\twarning\tYour inventory is full: the gods are holding 3 items for you.\t{count=3}"
            ),
            (
                "a crop as { id, name }",
                Got(900, "<color=#F25F5C>Your Carrot {withered}.</color>", new MessageArg("Crop", 1)),
                "CROP_FAILED\terror\tYour Carrot {withered}.\t{crop={id=1,name=Carrot}}"
            ),
            (
                "an argument the entry does not name is left out",
                Got(35, "Bob bought your Golden Koi for {price}.", Player("Bob"), Koi(69)),
                "MARKET_SOLD\tinfo\tBob bought your Golden Koi for {price}.\t{buyer=Bob,koi={id=69,name=Golden Koi}}"
            ),
            (
                "and so is one more than the entry has",
                Got(12, "Your inventory is full.", Money(5)),
                "INVENTORY_FULL\tinfo\tYour inventory is full.\t{}"
            ),
            (
                "a fishing outcome is delivered",
                Got(10, "The fish got away."),
                "FISH_GOT_AWAY\tinfo\tThe fish got away.\t{}"
            ),
        };
        CheckEach("a shown line reaches OnServerMessage as its kinds say", cases, cases.Length, c =>
            c.Got == c.Want ? null : c.What + ": " + c.Got
        );
    }

    // Only what the game shows: SysMsg.Show raises OnShown only for a line it shows, and the arguments its prefix
    // handed over belong to that call alone.
    static void MessagePairs()
    {
        var spy = new SpyArea();
        var audio = new FakeAudio();
        var game = new FakeMessages();
        using var rig = new Rig(new SoundArea(audio), spy, new MessageArea(game));
        rig.Mod("snd", null);
        rig.WriteBytes("snd", "sounds/msg_market_sold.wav", Files.Wav(0.2));
        rig.WriteBytes("snd", "sounds/msg_style_info.wav", Files.Wav(0.2));
        rig.Mod("m", DumpMessages);
        rig.Start();
        audio.ReadyAll();
        rig.Run(0.05);
        string After(Action a)
        {
            spy.Out.Clear();
            audio.Plays.Clear();
            a();
            rig.Run(0.2);
            return string.Join("|", spy.Out.Select(o => o.Split('\t')[0] + " " + o.Split('\t')[3]))
                + " / "
                + string.Join("|", audio.Plays.Select(p => p.Split('@')[0]));
        }
        var area = game.Area;
        var cases = new (string What, string Got, string Want)[]
        {
            (
                "a throttled repeat (no OnShown)",
                After(() => game.Dropped(35, Player("Bob"), Koi(69), Money(500))),
                " / "
            ),
            ("an unknown id", After(() => game.Show(999, "[sysmsg 999]")), " / "),
            ("OnShown without Show", After(() => area.Shown(35, "x")), " / "),
            (
                "OnShown for another id than the Show",
                After(() =>
                {
                    area.Showing(35, new[] { Player("Bob"), Koi(69), Money(500) });
                    area.Shown(12, "Your inventory is full.");
                    area.Done();
                }),
                " / "
            ),
            (
                "a Show inside another: each line gets its own arguments",
                After(() =>
                {
                    area.Showing(35, new[] { Player("Bob"), Koi(69), Money(500) });
                    game.Show(147, "Announcement: hi", new MessageArg("Text", 0, 0, "hi"));
                    area.Shown(35, "Bob bought your Golden Koi for 500.");
                    area.Done();
                }),
                "ANNOUNCEMENT {message=hi}|MARKET_SOLD {buyer=Bob,koi={id=69,name=Golden Koi},price=500} / "
                    + "msg_style_info.wav|msg_market_sold.wav"
            ),
            (
                "after a Show whose OnShown was skipped, the next line still pairs",
                After(() =>
                {
                    game.Dropped(12);
                    game.Show(35, "Bob bought your Golden Koi for 500.", Player("Bob"), Koi(69), Money(500));
                }),
                "MARKET_SOLD {buyer=Bob,koi={id=69,name=Golden Koi},price=500} / msg_market_sold.wav"
            ),
        };
        CheckEach("only a line the game showed reaches mods and sounds", cases, cases.Length, c =>
            c.Got == c.Want ? null : c.What + ": " + c.Got
        );
    }

    static void MessageSounds()
    {
        var audio = new FakeAudio();
        var game = new FakeMessages();
        using var rig = new Rig(new SoundArea(audio), new MessageArea(game));
        rig.Mod("a", null);
        rig.WriteBytes("a", "sounds/msg_inventory_full.wav", Files.Wav(0.2));
        rig.WriteBytes("a", "sounds/msg_inventory_ful.wav", Files.Wav(0.2));
        rig.Write("a", "sounds/sounds.xml", "<Sounds><Sound name=\"msg_inventory_full\" volume=\"0.5\" /></Sounds>");
        rig.Mod("b", null);
        rig.WriteBytes("b", "sounds/msg_style_error.wav", Files.Wav(0.2));
        rig.Start();
        audio.ReadyAll();
        rig.Run(0.05);
        string Played(int id, string text, params MessageArg[] args)
        {
            audio.Plays.Clear();
            game.Show(id, text, args);
            return string.Join("|", audio.Plays);
        }
        Check(
            Played(12, "Your inventory is full.") == "msg_inventory_full.wav@0.5 pack",
            "msg_inventory_full plays on INVENTORY_FULL, at its sounds.xml volume",
            string.Join("|", audio.Plays)
        );
        Check(
            Played(900, "Your Carrot withered.", new MessageArg("Crop", 1)) == "msg_style_error.wav@1 pack",
            "msg_style_error plays for an error without its own sound",
            string.Join("|", audio.Plays)
        );
        Check(
            Played(162, "x", new MessageArg("Number", 3)) == "" && Played(35, "x") == "",
            "a style without a file plays nothing"
        );
        var report = rig.Host.AssetReport(rig["a"]).Select(l => l.ToString()).ToList();
        Check(
            report.Contains("sounds/msg_inventory_full.wav: applied")
                && report.Contains(
                    "sounds/msg_inventory_ful.wav: ignored, there is no sound event called \"msg_inventory_ful\" "
                        + "(did you mean msg_inventory_full?)"
                ),
            "a key the table lacks is reported like any unknown name, with a suggestion",
            string.Join("|", report)
        );

        var off = new FakeAudio();
        using var blind = new Rig(new SoundArea(off), new MessageArea(new FakeMessages(known: false)));
        blind.Mod("a", null);
        blind.WriteBytes("a", "sounds/msg_inventory_full.wav", Files.Wav(0.2));
        blind.Start();
        var said = blind.Host.AssetReport(blind["a"]).Select(l => l.ToString()).ToList();
        Check(
            said.Contains(
                "sounds/msg_inventory_full.wav: ignored, message sounds do not play: the host could not read the "
                    + "game's list of messages"
            ),
            "without the game's table a msg_ file says why it is not used",
            string.Join("|", said)
        );
    }

    static void MessageTry()
    {
        var spy = new SpyArea();
        using var rig = new Rig(spy, new ToolsArea(new FakeTools()), new MessageArea(new FakeMessages()));
        rig.Mod("mymod", DumpMessages);
        rig.Start();
        string said = rig.Try("mymod msg MARKET_SOLD buyer=Bob koi=69 price=500");
        Check(
            spy.Out.SingleOrDefault()
                == "MARKET_SOLD\tinfo\tBob bought your Golden Koi for 500.\t{buyer=Bob,koi={id=69,name=Golden Koi},price=500}",
            "/try msg calls OnServerMessage with the table the game's line would give",
            string.Join("|", spy.Out)
        );
        Check(
            said.Contains(
                "[test] mymod OnServerMessage({ key = \"MARKET_SOLD\", style = \"info\", text = \"Bob bought your "
                    + "Golden Koi for 500.\", args = { buyer = \"Bob\", koi = { id = 69, name = \"Golden Koi\" }, "
                    + "price = 500 } }) ran ("
            ),
            "the answer shows the table",
            said
        );
        Check(rig.Try("mymod").Contains("msg <KEY> [name=value ...] (OnServerMessage)"), "the listing names msg");
        var texts = new (string Args, string Want)[]
        {
            (
                "market_sold",
                "MARKET_SOLD\tinfo\tPlayer bought your Plain Koi for 1,500.\t{buyer=Player,koi={id=1,name=Plain Koi},price=1500}"
            ),
            ("SERVER_CLOSING_IN minutes=1", "SERVER_CLOSING_IN\tinfo\tServer will close in 1 minute\t{minutes=1}"),
            ("SERVER_CLOSING_IN minutes=5", "SERVER_CLOSING_IN\tinfo\tServer will close in 5 minutes\t{minutes=5}"),
            (
                "ITEM_ACQUIRED item=100 amount=2",
                "ITEM_ACQUIRED\tinfo\tYou got [Hoe] x2.\t{amount=2,item={category=tool,id=100,meta=0,name=Hoe}}"
            ),
            (
                "ITEM_ACQUIRED item=9999:69 amount=1",
                "ITEM_ACQUIRED\tinfo\tYou got [Golden Koi].\t{amount=1,item={category=stone,id=9999,meta=69,name=Golden Koi}}"
            ),
            ("UNSTUCK_COOLDOWN left=330", "UNSTUCK_COOLDOWN\tinfo\tYou can use /unstuck again in 5m 30s.\t{left=330}"),
            (
                "ANNOUNCEMENT \"message=Maintenance at 6\"",
                "ANNOUNCEMENT\tinfo\tAnnouncement: Maintenance at 6\t{message=Maintenance at 6}"
            ),
            ("CROP_FAILED", "CROP_FAILED\terror\tYour Carrot {withered}.\t{crop={id=1,name=Carrot}}"),
        };
        CheckEach("/try msg writes the line as the game would and fills what is not given", texts, texts.Length, t =>
        {
            spy.Out.Clear();
            rig.Try("mymod msg " + t.Args);
            return spy.Out.SingleOrDefault() == t.Want ? null : t.Args + ": " + string.Join("|", spy.Out);
        });
        var problems = new (string Args, string Want)[]
        {
            ("msg", "msg needs a message's key"),
            ("msg MARKET_SOLDD", "there is no message \"MARKET_SOLDD\" (did you mean MARKET_SOLD?)"),
            ("msg MARKET_SOLD seller=Bob", "MARKET_SOLD has no value \"seller\"; its values: buyer, koi, price"),
            ("msg MARKET_SOLD price=lots", "price is a whole number, like price=500"),
            ("msg MARKET_SOLD koi=70", "there is no koi 70"),
            ("msg INVENTORY_FULL x=1", "INVENTORY_FULL has no values"),
            ("OnServerMessage", "OnServerMessage gets a table; try msg <KEY> [name=value ...] instead"),
        };
        CheckEach("/try msg says what is wrong and calls nothing", problems, problems.Length, p =>
        {
            spy.Out.Clear();
            string s = rig.Try("mymod " + p.Args);
            return s.Contains("Not tried: " + p.Want) && spy.Out.Count == 0 ? null : p.Args + ": " + s;
        });
    }

    static void MessageNames()
    {
        var names = new NamesCatalog { GameVersion = "1", Messages = new MessageTable(FakeMessages.Entries) };
        string text = names.ToText();
        var lines = text.Split('\n');
        Check(
            lines.Contains(
                "MARKET_SOLD\tbuyer:player, koi:koi, price:money\t{buyer} bought your {koi} for {price}.\tinfo"
            )
                && lines.Contains("UNSTUCK_COOLDOWN\tleft:seconds\tYou can use /unstuck again in {left@exact}.\tinfo")
                && lines.Contains("INVENTORY_FULL\t-\tYour inventory is full.\tinfo")
                && lines.Contains("RAW_TEXT\ttext:text\t{text}\tinfo"),
            "[messages] lists every key with its args, the line and the style",
            text.Substring(text.IndexOf("[messages]"))
        );
        int sounds = Array.IndexOf(lines, lines.First(l => l.StartsWith("[sounds]")));
        Check(
            MessageTable.Styles.All(s => lines.Skip(sounds).TakeWhile(l => l.Length > 0).Contains("msg_style_" + s)),
            "[sounds] lists the style sounds"
        );
        var again = new NamesCatalog { GameVersion = "1", Messages = names.Messages };
        again.Merge(text);
        Check(again.ToText() == text, "reading the file back changes nothing");
        Check(
            new NamesCatalog().ToText().Contains("[messages]")
                && new NamesCatalog().ToText().Contains("(the host could not read the game's list of messages)"),
            "without the table [messages] says so"
        );
        var table = new MessageTable(FakeMessages.Entries);
        Check(
            table.Entries.All(e =>
                !MessageTable.Styles.Any(s => MessageTable.SoundOf(e.Key) == MessageTable.StyleSound(s))
            ),
            "no key's sound is a style's"
        );
    }

    static void TagStripping()
    {
        var cases = new (string In, string Want)[]
        {
            ("You got <link=item:100:0>[Hoe]</link> x2.", "You got [Hoe] x2."),
            ("<color=#F25F5C>No.</color>", "No."),
            ("a < b and c > d", "a < b and c > d"),
            ("<3 you", "<3 you"),
            ("<noparse><b>bold</b></noparse> <i>x</i>", "<b>bold</b> x"),
            ("unclosed <b", "unclosed <b"),
            ("<<b>>", "<>"),
            ("Bob˂b˃", "Bob˂b˃"),
            ("", ""),
        };
        CheckEach("StripTags leaves the text rich text shows", cases, cases.Length, c =>
        {
            string got = TextEscape.StripTags(c.In, 100);
            return got == c.Want ? null : c.In + " gave " + got;
        });
        Check(TextEscape.StripTags(null, 10) == "", "null is empty");
        Check(TextEscape.StripTags(new string('x', 50), 10).Length == 10, "cut to max first");
    }
}
