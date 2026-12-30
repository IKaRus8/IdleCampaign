---
id: IC-53
title: Очистить демонстрационные материалы Extenject
status: ToDo
assignee: []
created_date: '2026-12-30T09:42:00Z'
labels: []
dependencies: []
documentation:
  - docs/plugins.md
priority: p2
type: Chore
ordinal: 53000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

В Assets/Plugins/Zenject/OptionalExtras отделить SampleGame1 и SampleGame2 от используемых компонентов. Проверить тестовые Resources, сборки и инструменты поставщика по отдельности. Сохранить рабочую DI, игровые тесты, лицензию и возможность повторить очистку при обновлении.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 До удаления составлена карта ссылок из .asmdef, сцен, Resources и кода. Для Signals, TestFramework и ReflectionBaking решение опирается на фактические зависимости.
- [ ] #2 После очистки отсутствуют неиспользуемые демоигры и их метаданные. Записаны версия Extenject и перечень исключений для следующего обновления.
- [ ] #3 После чистого импорта работают ProjectContext, SceneContext и оба инсталлера. Путь Boot → меню → RoadScene проходит без ошибок DI, сохранённые тестовые сборки компилируются.
<!-- AC:END -->
