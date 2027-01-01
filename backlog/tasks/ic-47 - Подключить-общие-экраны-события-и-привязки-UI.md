---
id: IC-47
title: Подключить общие экраны, события и привязки UI
status: Review
assignee: []
created_date: '2026-12-30T08:48:00Z'
updated_date: '2027-01-01T16:53:00Z'
labels: []
dependencies:
  - IC-04
  - IC-45
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 47000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Пакет Core](../../AUDIT.md#core)

Проверить регистрацию экранов и шины пакета на меню и панели загрузки. Вынести команды из [MainMenuController](../../Assets/Scripts/UI/UIControllers/MainMenuController.cs) в презентер. Представление передаёт ввод, презентер вызывает приложение и отображает подтверждённое состояние. Зафиксировать порядок подписки, повторного входа и освобождения. Выбрать штатный путь для итогового окна до [IC-16](ic-16%20-%20Завершать-забег-при-поражении-и-предлагать-повтор-или-меню.md).
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 Повторное открытие меню и пересоздание дерева UI сохраняют одну реакцию на одно касание. Закрытый экран больше не получает сообщения. Новая привязка видит актуальное состояние, даже если пропустила событие.
- [x] #2 При синхронном уведомлении повторный вход видит зафиксированное состояние. Ошибка подписчика не меняет уже принятый исход.
- [x] #3 Для [PopupService](../../Assets/Scripts/GameLogic/Services/PopupService.cs) и [ScreenManager](../../Assets/Scripts/UI/Services/ScreenManager.cs) перечислены потребители либо доказано их отсутствие. Новый экран результата будет использовать один путь показа.
<!-- AC:END -->
