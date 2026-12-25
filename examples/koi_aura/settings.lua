-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.koi_aura.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  { id = "show_hud", ui_name = "Show the aura panel", ui_description = "/aura works either way.", value_default = true },
  { id = "show_change", ui_name = "Show the last change", ui_description = "A line like: Cold +23, when you take or put away a koi.", value_default = true },
  {
    id = "corner",
    ui_name = "Where it sits",
    ui_description = "You can also drag it; right-click puts it back.",
    value_default = "right",
    values = {
      { "right", "Right side" },
      { "left", "Left side" },
      { "top_left", "Top left" },
      { "top_right", "Top right" },
      { "bottom_left", "Bottom left" },
    },
  },
}
