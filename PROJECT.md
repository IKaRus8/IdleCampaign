# IdleCampaign

IdleCampaign — мобильная idle-игра на Unity. Отряд автоматически движется по бесконечному коридору.
При встрече с врагами бойцы сближаются с ними и атакуют. После победы отряд продолжает путь.

В прототипе отряд состоит из одного бойца. После его гибели нет экрана итогов и кнопки повтора.
Вкладки **Store** и **Squad** пока показывают только названия разделов. Награды и сохранение прогресса ещё предстоит реализовать.

[Правила и баланс MVP](docs/ic-07-08-mvp.md) · [Архитектура и границы модулей](ARCHITECTURE.md) · [Аудит и план разработки](AUDIT.md)

## Запуск в Unity Editor

Инструкция относится к локальной копии после миграции на **Unity 6000.7.1f1**.
В базовой ревизии `1d7c2a2` указана Unity 2022.2.20f1. Перед открытием сверьте [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) в своей копии. Для первого разрешения пакетов нужны Git в `PATH` и доступ к GitHub, OpenUPM и реестру Unity. [Зависимости IC-45](docs/ic-45-core.md#зависимости-и-граница-подключения).

1. Откройте корень локального проекта в Unity 6000.7.1f1 и дождитесь загрузки пакетов.
2. Откройте [Boot.unity](Assets/Scenes/Boot.unity) и войдите в Play Mode.
3. В [главном меню](Assets/Scenes/StartMenuScene.unity) на вкладке **Home** нажмите **Play**. Загрузится [RoadScene](Assets/Scenes/RoadScene.unity).
4. Дождитесь исчезновения панели загрузки. После регистрации бойца на NavMesh отряд начнёт движение. Враги появляются случайно.

Во время загрузки дороги **Cancel** возвращает в меню. При ошибке панель указывает этап сбоя — инициализацию ресурсов, загрузку меню или дороги, чтение настроек глав или боя, подготовку бойца. **Retry** начинает новый переход после устранения причины. Если Play не удался, **Back to menu** возвращает на Home. При сбое первичной инициализации каталога Addressables исправьте причину и перезапустите игру. [Запуск и настройка глав](docs/ic-10-loading.md)

В [списке сцен сборки](ProjectSettings/EditorBuildSettings.asset) включена только `Boot`. Меню и уровень загружаются по ключам Addressables.
В [настройках Addressables](Assets/AddressableAssetsData/AddressableAssetSettings.asset) выбран режим `BuildWithPlayer`. Unity собирает каталог и пакеты ресурсов вместе с приложением независимо от настроек редактора. Запуск на телефоне проверяйте отдельно.

## Как устроен прототип

- **Старт и меню.** Boot и Play обращаются к проектному сервису переходов. Он принимает один запрос за раз, ждёт готовности Core и загружает нужную сцену через Addressables. Панель перехода живёт в `ProjectContext` и показывает статус и доступные действия. [SceneLoadService](Assets/Scripts/UI/Services/SceneLoadService.cs) · [RunLoadingOverlay](Assets/Scripts/UI/UIControllers/RunLoadingOverlay.cs)
- **Отряд.** Сессия загруженной `RoadScene` получает снимок запуска и разрешает движение, бой и спавн после регистрации живого `DogPBR` на NavMesh. [RunSession](Assets/Scripts/GameLogic/Services/RunSession.cs) · [SceneLoader](Assets/Scripts/GameLogic/Services/SceneLoader.cs)
- **Дорога.** [SegmentContainer](Assets/Scripts/GameLogic/Controllers/SegmentContainer.cs) переносит пройденные сегменты вперёд,
  перестраивает NavMesh и обновляет позицию края дороги в `EdgeSegmentPos`.
- **Противники.** [EnemyManager](Assets/Scripts/GameLogic/Services/EnemyServices/EnemyManager.cs) реагирует на изменение этой позиции.
  Если случайная проверка проходит, [EnemyFactory](Assets/Scripts/GameLogic/Services/EnemyServices/EnemyFactory.cs)
  ищет точку на NavMesh и создаёт врага по ключу `DogPolyart`.
- **Бой.** В `FixedUpdate` контроллеры обновляют состояния [отряда игрока](Assets/Scripts/GameLogic/State/SquadUnitsStateManager.cs)
  и [врагов](Assets/Scripts/GameLogic/StateEnemy/SquadEnemyStateManager.cs). Дистанция до цели определяет переходы к преследованию и атаке.
  При Play настройки боя фиксируются на попытку в снимке [CombatCatalog.asset](Assets/Settings/Campaign/CombatCatalog.asset).
  [Combat.Fighter.TryAttack](Assets/Scripts/Combat/Fighter.cs) применяет урон и фиксирует первую гибель. После обхода бойцов публикуются уведомления о гибели, затем владельцы состава удаляют погибших и освобождают их представления.

## Технологический стек прототипа

| Технология | Роль в проекте |
| --- | --- |
| Unity 6 и C# | Сцены, физика движения и игровая логика |
| UI Toolkit | [Разметка меню на UXML](Assets/Scripts/UI/UIDocuments/BootUIDocument.uxml) и [стили USS](Assets/Scripts/UI/UIStyle/TabbedMenu.uss) |
| Addressables 4.2.0 | Загрузка сцен и префабов по [ключам ресурсов](Assets/AddressableAssetsData/AssetGroups) |
| AI Navigation 2.0.17 | Перестроение NavMesh при переносе дороги и поиск точек для появления врагов |
| UniTask 2.5.11 | Асинхронная загрузка сцен и префабов |
| UniRx 7.1.0 | Уведомление о смене позиции крайнего сегмента дороги |
| [Extenject 9.2.0](Assets/Plugins/Zenject/package.json) | Внедрение зависимостей через API Zenject на уровне проекта и сцены |
| [IkarGames Core 2.0.0](docs/ic-45-core.md) | Фазы Boot, загрузка префабов, сроки жизни, события и управление вводом. Закреплён по Git SHA |
| DOTween 1.2.765 | Зависимость Core. [Readme поставки](Assets/Plugins/DOTween/readme.txt) · [Лицензия](https://dotween.demigiant.com/license.php) |

Зависимости Unity перечислены в [manifest.json](Packages/manifest.json).
Фактические версии пакетов зафиксированы в [packages-lock.json](Packages/packages-lock.json).

## Принятое направление

Сразу закладываем архитектуру для расширения игры. Разделяем общую инфраструктуру, игровые правила, сценарии и представление.
У каждого состояния будет свой срок жизни. При новом забеге дорога, бойцы и противники создаются заново, а прогресс игрока сохраняется между попытками.

**Core из WordArena подключён отдельным пакетом Unity.** Первый потребитель в IdleCampaign — инициализация Boot. [Состав пакета и границы подключения](docs/ic-45-core.md).
За IdleCampaign остаются дорога, отряд, бой, правила забега и прогресса, экраны и их связь с игровыми действиями.

Игровые фабрики создают персонажей из префабов, загруженных Core. Core также предоставляет шину событий и управление вводом для меню и сценической панели дороги. [Владение ресурсами и привязки UI](docs/ic-46-47-core.md).

## С чего начать

Актуальную очередь, статусы и зависимости проверяйте в [Backlog.md](docs/backlog-workflow.md#открыть-очередь).

- **Сборка и запуск.** Набор файлов для Unity 6 подготовлен в [IC-01](AUDIT.md#task-01), редакторские импорты удалены в [IC-02](AUDIT.md#task-02). [IC-03](AUDIT.md#task-03) охватывает сборку Addressables и запуск Android с `Boot`, [IC-04](AUDIT.md#task-04) — ввод в меню.
- **Правила и баланс.** Согласованные главы, исходы забега и стартовые параметры описаны в [GDD MVP](docs/ic-07-08-mvp.md). Работа с авторским каталогом и границы загрузки описаны в [IC-10](docs/ic-10-loading.md).
- **Переход на Core.** В IC-44 зафиксирована карта операций до подключения. В IC-45 описаны подключение по Git SHA и сверка восьми областей пакета. [Карта IC-44](ARCHITECTURE.md#core-map) · [Интеграция IC-45](docs/ic-45-core.md).
