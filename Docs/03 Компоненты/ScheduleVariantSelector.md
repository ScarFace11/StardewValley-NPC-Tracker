---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/ScheduleVariantSelector.cs
aliases:
  - ScheduleVariantSelector
  - Выбор ключа расписания
updated: 2026-12-14
status: stable
---

# ScheduleVariantSelector

Чистая логика выбора активного ключа расписания: ни `Game1`, ни `NPC`, ни SMAPI. Поэтому файл включён в тестовый проект и покрыт юнит-тестами.

Появился при разделении [[ScheduleVariantResolver]]: резолвер собирает состояние мира, селектор решает, какой ключ взять.

## API

| Метод | Назначение |
| --- | --- |
| `GetDayOfWeek(int dayOfMonth)` | трёхбуквенный день недели из дня месяца 1–28; неположительный день нормализуется положительным остатком, без исключения |
| `CandidateKeys(season, day, dayOfWeek, isMarried, isRaining, hearts, npcGender = null, npcName = null, isGreenRain = false, year = 1, passiveFestivals = null, isRoommate = false)` | кандидаты в порядке убывания приоритета |
| `FindCandidateKey(availableKeys, …)` | первый кандидат, который есть в наборе без учёта регистра; `null`, если совпадений нет. Возвращается ключ в написании мода, потому что по нему расписание ищется в сырых данных |
| `SelectFallback(availableKeys)` | фолбэк: `SimpleDayKeys` → ключ без `_` → первый ключ |

## Приоритеты

```text
0. Спецключ:  GreenRain (только год 1)
1. Брак:      если сосед:
                roommate_{festival}_{festivalDay} → roommate_{festival}
                → roommate_{season}_{day} → roommateJob
                → roommate_{dayOfWeek} (только без дождя) → roommate
              затем:
                marriage_{festival}_{festivalDay} → marriage_{festival}
                → marriage_{season}_{day} → marriageJob
                → marriage_{dayOfWeek} (только без дождя)
2. Пол NPC:   {gender}_{season}_rain → {gender}_rain → {gender}_{season}_{day}
              → {gender}_{season}_{dayOfWeek} → {gender}_{season} → {gender}
3. Погода:    {season}_rain → rain_{day} → rain
4. Дружба:    {season}_{day}_{hearts} … {season}_{day}_2 (чётные уровни вниз)
5.            {season}_{day}
6.            {season}_{dayOfWeek} → {dayOfWeek}
7.            {day}
8.            {season}
9.            spring (только если сезон не spring)
10.           default → Default
```

> [!important] Порядок — контракт
> Он повторяет начало `NPC.TryLoadSchedule()` игры. Менять порядок можно только вместе с тестами `ScheduleVariantSelectorTests`: от него зависит, какое расписание увидит игрок. Для соседа сначала проверяются все `roommate_*`, затем `roommate`, затем обычные брачные ключи — так 1.6.16 сохраняет fallback на `marriage_*`.

## Фолбэк

`SimpleDayKeys` = `Mon..Sun`, `spring/summer/fall/winter`, `default`, `Default`, `rain`. Сравнение ключей в `SimpleDayKeys` и дня недели в `IsMarriageJobDay` идёт без учёта регистра (`tue`, `Spring`, `RAIN` тоже считаются простыми).

Если ни один кандидат не найден, выбирается первый «простой» ключ; иначе первый ключ без `_`; иначе первый доступный. Пустой набор → `null`.

Для семейного NPC кандидаты заканчиваются на брачных ключах: фолбэк на обычное расписание не выполняется, потому что игра его в этом случае не использует.

> [!note] Пассивные фестивали
> Для семейного NPC селектор добавляет `marriage_<festival>_<festival_day>` и `marriage_<festival>` перед обычными брачными ключами. Обычные ключи `<festival>` для несемейных NPC здесь не генерируются.

> [!note] Почему не первый ключ сразу
> У модовых NPC ключи часто узкие (`fall_6_8`, `marriage_Mon`). Простой ключ дня или сезона почти всегда ближе к тому, что игрок увидит в игре.

## Тесты

`NpcTrackerMod.Tests/ScheduleVariantSelectorTests.cs`: день недели, отсутствие брачных ключей, порядок `GreenRain` и пассивных фестивалей, порядок `roommate_*` и fallback на брак, порядок дождя, пол NPC, уровни сердечек, `spring`-дефолт, поиск совпадения, фолбэки и `null`-входы.

## Связанные заметки

- [[ScheduleVariantResolver]]
- [[Расписания и варианты]]
- [[Тесты]]
- [[Известные ограничения]]
