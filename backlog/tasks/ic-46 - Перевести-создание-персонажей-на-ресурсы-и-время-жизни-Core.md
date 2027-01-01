---
id: IC-46
title: Перевести создание персонажей на ресурсы и время жизни Core
status: Review
assignee: []
created_date: '2026-12-30T08:47:00Z'
updated_date: '2027-01-01T16:53:00Z'
labels: []
dependencies:
  - IC-45
documentation:
  - AUDIT.md
  - ARCHITECTURE.md
priority: p1
ordinal: 46000
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
**Ведёт** `developer` · [Пакет Core](../../AUDIT.md#core)

[ResourceLoadService](../../Assets/Scripts/UI/Services/ResourceLoadService.cs) отдаёт объект из `Addressables.InstantiateAsync`. Сейчас `Unit` и `Enemy` вызывают `Destroy`, в игровом коде не найден `ReleaseInstance`. Проверить также ответственность [AddressablesManager](../../Assets/Scripts/UI/Services/AddressablesManager.cs) за запуск. Подключить готовность и освобождение ресурсов через фактический API пакета. Передать родительские Transform и точку на NavMesh игровым фабрикам через DI. Оставить навигацию между сценами у приложения.
<!-- SECTION:DESCRIPTION:END -->

## Acceptance Criteria
<!-- AC:BEGIN -->
- [x] #1 Для DogPBR и DogPolyart зафиксирована схема владения. Для `InstantiateAsync` проверена парная выдача и освобождение экземпляра. При загрузке префаба отдельно проверены удаление копий и освобождение ресурса после последнего пользователя.
- [x] #2 Неверный ключ, отказ в регистрации созданного бойца, отмена при ожидании и позднее завершение не оставляют персонажа или занятого ресурса. В штатном сценарии сохранены положение и привязка к NavMesh.
- [x] #3 После переноса потребителей старые привязки отключены. Проверка [IC-05](ic-05%20-%20Автоматизировать-проверку-движения-появления-врагов-и-урона.md) проходит после удаления подтверждённых дублей. [IC-15](ic-15%20-%20Завершать-загрузки-таймеры-и-подписки-вместе-с-забегом.md) расширяет проверку на весь забег.
<!-- AC:END -->
