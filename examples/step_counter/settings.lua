-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.step_counter.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  { id = "show_hud", ui_name = "Show the step counter", ui_description = "/steps works either way.", value_default = true },
  { id = "show_grounds", ui_name = "Show the grounds you walked most", ui_description = "A line like: snow 612 · wood 300 · stone 210.", value_default = true },
  { id = "hide_in_menus", ui_name = "Hide while a game menu is open", ui_description = "Your bag, a shop, the island panel and the game's other menus.", value_default = true },
  {
    id = "corner",
    ui_name = "Where it sits",
    ui_description = "You can also drag it; right-click puts it back.",
    value_default = "bottom_left",
    values = {
      { "bottom_left", "Bottom left" },
      { "top_left", "Top left" },
      { "top_right", "Top right" },
      { "left", "Left side" },
      { "right", "Right side" },
    },
  },
}
