---
id: IC-01
title: Подготовить воспроизводимый набор файлов для перехода на Unity 6
status: ToDo
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2026-12-30T08:48:00Z'
labels: []
dependencies: []
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p0
ordinal: 1000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Сборка и запуск](../../AUDIT.md#build)

В ревизии `1d7c2a2` указан редактор 2022.2.20f1, в рабочем [ProjectVersion.txt](../../ProjectSettings/ProjectVersion.txt) уже стоит 6000.7.1f1. Собрать набор для повторного импорта, включив [манифест](../../Packages/manifest.json), [зафиксированные версии пакетов](../../Packages/packages-lock.json), требуемые изменения скриптов и ассетов. В частности, [настройки Addressables](../../Assets/AddressableAssetsData/AddressableAssetSettings.asset) ссылаются на новые [BuildScriptSchemaDriven](../../Assets/AddressableAssetsData/DataBuilders/BuildScriptSchemaDriven.asset) и [Content Directory](../../Assets/AddressableAssetsData/AssetGroupTemplates/Content%20Directory.asset), пока вне Git. Отдельно сверить изменения TextMesh Pro. Посторонние правки и локальные настройки сохранить в исходной копии.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [ ] #1 Для набора указаны базовая ревизия, пути и контрольные суммы. У новых ассетов есть парные `.meta`, прежние GUID сохранены.
- [ ] #2 Чистая копия с этим набором импортируется без исходных `Library`, `UserSettings` и потерянных ссылок. Итоговую приёмку Android провести отдельно.
<!-- AC:END -->
