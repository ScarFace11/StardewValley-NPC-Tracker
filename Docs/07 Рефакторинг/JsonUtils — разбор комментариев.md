---
tags:
  - npctracker/refactoring
  - npctracker/scheduling
type: refactoring
file: NpcTrackerMod/Scheduling/JsonUtils.cs
aliases:
  - JsonUtils
  - Разбор комментариев
updated: 2026-11-09
---

# JsonUtils — разбор комментариев

**Файл:** `NpcTrackerMod/Scheduling/JsonUtils.cs`
**Тесты:** `NpcTrackerMod.Tests/JsonUtilsExtendedTests.cs`

## Что было

```csharp
private static readonly Regex _singleLineComment =
    new Regex(@"(?<!:)//.*?(?=\r?$)", RegexOptions.Multiline | RegexOptions.Compiled);
private static readonly Regex _multiLineComment =
    new Regex(@"/\*.*?\*/", RegexOptions.Singleline | RegexOptions.Compiled);

public static string RemoveComments(string json)   // два Replace подряд
```

Регулярки не знали контекста, поэтому:

| Вход | Было | Стало |
| --- | --- | --- |
| `"note": "fix // later"` | хвост значения срезался | значение целиком сохраняется |
| `{ /* contains // inside */ "key": "value" }` | `//` обрывал блочный комментарий, ключ терялся | удаляется весь блочный комментарий, ключ на месте |
| `"a /* b"` | маркер `/*` внутри строки считался комментарием | остаётся частью значения |
| `{"a": "x\" // y"}` | экранированная кавычка не учитывалась | строка не закрывается на `\"` |

## Что стало

```csharp
public static string RemoveComments(string json)
```

Один проход по символам (`StringBuilder`, без регулярок и без `RegexOptions.Compiled`-кешей):

- флаг `inStr` — внутри строкового литерала комментарии не ищутся;
- флаг `escape` — `\"` не закрывает строку;
- `//` — курсор доводится до `\n`/`\r` (сам перевод строки остаётся);
- `/* … */` — удаляется вместе с содержимым, но **переносы строк внутри сохраняются**, чтобы номера строк в логе не съезжали;
- незакрытый `/*` — срезается до конца файла.

## Что изменилось в вызывающем коде

Ничего: сигнатура и семантика «вычистить комментарии из JSON-строки расписания» те же. Вызовы — `CustomScheduleLoader` (перед `JsonConvert.DeserializeObject`).

## Тесты

Было 14 тестов, два из них документировали баги как «известное ограничение» (`…_KnownLimitation`). Теперь они проверяют правильное поведение, плюс добавлены:

- `RemoveComments_BlockMarkerInsideString_IsKept`
- `RemoveComments_EscapedQuoteInsideString_KeepsCommentMarkers`
- `RemoveComments_UnterminatedBlockComment_DropsTail`
- `RemoveComments_BlockCommentKeepsLineCount`

Итог: 18 тестов, все проходят. Ограничение «висячие запятые не удаляются» осталось — это отдельная задача, к комментариям отношения не имеет.
