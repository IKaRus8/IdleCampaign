---
id: IC-03
title: Запускать Android Player с Boot и собирать контент Addressables
status: Done
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2026-12-30T14:03:00Z'
labels: []
dependencies:
  - IC-02
references:
  - https://github.com/IKaRus8/IdleCampaign/pull/6
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p0
ordinal: 3000
---

## Final Summary

<!-- SECTION:FINAL_SUMMARY:BEGIN -->
В dev через PR №6. Boot включена первой, BuildWithPlayer собирает Addressables независимо от Preferences. На Android 15 в эмуляторе проверены чистая установка, меню и переход на дорогу. Требования и критерии сохранены в 2097813.
<!-- SECTION:FINAL_SUMMARY:END -->
