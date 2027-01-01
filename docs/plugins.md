# IdleCampaign · Аудит плагинов и инструментов

**В рабочей копии на базе `0fcb079` удалены Heat UI, Hovl Studio, остатки Editor Enhancers и две демоигры Extenject.** Меню использует UI Toolkit. Сохранены Input System, uGUI и TextMesh Pro, графика DogKnight и материалы дороги.

[Перейти к карточкам IC-50–IC-61](#tasks) · [Исходный аудит](#audit)

## Удалённые ассеты

Пути указаны от `Assets/`. Удалены и сами каталоги, и все связанные файлы `.meta`, включая метаданные корневых папок.

| Задача | Каталог | Байт без `.meta` |
| --- | --- | ---: |
| IC-50 | `Heat - Complete Modern UI` | 78 940 361 |
| IC-51 | `Hovl Studio` | 78 159 642 |
| IC-51 | `Editor Enhancers Bundle` | 704 927 |
| IC-53 | `Plugins/Zenject/OptionalExtras/SampleGame1 (Beginner)` | 17 730 935 |
| IC-53 | `Plugins/Zenject/OptionalExtras/SampleGame2 (Advanced)` | 920 705 |
| **Всего** | | **176 456 570** |

В исходниках эти файлы занимали **168,3 МиБ** плюс 1 752 292 байта метаданных. Влияние на размер Player можно оценить только по сопоставимым сборкам.

До удаления проверили GUID, код и строки в `Assets`, `Packages` и `ProjectSettings`, обращения к Michsky, ссылки из сцен и `.asmdef`, восемь путей `Resources` и пять ключей [Addressables](../Assets/AddressableAssetsData/AssetGroups/). Внешних потребителей не нашли. Три ссылки между демоиграми остались внутри удаляемого набора. Статический поиск не исключает загрузку по вычисляемому пути.

### Как повторить очистку Extenject при обновлении

В [Extenject 9.2.0](../Assets/Plugins/Zenject/package.json) список исключений ограничен двумя строками IC-53 из таблицы. При обновлении заново проверьте пути и внешние ссылки, затем исключите обе демоигры вместе с их `.meta`. Сохраните [лицензию](../Assets/Plugins/Zenject/LICENSE.txt) и GUID оставшихся ассетов.

- [Сборка Zenject](../Assets/Plugins/Zenject/zenject.asmdef) нужна игровым инсталлерам. Она включает `Signals`, которые используют шесть файлов [модульных тестов](../Assets/Plugins/Zenject/OptionalExtras/UnitTests/Editor/Signals/).
- На [TestFramework](../Assets/Plugins/Zenject/OptionalExtras/TestFramework/Zenject-TestFramework.asmdef) ссылаются `Zenject-IntegrationTests`, `Zenject-IntegrationTests-Editor` и `Zenject-UnitTests-Editor`. Интеграционные тесты [загружают ресурсы по строковым путям](../Assets/Plugins/Zenject/OptionalExtras/IntegrationTests/Tests/Util/FixtureUtil.cs). Сохранены 59 файлов в `Resources` с 58 уникальными путями загрузки. В `AutoLoader` и `Decorators` есть по файлу `ZenjectDefaultSceneContractConfig.asset`.
- `ReflectionBaking` и `MemoryPoolMonitor` сохранены как отдельные инструменты Editor. [ReflectionBakingBuildObserver](../Assets/Plugins/Zenject/OptionalExtras/ReflectionBaking/Unity/ReflectionBakingBuildObserver.cs) подписывается на завершение компиляции и пропускает обработку без активных настроек. Ассет `ZenjectReflectionBakingSettings` в проекте не найден.

## Addressables и пакеты Unity

**IC-01.** В Addressables 4.2.0 отсутствует скрипт старого сборщика `BuildScriptVirtualMode`. Удалены его ассет с `.meta` и пустой слот в [настройках](../Assets/AddressableAssetsData/AddressableAssetSettings.asset#L127). Активным остался [BuildScriptSchemaDriven](../Assets/AddressableAssetsData/DataBuilders/BuildScriptSchemaDriven.asset) с прежним GUID. Его индекс изменился с 4 на 3.

**IC-02.** Из [Unit](../Assets/Scripts/Models/Unit.cs), [IEnemy](../Assets/Scripts/Models/Interfaces/IEnemy.cs) и [EnemyManager](../Assets/Scripts/GameLogic/Services/EnemyServices/EnemyManager.cs) убрали импорты `Codice.Client`, из [EnemyChaseState](../Assets/Scripts/GameLogic/StateEnemy/EnemyChaseState.cs) — `log4net.Util`. До удаления пакетов прошла компиляция скриптов Editor и Android Player. Получены 37 DLL для Player без редакторских библиотек Plastic. Сборка APK в эту проверку не входила.

**IC-54 и IC-52.** В изолированной копии Unity 6000.7.1f1 для Android пакеты снимали по одному через UPM. Изначально было 56 прямых зависимостей в [манифесте](../Packages/manifest.json) и 69 записей в [packages-lock.json](../Packages/packages-lock.json).

| Снятая прямая зависимость | Прямые / всего | Основание и изменение графа |
| --- | ---: | --- |
| Timeline 6.7.0 | 55 / 68 | Игровых временных шкал нет. Cinemachine 6.7.0 подключает поддержку Timeline условно через `CINEMACHINE_TIMELINE`. |
| Burst 2.0.0 | 54 / 68 | Прямых вызовов в игре нет. Cinemachine требует Splines 2.9.2, где использование Burst условно (`UNITY_BURST_ENABLED`). Burst остался зависимостью Collections на глубине 1. |
| Collections 6.7.0 | 53 / 64 | В игре вызовов нет. Splines использует пространство имён `Unity.Collections`, но пакет в его зависимостях UPM не указан. Вместе с Collections ушли Burst, `com.unity.nuget.mono-cecil` 1.11.6 и `com.unity.test-framework.performance` 6.7.0. |
| 2D Sprite 1.0.0 | 52 / 63 | Пакет добавляет Sprite Editor. Зависимых пакетов и обращений к его API в проекте не найдено. [EmojiOne](../Assets/TextMesh%20Pro/Sprites/EmojiOne.png.meta#L66) импортируется как обычная текстура (`textureType: 0`) без нарезки. |
| Collab Proxy 2.15.0 | 51 / 62 | Проект хранится в Git. После IC-02 сборки не требуют Plastic. |
| Multiplayer Center 3.0.0 | 50 / 61 | Сетевых сценариев и зависимостей от инструментов Multiplayer Center не найдено. |

При ранней проверке на графе 52 / 63 камера следовала за игроком в RoadScene, а повторный импорт пробного спрайта сохранил его имя и идентификаторы. Интеграции Rider 3.1.2 и Visual Studio 2.0.29 оставили для генерации файлов проекта. Команда не подтвердила, какими IDE пользуется.

<a name="audit"></a>

## Исходный аудит и рекомендации

Далее приведены состав проекта и рекомендации для ревизии `aec63d6` ветки `develop` на [Unity 6000.7.1f1](../ProjectSettings/ProjectVersion.txt) до очистки. Ссылки открывают сохранившиеся файлы рабочей копии и снимок кода до перехода на общие ресурсы и экраны.

Первым кандидатом на удаление был Heat UI. Рабочее меню уже построено на встроенном UI Toolkit. Для следующего экрана достаточно собственных компонентов, разметки UXML и стилей USS. Из сторонних библиотек с игровым кодом разумнее всего заменить UniRx. UniTask и Extenject стоит сохранить до проверки совместимости с Core из WordArena.

### Сторонние библиотеки и ассеты

| Что установлено | Объём в Assets | Файлов C# | Что обнаружено и как поступить |
| --- | ---: | ---: | --- |
| Heat — Complete Modern UI 1.0.6 | 75,3 МиБ | 116 | Удалить. Ссылок на Heat из игры не найдено. Внутри есть демонстрационные сцены, собственные ресурсы, зависимости от Input System, uGUI и TextMesh Pro. |
| Hovl Studio — Magic effects pack | 74,5 МиБ | 0 | Удалить. Внешних ссылок на эффекты не найдено. У профиля `Resources/Settings/PP low.asset` четыре ссылки на скрипты, для которых не нашлось соответствующих GUID. |
| Editor Enhancers Bundle | 0,7 МиБ | 0 | Удалить оставшийся PDF. Исполняемых расширений в этой папке нет. |
| [DogKnight](../Assets/DogKnight/) | 71,8 МиБ | 0 | Сохранить до замены графики. Игровые префабы [DogPBR](../Assets/Prefabs/Characters/Players/DogPBR.prefab) и [DogPolyart](../Assets/Prefabs/Characters/Enemies/DogPolyart.prefab) используют модели, оружие, материалы и контроллер анимации. |
| [Extenject 9.2.0](../Assets/Plugins/Zenject/package.json) · API Zenject | 20,8 МиБ | 577 | Сохранить внедрение зависимостей. Отдельно проверить примеры, тестовые ресурсы и редакторские дополнения в `OptionalExtras`. Две демонстрационные игры занимают около 17,8 МиБ. |
| UniRx 7.1.0 | Через OpenUPM | — | Заменить уведомления дороги событиями C#, а диспетчер корутин в бою — таймерами или корутинами Unity. |
| UniTask 2.5.11 | Через OpenUPM | — | Сохранить. Входит в интерфейсы загрузки и создания персонажей. Решение о переходе на `Awaitable` или `Task` отложить до проверки Core. |

Объём рассчитан по файлам в соответствующих каталогах без `.meta`. Первые три позиции занимают около **150 МиБ на диске**. Изменение размера Player можно определить только по сопоставимым сборкам. В Heat и Hovl есть папки `Resources`, поэтому перед удалением нужно проверить также загрузку по строковым путям.

### Интерфейс без Heat

В [StartMenuScene](../Assets/Scenes/StartMenuScene.unity#L389) компонент `UIDocument` ссылается на [PanelSettings](../Assets/UI%20Toolkit/PanelSettings.asset) и [BootUIDocument.uxml](../Assets/Scripts/UI/UIDocuments/BootUIDocument.uxml). Стили задаёт [TabbedMenu.uss](../Assets/Scripts/UI/UIStyle/TabbedMenu.uss). [TabbedMenuController](../Assets/Scripts/UI/UIControllers/TabbedMenuController.cs) переключает вкладки, а [MainMenuController](../Assets/Scripts/UI/UIControllers/MainMenuController.cs) обрабатывает Play и запрашивает загрузку дороги. Во вкладках Store и Squad пока только подписи.

| Потребность | Предлагаемая реализация |
| --- | --- |
| Кнопки, вкладки и темы | `Button`, существующая логика вкладок, классы и переменные USS |
| Окна и повторяющиеся элементы | Шаблоны UXML, привязка данных и обработчики на C# |
| Полосы здоровья, прогресс и HUD | `ProgressBar` или свой `VisualElement` |
| Списки бойцов и предметов | `ListView` с переиспользуемыми строками |
| Переходы и анимации | Переходы USS и логика на C# по необходимости |
| Открытие и закрытие экранов | Сервис Core после проверки его контрактов. Представление и ввод остаются в игре. |

**Отдельная миграция нужна экрану загрузки.** В [RoadScene](../Assets/Scenes/RoadScene.unity#L414) остались Canvas, Image, [текст Loading...](../Assets/Scenes/RoadScene.unity#L1316) с LiberationSans SDF, EventSystem и StandaloneInputModule. [InitGameSceneController](../Assets/Scripts/UI/UIControllers/InitGameSceneController.cs) показывает панель до завершения инициализации. При переносе на UI Toolkit важно сохранить этот момент скрытия и проверить поведение при задержке и ошибке.

Сохранить привязки [PlayerParent и EnemiesParent](https://github.com/IKaRus8/IdleCampaign/blob/8ab73cb6c9edf8aa60ee1fa98d52496a9f420690/Assets/Scenes/RoadScene.unity#L291) из [UIContainer](https://github.com/IKaRus8/IdleCampaign/blob/8ab73cb6c9edf8aa60ee1fa98d52496a9f420690/Assets/Scripts/UI/Models/UIContainer.cs) до их переноса к владельцу объектов сцены. Ими пользуются [загрузчик игрока](https://github.com/IKaRus8/IdleCampaign/blob/8ab73cb6c9edf8aa60ee1fa98d52496a9f420690/Assets/Scripts/UI/Services/SceneLoader.cs) и [фабрика врагов](https://github.com/IKaRus8/IdleCampaign/blob/8ab73cb6c9edf8aa60ee1fa98d52496a9f420690/Assets/Scripts/GameLogic/Services/EnemyServices/EnemyFactory.cs).

Даже после переноса панели отключать uGUI рано. В UniRx 7.1.0 есть расширения для `UnityEngine.UI` и `EventSystems`. В игре остались статические импорты [CanvasScaler](../Assets/Scripts/GameLogic/State/UnitAttackState.cs#L12) и [EventTrigger](../Assets/Scripts/GameLogic/StateEnemy/EnemyChaseState.cs#L10). После устранения этих связей проверить сборки, ввод и ссылки на шрифты, затем решить, можно ли удалить пакет uGUI и ресурсы TextMesh Pro.

### Где собственный код оправдан

#### UniRx и бой

[SegmentContainer](../Assets/Scripts/GameLogic/Controllers/SegmentContainer.cs) через [ISegmentContainer](../Assets/Scripts/GameLogic/Interfaces/ISegmentContainer.cs) публикует два значения.

- `EdgeSegmentPos` получает [EnemyManager](../Assets/Scripts/GameLogic/Services/EnemyServices/EnemyManager.cs). Сохранить порядок «перенести сегмент → перестроить NavMesh → уведомить о новой позиции». Новая подписка не должна создавать дополнительную группу на уже обработанном участке.
- `ActiveRoadRx` читает [RoadManager](../Assets/Scripts/GameLogic/Services/RoadManager.cs). В установщике дороги его регистрация не найдена. Перед переносом проверить, есть ли у этого наблюдателя потребитель.

Для каждого нужного значения достаточно свойства и локального события C# со снятием подписки при выгрузке сцены. При переходе с `ReactiveProperty` отдельно определить, когда читать текущее значение и как исключать повторы. Для межмодульных событий можно рассмотреть общую шину Core.

[UnitAttackState](../Assets/Scripts/GameLogic/State/UnitAttackState.cs#L25) и [EnemyAttackState](../Assets/Scripts/GameLogic/StateEnemy/EnemyAttackState.cs#L23) используют `MainThreadDispatcher.StartCoroutine`. Сохранить немедленный первый удар, индивидуальный интервал атаки и отсутствие повторного урона в течение ожидания. Проверить смерть цели и выход из сцены. Затем убрать ссылки на UniRx из [GameLogic](../Assets/Scripts/GameLogic/GameLogic.asmdef) и [GameLogic.Interfaces](../Assets/Scripts/GameLogic/Interfaces/GameLogic.Interfaces.asmdef).

#### Камера

В [RoadScene](../Assets/Scenes/RoadScene.unity#L1547) у PlayerVcam одна цель для Follow и LookAt. Камера использует [смещение и сглаживание](../Assets/Scenes/RoadScene.unity#L1128). Четыре компонента Cinemachine из этой сцены находятся в `Runtime/Deprecated` установленного пакета. Аналогичные ссылки есть в [SampleScene](../Assets/Scenes/SampleScene.unity).

Для прямого коридора можно испытать небольшой контроллер слежения. Перед заменой сравнить кадр, плавность, поведение при остановке, бое и возобновлении движения. Если преимущества не подтвердятся, оставить Cinemachine и оценить переход на актуальные компоненты пакета.

#### Что зависит от будущего Core

[ProjectInstaller](../Assets/Scripts/DI/Installers/ProjectInstaller.cs) и [RoadSceneMainInstaller](../Assets/Scripts/DI/Installers/RoadSceneMainInstaller.cs) создают сервисы через Extenject. В проекте есть [ProjectContext](../Assets/Resources/ProjectContext.prefab) и контексты трёх игровых сцен. UniTask участвует в [ожидании инициализации](https://github.com/IKaRus8/IdleCampaign/blob/8ab73cb6c9edf8aa60ee1fa98d52496a9f420690/Assets/Scripts/UI/Interfaces/IAsyncInitialization.cs), [загрузке ресурсов](https://github.com/IKaRus8/IdleCampaign/blob/8ab73cb6c9edf8aa60ee1fa98d52496a9f420690/Assets/Scripts/UI/Services/ResourceLoadService.cs) и [смене сцен](../Assets/Scripts/UI/Services/SceneLoadService.cs).

[Архитектура проекта](../ARCHITECTURE.md#core-map) предусматривает общие сервисы из Core WordArena. На проверенной ревизии пакет ещё не подключён. Перед заменой этих библиотек сопоставить фактические зависимости Core, время жизни сервисов, обработку ошибок, отмену и освобождение ресурсов. Исключить вторую копию Extenject. Если Core совместим с текущим стеком, после вывода UniRx из сторонних библиотек игрового кода могут остаться только UniTask и Extenject.

### Пакеты и инструменты Unity

| Пакет | Версия | Решение и основание |
| --- | --- | --- |
| UI Toolkit | Модуль Unity | Оставить для меню, HUD и окон. |
| Addressables | 4.2.0 | Оставить. [Группы](../Assets/AddressableAssetsData/AssetGroups/) содержат StartMenuScene, RoadScene, DogPBR, DogPolyart и RoadPart. |
| AI Navigation | 2.0.17 | Оставить для NavMeshSurface, перестройки дороги и выбора точки появления врага. |
| Input System | 6.7.0 | Пока оставить. Heat импортирует этот API, в [настройках](../ProjectSettings/ProjectSettings.asset) включены обе системы ввода. После удаления Heat проверить касания и работу меню на устройстве. |
| Test Framework | 1.9.0 | Оставить для проверок игры. Пакет также требуется Addressables и Collections. |
| Android Logcat | 1.5.0 | Сохранить для диагностики на Android, при необходимости подключить напрямую. |
| Cinemachine | 6.7.0 | Оставить до сравнения с собственным контроллером. |
| uGUI и TextMesh Pro | 2.7.0 у uGUI | Оставить до миграции панели, устранения зависимостей UniRx и проверки ввода. |
| Collections / Burst | 6.7.0 / 2.0.0 | Прямых вызовов в игровом коде не найдено. Collections зависит от Burst. Проверить необходимость обоих пакетов и пересчитать зависимости после изменений. |
| 2D Sprite | 1.0.0 | Уточнить потребность в инструментах подготовки спрайтов. |
| Mobile Feature Set | 1.0.0 | Рассмотреть выборочное подключение вместо набора. Через него пришли Android Logcat, Adaptive Performance и Mobile Notifications. |
| Adaptive Performance | 6.0.0 | Есть настройки симулятора. Игровых вызовов не найдено. Проверить конфигурацию перед отключением. |
| Mobile Notifications | 2.5.0 | Есть настройки, вызовов из игры не найдено. Оставлять при подтверждённой необходимости уведомлений. |
| Multiplayer Center | 3.0.0 | Кандидат на удаление. Сетевых сценариев в игре не обнаружено. |
| Timeline | 6.7.0 | Игровых временных шкал не найдено. Перед удалением проверить совместимость с Cinemachine. |
| Unity Version Control · Collab Proxy | 2.15.0 | Для проекта используется Git. Перед удалением устранить редакторские импорты из игровых сборок. |
| Rider / Visual Studio | 3.1.2 / 2.0.29 | Сохранить интеграции редакторов, которыми пользуется команда. |

**Риск для сборки Player на момент аудита.** Четыре импорта в игровых сборках ссылались на пространства имён из редакторских DLL Collab Proxy. Рекомендация — убрать эти импорты до удаления пакета и проверить компиляцию Player.

<a name="tasks"></a>

### Задачи рефакторинга

Начать можно с удаления Heat, перехода дороги на события и переноса панели загрузки. Эти три работы независимы. Порядок внутри каждой цепочки определяют обязательные предпосылки в [Backlog.md](backlog-workflow.md).

| Карточка | Результат | Что нужно сначала |
| --- | --- | --- |
| [IC-50](../backlog/tasks/ic-50%20-%20Удалить-Heat-UI-и-сохранить-меню-на-UI-Toolkit.md) | Удалить Heat UI, сохранить меню на UI Toolkit | — |
| [IC-51](../backlog/tasks/ic-51%20-%20Убрать-неиспользуемые-эффекты-Hovl-и-остатки-Editor-Enhancers.md) | Удалить ненужные эффекты Hovl и PDF Editor Enhancers | — |
| [IC-52](../backlog/tasks/ic-52%20-%20Удалить-Unity-Version-Control-и-Multiplayer-Center.md) | Убрать Unity Version Control и Multiplayer Center | [IC-02](../backlog/tasks/ic-02%20-%20Убрать-четыре-редакторских-импорта-из-игровых-сборок.md) · убрать редакторские импорты |
| [IC-53](../backlog/tasks/ic-53%20-%20Очистить-демонстрационные-материалы-Extenject.md) | Очистить демонстрационные материалы Extenject | — |
| [IC-54](../backlog/tasks/ic-54%20-%20Проверить-необходимость-Timeline-Burst-Collections-и-инструментов-редактора.md) | Проверить Timeline, Burst, Collections, 2D Sprite и интеграции IDE | — |
| [IC-55](../backlog/tasks/ic-55%20-%20Сократить-мобильные-пакеты-и-сохранить-диагностику-Android.md) | Пересмотреть Mobile Feature Set и сохранить Android Logcat | [IC-03](../backlog/tasks/ic-03%20-%20Запускать-Android-Player-с-Boot-и-собирать-контент-Addressables.md) · получить исходную сборку Android |
| [IC-56](../backlog/tasks/ic-56%20-%20Заменить-реактивные-свойства-дороги-событиями-C.md) | Перевести уведомления дороги на события C# | — |
| [IC-57](../backlog/tasks/ic-57%20-%20Перенести-панель-загрузки-RoadScene-на-UI-Toolkit.md) | Перенести Loading… на UI Toolkit | — |
| [IC-58](../backlog/tasks/ic-58%20-%20Заменить-диспетчер-атак-и-снять-прямую-зависимость-от-UniRx.md) | Убрать зависимость атак от диспетчера и снять прямую зависимость от UniRx | [IC-56](../backlog/tasks/ic-56%20-%20Заменить-реактивные-свойства-дороги-событиями-C.md) |
| [IC-59](../backlog/tasks/ic-59%20-%20Проверить-отказ-от-uGUI-и-ресурсов-TextMesh-Pro.md) | Проверить возможность удаления uGUI и ресурсов TMP | [IC-04](../backlog/tasks/ic-04%20-%20Настроить-единый-ввод-для-меню-на-Android.md) · единый ввод, [IC-50](../backlog/tasks/ic-50%20-%20Удалить-Heat-UI-и-сохранить-меню-на-UI-Toolkit.md), [IC-57](../backlog/tasks/ic-57%20-%20Перенести-панель-загрузки-RoadScene-на-UI-Toolkit.md), [IC-58](../backlog/tasks/ic-58%20-%20Заменить-диспетчер-атак-и-снять-прямую-зависимость-от-UniRx.md) |
| [IC-60](../backlog/tasks/ic-60%20-%20Сравнить-Cinemachine-с-собственной-камерой-слежения.md) | Сравнить прототип камеры с Cinemachine | Исследование отложено до решения о приоритете |
| [IC-61](../backlog/tasks/ic-61%20-%20Определить-роль-Extenject-и-UniTask-после-подключения-Core.md) | Определить роль Extenject и UniTask в игре с Core | [IC-45](../backlog/tasks/ic-45%20-%20Подключить-поставленную-версию-Core-и-проверить-состав-пакета.md) · проверить поставленный пакет |

Полный жизненный цикл таймеров и подписок остаётся в [IC-15](../backlog/tasks/ic-15%20-%20Завершать-загрузки-таймеры-и-подписки-вместе-с-забегом.md). Подключение сервиса экранов Core к меню и панели загрузки описано в [IC-47](../backlog/tasks/ic-47%20-%20Подключить-общие-экраны-события-и-привязки-UI.md).

### Предлагаемый порядок работ

1. Удалить Heat, Hovl и оставшийся PDF после проверки строковых загрузок. Проверить меню и переход на дорогу.
2. Устранить редакторские импорты. Проверить отключение Collab Proxy и Multiplayer Center.
3. Очистить ненужные примеры Zenject. Проверить Timeline, мобильный набор, пакеты оптимизации и инструменты редактора по отдельности.
4. Заменить UniRx в дороге и бою. Проверить спавн, интервалы ударов и повторный вход в сцену.
5. Перенести панель загрузки на UI Toolkit. Проверить возможность отказа от uGUI и ресурсов TextMesh Pro.
6. Сравнить собственную камеру с Cinemachine на одинаковом участке дороги.
7. После поставки Core пересмотреть Extenject, UniTask и возможные дубли общих сервисов.

### Что проверено

В [манифесте](../Packages/manifest.json) 56 прямых зависимостей, в том числе 39 модулей `com.unity.modules.*`. В [файле зафиксированных версий](../Packages/packages-lock.json) 69 записей с учётом косвенных зависимостей. Все прямые версии совпадают. Дополнительно проверены C#, файлы `.asmdef`, текстовая сериализация сцен и префабов, связи GUID с `.meta`, Addressables, настройки проекта и локальный кэш пакетов.

Проверка статическая. Отсутствие найденных ссылок не исключает загрузку по вычисляемому пути. Unity и Player в рамках аудита не запускались. В [EditorBuildSettings](../ProjectSettings/EditorBuildSettings.asset#L7) список сцен пуст. После изменений отдельно проверить сборку и запуск Player, а в Editor пройти путь Boot → Home → Squad → Home → Play → RoadScene, дождаться появления игрока и противника и проверить бой.
