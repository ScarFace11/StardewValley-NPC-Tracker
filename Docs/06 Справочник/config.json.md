---
tags:
  - npctracker/reference
  - npctracker/config
type: reference
aliases:
  - config.json
  - Конфигурация
updated: 2026-11-12
---

# config.json

Файл создаётся SMAPI рядом с `manifest.json`:

```text
Mods/NpcTrackerMod/config.json
```

Читается в `ModEntry.Entry` (`Helper.ReadConfig<ModConfig>()`), пишется кнопками настроек (`Helper.WriteConfig`).

## Поля

| Поле | Тип | По умолчанию | Описание |
| --- | --- | --- | --- |
| `MenuKey` | `SButton` | `"G"` | открыть меню |
| `DebugKey` | `SButton` | `"Z"` | только dev-сборка: граф варпов и лог текущей локации |
| `SelectNpcKey` | `SButton` | `"MouseMiddle"` | инспектор тайла |
| `RouteColor` | `string` | `"Green"` | цвет маршрута |
| `PositionColor` | `string` | `"Blue"` | цвет позиции NPC |
| `LastActiveTab` | `int` | `0` | последняя вкладка по стабильному ID (0 Main, 1 NPC, 2 Settings, 3 Info — только Debug, 4 Routes) |
| `ShowMapPreview` | `bool` | `true` | карта локации при наведении на портрет в инспекторе тайла |
| `ShowMapRoutes` | `bool` | `true` | маршруты NPC на игровой карте |
| `MapRoutesSingleColor` | `bool` | `false` | один цвет `RouteColor` для всех маршрутов на карте вместо цветов по NPC; только при `ShowMapRoutes` |
| `NpcRouteStyles` | `Dictionary<string,string>` | `{}` | оформление маршрута по NPC: `unique` — свой цвет, `hidden` — не рисовать; пишет кнопка оформления в инспекторе тайла |
| `ShowGameFaces` | `bool` | `true` | `true` — игровые лица из спрайта, `false` — обычные портреты; галочка «Портреты NPC» в настройках использует обратное значение |
| `ShowNpcCompass` | `bool` | `true` | головы и стрелки у края экрана: к NPC в текущей локации или ко входу в его локацию |
| `NpcCompassSelectedOnly` | `bool` | `true` | `true` — только выбранные NPC, `false` — только жители текущей локации; работает при `ShowNpcCompass` |
| `DrawRoutesOnTop` | `bool` | `true` | клетки маршрута поверх мира; `false` — под NPC, как плитка пола |
| `DebugRouteBreaks` | `bool` | `false` | только для отладки: красные кресты и линия в местах обрыва дневного маршрута |
| `EnableRouteCache` | `bool` | `false` | кэш дневных/глобальных маршрутов после профилирования; проверяет save id, дату, `When`, активные ключи и подпись модов |
| `ShowTechnicalNames` | `bool` | `false` | диагностика: внутренние имена локаций и `UniqueID` модов |
| `NpcAvailableOnly` | `bool` | `false` | вкладка NPC: показывать только жителей текущей локации |
| `NpcHideNoRoute` | `bool` | `false` | вкладка NPC: скрывать жителей без расписания и без маршрута (то же правило, что в «Обзоре») |
| `NpcOnlyIssues` | `bool` | `false` | только Debug: вкладка NPC показывает только проблемных жителей |
| `NpcSortMode` | `int` | `0` | вкладка NPC: режим сортировки (`0` имя, `1` доступные, `2` локация) |
| `DepartureAlertMinutes` | `int` | `30` | порог уведомления об уходе по умолчанию; на карточке инспектора листается 30/60/90/120 минут, ручное значение сводится к ближайшему шагу |
| `QuietMode` | `bool` | `false` | общий тихий режим уведомлений |
| `DepartureAlertMutedNpcs` | `List<string>` | `[]` | NPC без уведомлений: переключает колокол в инспекторе |
| `NpcAlertMinutes` | `Dictionary<string, int>` | `{}` | личный порог NPC; нет записи — действует `DepartureAlertMinutes` |

## Пример

```json
{
  "MenuKey": "G",
  "DebugKey": "Z",
  "SelectNpcKey": "MouseMiddle",
  "RouteColor": "Green",
  "PositionColor": "Blue",
  "LastActiveTab": 0,
  "ShowMapPreview": true,
  "ShowMapRoutes": true,
  "MapRoutesSingleColor": false,
  "NpcRouteStyles": {},
  "ShowGameFaces": true,
  "DrawRoutesOnTop": true,
  "DebugRouteBreaks": false,
  "EnableRouteCache": false,
  "ShowTechnicalNames": false,
  "NpcAvailableOnly": false,
  "NpcHideNoRoute": false,
  "NpcSortMode": 0,
  "DepartureAlertMinutes": 30,
  "QuietMode": false,
  "DepartureAlertMutedNpcs": [],
  "NpcAlertMinutes": {}
}
```

## Цвета

Именованные (без учёта регистра):

```text
Green, Blue, Red, Yellow, Orange, Purple, White, Cyan, Pink
```

HEX:

```text
"#RRGGBB"   →  "RouteColor": "#4CAF50"
```

Некорректное значение → `fallback` в `ParseColor` (`Green` для маршрута, `Blue` для позиции).

> [!tip] Палитра в меню
> 36 готовых HEX-цветов соответствуют `TrackingMenu.PaletteHex`; выбранный цвет сохраняется в конфиг как `#RRGGBB`.

## Значения клавиш

`SButton` сериализуется строкой: `"G"`, `"F5"`, `"MouseMiddle"`, `"LeftShift"` и т.д. В игре проще переназначить во вкладке Settings, чем править файл вручную.

## Диапазоны слайдеров

| Слайдер | Значения |
| --- | --- |
| Фильтр времени | `-1` (всё время), `600`, `700`, … `2600` |

> [!note] Прозрачность плиток удалена
> Настройки `RouteAlpha` и слайдера Opacity больше нет: тайлы всегда рисуются с фиксированной альфой 0.1 (`TileRenderer.RouteAlpha`). Старое поле в уже существующем `config.json` игнорируется при чтении и исчезнет после первого сохранения настроек.

## Ограничения

- `PerfDiagnostics` есть только в DEBUG-сборке: в Release-сборке поле и замеры отсутствуют.
- `DebugRouteBreaks` — диагностическая настройка: она рисует отладочные пометки поверх маршрута и не нужна в обычной игре.
- `EnableRouteCache` по умолчанию выключен: кэш (`route-cache.json` в папке мода) стоит включать только после профилирования в DEBUG-сборке, если построение действительно заметно.
- Уведомления: HUD-сообщение о следующей остановке («будет в <локация> через N мин») для выбранных NPC, даже если игрок в другой локации; один алерт на переход, повторов нет из-за ключа в `_departureAlertsShown`. Уходы в одну минуту и место дают одно сообщение. `QuietMode`, `DepartureAlertMutedNpcs` и личный порог `NpcAlertMinutes` проверяются до показа; порог на карточке листает 30/60/90/120 и последним возвращает общий.
- `config.json` — **не** хранилище runtime-состояния. Флаги вроде `EnableDisplay` живут в [[ModConfig и ModState|ModState]] и не сохраняются между запусками.
- `LastActiveTab` меняется при переключении вкладок и записывается в файл при закрытии меню.

## Связанные заметки

- [[ModConfig и ModState]]
- [[Управление и горячие клавиши]]
- [[TrackingMenu]]
