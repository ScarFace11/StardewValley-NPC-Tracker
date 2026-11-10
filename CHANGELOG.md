# Changelog

All notable changes to this mod are documented in this file.

## [Unreleased]

### Added
- Step arrows now reach farmhands in multiplayer: snapshot v4 carries the ordered day and variant steps, and the renderer places an arrow on every tile of the current step at one-tile size. The F12 dev overlay lists NPCs whose portrait falls back to a letter, together with their source and the reason (missing, too small, flat placeholder), and writes the full list to the SMAPI log.
- Step-by-step view draws vanilla direction arrows on the current route; the toggle button appears next to the step navigator, and enabling step mode from the entire-file route returns to the day route so the step and variant controls stay reachable. Ordered route segments are kept alongside the existing tile sets.
- The collapsed tile-inspector row now shows the current stay and the next different location instead of a dash: when the schedule has no entry for now, it shows the current location as `until HH:mm` (or `now`); the current row keeps a stronger wheat highlight, hover is brighter, and a clipped location has a tooltip. Schedule grouping and compact-row selection moved into the testable `ScheduleView`, and selected variants keep their resolved raw rows (`VariantRawSchedules`) so the inspector shows each slot's real target; the snapshot format is v3.
- Tile inspector cards use the vanilla parchment 9-slice again, the footer shows `1/11`, and the next-stop line reads "Now: X until 08:00" / "Now: X, then Y at 19:00"; "until" is the end of the current same-location stay, not the time of its next sub-entry. "More: N" expands the NPC card in place, repeated same-location times are grouped into intervals, clicking a row shows adjacent locations with estimated times below it, and times use a stronger ochre. The Menu button no longer selects the NPC.
- The bottom tile-inspector card is clipped at the content edge instead of drawing over the window frame; its hidden rows and buttons are not drawn either.
- The tile inspector scrolls by pixels with smooth easing, so a wheel step moves the card list continuously instead of jumping from card to card. Cards are clipped at both content edges and hidden rows and buttons are neither drawn nor clickable, so expanded cards no longer collide with the header or footer.
- The tile tooltip pages three NPCs at a time with a page counter, keeps the vanilla text arrow and the corner page chevrons, and separates the inspector hint with spacing; the inspector title is drawn as an active tab.
- Right-clicking an NPC on the NPC tab opens the tile inspector on that NPC's current tile, listing every NPC that shares it.
- Split-screen support: each player on a shared screen gets their own tracker state, tile and route caches, NPC selection and menu, while the world and its routes are still built once.
- 66 unit tests for the new `UiMath` helper: slider mapping in both directions, scroll limits and thumb geometry, visible-row counts, timeline positions, panel and tab sizing and chip wrapping, so menu geometry is checked without launching the game.
- 27 unit tests for the `When` evaluator: season, day, day of week and weather matching, arrays, tokens, unknown keys and combined conditions.
- `PerfDiagnostics` config flag: writes average and worst draw time plus route-build time to the SMAPI log, so lag can be measured on a real modded save instead of guessed.
- Unit tests for `TilePoint` value semantics: equality, hashing, `ToString`, use as `HashSet` element and `Dictionary` key.
- Unit tests for `RouteSyncEnvelope`: null/empty/corrupted payloads, gzip of invalid JSON, wrong JSON shape, foreign format version, `Pack(null)`, unicode round-trip and empty snapshot defaults.
- Unit tests for `RouteSnapshot` deserialization helpers: `ToSetPaths`, `ToSetTimed`, `ToSetTimedPaths`, `ToSetVariants`, `ToSetVariantPaths`, duplicate-tile collapsing, null tile lists and nested int-keyed JSON round-trips.
- Unit tests for `ScheduleEntryParser.Parse`: empty input defaults, location inheritance from the previous slot, negative coordinates, non-numeric and out-of-range facing, behaviour vs. dialogue message, extra trailing tokens.
- Unit tests for the extracted `ScheduleVariantSelector`: day-of-week mapping, marriage and rain priorities, heart tiers, `spring` fallback, first-match lookup and `null` inputs.
- Known-limitation tests for `JsonUtils.RemoveComments` (comment markers inside string values, trailing commas, unicode text).

