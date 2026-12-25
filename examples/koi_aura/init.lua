-- Koi aura: your aura in numbers, and what the last koi you took or put away did to it.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- The koi you carry give your character its aura: 20 effects, each with a strength from 0 (not there) to 255
-- (as strong as it gets). The server works them out; a mod can only read them, and only your own.

local MOST = 6  -- the panel shows this many effects, the strongest first; /aura lists them all

local change = nil  -- the last change as text, "Cold +23"; nil until there is one

-- "static_field" -> "Static field"
local function name_of(effect)
  local text = effect:gsub("_", " ")
  return text:sub(1, 1):upper() .. text:sub(2)
end

-- The effects that are there, strongest first: { { name, strength }, ... }.
local function strongest(aura)
  local list = {}
  for effect, strength in pairs(aura) do
    if strength > 0 then
      table.insert(list, { name_of(effect), strength })
    end
  end
  table.sort(list, function(a, b) return a[2] > b[2] or (a[2] == b[2] and a[1] < b[1]) end)
  return list
end

-- Builds the panel's text and shows it, or hides it (setting off, or not in the world).
local function refresh()
  local aura = AuraGet()
  if aura == nil or not ModSettingGet("show_hud") then
    HudShow("aura", false)
    return
  end
  local lines = {}
  local list = strongest(aura)
  for i = 1, math.min(#list, MOST) do
    table.insert(lines, list[i][1] .. " " .. list[i][2])
  end
  if #list == 0 then
    table.insert(lines, "No aura: carry a koi")
  elseif #list > MOST then
    table.insert(lines, "and " .. (#list - MOST) .. " more")
  end
  if change ~= nil and ModSettingGet("show_change") then
    table.insert(lines, "Last: " .. change)
  end
  HudText("aura", table.concat(lines, "\n"), { anchor = ModSettingGet("corner"), color = "#d8d0f0", plate = true, draggable = true })
  HudShow("aura", true)
end

CommandRegister("aura", "lists every effect of your aura with its strength")

refresh()

-- You are in the world (after logging in, or after this mod reloads there).
function OnPlayerReady()
  refresh()
end

-- Your aura changed: the strengths now and the ones before, both as AuraGet gives them.
function OnAuraChanged(aura, before)
  local parts = {}
  for effect, strength in pairs(aura) do
    local by = strength - before[effect]
    if by ~= 0 then
      table.insert(parts, name_of(effect) .. (by > 0 and " +" or " ") .. by)
    end
  end
  table.sort(parts)
  change = table.concat(parts, ", ")
  refresh()
end

-- The player typed /aura.
function OnCommand_aura(args)
  local aura = AuraGet()
  if aura == nil then
    GamePrint("Your aura is known once you are in the world.")
    return
  end
  local parts = {}
  for _, entry in ipairs(strongest(aura)) do
    table.insert(parts, entry[1] .. " " .. entry[2])
  end
  GamePrint(#parts > 0 and "Your aura: " .. table.concat(parts, ", ") .. "." or "You have no aura: carry a koi.")
end

-- You changed a setting on the Mods page (or in the settings file).
function OnSettingChanged(id, value)
  refresh()
end
