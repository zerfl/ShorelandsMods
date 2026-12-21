-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.fishing_journal.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  { id = "show_hud", ui_name = "Show the journal while fishing", ui_description = "Catches, spooked fish, fish that got away and how many you landed, this session.", value_default = true },
  {
    id = "linger",
    ui_name = "Keep it up after fishing (seconds)",
    ui_description = "How long the journal stays after you stop fishing.",
    value_default = 10,
    value_min = 0,
    value_max = 60,
  },
  { id = "notice_new", ui_name = "Notice for a new koi", ui_description = "When a catch is a koi you did not have yet.", value_default = true },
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
