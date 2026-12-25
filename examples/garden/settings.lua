-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.garden.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  { id = "show_hud", ui_name = "Show the garden panel", ui_description = "Only while you are on your island. /garden works either way.", value_default = true },
  { id = "show_kinds", ui_name = "One line per kind of crop", ui_description = "A line like: Carrot 2 of 5 ready, 1 dry.", value_default = true },
  { id = "notices", ui_name = "Tell me when crops are ready", ui_description = "A notice when crops ripen while you are on your island.", value_default = true },
  {
    id = "corner",
    ui_name = "Where it sits",
    ui_description = "You can also drag it; right-click puts it back.",
    value_default = "left",
    values = {
      { "left", "Left side" },
      { "right", "Right side" },
      { "top_left", "Top left" },
      { "top_right", "Top right" },
      { "bottom_left", "Bottom left" },
    },
  },
}
