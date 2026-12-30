---
id: IC-03
title: Запускать Android Player с Boot и собирать контент Addressables
status: Review
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2026-12-30T14:00:00Z'
labels: []
dependencies:
  - IC-02
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p0
ordinal: 3000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Сборка и запуск](../../AUDIT.md#build)

В [EditorBuildSettings.asset](../../ProjectSettings/EditorBuildSettings.asset) список сцен пуст, а [режим сборки Addressables](../../Assets/AddressableAssetsData/AddressableAssetSettings.asset) зависит от предпочтений конкретного редактора. Поставить [Boot](../../Assets/Scenes/Boot.unity) первой включённой сценой Android. Сохранить загрузку [меню и уровня](../../Assets/AddressableAssetsData/AssetGroups/Scenes.asset) по ключам. В проекте выбрать `BuildWithPlayer` или явно собирать контент для Android перед сборкой приложения.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 Без прежнего кэша и при отключённой автосборке в Preferences создаются свежие каталог и пакеты для Android. Доступны `StartMenuScene`, `RoadScene`, `DogPBR` и `DogPolyart`.
- [x] #2 При холодном запуске после чистой установки открывается меню через `Boot`. В журнале Player нет ошибок загрузки каталога или сцены.
<!-- AC:END -->
