-- Fishing journal: how your fishing went, this session and ever.
--
-- How a Lua mod works: the host runs this file once when the mod loads, then calls the functions named
-- On...() below when something happens in the game. Everything the mod can call is listed in mods/_api.txt.
--
-- What a mod can know about fishing, and why: a mod never learns when a fish nibbles or bites. To a mod your
-- whole fishing, from the cast to the catch, is one activity, "fishing", so no mod can react while your own
-- timing still matters. Only once it is over does the outcome arrive, the same lines you read in chat:
--   "Too early, you scared it off."   OnServerMessage, key FISH_SPOOKED
--   "The fish got away."               OnServerMessage, key FISH_GOT_AWAY
--   the catch itself                   OnItemGained, while (or just after) you are fishing
-- Counting outcomes after the fact is all this journal does.

local CATCH_GRACE = 3  -- an item that arrives up to 3 s after you stopped fishing is still that catch

local function new_counts()
  return { caught = 0, spooked = 0, away = 0, new_koi = 0, last_new = "" }
end

-- `local` keeps these variables inside this file. Only the On...() functions are globals on purpose:
-- that is how the host finds them.
local ever = DataLoad("ever", new_counts())  -- kept for good
local session = SessionGet("session")         -- kept until the game closes
if session == nil then
  session = new_counts()
  SessionSet("session", session)
end

local fishing = false   -- true while your activity is "fishing"
local stopped_at = -99  -- when you last stopped fishing, in os.clock() seconds
local hide_timer = nil

local function save()
  DataSave("ever", ever)
  SessionSet("session", session)
end

-- 12 caught of 17 tries -> "71%". The tries are every outcome: caught, spooked or got away.
local function rate(c)
  local tries = c.caught + c.spooked + c.away
  if tries == 0 then
    return "0%"
  end
  return math.floor(c.caught * 100 / tries + 0.5) .. "%"
end

-- The HUD lines: shown while you fish and for a little while after, if the setting is on.
local function refresh()
  if not ModSettingGet("show_hud") or (not fishing and hide_timer == nil) then
    HudShow("journal", false)
    return
  end
  local text
  if session.caught + session.spooked + session.away == 0 then
    text = "Fishing journal: good luck!"
  else
    text = "Caught " .. session.caught .. " of " .. (session.caught + session.spooked + session.away) .. " (" .. rate(session) .. ")"
      .. "\nSpooked " .. session.spooked .. "  ·  got away " .. session.away
    if session.last_new ~= "" then
      text = text .. "\nNew koi: " .. session.new_koi .. ", last " .. session.last_new
    end
  end
  HudText("journal", text, { anchor = ModSettingGet("corner"), color = "#a8d8ff", plate = true, draggable = true })
  HudShow("journal", true)
end

local function count(what)
  session[what] = session[what] + 1
  ever[what] = ever[what] + 1
  save()
  refresh()
end

-- How many of this koi you have now: in your bags and in your statue.
local function koi_count(id)
  local n = (WalletGetKoiCounts() or {})[id] or 0
  for _, item in ipairs(InventoryGetItems("all") or {}) do
    if item.id == 9999 and item.meta == id then
      n = n + item.count
    end
  end
  return n
end

CommandRegister("journal", "shows your fishing journal: this session and ever")

-- You are in the world (after logging in, or after this mod reloads there).
function OnPlayerReady()
  fishing = PlayerGetActivity() == "fishing"
  refresh()
end

-- Your activity changed: "fishing" from the cast to the catch, then back to "idle" or "walking".
function OnActivityChanged(activity)
  if activity == "fishing" then
    fishing = true
    if hide_timer ~= nil then
      TimerCancel(hide_timer)
      hide_timer = nil
    end
  elseif fishing then
    fishing = false
    stopped_at = os.clock()
    -- Keep the line up a little while, so you can read how that cast went.
    hide_timer = TimerAfter(ModSettingGet("linger"), function()
      hide_timer = nil
      refresh()
    end)
  end
  refresh()
end

-- You have more of an item than before. While you fish (or right after), that is your catch.
function OnItemGained(item)
  if not fishing and os.clock() - stopped_at > CATCH_GRACE then
    return  -- a harvest, a purchase, a trade: not a catch
  end
  -- A koi (item 9999) you had none of before this catch is new to your collection.
  if item.id == 9999 and koi_count(item.meta) == item.count then
    session.new_koi = session.new_koi + 1
    session.last_new = item.name
    ever.new_koi = ever.new_koi + 1
    ever.last_new = item.name
    if ModSettingGet("notice_new") then
      NoticeShow("New to your collection: " .. item.name .. "!", 4)
    end
  end
  count("caught")
end

-- A server or info line was shown in your chat: the outcomes that are not a catch.
function OnServerMessage(msg)
  if msg.key == "FISH_SPOOKED" then
    count("spooked")
  elseif msg.key == "FISH_GOT_AWAY" then
    count("away")
  elseif msg.key == "FISH_CATCH_DROPPED" then
    count("caught")  -- your bag was full, so the catch lies on the ground: still caught
  end
end

-- The player typed /journal.
function OnCommand_journal(args)
  for _, part in ipairs({ { "This session", session }, { "Ever", ever } }) do
    local c = part[2]
    local text = string.format("%s: caught %s, spooked %s, got away %s; %s landed.", part[1],
      TextNumber(c.caught), TextNumber(c.spooked), TextNumber(c.away), rate(c))
    if c.last_new ~= "" then
      text = text .. " New koi: " .. c.new_koi .. ", the last " .. c.last_new .. "."
    end
    GamePrint(text)
  end
end

-- You changed a setting on the Mods page (or in the settings file).
function OnSettingChanged(id, value)
  refresh()
end
