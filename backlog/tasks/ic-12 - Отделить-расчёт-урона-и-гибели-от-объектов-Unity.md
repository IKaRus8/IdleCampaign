---
id: IC-12
title: Отделить расчёт урона и гибели от объектов Unity
status: Done
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2027-01-02T13:54:00Z'
labels: []
dependencies:
  - IC-09
  - IC-11
  - IC-45
references:
  - https://github.com/IKaRus8/IdleCampaign/pull/16
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 12000
---

## Final Summary

<!-- SECTION:FINAL_SUMMARY:BEGIN -->
[Combat.Fighter](../../Assets/Scripts/Combat/Fighter.cs) рассчитывает урон и фиксирует первую гибель без зависимости от Unity. Погибшие сразу исключаются из боя. После обхода публикуются уведомления, очищаются составы и освобождаются представления. Проверены повторный удар и гибель двух бойцов по очереди. [PR №16](https://github.com/IKaRus8/IdleCampaign/pull/16).
<!-- SECTION:FINAL_SUMMARY:END -->
