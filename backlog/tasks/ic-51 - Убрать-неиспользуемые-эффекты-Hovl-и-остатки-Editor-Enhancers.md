---
id: IC-51
title: Убрать неиспользуемые эффекты Hovl и остатки Editor Enhancers
status: ToDo
assignee: []
created_date: '2026-12-30T09:42:00Z'
labels: []
dependencies: []
documentation:
  - docs/plugins.md
priority: p2
type: Chore
ordinal: 51000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

Проверить Hovl Studio с демосценой и профилем Resources/Settings/PP low.asset, а также единственный PDF Editor Enhancers Bundle. Удалить подтверждённо неиспользуемые каталоги с метаданными. Сохранить графику DogKnight и материалы дороги.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 По GUID, путям Resources, строкам и группам Addressables подтверждено отсутствие внешних потребителей. Для найденного потребителя сохранён нужный ресурс и указана причина.
- [ ] #2 После очистки нет осиротевших .meta и новых потерянных ссылок. Проверены чистый импорт и создание DogPBR и DogPolyart на дороге.
- [ ] #3 Изменение размера исходников указано отдельно от размера Player. Экономия в Player приводится только при наличии сопоставимых сборок.
<!-- AC:END -->