- The tile inspector's D-pad navigation reaches every card now: all cards are focusable and the list scrolls to follow the focus, instead of stopping at the cards that happened to be visible.
- A failed route snapshot is visible: `RouteSyncState.SendFailed` and a red line on the Main tab, instead of a silent `Error` in the log.
- With `DebugRouteBreaks` on, a jump that `LocationMapper` could not explain is drawn as a red line to the next tile rather than a single cross.
- Multiplayer shows where the routes came from: the Main tab says whether it is waiting for the host, synced, or running on the local fallback (`RouteSyncState`, set by `RouteSync`).
- NPCs whose custom schedule depends on a `When` condition the mod cannot evaluate carry an amber "?" and an explanation in the row tooltip; NPCs with no route data at all carry a grey one.
- `DebugRouteBreaks` in `config.json` marks the last tile before a day route jumps without an adjacent tile, so a broken schedule can be found on the map instead of in the log.
- Debug builds log missing translation keys once per key (`LocalizationHelper.Init`), so forgotten `i18n` entries show up while clicking through the menu.
- The map preview logs each location's tile sheets once: sheet id, `ImageSource`, declared grid and tile size, loaded texture size, spacing and margin, and how many tiles fell outside the texture, so a mismatched sheet can be identified from the SMAPI log.
- Hovering an entry in the mod filter's open list shows the full mod name when the entry is truncated.

