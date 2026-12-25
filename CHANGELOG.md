# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), the version numbers
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). A mod states the host version it needs in its
`mod.xml` (`needs_host`).

## [0.5.0] - 2026-12-25

Checked on the game's 0.71b. Everything only adds.

### Added

- **Your crops.** `CropGetPlanted()` lists the crops on your own island (name, stage, ready, watered) and
  `CropCountReady()` counts them. `OnCropsChanged()` is called when your field changes and when you come to your
  island or leave it, `OnCropsRipened( crops )` when crops become ready while you are there. Where a crop stands is
  not told, and nothing about other players' islands.
- **Your aura.** `AuraGet()` gives the strength of each of the 20 aura effects from 0 to 255, and
  `OnAuraChanged( aura, before )` says what a koi you took or put away changed. Only your own aura.
- **Your pet.** `PetGetFollowing()` and `OnPetChanged( pet )`: the pet that follows you.
- **Fireflies.** `FirefliesAreOut()` and `OnFirefliesChanged( out )` for the coloured fireflies, and
  `fireflies_start`, `fireflies_stop` and `fireflies_loop` for a sound pack.
- `/try <mod>` shortcuts: `fireflies`, `fireflies stop`, `crops`, `ripe <crop id> [count]`, `pet <item id>`,
  `pet none` and `aura <effect> <0 to 255> ...`.
- **Two new example mods.** `garden` (the crops on your island: ready, growing and dry, with a notice when they
  ripen, `/garden`) and `koi_aura` (your aura in numbers and what the last koi changed, `/aura`).

## [0.4.0] - 2026-12-21

Checked on the game's 0.70c. One change a sound pack notices: rain sounds no longer play while it snows (see
Changed). Everything else only adds.

### Added

- **Server and info lines.** `OnServerMessage( msg )` gets every server and info line the game shows in chat
  (inventory full, a koi sold, announcements, fishing outcomes ...) as `{ key, style, text, args }`: its key, its
  style (`"info"`, `"success"`, `"warning"`, `"error"`), its text without colours and its values
  (`msg.args.price`). A fishing outcome arrives after the moment is over, like the game's own line.
- **Message sounds without Lua.** `sounds/msg_<key>` plays with that line, `msg_style_<style>` with every line of
  that style that has no sound of its own. `_names.txt` lists every key with its values, the line and its style
  in `[messages]`.
- **Game menus.** `InventoryIsOpen()`, `MenuIsOpen( name )`, `MenuGetOpen()` and `OnMenuOpened( name )` /
  `OnMenuClosed( name )` for the game's windows: inventory, profile, profile_koi, koi_statue, pet_statue,
  offering, offering_results, shop, travel, island, inspect, koi_market, trade, dialog, settings (`other` for a
  window newer than the host). A mod's own windows never count.
- **Menu sounds without Lua.** `sounds/menu_open_<menu>` and `menu_close_<menu>`, with `menu_open` / `menu_close`
  for every menu that has no file of its own.
- **Someone's CosmiKoi.** When you open the CosmiKoi list on a profile, `OnProfileKoiShown( player, koi )` gets
  that list as `{ [koi id] = count }`, and `ProfileKoiGet()` gives it while the window is open. A mod cannot ask
  for a list itself.
- **The ground and footsteps.** `PlayerGetGround()` says what your character stands on (`grass`, `snow`, `sand`,
  `dirt`, `tilled`, `wood`, `stone`, `ice`, `other`), `OnGroundChanged( ground )` when it changes. With each step
  of your own character, in time with the walk, `sounds/step_<ground>` plays (or `sounds/step` for any ground
  without its own file) and `OnStep( ground )` is called. `_names.txt` lists the grounds in `[grounds]`.
- **Snow.** `WeatherGet()` and `OnWeatherChanged( weather )`: `"clear"`, `"rain"` or `"snow"`, as it looks.
  `snow_start`, `snow_stop` and `snow_loop` play while it snows.
- **Several sounds for one event.** A folder `sounds/<event>/` of `.ogg`/`.wav` files plays one of them at random
  each time, never the same one twice in a row; a loop picks one each time it starts. `/mods <id>` and the Mods
  page show the folder as one line with its number of files; `/preview <mod> <event>` plays one and names it,
  `/preview <mod> sounds/<event>/<file>` plays that one.
