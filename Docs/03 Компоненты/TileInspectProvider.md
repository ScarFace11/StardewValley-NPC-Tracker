---
tags:
  - npctracker/component
  - npctracker/ui
type: component
file: NpcTrackerMod/UI/TileInspectProvider.cs
aliases:
  - TileInspectProvider
updated: 2026-11-12
status: stable
---

# TileInspectProvider

Собирает `NpcCardData` для [[TileInspectMenu]], чтобы меню не занималось расписаниями и выбором источника. Не рисует и не обрабатывает клики.

## API

| Метод | Что делает |
| --- | --- |
| `Build(registry, state, owners, gameNpcs)` | создаёт карточки: имя, время, источник, живого `NPC`, активный ключ и склеенное расписание |
| `BuildSchedule` | выбирает источник по приоритету: сырая строка варианта → `VariantTimedPaths` → `npc.Schedule` → `TimedDayPaths` |
| `GroupTimed` | берёт последнюю цель каждого временного шага для fallback |
| `ActiveRouteKey` | читает `NpcPathStore.ActiveScheduleKeys` |

`bed` нормализуется в `npc.DefaultMap`, пустые имена NPC пропускаются. Модель `NpcCardData` объявлена рядом с провайдером и доступна только внутри сборки.

## Связанные заметки

- [[TileInspectMenu]]
- [[TileInspectMenu#Компактная строка — ScheduleView]]
- [[Парсинг расписаний]]