### Changed
- The tile inspector title sits on the top frame, the current-stay time uses the normal text color instead of green, and expanded detail lines have more spacing with locations before timestamps. The local F8 dev menu replaces the F12 overlay and adds Status/Sources tabs, route toggles, route and snapshot logging, and a scrollable source table with portrait and fallback counts.
- The tile inspector shows the NPC's location map again when hovering a portrait, with wheel zoom, instead of the location card; schedule rows have more space between them, and the scrollbar is a wooden track with a gold thumb and no arrow caps.
- The tile inspector cards are no longer drawn with the 9-slice card texture, whose light edges showed as white bands: they are flat parchment plates with a thin wooden border. The card grew to 240 px with wider inner padding, more space between schedule rows and a dedicated line above the buttons, so the schedule no longer collides with them.
- The tile tooltip is easier to scan: it shows `(1/5)` for the visible NPC window, draws the next-stop arrow at capital-letter height in grey, adds wider padding, and the mouse wheel now scrolls the list even though the plate is offset from the cursor. The NPC row tooltip uses one fixed layout (name, current location, source, next stop, notes), next stops are cleaned of internal mod location names, and vanilla/mod duplicates such as Marlon and MarlonFay collapse into one row.
- The tile inspector cards are easier to read: current place and next stop share one dark-brown status line instead of green text, the select button uses the vanilla wooden style (pressed look when selected), the mod source moved next to the name so long names are no longer truncated, repeated schedule entries collapse into ranges like `09:30–15:00`, `+N` became a localised "Ещё N…", truncated names and status lines get a hover tooltip, and the scrollbar is wider. The inactive «Актуальное» toggle was removed.
- The tile tooltip no longer grows without limit: it shows three NPCs, adds an ellipsis and faint arrows in its right corners when more are behind them, and scrolls with the mouse wheel. Arrows appear only in the direction that still has entries, and the tooltip is not drawn while a menu is open.
- Global routes are built once per save load instead of every morning: a new day keeps them, and only NPCs whose `When` conditions changed are rebuilt. This keeps the all-schedule mode preloaded without repeating the heaviest pass daily.
- The NPC row tooltip appears for every row now, but stops repeating what the row already shows: it carries only clipped name or location, the mod source, the next stop, the reason behind an amber or grey "?", and a right-click hint.
- Routes for every NPC are built in the background right after the day's routes for the current location, so turning on "all locations" shows them at once instead of trickling in one NPC at a time. Global (all-schedule) routes are preloaded the same way, last, so the all-day toggle no longer starts a load of its own. Both phases keep the per-tick budget and run after the host's snapshot is sent, so nothing waits on them.
- `ModEntry` is split into partial files by responsibility - `Events`, `Update`, `RouteBuild`, `Screen` - so the composition root keeps only its fields and `Entry`; no behavior changed.
- Comment stripping in `JsonUtils` is a character scanner now: `//` and `/*` inside a JSON string value are left alone (paths like `a//b`, a note with a block marker, an escaped quote before `//`), and block comments keep their line breaks so log line numbers stay put.
- NPC list search, filters and sort order live in the testable `NpcListQuery`; `RebuildNpcFilter` only collects rows from the caches.
- Route splitting lives in `RouteSegmenter`, which reports jumps instead of writing them; `FilterRouteByLocation` is a thin adapter over it. The warp arrival tile now opens the next segment instead of being dropped.
- The tile inspector's scroll-follow calculation uses `UiMath.EnsureVisible` instead of a local formula.
- The tile inspector shows as many cards as the screen height allows - up to five instead of a hard three - so a 1440p or 4K window is no longer a small three-card box.
- The step navigator no longer depends on route rendering: `RouteStepInfo` computes the step count, time and schedule key and `ModEntry` refreshes them every tick, so switching map display off leaves the timeline, the arrows and the schedule label working.
- The caret in the NPC search field blinks like a vanilla text box.
- Removed the unused `ModState.SwitchListFull` flag.
- The NPC tab is easier to read: clipped names and locations end in three dots instead of a glyph the game fonts lack (which is why a long location looked chopped off with no ellipsis at all), locations use a darker brown, the sort button carries only the mode and is centred against the counter instead of hanging below it, and the search field says just "Search...".
- The NPC tab explains itself on hover: the search field lists what it matches, the reset button says it clears the selection rather than the search, the scrollbar arrows - the one that looked like a bell - say which way they scroll, and row tooltips add the NPC's next schedule stop. The mod filter is called "In this location" with a hint, and portraits with a baked-in background get a thin frame while transparent ones stay unframed.
- The mod filter drop-down opens on click and stays open until an item or an outside click is chosen; its items sit below the field so the first entry ("All mods") can be selected, and long mod names are truncated with an ellipsis instead of overflowing the box.
- NPC portraits are drawn without the light plate behind them, so their background stays transparent.
- The tile inspector no longer moves the camera: the "On map" button is a map icon whose framed preview appears on hover, showing the location's map with the NPC's tile highlighted and the location name underneath.
- Menu text is drawn with the game's own fonts at native size - `dialogueFont` for headers and NPC names, `smallFont` for rows, values and buttons - with no fractional scaling and no drop shadow, so glyphs stay pixel-sharp like vanilla menus instead of looking smoothed.
- The NPC mod filter is the game's own `OptionsDropDown` component instead of a hand-drawn popup list, so it opens, highlights and drags exactly like the dropdowns in the game's options.
- The NPC tab is a vanilla list now: the separate cream table, striped rows and inner frame are gone, rows sit on the panel parchment, selection uses the game's wheat highlight, and the list keeps the vanilla scrollbar. The portrait fallback with the first letter of the name is unchanged.
- The menu and the tile inspector now size and place themselves from `Game1.uiViewport`, so the interface lines up with the game view when it is zoomed or split instead of drifting with the world camera.
- The Info tab shows the date through the game's own localized `SDate` formatting, cleans raw map names into location names, and takes the NPC source counter from a new `info.sourceCount` translation key.
- Text is drawn in a single pass at whole-pixel coordinates, so glyphs stay sharp; the extra bold pass that smeared them was removed and small labels were enlarged instead.
- The menu uses the game's natural palette: deep green section headers, wooden frames with a gold inner line, warm parchment fills and softer avatar plates.
- Main tab controls explain themselves: every switch and either/or row carries a short description of what it changes.
- The NPC tab is a table of its own: the counter, the sort mode and the list sit in a warm parchment panel with a wooden frame, a tinted header and striped rows, and the sort mode is a wooden button instead of grey text.
- Type across the menu is larger and no longer collides with the frames: checkboxes, switches, tab labels, list rows, keybind buttons and Info values use the dialogue font at a readable scale, the time filter has room above its groove, and Info rows are spaced for the new size.
- The NPC tab follows the same vanilla look: the counter is a section header, rows keep no table lines or separators, portraits sit in a thin dark frame, the status dot is smaller and the sort mode is a plain right-aligned label that underlines on hover.
- The menu chrome is vanilla again: the title sits in its own wooden plate on the panel's top edge, tabs are horizontal plates the active one protrudes from, buttons and either/or switches are `MenuTiles` boxes, checkboxes are the game's own 27 px sprite with a green cross, and the time filter is one groove with the value beside it instead of a caption row over overlapping scale labels. Reset buttons are wooden with a dark red label.
- Modded schedule `When` conditions are evaluated for the current day instead of being ignored: a patch matching today's season, day, day of week or weather now wins over an unconditional one, and unknown conditions remain a fallback. Custom schedules are re-registered every day, and global routes for NPCs whose selection changed are rebuilt.
- The NPC tab keeps portrait and status caches until the NPC set, the day or the game time changes, so typing in the search box no longer rebuilds every portrait and status on each keystroke; status lookup goes through a name index instead of scanning `GameNpcs`.
- Route building on `DayStarted` is spread across ticks with a 4 ms budget per tick instead of one long pass over every NPC.
- Menu sizes itself to the viewport: side tabs and the tile inspector no longer get cut off in small windows, and the close button sits inside the frame.
- NPC list measures the location/time column first, so long names no longer run into it; locations show display names instead of raw map IDs such as `Custom_Alesia_WarpRoom`, and portraits of an unexpected size no longer draw as black squares.
- Search field, reset-selection button, mod filter chips, schedule-step label and time filter arrows are sized from measured text and clip instead of spilling over each other.
- Settings show readable key names (MMB instead of `MouseMiddle`) and localized color names; the reset button stays inside the panel.
- Schedule key selection moved out of `ScheduleVariantResolver` into the pure `ScheduleVariantSelector`, so priorities and fallbacks are covered by unit tests instead of only manual play-testing.
- Grid overlay now draws one line per tile row and column instead of four sprite draws per tile — about 20x fewer draw calls for a full-screen grid at 1080p.
- Comment cleanup across the mod: multi-line XML summaries collapsed to one line, `<param>`/`<returns>`/`<remarks>` blocks and long inline explanations removed. Comment lines went from 1119 to 553; behaviour is unchanged.
- Per-frame work in the menu and the overlay was cut without changing what is drawn: text widths are cached instead of re-measured every frame, the sort label, mod filter label and the NPC row's location/time label are built only when their inputs change, text truncation uses a binary search over prefix lengths instead of trying every length, and the tile loop only probes the NPC-position map for tiles that can actually be overridden.

