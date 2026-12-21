Step counter  (an example Lua mod)

What it does
  Counts your steps. A small panel at the bottom left shows, for this session:
      Steps: 1,284
      On snow: 702                       what you stand on now, and your steps on it
      snow 702  ·  wood 318  ·  stone 211    the three grounds you walked most
  The grounds are snow, grass, sand, dirt, tilled soil, wood (piers, bridges, wooden floors), stone (paths,
  caves), floor (other floors indoors), ice, shallow water and other ground.
  When you open one of the game's menus (your bag, a shop, the island panel, a trade, ...) the panel hides,
  and it comes back when the last one closes.
  Type /steps in chat for every ground and your all-time count:
      Steps this session: 1,284 (snow 702, wood 318, stone 211, ice 53). All time: 98,765.
  /steps reset starts this session's count again (the all-time count stays).
  "This session" is since you started the game; it carries on when you log out and back in.

  Only your own steps are counted; the mod cannot see other players walk. It goes well with Cozy sounds,
  which plays a footstep sound for every step this mod counts.

Settings (Options > Mods > Step counter)
  Show the step counter               on or off (/steps works either way)
  Show the grounds you walked most    the third line, on or off
  Hide while a game menu is open      on or off
  Where it sits                       bottom left, top left, top right, left side or right side. You can
                                      also drag it with the mouse; right-click puts it back.
  The settings are kept in BepInEx/config/mods.step_counter.cfg.

What it shows (for mod makers)
  OnStep( ground ): every footfall of your character, with the ground under it.
  OnGroundChanged( ground ): you stepped onto another kind of ground.
  OnMenuOpened( name ) / OnMenuClosed( name ): one of the game's menus opened or closed, by name
  ("inventory", "shop", "island", ...).
  MenuGetOpen(): the names of the game menus open now. Several can be open at once, so when one closes the
  mod asks whether any is left before it shows the panel again.
  mods/_names.txt, section [grounds], lists the grounds; _api.txt lists the menu names.

Try it without walking
  /try step_counter step snow            one step on snow
  /try step_counter ground wood          you stepped onto wood
  /try step_counter menu inventory       your bag opens: the panel hides
  /try step_counter menu inventory closed

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - A goal: NoticeShow( "10,000 steps today!" ) when total() reaches 10000.
    - Count only steps on snow, or show which ground you walked least.
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
  The all-time count is saved in mods_data/step_counter/data.json, outside the mod folder.
