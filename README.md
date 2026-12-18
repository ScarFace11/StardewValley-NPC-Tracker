<div align="center">

# 🌾 NPC Tracker

**See where every villager is going — and which tiles they walk on.**

![Game](https://img.shields.io/badge/Stardew%20Valley-1.6%2B-8BC34A?style=for-the-badge)
![SMAPI](https://img.shields.io/badge/SMAPI-4.0%2B-blue?style=for-the-badge)
![Platform](https://img.shields.io/badge/Windows%20%7C%20Linux%20%7C%20macOS-lightgrey?style=for-the-badge)
![License](https://img.shields.io/badge/License-MIT-green?style=for-the-badge)

</div>

---

## What it does

NPC Tracker draws the daily schedule of every villager straight onto the world: the tiles they will walk, where they are standing right now, and where they are heading. Useful when you are hunting down a villager for a gift, planning a route through town, or debugging a schedule on a modded NPC.

- **Overview** — one list of villagers with three modes: today's schedule, an hour-by-hour forecast, or every visitor of a chosen location.
- **Route overlay** — the tiles an NPC walks today, drawn on the current location.
- **Live position** — the tile each tracked NPC occupies at this moment.
- **Step-by-step day** — scrub through the day hour by hour and see where the NPC will be.
- **Schedule variants** — switch between the variants of an NPC's schedule (weekday, festival, marriage, rain…).
- **Tile inspector** — middle-click a route tile to see everyone who walks over it and when.
- **Per-NPC tracking** — follow one villager, several, or all of them.
- **Modded NPCs** — schedules shipped by other mods are read from their `Schedules/*.json`.
- **One villager roster** — duplicate internal names (`Marlon` / `MarlonFay`) collapse to one visible name in both the Overview and the NPC tab; the internal name stays in tooltips and diagnostics.
- **Multiplayer** — the host builds the routes once and sends them to farmhands.
- **English and Russian** UI, plus colour settings.

> **Screenshots:** the mod page (Nexus Mods / ModDrop) has screenshots and a short GIF. They are intentionally not stored in this repository.

---

## Installation

**Requirements**

- Stardew Valley **1.6** or newer
- [SMAPI](https://smapi.io) **4.0** or newer (it brings the required .NET runtime)

**Steps**

1. Install SMAPI following its [player guide](https://stardewvalleywiki.com/Modding:Player_Guide/Getting_Started).
2. Download the release archive from the Releases page (or from the mod page).
3. Unzip it so that you get `Stardew Valley/Mods/NpcTrackerMod/` with `manifest.json` inside.
4. Start the game **through SMAPI**.

On first launch the mod creates `config.json` next to `manifest.json`.

---

## Quick start

1. Load a save (routes are built when the day starts, so a brand-new install shows them from the next in-game day).
2. Press **G** to open the tracker.
3. Pick what to show on the **Main** tab — grid, routes, current positions.
4. Walk around; only the location you are in is drawn, because coordinates of other maps mean nothing here.
5. Middle-click any route tile to open the **tile inspector**.

---

## Controls

| Action | Default |
| --- | --- |
| Open / close the tracker | `G` (pressing it again closes the tracker) |
| Open the tile inspector under the cursor | Middle mouse |
| Select all NPCs whose route crosses the tile in the current route mode | Left mouse |
| Log warps and toggle the warp graph (developer build only) | `Z` |

The key-bound actions are rebindable in `config.json` or on the **Settings** tab in game; left-click selection is fixed. The `Z` warp graph is available only in the developer build.

---

## Interface

| Tab | What is there |
| --- | --- |
| **Overview** | Where villagers are now, the nearest event card, and the schedule / time / location modes over one villager list. Statuses say whether a villager is available right now and what happens next. |
| **Routes** | Day or global route, time filter, step-by-step navigator, schedule variants |
| **NPC** | All vanilla and modded villagers, one row per visible name; search, mod/location/issue filters, sort and tracking |
| **Settings** | Key bindings, route colour, position colour, map overlay, alerts, reset to defaults |
| **Info** (Debug builds) | Location, weather, schedule health, per-source counts and the route diagnostics card |

---

## Configuration

`config.json` (created automatically):

| Key | Default | Meaning |
| --- | --- | --- |
| `MenuKey` | `G` | opens the tracker |
| `DebugKey` | `Z` | developer build: writes the current location's warps and doors to the SMAPI log and toggles the warp graph |
| `SelectNpcKey` | `MouseMiddle` | selects an NPC / opens the tile inspector |
| `RouteColor` | `Green` | route tile colour |
| `PositionColor` | `Blue` | current-position tile colour |
| `LastActiveTab` | `0` | last opened tab (managed by the mod) |
| `ShowGameFaces` | `false` | `false` uses dialogue portraits for avatars; `true` uses in-game sprite faces |

Colours accept names (`Green`, `Blue`, `Red`, `Yellow`, `Orange`, `Purple`, `White`, `Cyan`, `Pink`) or `#RRGGBB`. An unknown value falls back to the default colour instead of crashing.

---

## Multiplayer

- The **host** builds the routes and broadcasts a compressed snapshot at the start of each day and whenever a player joins.
- **Farmhands** apply the host snapshot instead of computing their own routes, so everyone sees the same thing.
- If the snapshot cannot be delivered (for example the modpack is so large the packet exceeds SMAPI's 512 KiB limit), the farmhand falls back to building routes locally.
- Everyone should run the same mod version. On a schema mismatch the farmhand also falls back to a local build.
- Split-screen has not been tested; feedback is welcome.

---

## Compatibility

- **Game:** 1.6.x (built against 1.6, `MinimumGameVersion` 1.6.0).
- **SMAPI:** 4.0+.
- **Platforms:** Windows, Linux and macOS (no platform-specific code).
- **Modded NPCs:** schedules are read from other mods' `Schedules/*.json`. Common Content Patcher `When` conditions and the base `{{Season}}`, `{{Day}}`, `{{DayOfWeek}}`, `{{Weather}}` and `{{Gender}}` tokens are evaluated; `{{i18n:…}}`, `{{FromFile:…}}` and other tokens are still skipped, so heavily conditional schedules may be incomplete.
- **Other mods:** does not patch game data, so it does not conflict with content mods. It only reads NPC schedules and draws an overlay.

---

## Troubleshooting

**No routes at all**

Routes are built at the start of a day. After installing the mod, load a save or sleep once. If the overlay is still empty, check that «Маршруты в мире» / «World routes» is on in Settings → «Визуал маршрута».

**Routes look wrong for a modded NPC**

The mod does not run Content Patcher, so conditional schedule edits cannot be resolved. Please report it with the NPC name and the mod that ships the schedule.

**Something crashed or the overlay is missing**

Upload your log to [smapi.io/log](https://smapi.io/log) and include the link in the bug report. The mod catches rendering errors and logs them instead of crashing the game, so the log is the fastest way to see what happened.

**Multiplayer: farmhand sees different routes**

Make sure host and farmhand run the same mod version; otherwise the farmhand falls back to its own build.

---

## Known limitations

- Only the current location is drawn.
- Global route data is built once per save load and reset when another save is loaded.
- The tile inspector builds its cards when opened; schedule changes during the day do not refresh an already open window.
- Schedule key `bed` is approximated by the first warp of the NPC's home, so a route "home" can stop at the door.

---

## For developers

```bash
# unit tests (no game install required)
dotnet test NpcTrackerMod.Tests/NpcTrackerMod.Tests.csproj

# build the mod (needs Stardew Valley + SMAPI installed)
dotnet build NpcTrackerMod/NpcTrackerMod.csproj -c Release

# developer build with the F8 dev menu (separate output folder)
dotnet build NpcTrackerMod/NpcTrackerMod.csproj -c Debug -p:DeveloperBuild=true
```

Building the `Debug` configuration (including Visual Studio's **Rebuild Solution**) produces the developer build automatically. The project targets .NET 6 and pins **C# 10** (`LangVersion` 10.0). A normal build produces a ready-to-upload zip in `NpcTrackerMod/bin/Release/net6.0/` without `Dev/` sources and without the F8 menu. The developer build uses `NpcTrackerMod/bin/Developer/Debug/net6.0/` and produces both a zip and a ready-to-copy `NpcTrackerMod-Dev/` folder; it contains the F8 menu, warp graph and extra diagnostics. Its `manifest.json` uses `ScarFace.NpcTrackerMod.Dev` and takes its `Version` from `NpcTrackerMod/manifest.json` during the build, so it can be installed next to the normal mod and follows the next release; run one version at a time to avoid drawing every route twice. CI runs the tests on Windows, Linux and macOS and validates the JSON files; the release workflow creates a GitHub release on a `v*` tag.

If the release workflow cannot download the game (missing Steam secrets, Steam Guard, or a SteamCMD failure), build locally with the command above and attach `NpcTrackerMod/bin/Release/net6.0/*.zip` to the GitHub release. The release checklist is in [`Docs/05 Разработка/CI и релизы.md`](Docs/05%20Разработка/CI%20и%20релизы.md).

Architecture notes and per-component documentation live in [`Docs/`](Docs/) (an Obsidian vault; open the folder as a vault and start from the index note). `Agent.md` contains the rules for AI assistants working on this repository.

---

## Contributing

Bug reports and pull requests are welcome — please open an issue first for larger changes. When reporting a routing problem, attach the SMAPI log and the NPC's name.

---

## License

[MIT](LICENSE) — free to use, modify and redistribute with attribution.

---

<div align="center">

**Кратко по-русски**

Установите SMAPI, распакуйте архив в `Stardew Valley/Mods/`. Клавиша **G** открывает трекер, **средняя кнопка мыши** — инспектор тайла, **левая кнопка по видимому маршруту** выделяет всех NPC, проходящих через этот тайл. Маршруты строятся на старте игрового дня. В мультиплеере маршруты считает хост и рассылает остальным; версии мода у всех должны совпадать.

</div>
