---
id: IC-47
title: Подключить общие экраны, события и привязки UI
status: Done
assignee: []
created_date: '2026-12-30T08:48:00Z'
updated_date: '2027-01-02T08:22:00Z'
labels: []
dependencies:
  - IC-04
  - IC-45
references:
  - https://github.com/IKaRus8/IdleCampaign/pull/14
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 47000
---

## Final Summary

<!-- SECTION:FINAL_SUMMARY:BEGIN -->
Меню и панель загрузки используют экраны и события Core. Повторная привязка восстанавливает состояние без дублирования команд. Проверены повторный вход, ошибки подписчиков и переход на дорогу на Android 15. [Контракт](../../docs/ic-46-47-core.md) · [PR №14](https://github.com/IKaRus8/IdleCampaign/pull/14).
<!-- SECTION:FINAL_SUMMARY:END -->
