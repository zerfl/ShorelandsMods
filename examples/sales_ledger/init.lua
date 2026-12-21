-- Sales ledger: every koi you sold on the market, with buyer and price, and your totals.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- Where the sales come from: when someone buys your koi, the server puts a line in your chat,
-- "Mira bought your Heart Glasses for 1,200." The host hands each such line to OnServerMessage as a table,
-- with its parts already picked out (msg.args.buyer, msg.args.koi, msg.args.price), so the mod never has to
-- read the text itself. Sales made while you were offline arrive the same way right after you log in.

local WINDOW = "sales"
local KEEP = 500  -- the list keeps the last 500 sales; the all-time totals count every sale

-- `local` keeps these variables inside this file. Only the On...() functions are globals on purpose:
-- that is how the host finds them.
local sales = DataLoad("sales", {})                     -- { t, buyer, koi, koi_id, price, away }, oldest first
local ever = DataLoad("ever", { count = 0, total = 0 })  -- DataSave keeps these for good

-- "This session" means since you started the game. SessionSet keeps it until the game closes, also when the
-- mod reloads (for example after you edit this file).
local session = SessionGet("session")
if session == nil then
  session = { started = os.time(), count = 0, total = 0 }
  SessionSet("session", session)
end

local view = "all"     -- what the window lists: "all" or "session"
local away = {}        -- sales made while you were away, waiting to be told in one notice
local away_timer = nil

-- fill( "Sold {count}", { count = 3 } ) -> "Sold 3". A {word} the mod does not know stays as it is.
local function fill(format, values)
  local text = string.gsub(format, "{(%w+)}", function(word)
    if values[word] ~= nil then
      return tostring(values[word])
    end
    return nil
  end)
  return text
end

-- sales.txt in mods_data/sales_ledger/export/, for OBS. Its text is a setting.
local function export()
  local last = sales[#sales]
  ExportText("sales", fill(ModSettingGet("export_format"), {
    count = TextNumber(session.count),
    total = TextNumber(session.total),
    ever_count = TextNumber(ever.count),
    ever_total = TextNumber(ever.total),
    last = last and (last.koi .. " to " .. last.buyer .. " for " .. TextNumber(last.price)) or "none yet",
  }))
end

-- One sale as a line of the window: "Dec 21, 14:05  Heart Glasses to Mira for 1,200".
local function row(sale)
  local text = os.date("%b %d, %H:%M", sale.t) .. "  " .. sale.koi .. " to " .. sale.buyer .. " for " .. TextNumber(sale.price)
  if sale.away then
    text = text .. "  (while you were away)"
  end
  -- koi = id: the host draws that koi's picture in front of the line.
  return { text = text, koi = sale.koi_id, color = sale.t >= session.started and "#f2d27a" or "#c8c8c8" }
end

-- Gives the window its list (newest first), the totals above it and the buttons' look.
local function show()
  local rows = {}
  for i = #sales, 1, -1 do
    if view == "all" or sales[i].t >= session.started then
      table.insert(rows, row(sales[i]))
    end
  end
  WindowSetList(WINDOW, rows)
  WindowSetText(WINDOW, table.concat({
    "This session: " .. TextNumber(session.count) .. " koi sold for " .. TextNumber(session.total) .. " Sweat.",
    "Ever: " .. TextNumber(ever.count) .. " koi sold for " .. TextNumber(ever.total) .. " Sweat.",
    #rows == 0 and "No sales to show yet. Put a koi up on a market stall!" or "Newest first; this session's in gold.",
  }, "\n"))
  WindowSetButton(WINDOW, "all", { selected = view == "all" })
  WindowSetButton(WINDOW, "session", { selected = view == "session" })
end

local function set_view(v)
  view = v
  show()
end

local function coin()
  if ModSettingGet("coin") then
    SoundPlay("files/coin.ogg", 0.7)
  end
end

-- Sales made while you were away all arrive at login, one after another. Instead of a notice each, the
-- first one starts a short timer and one notice tells them all.
local function tell_away()
  away_timer = nil
  if ModSettingGet("notice") and #away == 1 then
    local s = away[1]
    NoticeShow("While you were away, " .. s.buyer .. " bought your " .. s.koi .. " for " .. TextNumber(s.price) .. ".", 6)
  elseif ModSettingGet("notice") then
    local total = 0
    for _, s in ipairs(away) do
      total = total + s.price
    end
    NoticeShow("While you were away, " .. #away .. " of your koi sold for " .. TextNumber(total) .. " in all. /sales lists them.", 6)
  end
  away = {}
  coin()
end

local function add(msg, was_away)
  -- The parts of the line, by the names the game gives them (mods/_names.txt, section [messages]).
  local args = msg.args
  local koi = args.koi or { id = 0, name = "a koi" }
  local sale = { t = os.time(), buyer = args.buyer or "someone", koi = koi.name, koi_id = koi.id, price = args.price or 0, away = was_away }

  table.insert(sales, sale)
  if #sales > KEEP then
    table.remove(sales, 1)
  end
  ever.count = ever.count + 1
  ever.total = ever.total + sale.price
  session.count = session.count + 1
  session.total = session.total + sale.price
  DataSave("sales", sales)
  DataSave("ever", ever)
  SessionSet("session", session)
  export()
  if WindowIsOpen(WINDOW) then
    show()
  end

  if was_away then
    table.insert(away, sale)
    if away_timer == nil then
      away_timer = TimerAfter(1, tell_away)
    end
  else
    if ModSettingGet("notice") then
      NoticeShow(sale.buyer .. " bought your " .. sale.koi .. " for " .. TextNumber(sale.price) .. "!", 5)
    end
    coin()
  end
end

-- The window is made once, here; it stays closed until WindowOpen.
WindowCreate(WINDOW, "Sales ledger", 340, 280)
WindowAddSearch(WINDOW, "Search: koi, buyer, date")  -- the host filters the rows by the words typed
WindowAddButton(WINDOW, "all", "All sales", function() set_view("all") end)
WindowAddButton(WINDOW, "session", "This session", function() set_view("session") end)

CommandRegister("sales", "opens the list of koi you sold; /sales clear forgets them")

-- The file is right from the start, even before you log in.
export()

-- A server or info line was shown in your chat. Only two kinds matter here; every other key is ignored.
function OnServerMessage(msg)
  if msg.key == "MARKET_SOLD" then
    add(msg, false)
  elseif msg.key == "MARKET_SOLD_WHILE_AWAY" then
    add(msg, true)
  end
end

local function clear()
  sales = {}
  ever = { count = 0, total = 0 }
  session = { started = os.time(), count = 0, total = 0 }
  DataSave("sales", sales)
  DataSave("ever", ever)
  SessionSet("session", session)
  export()
  if WindowIsOpen(WINDOW) then
    show()
  end
  GamePrint("The sales ledger starts again from now.")
end

-- The player typed /sales or /sales clear.
function OnCommand_sales(args)
  if args == "clear" then
    -- Ask first: a click on the link clears, anything else leaves it all as it is.
    GamePrintLink("This forgets " .. #sales .. " sales and the all-time totals.", "Yes, clear it", clear)
    return
  end
  if WindowIsOpen(WINDOW) then
    WindowClose(WINDOW)
  elseif ZoneGet() ~= nil then  -- windows are drawn only in the world
    view = "all"
    show()
    WindowOpen(WINDOW)
  end
end

-- You changed a setting on the Mods page (or in the settings file).
function OnSettingChanged(id, value)
  export()
end
