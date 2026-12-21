-- The settings of this mod. They show on the Mods page (Options > Mods) and are kept in
-- BepInEx/config/mods.sales_ledger.cfg. init.lua reads them with ModSettingGet( "id" ).

mod_settings = {
  { id = "notice", ui_name = "Notice for each sale", ui_description = "Shows who bought which koi and for how much.", value_default = true },
  { id = "coin", ui_name = "Coin sound", ui_description = "A coin drops into your purse with each sale. Off at first, since Cozy sounds plays one too.", value_default = false },
  {
    id = "export_format",
    ui_name = "Text of sales.txt",
    ui_description = "For OBS. {count} and {total}: this session; {ever_count} and {ever_total}: ever; {last}: the last sale.",
    value_default = "Koi sold this session: {count} for {total}",
    text_max_length = 100,
  },
}
