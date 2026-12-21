Fishing journal  (an example Lua mod)

What it does
  Counts how your fishing goes. While you fish (and for ten seconds after), a small panel on the left shows
  this session:
      Caught 12 of 17 (71%)
      Spooked 3  ·  got away 2
      New koi: 2, last Heart Glasses
  Caught       every catch, also one that fell on the ground because your bag was full
  Spooked      "Too early, you scared it off."
  Got away     "The fish got away."
  71%          how many of your tries you landed
  New koi      catches of a koi you did not have before (in your bags or your statue), and the last one.
               A notice says so too: "New to your collection: Heart Glasses!"
  Type /journal in chat for this session and your all-time totals:
      This session: caught 12, spooked 3, got away 2; 71% landed. New koi: 2, the last Heart Glasses.
      Ever: caught 431, spooked 88, got away 61; 74% landed. ...
  "This session" is since you started the game; it carries on when you log out and back in.

What it cannot know, on purpose
  The journal never knows when a fish nibbles or bites. For every mod, fishing is one long "fishing", from
  the cast to the catch, so no mod can react while your timing still matters. It only counts the outcome
  once it is over: the line in your chat, or the item that lands in your bag. That is the same as you
  keeping a tally on paper, and it cannot help anyone reel in.

Settings (Options > Mods > Fishing journal)
  Show the journal while fishing        on or off (/journal works either way)
  Keep it up after fishing (seconds)    0 to 60
  Notice for a new koi                  on or off
  Where it sits                         left side, right side, top left, top right or bottom left. You can
                                        also drag it with the mouse; right-click puts it back.
  The settings are kept in BepInEx/config/mods.fishing_journal.cfg.

What it shows (for mod makers)
  OnServerMessage( msg ) for the outcomes: msg.key FISH_SPOOKED, FISH_GOT_AWAY and FISH_CATCH_DROPPED.
  OnActivityChanged( activity ): "fishing" while you fish, from the cast to the catch.
  OnItemGained( item ): an item that arrives while you fish, or up to 3 seconds after, is the catch.
  Also: DataSave for the all-time totals, SessionSet for this session, a HUD panel that a TimerAfter hides.

Try it without fishing
  /try fishing_journal fishing                 you start fishing: the panel shows
  /try fishing_journal msg FISH_SPOOKED        a spooked fish
  /try fishing_journal msg FISH_GOT_AWAY       one that got away
  /try fishing_journal koi 431                 a koi lands (while "fishing")
  /try fishing_journal idle                    you stop
  Careful: these count like real ones.

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - Count catches per zone: ZoneGet() tells you where you are when a catch comes.
    - Write the session's catch rate to a text file for OBS with ExportText (see stream_ticker).
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
  The all-time totals are saved in mods_data/fishing_journal/data.json, outside the mod folder.
