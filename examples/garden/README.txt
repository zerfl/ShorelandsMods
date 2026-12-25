Garden  (an example Lua mod)

What it does
  Shows the crops on your island in a small panel while you are there:
      Garden: 3 of 9 ready
      Carrot 2 of 5 ready, 1 dry
      Pumpkin 1 of 4 ready
  A crop grows a stage only while it is watered, and rain is what waters it. "Dry" crops stand still until
  the next rain.
  When crops ripen while you are on your island a notice says so: Ready to harvest: 2 Carrot, 1 Pumpkin.
  Type /garden in chat for the list.

  Away from your island the panel hides: the game does not know your crops then. On another player's island
  it shows nothing; mods only see your own.

Settings (Options > Mods > Garden)
  Show the garden panel            on or off (/garden works either way)
  One line per kind of crop        off leaves only the first line
  Tell me when crops are ready     the notice, on or off
  Where it sits                    left side, right side, top left, top right or bottom left. You can also
                                   drag it with the mouse; right-click puts it back.
  The settings are kept in BepInEx/config/mods.garden.cfg.

What it shows (for mod makers)
  CropGetPlanted(): your crops, each with its name, stage, stages, ready and watered.
  CropCountReady(): how many are ready, and how many are planted.
  OnCropsChanged(): something on your field changed, or you came to your island or left it.
  OnCropsRipened( crops ): crops became ready while you are there.

Try it without waiting
  /try garden ripe 6 3               three carrots ripened (6 is the carrot's crop id)

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - Name the crop that has the most dry plants.
    - Count your harvests with OnItemGained and DataSave.
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
