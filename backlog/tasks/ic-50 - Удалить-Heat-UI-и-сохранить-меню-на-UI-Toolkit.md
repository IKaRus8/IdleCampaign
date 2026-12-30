---
id: IC-50
title: Удалить Heat UI и сохранить меню на UI Toolkit
status: ToDo
assignee: []
created_date: '2026-12-30T09:42:00Z'
labels: []
dependencies: []
documentation:
  - docs/plugins.md
priority: p1
type: Chore
ordinal: 50000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

В StartMenuScene меню уже использует BootUIDocument.uxml и TabbedMenuController. Удалить Heat - Complete Modern UI вместе с демосценами, редакторскими скриптами и Resources. Сохранить Input System, uGUI и ресурсы TextMesh Pro для их действующих потребителей.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 До удаления проверены GUID, строковые загрузки и обращения к Michsky за пределами Heat. После удаления в Assets нет комплекта, его .meta и внешних ссылок на него.
- [ ] #2 После чистого импорта и сборки контента Addressables игровые сцены открываются без новых ошибок и потерянных компонентов.
- [ ] #3 При запуске из Boot мышью переключаются Home → Store → Squad → Home. Видна одна панель, одно нажатие Play открывает RoadScene, появляется игрок и исчезает панель загрузки.
<!-- AC:END -->
