---
tags:
  - npctracker/reference
  - npctracker/config
type: reference
aliases:
  - config.json
  - Конфигурация
updated: 2026-11-06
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
| `DebugKey` | `SButton` | `"Z"` | лог варпов текущей локации |
| `SelectNpcKey` | `SButton` | `"MouseMiddle"` | инспектор тайла |
| `RouteColor` | `string` | `"Green"` | цвет маршрута |
| `PositionColor` | `string` | `"Blue"` | цвет позиции NPC |
| `LastActiveTab` | `int` | `0` | последняя вкладка (0 Main, 1 NPC, 2 Settings, 3 Info) |

## Пример

```json
{
  "MenuKey": "G",
  "DebugKey": "Z",
  "SelectNpcKey": "MouseMiddle",
  "RouteColor": "Green",
  "PositionColor": "Blue",
  "LastActiveTab": 0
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

- `config.json` — **не** хранилище runtime-состояния. Флаги вроде `EnableDisplay` живут в [[ModConfig и ModState|ModState]] и не сохраняются между запусками.
- `LastActiveTab` меняется при переключении вкладок и сразу сохраняется.

## Связанные заметки

- [[ModConfig и ModState]]
- [[Управление и горячие клавиши]]
- [[TrackingMenu]]