### Added
- NPC tab sorting: by name, available first, location or source; search now also matches the source mod and the current location, with a clear button.
- The NPC scrollbar can be dragged, arrow keys/PageUp/PageDown/Enter work on the list, status dots explain themselves on hover, and the scroll position survives tab switches.
- Main tab shows which NPCs are tracked, and the global/step route modes now turn each other off instead of contradicting each other.
- Settings has a performance-diagnostics toggle, so frame timings no longer require editing `config.json`.
- The tile inspector has "On map" (centres the camera on the tile) and "Upcoming" (hides schedule entries that already passed).

### Changed
- The menu keeps the classic SDV look: panels, tabs, buttons, the time slider and the NPC scrollbar are drawn from `menuTexture`, and checkboxes use the game cursor textures. Only the layout is new; no parchment theme.
- Main tab separates independent switches from either/or choices: the tracker, grid and step-by-step view are buttons, locations (current/all) and route (day/entire file) are two-segment switches that show the active side. The tracker starts on, "Tracking: ..." is gone, and step-by-step view cannot be enabled while the entire-file route is selected.
- Route building no longer freezes the game: global routes are queued one schedule key at a time instead of one NPC at a time (the worst frame in the log was 336 ms), and global routes are only built for NPCs the tracker actually draws, not for all 62 NPCs in the save.
- The step mode no longer writes a `[StepRoute]` line on every rendered frame, and a day route that resolves to nothing no longer triggers an inline full-file build.
- The time slider now uses the game's own slider sprites (`Cursors` track and knob), and variant chips use the flat `Cursors` frame instead of a wooden box; the available UI styles are documented in `Docs/03 Компоненты/UI-стили.md`.
- The time filter moved from Settings to the Main tab's display block, where it sits under the tracker and grid switches, and its slider now looks like the game's own: dark frame, light track, orange knob and an end stop.
- The Main tab goes back to vanilla checkboxes (empty square, green tick when selected) with their labels on the right, and each either/or row is one state button that shows its current position instead of two side-by-side buttons.
- The window title and close button now sit in their own framed header bar, and the NPC tab uses separate control styles: an inset search field, an inset mod field with its own chevron cell, a flat sort label, a checkbox for "only available", a flat reset action, and table row separators with a warm selection instead of white and yellow bands.
- The NPC tab is rebuilt for readability: 46 px rows with names at 72% of the dialogue font and locations at 55% instead of the tiny small font, controls are 44 px tall, and clipped names, locations, sort modes and mod names show their full text in a hover tooltip.
- Mod filter chips are now a drop-down list, sorting by source is gone (search already matches the mod name), and the scrollbar is the vanilla one: up/down arrows move one row and an orange thumb can be dragged.
- Row highlighting is quieter: selected rows use a soft gold fill with a left accent bar, hover is a warm tint, and the gold keyboard frame appears only while the list is driven by the keyboard.

