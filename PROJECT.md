# IdleCampaign

IdleCampaign — мобильная idle-игра на Unity. Отряд автоматически движется по бесконечному коридору.
При встрече с врагами бойцы сближаются с ними и атакуют. После победы отряд продолжает путь.

В прототипе отряд состоит из одного бойца. После его гибели нет экрана итогов и кнопки повтора.
Вкладки **Store** и **Squad** пока показывают только названия разделов. Награды и сохранение прогресса ещё предстоит реализовать.

[Архитектура и границы модулей](ARCHITECTURE.md) · [Аудит и план разработки](AUDIT.md)

## Запуск в Unity Editor

Инструкция относится к локальной копии после миграции на **Unity 6000.7.1f1**.
В базовой ревизии `1d7c2a2` указана Unity 2022.2.20f1. Перед открытием сверьте [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) в своей копии.

1. Откройте корень локального проекта в Unity 6000.7.1f1 и дождитесь загрузки пакетов.
2. Откройте [Boot.unity](Assets/Scenes/Boot.unity) и войдите в Play Mode.
3. В [главном меню](Assets/Scenes/StartMenuScene.unity) на вкладке **Home** нажмите **Play**. Загрузится [RoadScene](Assets/Scenes/RoadScene.unity).
4. Дождитесь исчезновения панели загрузки. Отряд начнёт движение. Враги появляются случайно.

В [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset) список сцен сборки пуст. Запуск на телефоне требует отдельной проверки.

## Как устроен прототип

- **Старт и меню.** [ProjectInstaller](Assets/Scripts/DI/Installers/ProjectInstaller.cs) регистрирует общие сервисы загрузки.
  В `Boot` [StartSceneController](Assets/Scripts/UI/UIControllers/StartSceneController.cs) запрашивает меню.
  [SceneLoadService](Assets/Scripts/UI/Services/SceneLoadService.cs) загружает `StartMenuScene`, а по нажатию **Play** — `RoadScene`.
- **Отряд.** [RoadSceneMainInstaller](Assets/Scripts/DI/Installers/RoadSceneMainInstaller.cs) связывает зависимости сцены.
  [SceneLoader](Assets/Scripts/UI/Services/SceneLoader.cs) создаёт бойца по ключу `DogPBR` и добавляет его в отряд.
- **Дорога.** [SegmentContainer](Assets/Scripts/GameLogic/Controllers/SegmentContainer.cs) переносит пройденные сегменты вперёд,
  перестраивает NavMesh и обновляет позицию края дороги в `EdgeSegmentPos`.
- **Противники.** [EnemyManager](Assets/Scripts/GameLogic/Services/EnemyServices/EnemyManager.cs) реагирует на изменение этой позиции.
  Если случайная проверка проходит, [EnemyFactory](Assets/Scripts/GameLogic/Services/EnemyServices/EnemyFactory.cs)
  ищет точку на NavMesh и создаёт врага по ключу `DogPolyart`.
- **Бой.** В `FixedUpdate` контроллеры обновляют состояния [отряда игрока](Assets/Scripts/GameLogic/State/SquadUnitsStateManager.cs)
  и [врагов](Assets/Scripts/GameLogic/StateEnemy/SquadEnemyStateManager.cs). Дистанция до цели определяет переходы к преследованию и атаке.
  [Unit](Assets/Scripts/Models/Unit.cs) и [Enemy](Assets/Scripts/Models/Enemy.cs) учитывают урон и удаляют персонажа при нулевом здоровье.

## Технологический стек прототипа

| Технология | Роль в проекте |
| --- | --- |
| Unity 6 и C# | Сцены, физика движения и игровая логика |
| UI Toolkit | [Разметка меню на UXML](Assets/Scripts/UI/UIDocuments/BootUIDocument.uxml) и [стили USS](Assets/Scripts/UI/UIStyle/TabbedMenu.uss) |
| Addressables 4.2.0 | Загрузка сцен и создание персонажей по [ключам ресурсов](Assets/AddressableAssetsData/AssetGroups) |
| AI Navigation 2.0.17 | Перестроение NavMesh при переносе дороги и поиск точек для появления врагов |
| UniTask 2.5.11 | Асинхронная загрузка сцен и префабов |
| UniRx 7.1.0 | Уведомление о смене позиции крайнего сегмента дороги |
| [Extenject 9.2.0](Assets/Plugins/Zenject/package.json) | Внедрение зависимостей через API Zenject на уровне проекта и сцены |

Зависимости Unity перечислены в [manifest.json](Packages/manifest.json).
Фактические версии пакетов зафиксированы в [packages-lock.json](Packages/packages-lock.json).

## Принятое направление

Сразу закладываем архитектуру для расширения игры. Разделяем общую инфраструктуру, игровые правила, сценарии и представление.
У каждого состояния будет свой срок жизни. При новом забеге дорога, бойцы и противники создаются заново, а прогресс игрока сохраняется между попытками.

**Core из WordArena станет общей основой проекта.** Владелец игры готовит его как отдельный пакет Unity. К IdleCampaign пакет пока не подключён.
За IdleCampaign остаются дорога, отряд, бой, правила забега и прогресса, экраны и их связь с игровыми действиями.

Один из кандидатов на замену — загрузка ресурсов в [ResourceLoadService](Assets/Scripts/UI/Services/ResourceLoadService.cs).
Решение о замене примем после проверки конкретной версии Core. Важно проверить создание персонажей, обработку ошибок и освобождение ресурсов при выходе из сцены.

## С чего начать

До поставки Core можно параллельно вести три задачи.

- [IC-01](AUDIT.md#task-01) — подготовить воспроизводимую копию проекта после миграции на Unity 6.
- [IC-07](AUDIT.md#task-07) — определить правила первой версии, исходы забега и то, что сохраняется при повторе.
- [IC-44](AUDIT.md#task-44) — составить карту операций, их владельцев и требований к Core.

Когда будут готовы сборка [IC-03](AUDIT.md#task-03), ввод [IC-04](AUDIT.md#task-04), тесты [IC-05](AUDIT.md#task-05), карта перехода и сам пакет, в [IC-45](AUDIT.md#task-45) подключим поставленную версию Core и проверим её совместимость с проектом.
