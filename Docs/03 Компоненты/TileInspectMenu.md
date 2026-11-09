---
tags:
  - npctracker/component
  - npctracker/ui
type: component
file: NpcTrackerMod/UI/TileInspectMenu.cs
aliases:
  - TileInspectMenu
  - Инспектор тайла
updated: 2026-11-06
status: watch
---

# TileInspectMenu

Меню-инспектор конкретного тайла маршрута: показывает всех NPC, проходящих через тайл, их расписание и источник.

## Открытие

Два входа: правый клик по строке NPC на вкладке NPC (`ModEntry.OpenInspectorForNpc` — тайл равен текущей клетке NPC, а если маршрута на ней нет, карточка собирается из одного имени) и клавиша `SelectNpcKey` (по умолчанию средняя кнопка мыши):

```text
тайл = (viewport + mouse) / tileSize
если TileRenderer.TileOwners[тайл] непуст →
    new TileInspectMenu(monitor, state, registry, tile, owners, GameNpcs,
                        i18n, ToggleNpc, locationName, OpenInspectorNpcInMenu)
    Helper.Input.Suppress(button); Game1.playSound("smallSelect")
```

## Конструктор

```csharp
TileInspectMenu(
    IMonitor monitor,
    ModState state,
    NpcRegistry registry,
    Point tile,
    List<(string NpcName, string TimeInfo)> owners,
    List<NPC> gameNpcs,
    ITranslationHelper i18n = null,
    Action<string> onToggleNpc = null,
    string locationName = null,
    Action<string> onOpenInMenu = null)
```

`onToggleNpc` и `onOpenInMenu` — callbacks в `ModEntry`. **UI не меняет `NpcRegistry` напрямую**: бизнес-логика выбора живёт в `ModEntry.ToggleNpc`.

Навигация по карточкам: все карточки попадают в `_interactive`, `MoveSnap` крутит `_snapIndex` через `UiMath.WrapIndex`, а `EnsureSnapCardVisible` считает прокрутку через `UiMath.EnsureVisible` ([[Прокрутка — UiMath.EnsureVisible]]).

## Модель карточки

```csharp
private class NpcCardData
{
    public string Name;
    public string TimeInfo;      // время из TileOwners ("09:30 (3/7)")
    public string Source;        // NpcModSource
    public NPC Npc;              // живая ссылка для «сейчас» и «следующий пункт»
    public List<(int Time, string Location)> Schedule;
    public Texture2D Portrait;
}
```

### Источник расписания (`BuildSchedule`)

```text
1. если SelectedVariantKey задан и вариант построен → VariantTimedPaths[name][variant]
2. иначе → TimedDayPaths[name]
3. иначе (у мода нет данных) → npc.Schedule (сырое игровое расписание)
```

Локации локализуются через `Game1.getLocationFromName(...).DisplayName`, время хранится исходным (нужно для фильтра).

> [!important] Расписание в карточке — это данные мода
> Показывается именно то, что реально нарисовано на карте, а не то, что «думает» игра. Игровое расписание — только fallback.

## Отображение

| Константа | Значение |
| --- | --- |
| `BOX_W_MAX` | 720 (ширина зажата вьюпортом) |
| `PAD` | 20 |
| `HEADER_H` | 92 |
| `CARD_H` | 190 |
| `CARD_MAX` | 5 |

Число видимых карточек считается от высоты экрана: `VisibleCards = clamp((uiViewport.Height - HEADER_H - 44) / CARD_H, 1, CARD_MAX)`, поэтому на 1440p видно больше трёх карточек.

Высота окна динамическая: `HEADER_H + 8 + min(N, VisibleCards) * CARD_H + (N > VisibleCards ? 26 : 8)`.

Строки карточки:

1. портрет + имя + чип источника;
2. `inspect.currentLocation` + `TimeInfo` + метка «здесь сейчас» (если NPC стоит ровно на этом тайле);
3. `inspect.scheduleFinished` или живая строка «→ Локация в 12:00» (`ScheduleDisplayHelper`);
4. разделитель и до 4 записей расписания в 2 колонки; записи позже `TimeFilter` затемняются;
5. `+N` если записей больше;
6. кнопки **Menu** (открыть главное меню на этом NPC) и **Select/Deselect**.

> [!tip] Hover с полным расписанием
> Если записей больше 4 или строки обрезаны, наведение на блок расписания показывает панель со всем списком (тоже с затемнением по фильтру времени).

> [!tip] Лог листов карты
> Первое построение превью каждой локации пишет в SMAPI-лог строки `[MapPreview]`: id листа, `ImageSource`, размер сетки и тайла, размер загруженной текстуры, `spacing`/`margin` и число тайлов, выпавших за пределы текстуры. Расхождение этих чисел и есть причина «кривых» тайлов.

## Ввод

| Ввод | Действие |
| --- | --- |
| Клик по кнопкам | `ToggleNpc` / `OpenInMenu` callbacks |
| **Menu** на карточке | `ModEntry.OpenInspectorNpcInMenu`: `exitThisMenu()` инспектора, затем `OpenMenu()` — два меню в стеке не остаются |
| Полоса прокрутки / колесо | `_scrollOffset`, пересборка регионов |
| `Esc` / `B` | закрыть |
| `↑`/`↓`, D-Pad | фокус |
| `Enter` / `A` | активировать фокус |

## Ограничения

- Карточки строятся **один раз при открытии**; живые данные — только локация, «сейчас» и «следующий пункт» (через `NPC`-ссылку). `TimeFilter` меняется только в главном меню, поэтому затемнение записей в уже открытом инспекторе не пересчитывается; если переключатель времени появится прямо в инспекторе, нужно повторно вызывать `BuildNpcData()`.
- Внутри есть подготовка данных (`BuildSchedule`, `BuildNpcData`). Если логика начнёт расти — выделять отдельный provider, а не раздувать UI. См. [[Известные ограничения]].

## Связанные заметки

- [[TileRenderer и TooltipRenderer]]
- [[TrackingMenu]]
- [[NpcRegistry и NpcTracker]]
- [[Интерфейс и навигация]]
