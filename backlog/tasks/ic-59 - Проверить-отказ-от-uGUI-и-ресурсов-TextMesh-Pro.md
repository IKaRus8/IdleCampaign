---
id: IC-59
title: Проверить отказ от uGUI и ресурсов TextMesh Pro
status: ToDo
assignee: []
created_date: '2026-12-30T09:48:00Z'
labels: []
dependencies:
  - IC-04
  - IC-50
  - IC-57
  - IC-58
documentation:
  - docs/plugins.md
priority: p2
type: Chore
ordinal: 59000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

После переноса загрузки и удаления прямых зависимостей проверить возможность снять com.unity.ugui и ненужные ресурсы TMP. Сохранить встроенный UI Toolkit и выбранный в IC-04 рабочий ввод.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Проверены Canvas, EventSystem, шрифты, префабы, образцы и зависимости пакетов. Удалены лишние импорты CanvasScaler и EventTrigger, проверены UniTask и фактически подключённый Core.
- [ ] #2 Если потребителей нет, удалены лишние ресурсы с .meta и пакет, повторно разрешён граф. При наличии блокера сохранена необходимая часть с точным перечнем ссылок и условием удаления.
- [ ] #3 После чистого импорта в Editor и на Android проверены Home → Store → Squad → Home, Play, панель загрузки и повторный вход. Текст читаем, на одно касание приходится одно действие, ошибок ввода и недостающих шрифтов нет.
<!-- AC:END -->
