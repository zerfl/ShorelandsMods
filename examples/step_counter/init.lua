-- Step counter: your steps this session, per ground, in a small HUD panel that steps aside for the game's menus.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- The game itself has no footsteps; the host notices each time your character's foot touches the ground while
-- you walk (about four times a second) and calls OnStep( ground ) with what you stand on: "snow", "wood",
-- "stone", ... (mods/_names.txt, section [grounds], lists them). Only your own steps: other players' never.

-- How each ground reads in a sentence ("on snow", "on tilled soil").
local GROUND_NAMES = {
  grass = "grass", snow = "snow", sand = "sand", dirt = "dirt", tilled = "tilled soil", wood = "wood",
  stone = "stone", floor = "floor", ice = "ice", water = "shallow water", other = "other ground",
}

-- `local` keeps these variables inside this file. Only the On...() functions are globals on purpose:
-- that is how the host finds them.
local counts = SessionGet("counts", {})  -- ground -> steps this session (since you started the game)
local ever = DataLoad("ever", 0)         -- every step since you installed the mod
local ground = nil                       -- what you stand on now; nil until the first step or ground change
local in_menu = false                    -- true while a game menu (your bag, a shop, ...) is open

local function name_of(g)
  return GROUND_NAMES[g] or g
end

-- The grounds of this session, most steps first (a tie by name, so the line does not flicker).
local function by_steps()
  local list = {}
  for g, n in pairs(counts) do
    table.insert(list, { g, n })
  end
  table.sort(list, function(a, b) return a[2] > b[2] or (a[2] == b[2] and a[1] < b[1]) end)
  return list
end

local function total()
  local sum = 0
  for _, n in pairs(counts) do
    sum = sum + n
  end
  return sum
end

-- Builds the panel's text and shows it, or hides it (setting off, or a game menu is open).
local function refresh()
  if not ModSettingGet("show_hud") or (in_menu and ModSettingGet("hide_in_menus")) then
    HudShow("steps", false)
    return
  end
  local lines = { "Steps: " .. TextNumber(total()) }
  if ground ~= nil then
    table.insert(lines, "On " .. name_of(ground) .. ": " .. TextNumber(counts[ground] or 0))
  end
  if ModSettingGet("show_grounds") then
    -- The three grounds you walked most this session: "snow 612 · wood 300 · stone 210".
    local parts = {}
    for i, entry in ipairs(by_steps()) do
      if i > 3 then
        break
      end
      table.insert(parts, name_of(entry[1]) .. " " .. TextNumber(entry[2]))
    end
    if #parts > 0 then
      table.insert(lines, table.concat(parts, "  ·  "))
    end
  end
  HudText("steps", table.concat(lines, "\n"), { anchor = ModSettingGet("corner"), color = "#e8dcc8", plate = true, draggable = true })
  HudShow("steps", true)
end

CommandRegister("steps", "shows your steps per ground; /steps reset starts this session's count again")

refresh()

-- You are in the world (after logging in, or after this mod reloads there). No game menu is open at login.
function OnPlayerReady()
  in_menu = false
  refresh()
end

-- One footfall of your character. ground: what the foot landed on.
function OnStep(g)
  ground = g
  counts[g] = (counts[g] or 0) + 1
  ever = ever + 1
  SessionSet("counts", counts)
  DataSave("ever", ever)
  refresh()
end

-- You stepped onto another kind of ground (not called for every tile, only when the kind changes).
function OnGroundChanged(g)
  ground = g
  refresh()
end

-- A game menu opened (your bag, a shop, the island panel, ...): get out of its way.
function OnMenuOpened(name)
  in_menu = true
  refresh()
end

-- A game menu closed. Another may still be open (a trade over your bag, say), so ask which are open now.
function OnMenuClosed(name)
  local open = MenuGetOpen()  -- the names of the game menus open now, or nil outside the world
  in_menu = open ~= nil and #open > 0
  refresh()
end

-- The player typed /steps or /steps reset.
function OnCommand_steps(args)
  if args == "reset" then
    counts = {}
    SessionSet("counts", counts)
    refresh()
    GamePrint("Step count starts again from now.")
    return
  end
  local parts = {}
  for _, entry in ipairs(by_steps()) do
    table.insert(parts, name_of(entry[1]) .. " " .. TextNumber(entry[2]))
  end
  if #parts == 0 then
    GamePrint("No steps yet this session. All time: " .. TextNumber(ever) .. ".")
  else
    GamePrint("Steps this session: " .. TextNumber(total()) .. " (" .. table.concat(parts, ", ") .. "). All time: " .. TextNumber(ever) .. ".")
  end
end

-- You changed a setting on the Mods page (or in the settings file).
function OnSettingChanged(id, value)
  refresh()
end
