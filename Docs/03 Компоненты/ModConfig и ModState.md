---
tags:
  - npctracker/component
  - npctracker/state
type: component
file: NpcTrackerMod/ModConfig.cs, NpcTrackerMod/Core/ModState.cs
aliases:
  - ModConfig
  - ModState
updated: 2026-11-06
status: stable
---

# ModConfig и ModState

> [!warning] Не смешивать
> `ModConfig` — **настройки пользователя**, которые сохраняются на диск.
> `ModState` — **текущее состояние сессии**, которое живёт только в памяти.

## ModConfig (`ModConfig.cs`)

Сериализуется SMAPI в `config.json` через `Helper.ReadConfig<ModConfig>()`.

| Свойство | Тип | По умолчанию | Смысл |
| --- | --- | --- | --- |
| `MenuKey` | `SButton` | `G` | открыть меню |
| `DebugKey` | `SButton` | `Z` | вывод варпов в лог |
| `SelectNpcKey` | `SButton` | `MouseMiddle` | инспектор тайла под курсором |
| `RouteColor` | `string` | `"Green"` | цвет маршрута |
| `PositionColor` | `string` | `"Blue"` | цвет позиции NPC |
| `LastActiveTab` | `int` | `0` | последняя вкладка меню (0–3) |

Методы:

- `ResetToDefaults()` — восстанавливает ключи, цвета, прозрачность (кнопка «Reset to defaults»). `LastActiveTab` **не** сбрасывает.
- `static ParseColor(string name, Color fallback)` — именованные цвета (`green`, `blue`, `red`, `yellow`, `orange`, `purple`, `white`, `cyan`, `pink`) или HEX `#RRGGBB`; иначе `fallback`.

> [!note] Почему цвет — строка
> SMAPI-конфиг читается человеком и правится вручную; `Color` сериализовался бы как объект с полями `R/G/B/A`. Строка + `ParseColor` даёт и именованные значения, и HEX.

## ModState (`Core/ModState.cs`)

Единый контейнер runtime-состояния. Передаётся через конструкторы — **никаких статиков и синглтонов**.

> [!note] Один экземпляр на экран
> `ModEntry` хранит `PerScreen<ScreenRuntime>`; каждый экран сплитскрина получает собственный `ModState`, `TileRenderer`, `RouteRenderer`, `TooltipRenderer` и `NpcTracker`. Общими остаются только мир и маршруты: `NpcPathStore`, `NpcRegistry` и очередь построения.

### Экранное состояние

| Свойство | Смысл |
| --- | --- |
| `SelectedNpcNames` | выбранные на этом экране NPC |
| `CurrentNpcName` | последний выбранный NPC этого экрана |
| `CurrentNpcList` | NPC текущей локации игрока этого экрана |
| `PreviousLocationName` | локация последнего перестроения тайлов |
| `LastEnableDisplay`, `LastGlobalMode`, `LastAllLocations` | предыдущие значения режимов для их отслеживания |

### Отображение

| Свойство | Смысл |
| --- | --- |
| `EnableDisplay` | глобальный выключатель трекера |
| `DisplayGrid` | рисовать сетку тайлов |
| `SwitchTargetLocations` | учитывать NPC из всех локаций |
| `SwitchGlobalNpcPath` | показывать глобальный маршрут вместо дневного |
| `SwitchTargetNPC` | режим «только выбранные NPC» |
| `SwitchGetNpcPath` | требуется пересобрать/перерисовать тайлы |
| `NpcCount` | число NPC в локации (детектор изменений) |
| `NpcSelected` | индекс выбранного NPC в `CurrentNpcList` |
| `TimeFilter` | `-1` = весь день, иначе граница `HHmm` |

### Пошаговый режим

| Свойство | Смысл |
| --- | --- |
| `RouteStepMode` | режим включён |
| `RouteStepIndex` | текущий шаг (0-based) |
| `RouteStepTotal` | всего шагов — **считает `Core.RouteStepInfo`** |
| `RouteStepTime` | игровое время шага — тоже `RouteStepInfo` |
| `RouteStepScheduleKey` | ключ отображаемого расписания — тоже `RouteStepInfo` |

### Варианты расписания

| Свойство | Смысл |
| --- | --- |
| `SelectedVariantKey` | выбранный ключ варианта (`null` = активное дневное расписание) |
| `SwitchBuildVariant` | запрос на построение варианта (обрабатывает `ModEntry`) |

### Прочее

- `ModConfig.DebugRouteBreaks` — красные кресты на точках обрыва дневного маршрута (`NpcPathStore.Breaks`); по умолчанию выключено.

- `NpcPreviousPositions: Dictionary<string, Point>` — предыдущий тайл NPC, чтобы стереть синий тайл после движения.
- `LocationSet: bool` — варп-таблица построена.

> [!important] Контракт «данные пишут, UI читает»
> `RouteStepTotal`, `RouteStepTime`, `RouteStepScheduleKey` заполняет `Core/RouteStepInfo.Refresh`: его вызывают `RouteRenderer.DrawStepRoute` (для тайлов шага) и `ModEntry.OnUpdateTicked` (каждый тик, пока включён пошаговый режим). Поэтому навигатор в меню работает и при выключенной отрисовке (`EnableDisplay == false`).

## Куда добавлять новое

| Что | Куда |
| --- | --- |
| Настройка, которую пользователь меняет в меню | `ModConfig` + сохранить через `_saveConfig()` |
| Флаг «перерисовать/пересобрать» на время сессии | `ModState` |
| Данные маршрутов | `NpcPathStore` |
| Данные NPC | `NpcRegistry` |

## Связанные заметки

- [[config.json]]
- [[TrackingMenu]]
- [[Соглашения кода]]
