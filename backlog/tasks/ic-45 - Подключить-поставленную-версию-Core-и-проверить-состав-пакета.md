---
id: IC-45
title: Подключить поставленную версию Core и проверить состав пакета
status: Done
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2027-01-01T14:16:00Z'
labels: []
dependencies:
  - IC-03
  - IC-04
  - IC-05
  - IC-44
references:
  - https://github.com/IKaRus8/IdleCampaign/pull/13
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 45000
---

## Final Summary

<!-- SECTION:FINAL_SUMMARY:BEGIN -->
Подключён IkarGamesCore по Git SHA 1ae2c18. Boot дожидается обязательной инициализации Addressables. Проверены 144 теста Core, 8 игровых тестов, отказ инициализации и запуск на эмуляторе Android 15. [Отчёт IC-45](../../docs/ic-45-core.md) · [PR №13](https://github.com/IKaRus8/IdleCampaign/pull/13).
<!-- SECTION:FINAL_SUMMARY:END -->
