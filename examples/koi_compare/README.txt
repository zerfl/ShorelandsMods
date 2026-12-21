Koi compare  (an example Lua mod)

What it does
  Open a player's profile and click their CosmiKoi box. Next to the game's window with their koi, this mod
  opens a window that compares their collection with yours:
    Mira owns 312 different koi (340 in all).
    Koi Mira has and you don't: maybe ask about a trade?
  Three buttons, each with how many koi it lists:
    You lack 48       koi Mira has and you have none of               in gold
                        #431  Heart Glasses  ·  Aqua  ·  Mira has 2
    Your spares 21    koi you have two or more of that Mira has none of: something to offer her
                        #69  Emo Hair  ·  Purple  ·  you have 3          in green
    Both have 264     koi you both have
                        #12  Blue Beanie  ·  Blue  ·  Mira 1, you 2      in grey
  Search: type part of a name, a number or a colour ("glasses", "431", "aqua").
  /compare opens the last comparison again (or closes the window); Escape or the X closes it too.
  Your own profile is left alone: there is nothing to compare.

What counts
  Theirs: exactly the list the game shows in their CosmiKoi window.
  Yours: the koi in your bags (the koi bag and the hotbar) and in your statue, counted together. Koi you
  put up on a market stall are in neither place, so they count as missing.
  The mod sees a player's koi only when you open them yourself, and only that list. It cannot look up
  anyone on its own.

Settings (Options > Mods > Koi compare)
  Open with their CosmiKoi   on: the comparison opens at once. Off: a notice says how many koi you lack
                             ("Mira has 48 koi you lack. /compare shows them.") and /compare opens it.
  A spare from               how many of a koi you need before it counts as a spare (2 to 10; 2 by default)
  The settings are kept in BepInEx/config/mods.koi_compare.cfg.

What it shows (for mod makers)
  OnProfileKoiShown( player, koi ): called when the game opens a player's CosmiKoi window, with their name
  and their koi as { [koi id] = how many }, the same shape as WalletGetKoiCounts() gives for your statue.
  ProfileKoiGet(): the list that window shows right now (nil, nil once it is closed). /compare uses it, so
  it works right after the mod reloads while the game's window is still open.
  Also: a window with a search and buttons whose labels change (WindowSetButton), InventoryGetItems and
  KoiGetAll for your side.

Try it without opening a profile
  /try koi_compare profilekoi Mira 431x2 69 12
  calls OnProfileKoiShown as if Mira owned two #431, one #69 and one #12.

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - Show only one colour: a button that keeps the rows whose koi has names[id].type == 3 (Aqua).
    - Remember the last few players you compared with SessionSet, and switch between them with buttons.
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
