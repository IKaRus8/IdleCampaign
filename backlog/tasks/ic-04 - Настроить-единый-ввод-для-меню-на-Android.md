---
id: IC-04
title: Настроить единый ввод для меню на Android
status: Review
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2026-12-30T18:09:00Z'
labels: []
dependencies:
  - IC-03
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 4000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Сборка и запуск](../../AUDIT.md#build)

В [ProjectSettings.asset](../../ProjectSettings/ProjectSettings.asset) значение `activeInputHandler` равно `2` и включает обе системы ввода. Установленный модуль Android предупреждает о несовместимости режима Both. Учесть старый `StandaloneInputModule` в [RoadScene](../../Assets/Scenes/RoadScene.unity), выбрать одну систему и проверить зависимости сцен и плагинов. [TabbedMenuController](../../Assets/Scripts/UI/UIControllers/TabbedMenuController.cs) и [MainMenuController](../../Assets/Scripts/UI/UIControllers/MainMenuController.cs) получают `ClickEvent` от UI Toolkit. Проверить доставку событий реальными касаниями.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 На устройстве после каждого касания в последовательности Home → Store → Squad → Home выделена одна вкладка и видна соответствующая панель.
- [x] #2 Одно касание Play вызывает один переход в `RoadScene`. Ввод мышью в Editor также работает. Проверка повторного нажатия при задержке входит в [IC-10](ic-10%20-%20Исключить-двойной-запуск-и-добавить-повтор-загрузки.md).
- [x] #3 После отключения и повторного создания `UIDocument` каждая кнопка по-прежнему вызывает действие ровно один раз.
<!-- AC:END -->
