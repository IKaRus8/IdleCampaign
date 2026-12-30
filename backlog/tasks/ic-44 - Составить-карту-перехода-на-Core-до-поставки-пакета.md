---
id: IC-44
title: Составить карту перехода на Core до поставки пакета
status: Review
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2026-12-30T19:56:00Z'
labels: []
dependencies: []
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 44000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `software_architect` · [Пакет Core](../../AUDIT.md#core)

Проследить от [проектного инсталлера](../../Assets/Scripts/DI/Installers/ProjectInstaller.cs) и [инсталлера дороги](../../Assets/Scripts/DI/Installers/RoadSceneMainInstaller.cs) каждую используемую операцию. Дополнить [карту замены](../../ARCHITECTURE.md#core-map) потребителями, временем жизни, ошибками, точкой переключения и способом возврата. Зафиксировать требования к пакету, включая новые системы без локального аналога.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 Для запуска, загрузки, окон, событий, сохранений, экономики, эффектов и пулов указан ответственный за правило и за ресурс. Отдельно отмечены кандидаты на удаление и отсутствующие функции.
- [x] #2 Для каждого кандидата описан тест исходного поведения. Сверка экспортируемых API отнесена к [IC-45](ic-45%20-%20Подключить-поставленную-версию-Core-и-проверить-состав-пакета.md). Выполнение этой карточки возможно до поставки пакета.
<!-- AC:END -->
