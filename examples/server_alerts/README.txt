Server alerts  (an example Lua mod)

What it does
  Some server lines in chat matter more than others, and they scroll away fast. This mod picks them out:
    - Admin announcements show as a notice at the top of the screen for ten seconds, with a calm chime:
          Announcement: Market day starts at 8!
          From the admins: The server restarts tonight for an update.
    - When the server is about to close, a notice says so and a countdown appears on the right:
          Server closes in 4:12
      It turns orange, and red in the last minute.
    - When someone arrives on your island, a notice says who, and a doorbell rings if you switch it on:
          Mira arrived on your island.
    - When a merchant says you have to wait before buying an item again, or /unstuck says you have to
      wait, a countdown shows how long:
          Buy Carrot Seeds again in 4:12
          /unstuck again in 1:30
      When the wait is over the line says so for ten seconds ("/unstuck is ready again"), then goes.
  The countdowns keep going when you log out and back in, and when the mod reloads.

  The mod only reacts to lines the game already shows in your chat. It sends nothing and asks the
  server nothing.

Settings (Options > Mods > Server alerts)
  Chime for announcements          on or off
  Notice when a visitor arrives    on or off
  Doorbell when a visitor arrives  off at first, because Cozy sounds rings its own; switch it on if you do
                                   not use Cozy sounds.
  Show the countdowns              on or off
  Where the countdowns sit         right side, top right, top left, left side or bottom left. You can also
                                   drag the panel with the mouse; right-click it to put it back.
  The settings are kept in BepInEx/config/mods.server_alerts.cfg.

What it shows (for mod makers)
  OnServerMessage( msg ) with six keys: ANNOUNCEMENT and FROM_ADMINS (msg.text is the whole line),
  SERVER_CLOSING_IN (msg.args.minutes), ISLAND_VISITOR_ARRIVED (msg.args.player), MERCHANT_COOLDOWN
  (msg.args.item.name, msg.args.wait in seconds), UNSTUCK_COOLDOWN (msg.args.left in seconds).
  mods/_names.txt, section [messages], lists every key and the names of its parts.
  Also: one HUD panel updated by a TimerEvery, SessionSet to keep countdowns over a reload, SoundPlay.

Try it without waiting
  /try server_alerts msg ANNOUNCEMENT message=Hello
  /try server_alerts msg SERVER_CLOSING_IN minutes=5
  /try server_alerts msg ISLAND_VISITOR_ARRIVED player=Mira
  /try server_alerts msg MERCHANT_COOLDOWN item=205 wait=90
  /try server_alerts msg UNSTUCK_COOLDOWN left=45

Change it
  init.lua is the whole mod, with comments. Some ideas:
    - A sound when your bag is full: add a branch for "INVENTORY_FULL" in OnServerMessage.
    - Count how many visitors came today and show it in the notice.
  Save the file while the game runs and the mod reloads by itself within a second or two.
  mods/_api.txt lists every function and callback a mod can use.