- `/try <mod>` shortcuts: `msg <KEY> [name=value ...]`, `menu <name> [closed]`,
  `profilekoi <name> <koi id>[x<count>] ...`, `ground <ground>`, `step [ground]`, `snow`, `snow stop` and
  `melting`. `rain` and `snow` call `OnRainChanged` and `OnWeatherChanged`, as the real weather does.
- **Six new example mods.** `cozy_sounds` (footsteps that change with the ground, four of each, sounds for the
  game's menus, a few server lines and snow; sounds only), `sales_ledger` (every koi you sold with buyer, price
  and totals, `/sales`, `sales.txt` for OBS), `koi_compare` (another player's CosmiKoi against yours: what you
  lack and your spares), `server_alerts` (announcements, a shutdown countdown, a notice when a visitor arrives,
  merchant and `/unstuck` countdowns), `fishing_journal` (catches, spooked fish and fish that got away, counted
  after the fact, `/journal`) and `step_counter` (steps per ground in a panel that hides while a game menu is
  open, `/steps`).

### Changed

- **Rain sounds no longer play while it snows.** While the rain looks like snow, `snow_start`, `snow_stop` and
  `snow_loop` play instead of `rain_*`, so a sound pack made for 0.3 is quiet in the snow until it adds `snow_`
  files. `WeatherIsRaining` and `OnRainChanged` are unchanged: they still say it rains while it snows.
- Falling through melting ice reads as the activity `"melting"` (0.3.1 read it as `"idle"`).
- `OnChatMessage` still gets no server or info lines; its description now points to `OnServerMessage`.

## [0.3.1] - 2026-12-21

Checked on the game's 0.70c.

### Fixed

- Sounds for the zones the game added in 0.70: `zone_frontierisland`, `zone_snowisland` and their `music_`
  tracks were refused as unknown names. `ZoneGet` already gave these zones; its description now names them.
- Falling through melting ice no longer leaves your activity at what it was before (often `"walking"`): it reads
  as `"idle"` until you wash up.

## [0.3.0] - 2026-11-27

The first public version.

### Added

- **The mod host.** One BepInEx plugin that loads every folder in the game's `mods` folder as a mod, in a load
  order you can change, and reloads a mod within a second or two when one of its files changes, also while you
  play. A mod that fails is switched off with a sentence saying what went wrong and where.
- **Pictures.** `art/textures/<name>.png` replaces a game texture by name, `art/items/<id>.png` an item icon
  (also in chat item links) and `art/koi/<id>.png` a koi icon. Changes are undone exactly when a mod is switched
  off or removed.
- **Sounds and music.** `sounds/<event>.ogg` or `.wav` replaces a game sound or a music track by event name.
- **Cues.** Own pictures (animated strips) and sounds for the fishing moments: nibble, bite, tug, leave, spook.
- **Lua mods** (Lua 5.2), in a sandbox: callbacks for zone, activity, wallet, items, inventory, chat, light,
  rain, the offering round, tooltips, ticks and frames; HUD texts, icons and bars; windows with lists, buttons
  and search fields; chat commands, chat highlights and clickable chat links; notices, timers, sounds; saved data
  per mod; text files for OBS. Every call has a time and memory budget; a mod cannot send anything to the server
  and can only read and write inside its own folders.
- **Settings for mods.** `settings.lua` in Noita's format: toggles, numbers, sliders, choices, text and keys,
  shown on a **Mods** page in the game's settings, which also switches mods on and off, orders them and lists
  every file of a mod as applied, waiting, ignored (with the reason) or overridden.
- **Tools for authors.** Inspect mode (F2) names the picture under the mouse and saves the game's original as a
  template; `/mods`, `/try` and `/export` in chat; `mods/_api.txt` lists every function and callback,
  `mods/_names.txt` every texture, item, koi, sound and cue name.
- **The guide** (`mods/_guide.html`) and nine example mods: a starter mod with every callback, a chat helper, a
  koi checklist, an offering reminder, session stats, a stream ticker for OBS, an icon pack, a sound pack and a
  UI theme.
