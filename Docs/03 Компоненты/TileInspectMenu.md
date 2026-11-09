---
tags:
  - npctracker/component
  - npctracker/ui
type: component
file: NpcTrackerMod/UI/TileInspectMenu.cs
aliases:
  - TileInspectMenu
  - Инспектор тайла
updated: 2026-11-09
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
    public List<ScheduleSpan> Schedule;   // склеенные отрезки, см. ScheduleSpanGrouper
    public Texture2D Portrait;
}
```

### Источник расписания (`BuildSchedule`)

```text
1. если SelectedVariantKey задан и вариант построен → VariantTimedPaths[name][variant]
2. иначе → TimedDayPaths[name]
3. иначе (у мода нет данных) → npc.Schedule (сырое игровое расписание)
```

Локации локализуются через `Game1.getLocationFromName(...).DisplayName`, время хранится исходным (нужно для фильтра). После сборки `ScheduleSpanGrouper.Group` склеивает подряд идущие записи одной локации в отрезок `Start…End`: 09:30, 12:00, 15:00 → `09:30–15:00`. Несколько локаций в один момент (варп) остаются отдельными отрезками.

> [!important] Расписание в карточке — это данные мода
> Показывается именно то, что реально нарисовано на карте, а не то, что «думает» игра. Игровое расписание — только fallback.

## Отображение

Заголовок окна — активная вкладка `UiTheme.DrawTab`: плашка на шапке, а не строка без фона.

| Константа | Значение |
| --- | --- |
| `BOX_W_MAX` | 720 (ширина зажата вьюпортом) |
| `PAD` | 20 |
| `HEADER_H` | 92 |
| `CARD_H` | 240 |
| `CARD_MAX` | 5 |

Карточка — плоская пергаментная плашка с деревянной рамкой: 9-slice текстура давала светлые кромки-полосы. Внутренние отступы 16/12, шаг строк расписания 22 px, отдельная строка «Ещё N…» и линия перед кнопками.

Число видимых карточек считается от высоты экрана: `VisibleCards = clamp((uiViewport.Height - HEADER_H - 44) / CARD_H, 1, CARD_MAX)`, поэтому на 1440p видно больше трёх карточек. Полоса прокрутки — 14 px с рамкой и бегунком не короче 24 px (`SCROLL_RESERVE = 26`), чтобы её было видно на пергаменте.

Высота окна динамическая: `HEADER_H + 8 + min(N, VisibleCards) * CARD_H + (N > VisibleCards ? 26 : 8)`.

Строки карточки:

1. портрет + имя (на всю ширину строки) + источник мелким шрифтом рядом с именем;
2. одна строка статуса: `Сейчас: Локация (09:30) · → Локация в 12:00`, метка «здесь сейчас» — часть той же строки, «Расписание на сегодня завершено» — приглушённо;
3. разделитель и до 4 отрезков расписания в 2 колонки (`09:30` или `09:30–15:00`); записи позже `TimeFilter` затемняются;
4. «Ещё N…» (`inspect.more`), если отрезков больше четырёх;
5. линия над кнопками, кнопки **Menu** и **Select/Deselect**: обе ванильные деревянные, выбранная — вдавленная (тень внутри рамки).

> [!tip] Hover с полным расписанием
> Если записей больше 4 или строки обрезаны, наведение на блок расписания показывает панель с теми же отрезками и затемнением по фильтру времени. Высота панели ограничена вьюпортом, внизу — «Ещё N…». Обрезанные имя и строка статуса показываются целиком подсказкой `IClickableMenu.drawHoverText`.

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

## Оформление карточки и расписание

Карточка рисуется ванильным 9-slice `menuTexture (0,256,60,60)`: пергаментная середина в деревянной кромке, выбранная карточка тонируется `Color.Wheat`, наведение — светлым оттенком. Отдельной рамки и плоских заливок нет.

Внизу окна, на нижней кромке, плашка-счётчик `1/11`: номер первого видимого NPC и всего NPC на тайле; страницы не показываются. Строка статуса строится из `ScheduleDisplayHelper.TryGetNextStop`: `Сейчас: <локация> до <время>` для той же локации, `Сейчас: <локация>, затем <локация> в <время>` для перехода, `расписание на сегодня завершено` без следующей записи.

«Ещё N...» — кликабельная ссылка: открывает вертикальную панель со всем расписанием и подсвечивается `Color.Wheat`. Клик по строке раскрывает подсписок: старт, промежуточные локации из `LocationTravel.FindPath` (BFS по варпам и дверям) и финиш; промежуточные времена считает `ScheduleTime.EstimateTimes` пропорционально числу переходов и помечает `≈`. Escape и клик мимо закрывают панель.

Кнопка «Меню» открывает главное меню, не добавляя NPC в выбранные.

## Ограничения

- Карточки строятся **один раз при открытии**; живые данные — только локация, «сейчас» и «следующий пункт» (через `NPC`-ссылку). `TimeFilter` меняется только в главном меню, поэтому затемнение записей в уже открытом инспекторе не пересчитывается; если переключатель времени появится прямо в инспекторе, нужно повторно вызывать `BuildNpcData()`.
- Внутри есть подготовка данных (`BuildSchedule`, `BuildNpcData`). Если логика начнёт расти — выделять отдельный provider, а не раздувать UI. См. [[Известные ограничения]].

## Общая логика

Склейка расписания вынесена в `Core/ScheduleSpanGrouper` (структура `ScheduleSpan`) и покрыта `ScheduleSpanGrouperTests`: UI только форматирует время (`FormatSpanTime`) и не занимается дедупликацией.

## Связанные заметки

- [[TileRenderer и TooltipRenderer]]
- [[TrackingMenu]]
- [[NpcRegistry и NpcTracker]]
- [[Интерфейс и навигация]]
