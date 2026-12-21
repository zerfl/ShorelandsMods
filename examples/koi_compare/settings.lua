-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.koi_compare.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  {
    id = "open_by_itself",
    ui_name = "Open with their CosmiKoi",
    ui_description = "Opens the comparison as soon as you open a player's CosmiKoi. Off: a notice says how many you lack, and /compare opens it.",
    value_default = true,
  },
  {
    id = "spare_from",
    ui_name = "A spare from",
    ui_description = "How many of a koi you need to have before one counts as a spare you could give away.",
    value_default = 2,
    value_min = 2,
    value_max = 10,
  },
}
