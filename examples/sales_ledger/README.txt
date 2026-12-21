Sales ledger  (an example Lua mod)

What it does
  Keeps a list of every koi you sell on the market, with who bought it and for how much.
    - A notice for each sale, with a coin sound if you switch it on:
          Mira bought your Heart Glasses for 1,200!
    - Koi that sold while you were offline are told right after you log in, in one notice:
          While you were away, 3 of your koi sold for 4,500 in all. /sales lists them.
    - Type /sales in chat for a window with the list, newest first, each line with the koi's picture:
          Dec 21, 14:05  Heart Glasses to Mira for 1,200
      Above it your totals:
          This session: 3 koi sold for 4,500 Sweat.
          Ever: 41 koi sold for 52,300 Sweat.
      This session's sales are in gold. Buttons: All sales, This session. Type in the search field to find
      a koi, a buyer or a date ("Mira", "glasses", "Dec 21").
      /sales, Escape or the X closes the window.
    - Writes sales.txt for OBS (see stream_ticker's README for how to show a text file in OBS), e.g.
          Koi sold this session: 3 for 4,500
  "This session" is since you started the game; it carries on when you log out and back in. The list keeps
  your last 500 sales; the "Ever" totals count them all. A sale made while you were away carries the time
  you logged in. /sales clear forgets the list and the totals (after you click "Yes, clear it").

  The mod knows only what your chat tells you: the server's line "Mira bought your Heart Glasses for 1,200."
  It cannot see the market, other stalls or other players' sales.

Settings (Options > Mods > Sales ledger)
  Notice for each sale    on or off
  Coin sound              off at first, because Cozy sounds plays its own sound for a sale; switch it on
                          if you do not use Cozy sounds.
  Text of sales.txt       {count} and {total} for this session, {ever_count} and {ever_total} for ever,
                          {last} for the last sale ("Heart Glasses to Mira for 1,200").
  The settings are kept in BepInEx/config/mods.sales_ledger.cfg.

What it shows (for mod makers)
  OnServerMessage( msg ): every server and info line the game shows in your chat, by its key
  (msg.key = "MARKET_SOLD") with its parts picked out (msg.args.buyer, msg.args.koi.name, msg.args.price).
  mods/_names.txt, section [messages], lists every key and the names of its parts.
  Also: a window with a list, a search and buttons; DataSave for the history, SessionSet for this session;
  ExportText for OBS; SoundPlay for files/coin.ogg; a timer that gathers several sales into one notice.

Try it without selling anything
  /try sales_ledger msg MARKET_SOLD buyer=Mira koi=431 price=1200
  /try sales_ledger msg MARKET_SOLD_WHILE_AWAY buyer=Ren koi=69 price=800
  Careful: these are counted like real sales. /sales clear starts again.

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - Count the koi you bought too: the key is MARKET_BOUGHT, with msg.args.seller, koi and price.
    - Note when a listing ran out: MARKET_RETURNED_EXPIRED gives msg.args.koi.
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
  The list and the totals are saved in mods_data/sales_ledger/data.json, outside the mod folder, so a new
  version of the mod keeps them.
