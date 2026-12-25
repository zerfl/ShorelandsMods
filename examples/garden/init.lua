-- Garden: what grows on your island, how much of it is ready to harvest, and a notice when crops ripen.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- The game only knows your crops while you are on your island. Away from it CropGetPlanted() gives nil and the
-- panel hides. A crop grows a stage only while it is watered, and rain is what waters it: a dry crop stands still.

-- The crops counted per kind, most planted first: { name, planted, ready, dry }. nil away from your island.
local function kinds()
  local crops = CropGetPlanted()
  if crops == nil then
    return nil
  end
  local list, by_name = {}, {}
  for _, crop in ipairs(crops) do
    local kind = by_name[crop.name]
    if kind == nil then
      kind = { name = crop.name, planted = 0, ready = 0, dry = 0 }
      by_name[crop.name] = kind
      table.insert(list, kind)
    end
    kind.planted = kind.planted + 1
    if crop.ready then
      kind.ready = kind.ready + 1
    elseif not crop.watered then
      kind.dry = kind.dry + 1
    end
  end
  table.sort(list, function(a, b) return a.planted > b.planted or (a.planted == b.planted and a.name < b.name) end)
  return list
end

-- "Carrot 2 of 5 ready, 1 dry"
local function describe(kind)
  local line = kind.name .. " " .. kind.ready .. " of " .. kind.planted .. " ready"
  if kind.dry > 0 then
    line = line .. ", " .. kind.dry .. " dry"
  end
  return line
end

-- Builds the panel's text and shows it, or hides it (setting off, not on your island, or nothing planted).
local function refresh()
  local ready, planted = CropCountReady()
  if not ModSettingGet("show_hud") or planted == nil or planted == 0 then
    HudShow("garden", false)
    return
  end
  local lines = { "Garden: " .. ready .. " of " .. planted .. " ready" }
  if ModSettingGet("show_kinds") then
    for _, kind in ipairs(kinds()) do
      table.insert(lines, describe(kind))
    end
  end
  HudText("garden", table.concat(lines, "\n"), { anchor = ModSettingGet("corner"), color = "#d8e8c0", plate = true, draggable = true })
  HudShow("garden", true)
end

CommandRegister("garden", "lists the crops on your island and how many are ready")

refresh()

-- Something on your field changed, or you came to your island or left it.
function OnCropsChanged()
  refresh()
end

-- Crops ripened while you are on your island: a list of them, whatever ripened together in one call.
function OnCropsRipened(crops)
  if not ModSettingGet("notices") then
    return
  end
  local counts, names = {}, {}
  for _, crop in ipairs(crops) do
    if counts[crop.name] == nil then
      counts[crop.name] = 0
      table.insert(names, crop.name)
    end
    counts[crop.name] = counts[crop.name] + 1
  end
  local parts = {}
  for _, name in ipairs(names) do
    table.insert(parts, counts[name] .. " " .. name)
  end
  NoticeShow("Ready to harvest: " .. table.concat(parts, ", "))
end

-- The player typed /garden.
function OnCommand_garden(args)
  local list = kinds()
  if list == nil then
    GamePrint("Your crops can only be counted while you are on your island.")
  elseif #list == 0 then
    GamePrint("Nothing is planted on your island.")
  else
    for _, kind in ipairs(list) do
      GamePrint(describe(kind))
    end
  end
end

-- You changed a setting on the Mods page (or in the settings file).
function OnSettingChanged(id, value)
  refresh()
end
