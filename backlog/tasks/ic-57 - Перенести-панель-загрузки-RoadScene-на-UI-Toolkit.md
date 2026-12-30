---
id: IC-57
title: Перенести панель загрузки RoadScene на UI Toolkit
status: ToDo
assignee: []
created_date: '2026-12-30T09:48:00Z'
labels: []
dependencies: []
documentation:
  - docs/plugins.md
priority: p1
type: Chore
ordinal: 57000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

Заменить Canvas и текст Loading… в RoadScene собственным представлением UXML и USS. Сохранить ожидание IAsyncInitialization в InitGameSceneController и привязки сцены. Интеграция экранов Core относится к IC-47, обработка сбоя и повтора к IC-10.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 При искусственной задержке панель видна до завершения инициализации и скрывается после готовности игрока. При быстром завершении она не остаётся поверх игры.
- [ ] #2 Игра использует одно представление загрузки без старого Image и TextMeshProUGUI. После повторного открытия сцены нет дубликатов. Сравнены кадры до и после на одинаковом разрешении.
- [ ] #3 Сохранены PlayerParent и EnemiesParent из UIContainer либо их эквивалентные привязки. Игрок и враг появляются в правильных контейнерах, меню и Play реагируют на штатный ввод.
<!-- AC:END -->
