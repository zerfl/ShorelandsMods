-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.server_alerts.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  { id = "sounds", ui_name = "Chime for announcements", ui_description = "A calm chime with admin announcements and the shutdown warning.", value_default = true },
  { id = "visitor_notice", ui_name = "Notice when a visitor arrives", ui_description = "Someone arrived on your island.", value_default = true },
  { id = "doorbell", ui_name = "Doorbell when a visitor arrives", ui_description = "Off at first, since Cozy sounds rings one too.", value_default = false },
  { id = "show_timers", ui_name = "Show the countdowns", ui_description = "Server shutdown, merchant and /unstuck waits.", value_default = true },
  {
    id = "corner",
    ui_name = "Where the countdowns sit",
    ui_description = "You can also drag them; right-click puts them back.",
    value_default = "right",
    values = {
      { "right", "Right side" },
      { "top_right", "Top right" },
      { "top_left", "Top left" },
      { "left", "Left side" },
      { "bottom_left", "Bottom left" },
    },
  },
}
