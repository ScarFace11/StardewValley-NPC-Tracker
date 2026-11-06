---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/ScheduleVariantResolver.cs
aliases:
  - ScheduleVariantResolver
  - Выбор варианта
updated: 2026-11-06
status: stable
---

# ScheduleVariantResolver

Статический класс, который отвечает ровно на один вопрос: **какое расписание NPC действует сегодня**. Маршруты не строит.

Сам выбор ключа делегирован в [[ScheduleVariantSelector]] — чистый класс без `Game1`, `NPC` и SMAPI. Здесь остаётся только сбор состояния мира и логирование.

## API

| Метод | Вход | Выход |
| --- | --- | --- |
| `GetActiveKey(NPC, IMonitor)` | NPC | ключ из `npc.getMasterScheduleRawData()` |
| `GetActiveKeyFromKeys(NPC, IMonitor, IEnumerable<string>)` | NPC + набор ключей | ключ из набора (для модовых NPC, у которых `rawData` пуст) |
| `GetActiveSchedule(NPC, IMonitor)` | NPC | `Dictionary` из одной записи `{key: value}`; если ключ не найден — весь `rawData` |

`GetActiveSchedule` вызывает `getMasterScheduleRawData()` **один раз** и передаёт словарь в ядро, чтобы не дёргать игровой API повторно.

## Порядок приоритетов

Повторяет логику `NPC.getSchedule()` игры:

```text
1. Брак (если NPC — супруг игрока)
     marriage_{season}_rain
     marriage_rain
     marriage_{season}_{day}
     marriage_{season}_{dayOfWeek}
     marriage_{season}
     marriage

2. Погода (дождь или гроза)
     {season}_rain
     rain_{day}
     rain

3. Дружба (чётные уровни сердечек, от максимума вниз)
     {season}_{day}_{hearts}
     … {season}_{day}_2

4. Сезон + день        {season}_{day}
5. Сезон + день недели {season}_{dayOfWeek}
6. День недели         {dayOfWeek}
7. Номер дня           {day}
8. Сезон               {season}
9. spring              (исторический дефолт многих модов)
10. default / Default
```

`GetDayOfWeek(dayOfMonth)` = `names[(day - 1) % 7]`, где `names = Mon..Sun`. Игровой месяц — 4 недели по 7 дней.

## Fallback

Если ни один кандидат не найден в словаре:

1. первый ключ из `SimpleDayKeys` (`Mon..Sun`, сезоны, `default`, `Default`, `rain`);
2. иначе первый ключ без `_`;
3. иначе первый ключ словаря.

Логируется на `Debug` — «ни один ключ-кандидат не найден».

## Определение контекста

```csharp
string season    = Game1.currentSeason ?? "spring";
int    day       = Game1.dayOfMonth;
bool   isRaining = Game1.isRaining || Game1.isLightning;
bool   isMarried = Game1.player.isMarriedOrRoommates()
                   && !string.IsNullOrEmpty(Game1.player.spouse)
                   && Game1.player.spouse == npc.Name;
int    hearts    = Game1.player.getFriendshipHeartLevelForNPC(npc.Name);
```

> [!note] Что покрыто тестами
> `ScheduleVariantResolver` читает `Game1`, поэтому в тестовый проект не входит. Приоритеты, генерация кандидатов, поиск первого совпадения и фолбэк живут в [[ScheduleVariantSelector]] и покрыты `ScheduleVariantSelectorTests`.

## Делегирование

```csharp
string key = ScheduleVariantSelector.FindCandidateKey(
    rawData.Keys, season, day, dayOfWeek, isMarried, isRaining, hearts);
if (key != null) { /* Trace-лог и return */ }
return ScheduleVariantSelector.SelectFallback(rawData.Keys);
```

`FindCandidateKey` возвращает `null`, если ни один кандидат не найден — именно это отличает «выбран по приоритету» от «сработал фолбэк» в логах.

## Где используется

| Место | Вызов |
| --- | --- |
| `ScheduleProcessor.BuildDayRoutes` | `GetActiveKey` → `ActiveScheduleKeys` |
| `ScheduleProcessor.BuildDayRoutesFromCustom` | `GetActiveKeyFromKeys` по ключам мода |
| `ScheduleProcessor.BuildDayRoutesFromRawData` | `GetActiveKey` |
| `ScheduleProcessor.BuildMasterSchedule` | `GetActiveSchedule` |
| `ScheduleProcessor.BuildTimedRoute` | `GetActiveKey`, если ключ ещё не сохранён |

## Связанные заметки

- [[ScheduleVariantSelector]]
- [[Расписания и варианты]]
- [[ScheduleProcessor]]
- [[Известные ограничения]]