- The tile inspector has no map button: a location card appears when the cursor rests on an NPC's portrait, showing the NPC portrait, current location, status and next stop. The existing `ShowMapPreview` setting (checkbox in Settings, on by default) turns the card off entirely.
- Map tiles are taken from the texture the game itself loaded for the sheet, with the sheet's margin and spacing applied, so outdoor maps no longer come out with shuffled tiles or stray lamp icons where the sheet geometry and the loaded image disagreed.
- The inspector's preview shows the resident themselves: their live sprite is drawn in place of the red frame that marked the tile, the window opens closer (13×8 tiles instead of 21×13) and zooms with the mouse wheel over the map icon, clamped to 7–33 tiles across so it cannot become an unreadable close-up or the whole map again.
- The preview bakes only the map's own layers (Back, Buildings, Paths, Front), so the always-front overlay layer no longer puts extra art over the picture.

### Fixed
- The tile inspector counter now picks the card that occupies most of the visible list instead of the first card with a visible edge, so smooth scrolling no longer reports the neighbouring NPC. The location card no longer repeats the current location in its status line, shows the mod source next to the name, and its portrait lookup falls back to the game-wide character lookup.
- The tile inspector reads target locations from the game's day schedule instead of every location of a timed path, so Clint no longer shows phantom `Town` and `00:00` rows; a same-location stay ends at the next different location (`08:50–19:00`), collapsed cards show one "now → next" row, past entries are grey, the current entry is green and future entries brown, expanded entries use one column, section headers are no longer drawn twice for fake bold, and the page counter no longer covers schedule rows.
- The inspector's map preview no longer shows another location's map: when the target location's map is not built yet, the window says the map is unavailable instead of drawing the previous location under a new caption.
- The inspector's title is clamped between the "only upcoming" button and the map icon, so they no longer overlap on a narrow window.
- Schedule variant chips no longer sit on top of the "no step data" hint when an NPC has variants but no route steps.
- The NPC list rebuilds its gamepad regions after scrolling with the wheel, the scrollbar or the keyboard, so pressing A no longer activates a neighbouring row; the gold focus frame also disappears as soon as the mouse is used.
- The Info tab's source list stops at the panel's bottom edge instead of drawing over the world, and the tip block is skipped when there is no room left.
- Settings lost one of two dividers that were drawn 2 px apart under the keybinds.
- Releasing the mod dropdown drag outside the list no longer resets the filter to "All mods".
- The tile inspector's map preview now zooms to a small area around the NPC instead of squeezing the whole location into the window, and it follows the NPC's current location rather than the location the inspector was opened in.
- Inactive tabs were drawn as dark plates with grey labels and were hard to read; they are light plates with dark ink now, and the tab strip sizes itself to the new label scale so "Настройки" is no longer cut.
- Modded NPCs whose portrait asset is a flat colour placeholder show a lettered plate instead of a dark square, while real portraits with a transparent background are kept.
- UI bugs found by the interface audit: the time-filter slider could only be dragged while the Settings tab was open even though it lives on the Main tab, the NPC and inspector scrollbars drew a thumb of one height but dragged it with another, dragging the inspector scrollbar could divide by zero when the thumb filled the whole track, resetting settings left gamepad navigation pointing at the old controls, and an NPC with an empty name could break the inspector card.
- The "entire file" route is built from the whole schedule file - every day, season and variant, plus all modded patches regardless of today's `When` conditions - instead of only the entries that match today. NPCs whose schedule is empty for the day now get a route too.
- Day-start hitching: routes are no longer rebuilt for every NPC at once. The current location (plus selected NPCs) is built first, other locations are added when the player warps in, and whole-day routes are only built when the global-route mode is on. The queue also uses a 2 ms slice and pauses for two ticks after one NPC takes over 8 ms, so a heavy NPC no longer stutters every frame.
- The SMAPI log is quiet by default: per-file schedule-loader details, per-NPC variant choices and empty-route notices appear only when the `PerfDiagnostics` toggle is on, and load results are reported as one summary line. The perf line also reports the slowest NPC and the remaining queue.
- The tab strip now sizes itself to the localized labels and shrinks the caption to fit, so "Главное" and "Настройки" are never cut off.
- The NPC tab reserves room for the scrollbar and measures the search box, reset button and location column, so nothing runs past the panel edge; modded map names like `Custom_Town_Square` are shown as `Town Square` when the map has no real display name.
- Settings colour rows use a fixed right-aligned control group, so arrows, swatch and name no longer stick together, and the duplicated "Всё время" caption under the time slider is gone.
- The tile inspector is a strict grid now: title and coordinates sit above the cards, each card holds portrait, name, source chip, current location, next stop and four schedule rows, and the "Меню"/"Выбрать" buttons live in their own row so they never cover text.
- Menu geometry clamps the panel and the side tab strip to the viewport, so tabs and the right-hand location column can no longer be cut off on a narrow window; the location column also reserves room for the scrollbar.
- Tile inspector cards are taller and keep a wider gap before the action buttons, so schedule rows stay inside the card and never run under "Menu"/"Select".
- NPC portraits from mods that store several frames in one texture are drawn as the single first frame instead of squeezing the whole sheet into the avatar square.
- Modded schedule detection: a file may now describe several NPCs (each patch's `Target` picks the NPC), only `EditData`/`Load` patches are used, and a conditional `When` patch no longer overwrites an unconditional one for the same key.
- Custom mod schedules are no longer registered twice when `TransferToProcessor` runs again after loading a save.

### Removed
- Tile opacity setting: `RouteAlpha` is gone from `config.json`, and the Opacity slider is gone from the Settings tab. Route tiles now always render at a fixed 0.1 alpha; an old `RouteAlpha` value in an existing config is ignored.
- Localization keys `settings.alpha` and `settings.alpha.tip`.

## [1.2.0] — 2026-11-06

### Added
- Multiplayer route sync: the host builds routes once and sends a compressed snapshot to farmhands; farmhands no longer compute their own (potentially wrong) routes.
- Tile inspector redesigned with Stardew-style panels, cleaner card layout and text truncation.
- Russian localization (`ru.json`) alongside the English default.
- Cross-platform support verified for Windows, Linux and macOS (UTF-8 sources, no platform-specific APIs).

### Changed
- Display name is now **NPC Tracker** in the SMAPI console and mod lists; the unique ID (`ScarFace.NpcTrackerMod`) is unchanged, so existing installs and config keep working.
- README rewritten for players: install, controls, compatibility, troubleshooting and configuration.
- `TilePoint` replaces XNA `Point` in the data layer; XNA conversion happens only at the rendering boundary.
- Route snapshots are GZip-compressed and cached per day on the host.
- Snapshots are applied atomically and only accepted from the host player; schema version mismatch falls back to a local build.
- NPC selection is preserved when a snapshot arrives mid-day.
- Schedule key `bed` handling now uses the `DefaultMap` property.

### Fixed
- Global routes (all-day mode) are rebuilt after loading another save in the same game session — previously they could come from the previous save.
- Modded NPCs now get all schedule variants in step mode.
- Modded NPCs build `TimedDayPaths` from custom schedule data.

### Removed
- Dead blacklist API (`Blacklist`/`Unblacklist`/`ApplyBlacklist`).
- Unused `System.ValueTuple` package reference.
- Stale `app.config` (.NET Framework artifact).
- Unused `NpcPathStore.EmptyKeys` field.

## [1.1.0] — 2026-07-21

### Added
- NPC tab: browse the full list of vanilla and modded NPCs, track each individually.
- Settings tab: customizable key bindings and a time filter for hourly route tracking.
- Info tab: location details and real-time statistics for tracked NPCs.
- Hover tooltips on route tiles and a wheel-click tile inspector.
- Modded NPC schedule support.

### Changed
- Migrated to .NET 6.0 for compatibility with game 1.6.x.

## [1.0.0] — 2026-07-10

Initial public release: tile grid overlay, NPC position highlight, movement path visualization, destinations, in-game toggle.
