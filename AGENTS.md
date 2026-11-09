# Правила работы над NpcTrackerMod

- Не менять шрифты (размер, начертание, тень, интерлиньяж) и другие визуальные элементы, о которых не просили явно. В UI-правке меняется только запрошенное: «заодно улучшить» запрещено.
- Ответы пользователю — по-русски, опираться на код и логи, не выдумывать факты.
- Комментарии в коде — одна строка.
- Changelog — только `CHANGELOG.md`, секция `[Unreleased]`; заметки — в `Docs/`.
- Ничего не пушить в GitHub без прямой просьбы.
- Игру не запускать: проверка — сборка и тесты.
- Сборка: `cd NpcTrackerMod && dotnet build NpcTrackerMod.csproj -c Release -p:UseSharedCompilation=false -p:EnableModDeploy=false`, затем `cd ../NpcTrackerMod.Tests && dotnet test --nologo -v q -p:UseSharedCompilation=false`.
