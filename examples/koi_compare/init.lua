-- Koi compare: open someone's CosmiKoi on their profile and see what they have that you lack, and which of
-- your spare koi they lack.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- Where their list comes from: on a player's profile you click the CosmiKoi box, and the game opens a window
-- with every koi that player owns. At that moment the host calls OnProfileKoiShown( player, koi ) with the
-- same list. A mod never gets a list you did not open yourself, and it cannot ask for one.

local WINDOW = "compare"

-- KoiGetAll gives each koi's colour as the game's number, 1 to 8. These are the names.
local COLOURS = { "Blue", "Dark blue", "Aqua", "Green", "Yellow", "Red", "Pink", "Purple" }

local names = {}       -- koi id -> { name, type }, from KoiGetAll once you are in the world
local theirs = nil     -- the last list you opened: { player = "Mira", koi = { [koi id] = count } }
local view = "lack"    -- what the window lists: "lack", "spare" or "both"
local lists = nil      -- the three lists of rows, made by compare()

-- How many of each koi you have: your bags (the koi bag and the hotbar) and your statue together.
local function my_koi()
  local mine = WalletGetKoiCounts() or {}  -- { [koi id] = how many } in your statue
  for _, item in ipairs(InventoryGetItems("all") or {}) do
    if item.id == 9999 then  -- 9999 is the koi item; meta says which koi it is
      mine[item.meta] = (mine[item.meta] or 0) + item.count
    end
  end
  return mine
end

-- "#431  Heart Glasses  ·  Aqua"
local function title(id)
  local k = names[id]
  if k == nil then
    return "#" .. id
  end
  return "#" .. id .. "  " .. k.name .. "  ·  " .. (COLOURS[k.type] or "?")
end

-- Sorts rows by koi number, so the lists read like the game's.
local function by_id(a, b)
  return a.koi < b.koi
end

-- Compares their list with your koi and makes the three lists of rows.
local function compare()
  local mine = my_koi()
  local spare_from = ModSettingGet("spare_from")
  local who = theirs.player
  lists = { lack = {}, spare = {}, both = {} }
  local kinds, total = 0, 0

  for id, n in pairs(theirs.koi) do
    kinds = kinds + 1
    total = total + n
    local have = mine[id] or 0
    if have == 0 then
      table.insert(lists.lack, { koi = id, text = title(id) .. "  ·  " .. who .. " has " .. n, color = "#f2d27a" })
    else
      table.insert(lists.both, { koi = id, text = title(id) .. "  ·  " .. who .. " " .. n .. ", you " .. have, color = "#c8c8c8" })
    end
  end
  for id, have in pairs(mine) do
    if have >= spare_from and theirs.koi[id] == nil then
      table.insert(lists.spare, { koi = id, text = title(id) .. "  ·  you have " .. have, color = "#a8e08c" })
    end
  end
  for _, list in pairs(lists) do
    table.sort(list, by_id)
  end
  lists.header = who .. " owns " .. TextNumber(kinds) .. " different koi (" .. TextNumber(total) .. " in all)."
end

-- Gives the window the list of the current view, the text above it and the buttons' labels.
local function show()
  local who = theirs.player
  WindowSetList(WINDOW, lists[view])
  local about = {
    lack = "Koi " .. who .. " has and you don't: maybe ask about a trade?",
    spare = "Koi you have " .. ModSettingGet("spare_from") .. " or more of that " .. who .. " doesn't have.",
    both = "Koi you both have.",
  }
  WindowSetText(WINDOW, lists.header .. "\n" .. about[view])
  WindowSetButton(WINDOW, "lack", { label = "You lack " .. #lists.lack, selected = view == "lack" })
  WindowSetButton(WINDOW, "spare", { label = "Your spares " .. #lists.spare, selected = view == "spare" })
  WindowSetButton(WINDOW, "both", { label = "Both have " .. #lists.both, selected = view == "both" })
end

local function set_view(v)
  view = v
  show()
end

local function open()
  compare()
  view = "lack"
  show()
  WindowOpen(WINDOW)
end

-- The window is made once, here; it stays closed until WindowOpen.
WindowCreate(WINDOW, "Koi compare", 340, 300)
WindowAddSearch(WINDOW, "Search: name, #id, colour")  -- the host filters the rows by the words typed
WindowAddButton(WINDOW, "lack", "You lack", function() set_view("lack") end)
WindowAddButton(WINDOW, "spare", "Your spares", function() set_view("spare") end)
WindowAddButton(WINDOW, "both", "Both have", function() set_view("both") end)

CommandRegister("compare", "compares the CosmiKoi of the profile you opened with yours")

-- You are in the world: the koi table exists now. This callback may take longer than the others (250 ms),
-- so the names of all 1,800 koi are read here, once.
function OnPlayerReady()
  if next(names) == nil then
    for _, k in ipairs(KoiGetAll() or {}) do
      names[k.id] = k
    end
  end
end

-- You clicked the CosmiKoi box on a profile and the game opened that player's koi. koi = { [koi id] = count }.
function OnProfileKoiShown(player, koi)
  if player == PlayerGetName() then
    return  -- your own profile: nothing to compare
  end
  theirs = { player = player, koi = koi }
  if ModSettingGet("open_by_itself") then
    open()
  else
    compare()
    NoticeShow(player .. " has " .. #lists.lack .. " koi you lack. /compare shows them.", 5)
  end
end

-- The player typed /compare.
function OnCommand_compare(args)
  if WindowIsOpen(WINDOW) then
    WindowClose(WINDOW)
    return
  end
  -- ProfileKoiGet gives the list the game's CosmiKoi window shows right now (nil, nil when it is closed).
  -- So /compare works also after this mod reloaded, while that window is still open.
  local player, koi = ProfileKoiGet()
  if player ~= nil and player ~= PlayerGetName() then
    theirs = { player = player, koi = koi }
  end
  if theirs == nil then
    GamePrint("Open a player's profile and click their CosmiKoi box; then /compare shows what they have that you don't.")
    return
  end
  open()
end

-- A setting changed on the Mods page: the open window counts spares the new way at once.
function OnSettingChanged(id, value)
  if theirs ~= nil and WindowIsOpen(WINDOW) then
    compare()
    show()
  end
end
