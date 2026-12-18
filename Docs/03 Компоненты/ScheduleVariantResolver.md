---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/ScheduleVariantResolver.cs
aliases:
  - ScheduleVariantResolver
  - Выбор варианта
updated: 2026-11-12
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
| `GetGenderKey(NPC)` | NPC | `male`, `female` или `undefined` для кастомных ключей и условий `When` |

`GetActiveSchedule` вызывает `getMasterScheduleRawData()` **один раз** и передаёт словарь в ядро, чтобы не дёргать игровой API повторно.

## Порядок приоритетов

Повторяет логику `NPC.getSchedule()` игры:

```text
1. Спецключ
     GreenRain  (только год 1)

2. Брак (если NPC — супруг любого игрока или сосед)
     если сосед:
       roommate_{festival}_{festivalDay}
       roommate_{festival}
       roommate_{season}_{day}
       roommateJob
       roommate_{dayOfWeek}  (только без дождя)
       roommate
     затем:
       marriage_{festival}_{festivalDay}
       marriage_{festival}
       marriage_{season}_{day}
     marriageJob  (Harvey/Maru: Tue, Thu; Penny: Tue, Wed, Fri)
     marriage_{dayOfWeek}  (только без дождя)

   Если брачный ключ не найден, обычные ключи не используются.

3. Пол NPC (кастомные ключи)
     {gender}_{season}_rain (если дождь)
     {gender}_rain        (если дождь)
     {gender}_{season}_{day}
     {gender}_{season}_{dayOfWeek}
     {gender}_{season}
     {gender}

4. Погода (дождь или гроза)
     {season}_rain
     rain_{day}
     rain

5. Дружба (чётные уровни сердечек, от максимума вниз)
     {season}_{day}_{hearts}
     … {season}_{day}_2

6. Сезон + день        {season}_{day}
7. Сезон + день недели {season}_{dayOfWeek}
8. День недели         {dayOfWeek}
9. Номер дня           {day}
10. Сезон               {season}
11. spring              (исторический дефолт многих модов)
12. default / Default
```

`GetDayOfWeek(dayOfMonth)` = `names[((day - 1) % 7 + 7) % 7]`, где `names = Mon..Sun`. Игровой месяц — 4 недели по 7 дней. Положительный остаток нужен для неположительного дня: иначе индекс уходит в минус и метод падает (`IndexOutOfRangeException`).

## Fallback

Если ни один кандидат не найден в словаре и NPC не состоит в браке или соседстве:

1. первый ключ из `SimpleDayKeys` (`Mon..Sun`, сезоны, `default`, `Default`, `rain`, без учёта регистра);
2. иначе первый ключ без `_`;
3. иначе первый ключ словаря.

Для семейного NPC фолбэка нет: возвращается `null`, потому что игра не использует его обычные ключи. Логируется на `Debug`.

## Определение контекста

```csharp
string season    = Game1.currentSeason ?? "spring";
int    day       = Game1.dayOfMonth;
bool   isRaining = Game1.isRaining || Game1.isLightning;
bool   isMarried = npc.isMarried(); // любой игрок, включая соседа; помолвка не считается
bool   isRoommate = npc.isRoommate(); // отдельные roommate_* ключи из 1.6.16
int    hearts    = Game1.player.getFriendshipHeartLevelForNPC(npc.Name);
string gender    = GetGenderKey(npc); // male / female / undefined
bool   greenRain = Game1.IsGreenRainingHere(); // учитывается только при year == 1
int    year      = Game1.year;
// активные пассивные фестивали и их относительный день
```

> [!note] Что покрыто тестами
> `ScheduleVariantResolver` читает `Game1`, поэтому в тестовый проект не входит. Приоритеты, генерация кандидатов, поиск первого совпадения и фолбэк живут в [[ScheduleVariantSelector]] и покрыты `ScheduleVariantSelectorTests`.

## Делегирование

```csharp
string key = ScheduleVariantSelector.FindCandidateKey(
            rawData.Keys, season, day, dayOfWeek, isMarried, isRaining, hearts,
            gender, npc.Name, greenRain, year, passiveFestivals, isRoommate);
if (key != null) { /* Trace-лог и return */ }
if (isMarried) return null;
return ScheduleVariantSelector.SelectFallback(rawData.Keys);
```

`FindCandidateKey` возвращает `null`, если ни один кандидат не найден — именно это отличает «выбран по приоритету» от «сработал фолбэк» в логах. Для семейного NPC `null` остаётся `null`: игра не разрешает ему обычное расписание, поэтому фолбэк не применяется.

## Где используется

| Место | Вызов |
| --- | --- |
| `ScheduleProcessor.BuildDayRoutes` | `GetActiveKey` → `ActiveScheduleKeys` |
| `ScheduleProcessor.BuildDayRoutesFromCustom` | `GetActiveKeyFromKeys` по ключам мода |
| `ScheduleProcessor.BuildDayRoutesFromRawData` | `GetActiveKey` → `BuildTimedRoute` |
| `ScheduleProcessor.BuildTimedRoute` | `GetActiveKey`, если ключ ещё не сохранён |

## Связанные заметки

- [[ScheduleVariantSelector]]
- [[Расписания и варианты]]
- [[ScheduleProcessor]]
- [[Известные ограничения]]
