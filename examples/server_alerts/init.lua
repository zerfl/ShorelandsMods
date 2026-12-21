-- Server alerts: the server's important lines made hard to miss, and a few countdowns.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- Every server and info line the game shows in your chat reaches OnServerMessage( msg ) as a table:
--   msg.key    which line it is, e.g. "ANNOUNCEMENT" (mods/_names.txt, section [messages], lists them all)
--   msg.text   the line as chat shows it
--   msg.args   its parts by name, e.g. msg.args.minutes for SERVER_CLOSING_IN
-- This mod picks six keys and ignores the rest.

local READY_SECONDS = 10  -- how long a finished countdown says "ready" before it goes

-- The countdowns on the HUD, by an id of our own: { label, ends, ready } where ends is in os.clock() seconds
-- (since the game started). Kept with SessionSet, so they carry on when the mod reloads.
local timers = SessionGet("timers", {})
local shown = nil  -- the HUD's text now, so the host is only asked when it changed

local function save()
  SessionSet("timers", timers)
end

-- The text of one countdown line; left is the seconds to go (0 or less: done).
local function line(timer, left)
  if timer.kind == "closing" then
    if left <= 0 then
      return "The server is closing now"
    end
    return "Server closes in " .. TextDuration(left)
  end
  if left <= 0 then
    return timer.ready
  end
  return timer.label .. " in " .. TextDuration(left)
end

-- Runs every second (see TimerEvery below): rewrites the countdown panel and drops finished lines.
local function update()
  local now = os.clock()
  local lines, colour = {}, "#ffffff"
  -- A table's keys come in no fixed order; sort them so the lines do not jump around.
  local ids = {}
  for id in pairs(timers) do
    table.insert(ids, id)
  end
  table.sort(ids)
  for _, id in ipairs(ids) do
    local timer = timers[id]
    local left = math.ceil(timer.ends - now)
    if left <= -READY_SECONDS then
      timers[id] = nil
      save()
    else
      table.insert(lines, line(timer, left))
      if timer.kind == "closing" then
        -- While the server is about to close, the whole panel turns orange, and red in the last minute.
        colour = left <= 60 and "#ff8c7a" or "#ffb070"
      end
    end
  end

  if #lines == 0 or not ModSettingGet("show_timers") then
    if shown ~= nil then
      HudShow("timers", false)
      shown = nil
    end
    return
  end
  local text = table.concat(lines, "\n")
  if text .. colour .. ModSettingGet("corner") ~= shown then
    shown = text .. colour .. ModSettingGet("corner")
    -- draggable: the player may move the panel with the mouse; right-click puts it back.
    HudText("timers", text, { anchor = ModSettingGet("corner"), color = colour, plate = true, draggable = true })
    HudShow("timers", true)
  end
end

local function start(id, kind, seconds, label, ready)
  timers[id] = { kind = kind, ends = os.clock() + seconds, label = label, ready = ready }
  save()
  update()
end

local function chime()
  if ModSettingGet("sounds") then
    SoundPlay("files/announce.ogg", 0.8)
  end
end

TimerEvery(1, update)

-- A server or info line was shown in your chat.
function OnServerMessage(msg)
  local args = msg.args

  if msg.key == "ANNOUNCEMENT" or msg.key == "FROM_ADMINS" then
    -- msg.text is the whole line: "Announcement: The market opens at 8!". Ten seconds, so it can be read.
    NoticeShow(msg.text, 10)
    chime()

  elseif msg.key == "SERVER_CLOSING_IN" then
    -- The server says this more than once as the time runs down; each one sets the countdown right again.
    local minutes = args.minutes or 0
    start("0_closing", "closing", minutes * 60)
    if minutes == 1 then
      NoticeShow("The server closes in 1 minute.", 8)
    else
      NoticeShow("The server closes in " .. minutes .. " minutes.", 8)
    end
    chime()

  elseif msg.key == "ISLAND_VISITOR_ARRIVED" then
    if ModSettingGet("visitor_notice") then
      NoticeShow((args.player or "Someone") .. " arrived on your island.", 5)
    end
    if ModSettingGet("doorbell") then
      SoundPlay("files/doorbell.ogg", 0.8)
    end

  elseif msg.key == "MERCHANT_COOLDOWN" then
    -- args.item is the item you tried to buy, args.wait the seconds until you can buy it again.
    local name = args.item and args.item.name or "that item"
    start("2_merchant_" .. name, "merchant", args.wait or 0, "Buy " .. name .. " again", name .. ": you can buy it again")

  elseif msg.key == "UNSTUCK_COOLDOWN" then
    start("1_unstuck", "unstuck", args.left or 0, "/unstuck again", "/unstuck is ready again")
  end
end

-- You changed a setting on the Mods page (or in the settings file): draw the panel again.
function OnSettingChanged(id, value)
  update()
end
