---
id: IC-46
title: Перевести создание персонажей на ресурсы и время жизни Core
status: Done
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2027-01-02T08:22:00Z'
labels: []
dependencies:
  - IC-45
references:
  - https://github.com/IKaRus8/IdleCampaign/pull/14
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 46000
---

## Final Summary

<!-- SECTION:FINAL_SUMMARY:BEGIN -->
DogPBR и DogPolyart создаются из префабов Core. Каждая копия удерживает ресурс до уничтожения. Проверены отмена, отказ регистрации, освобождение последней ссылки и привязка к NavMesh. [Контракт](../../docs/ic-46-47-core.md) · [PR №14](https://github.com/IKaRus8/IdleCampaign/pull/14).
<!-- SECTION:FINAL_SUMMARY:END -->
