---
id: IC-56
title: Заменить реактивные свойства дороги событиями C#
status: ToDo
assignee: []
created_date: '2026-12-30T09:48:00Z'
labels: []
dependencies: []
documentation:
  - docs/plugins.md
priority: p1
type: Chore
ordinal: 56000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

Убрать UniRx из ISegmentContainer и SegmentContainer. Передавать текущий участок и позицию края через свойства и локальные события. Перевести EnemyManager и проверить использование RoadManager. Правила начала встречи из IC-48 не менять.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 После переноса участка сначала обновляется NavMesh, затем публикуется новая позиция. В тесте с гарантированным появлением врага начальный ноль и повторное значение не создают группу.
- [ ] #2 Один перенос вызывает одну реакцию. При повторной подписке доступно текущее состояние без повторного спавна. После выгрузки прежний подписчик не реагирует.
- [ ] #3 Компилируются все потребители ISegmentContainer. В GameLogic.Interfaces нет типов и ссылок UniRx, проверены GUID в .asmdef. После повторного запуска продолжаются движение и появление противников.
<!-- AC:END -->
