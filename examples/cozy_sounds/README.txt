Cozy sounds  (an example mod: sounds only, no code)

What it changes
  The game has no sounds. This adds soft, cosy ones:
    Footsteps that change with the ground under your feet:
      snow     a crunch of packed snow           wood    a hollow knock on piers and bridges
      stone    a firm tap on paths and rock      grass   a soft brush of blades
      sand     a gentle "shff"                   dirt    a dull thud
      ice      a small glassy "tik"
      anything else (tilled soil, indoor floors): a soft, neutral pat
    Each ground has four slightly different steps, so walking never sounds like one sound on repeat.
    Only your own steps make a sound; other players' are silent.
  The game's menus: two wooden notes when one opens, the same going down when it closes; a rustle of the
    bag for your inventory; a little door bell when a shop opens.
  Server messages:
    msg_inventory_full           two soft low notes for "Your inventory is full."
    msg_market_sold              three coins and a sparkle when someone buys your koi
    msg_market_sold_while_away   two calm coins at login for koi sold while you were away
    msg_island_visitor_arrived   a ding-dong when someone arrives on your island
  Snow: a quiet wind with the odd ice crystal while it snows, rising and settling when snow starts and stops.

  It goes well with "Soft chiptune sounds" (sound_pack): that one has coins, items, chat, zones and rain,
  this one footsteps, menus, messages and snow. Sales ledger and Server alerts have a coin and a
  doorbell of their own, off at first so you hear each sound once.

How it works: the names
  Every sound is a file (or a folder) in sounds/ named after the moment it plays. The full list of names is in
  mods/_names.txt, section [sounds]; the server messages are in section [messages].
    step_<ground>         a footstep on that ground (step_snow, step_wood, ...). The grounds are listed in
                          mods/_names.txt, section [grounds]. step alone is for every ground without its own.
    menu_open_<menu>      a game menu opens (menu_open_inventory, menu_open_shop, ...); menu_close_<menu>
                          when it closes. menu_open and menu_close are for every menu without its own sound.
    msg_<message key>     a server or info line in chat, by its key in lower case: msg_inventory_full
                          for "Your inventory is full.". msg_style_info, msg_style_success, msg_style_warning
                          and msg_style_error play for every line of that style with no sound of its own.
    snow_start, snow_stop, snow_loop   like rain_start, rain_stop and rain_loop, but while it snows.

Variants: a folder instead of a file
  sounds/step_snow/ is a folder with 1.ogg, 2.ogg, 3.ogg and 4.ogg. Each step plays one of them at random,
  never the same one twice in a row. Any sound can be a folder like this; the file names inside do not
  matter. A folder and a plain file of the same name: the folder wins.

Make your own
  1. Copy this folder and rename the copy (e.g. my_steps). Change name="..." in mod.xml.
  2. Replace, add or delete files. Leave a sound out and that moment stays silent (or uses step, menu_open,
     menu_close for the ones without their own).
  3. sounds/sounds.xml sets each sound's volume (0 to 1) and cooldown (seconds before it can play again).
     A folder's line covers every file in it. Footsteps play about four times a second, so keep them quiet
     and short: a quarter of a second is plenty.
  4. Fade the first and last few milliseconds or you hear a click; a loop must end where it starts.
     .ogg must be Ogg Vorbis (Opus is refused); .wav works everywhere. A mod may have up to 64 sound files.
  Type /mods cozy_sounds in chat to see which sounds the game took and why it left any out.
  Hear one without waiting for the moment: Play on the Mods page, or /preview cozy_sounds step_snow in chat
  (a folder plays one of its files).

The sounds
  All synthesised from scratch by a script (examples/_tools/cozy_sounds.py in the ShorelandsMods source):
  filtered noise and tiny clicks for snow, grass, sand and dirt, ringing tones for wood, stone and ice, small
  bells and wooden notes for the rest. No recording or other game's sound is used.
