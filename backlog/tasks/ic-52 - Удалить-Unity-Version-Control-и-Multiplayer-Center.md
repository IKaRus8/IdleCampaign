---
id: IC-52
title: Удалить Unity Version Control и Multiplayer Center
status: ToDo
assignee: []
created_date: '2026-12-30T09:42:00Z'
labels: []
dependencies:
  - IC-02
documentation:
  - docs/plugins.md
priority: p2
type: Chore
ordinal: 52000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

Игра хранится в Git. После очистки редакторских импортов в IC-02 проверить отсутствие рабочих зависимостей от Plastic и многопользовательских инструментов. Снять ненужные com.unity.collab-proxy и com.unity.multiplayer.center через Package Manager.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Проверены игровые и редакторские сборки, плагины и настройки проекта. Ни одна нужная сборка не требует Codice, log4netPlastic или Multiplayer Center.
- [ ] #2 После повторного разрешения пакетов в манифесте и lock-файле нет удалённых пакетов. У оставленных зависимостей указаны реальные потребители.
- [ ] #3 Editor и скрипты Android Player компилируются без пропавших пространств имён. Git и локальные настройки разработчиков не изменены.
<!-- AC:END -->
