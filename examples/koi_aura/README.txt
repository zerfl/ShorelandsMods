Koi aura  (an example Lua mod)

What it does
  The koi you carry give your character its aura: 20 effects such as cold, wisps or footprints. This mod shows
  how strong each one is, from 0 to 255, in a small panel:
      Cold 255
      Eye color 42
      Last: Cold +23
  The panel lists the six strongest. "Last" is what the last koi you took or put away changed, so you can see
  what a koi adds: take it out of your statue and read the line.
  Type /aura in chat for every effect you have.

  255 is the most an effect can have; more koi of that kind add nothing you can see. Only your own aura is
  shown; the mod cannot see other players' auras.

Settings (Options > Mods > Koi aura)
  Show the aura panel              on or off (/aura works either way)
  Show the last change             the "Last" line, on or off
  Where it sits                    right side, left side, top left, top right or bottom left. You can also
                                   drag it with the mouse; right-click puts it back.
  The settings are kept in BepInEx/config/mods.koi_aura.cfg.

What it shows (for mod makers)
  AuraGet(): the strength of all 20 effects, by name.
  OnAuraChanged( aura, before ): the aura now and the one before, half a second after it stopped changing.

Try it without a koi
  /try koi_aura aura cold 120        your aura as it is, but with cold at 120

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - Remember with DataSave what each koi added, and show it with OnItemTooltip.
    - A HudBar for your favourite effect.
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
