---
id: IC-55
title: Сократить мобильные пакеты и сохранить диагностику Android
status: ToDo
assignee: []
created_date: '2026-12-30T09:42:00Z'
labels: []
dependencies:
  - IC-03
documentation:
  - docs/plugins.md
priority: p2
type: Chore
ordinal: 55000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Аудит зависимостей](../../docs/plugins.md)

Сравнить com.unity.feature.mobile с явным подключением Android Logcat и реально нужных мобильных модулей. Проверить Mobile Notifications и Adaptive Performance с их настройками, включая Simulator Provider. Не менять продуктовые правила уведомлений.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Снята исходная Android-сборка. Для каждого из трёх пакетов проверены вызовы, настройки, требования к устройству и зависимости сборки.
- [ ] #2 Если набор заменён, нужные пакеты закреплены напрямую, конфигурация удалённых провайдеров не оставляет битых ссылок. Если набор сохранён, указано техническое основание.
- [ ] #3 Повторная сборка устанавливается и запускается с Boot на том же устройстве. В Android Logcat видны сообщения процесса, нет новых запросов разрешений и ошибок инициализации провайдеров.
<!-- AC:END -->
