# IC-10 · Запуск и настройки глав

[Запуск игры](../PROJECT.md#запуск-в-unity-editor) · [Контракт забега](../ARCHITECTURE.md#run) · [Правила и баланс MVP](ic-07-08-mvp.md)

## Ошибка и повтор

Панель перехода в `ProjectContext` видна и при выгрузке предыдущей сцены. Сообщение подсказывает, на каком шаге произошёл сбой. Подробности доступны в Console Unity или в журнале приложения. [RunLoadingOverlay](../Assets/Scripts/UI/UIControllers/RunLoadingOverlay.cs)

| Сообщение | Действие |
| --- | --- |
| `Could not load the main menu.` | Восстановить ключ `StartMenuScene` или его контент и нажать **Retry**. |
| `Could not load the road.` | Восстановить ключ `RoadScene` или его контент и нажать **Retry**. |
| `Could not prepare your fighter.` | Проверить ключ `DogPBR`, префаб, привязку к NavMesh и регистрацию. После исправления **Retry** откроет новую RoadScene. |
| `Could not load the chapter settings.` | Если ассет назначен, исправить значения глав и нажать **Retry**. Если привязка отсутствует, назначить каталог в **Project Installer** на `ProjectContext.prefab` и заново войти в Play Mode или запустить исправленную сборку. Источник каталога получает ссылку при установке `ProjectContext`. |
| `Could not initialize game resources.` | При временном отказе Boot проверить причину в журнале, устранить её и нажать **Retry**. |
| `Could not initialize game resources. Restart the app.` | При невосстанавливаемом отказе первичной инициализации Addressables проверить причину в журнале, устранить её и перезапустить приложение. Ошибка сохраняется до конца процесса, кнопка **Retry** скрыта. [Первичная инициализация IC-45](ic-45-core.md#зависимости-и-граница-подключения) |

После ошибки Play доступно **Back to menu**. **Cancel** во время загрузки дороги отменяет запуск и возвращает в меню. Если загрузка Single уже началась, сервис сначала ждёт её завершения, затем оставляет ещё активное меню или загружает его заново.

## Настройка глав в Inspector

1. Выберите `Assets/Settings/Campaign/ChapterCatalog.asset` в окне Project и раскройте список **Chapters**. Введите для каждой строки стабильный **Chapter Id** (`ChapterId`), **Region Id** (`RegionId`) и **Start Meters** (`StartMeters`), порог в метрах кампании. Идентификаторы должны быть заполнены, ID глав уникальны. Первая строка начинается с 0, остальные пороги возрастают в порядке списка.
2. Откройте [ProjectContext.prefab](../Assets/Resources/ProjectContext.prefab) и проверьте, что в поле **Chapter Catalog** компонента **Project Installer** назначен этот ассет.
3. Сохраните изменения. Следующий Play проверит значения и создаст собственный неизменяемый снимок. Изменения ассета действуют на новый снимок. [ChapterCatalogAsset](../Assets/Scripts/GameLogic/Configuration/ChapterCatalogAsset.cs) · [Проверка каталога](../Assets/Scripts/GameLogic/Interfaces/ChapterCatalogSnapshot.cs)

| ChapterId | RegionId | StartMeters |
| --- | --- | ---: |
| `chapter-01` | `forest` | 0 |
| `chapter-02` | `desert` | 400 |
| `chapter-03` | `region-03` | 900 |

Это редактируемые данные. В примере 399 м относятся к лесу, 400–899 м к пустыне, 900 м и дальше к последней главе. У последней главы нет верхнего порога. Следующая авторская отметка задаст её конец.

## Пример вызова для разработчика

`MainMenuPresenter.Play` вызывает `LoadLevelSceneAsync`. Сервис сразу резервирует запрос, а конкурирующий запрос получает `Busy`. После готовности Core сервис проверяет каталог и создаёт `RunSpec` с новым `AttemptId` и ключом `DogPBR`. Например, с каталогом выше `StartChapter` возвращает `chapter-01`, а `Chapters.GetChapterAt(400)` возвращает `chapter-02`. [MainMenuPresenter](../Assets/Scripts/UI/UIControllers/MainMenuPresenter.cs) · [API переходов](../Assets/Scripts/UI/Interfaces/ISceneLoadService.cs) · [RunSpec](../Assets/Scripts/GameLogic/Interfaces/RunSpec.cs)

Загрузка Single подтверждает статус Addressables и возвращает конкретную `Scene`. Сервис передаёт спецификацию только в её активный контекст. `RunSession` разрешает обновление контроллеров и сегментов и включает подписку спавна после `TryAddUnit` и проверки живого бойца на NavMesh. Сервис переходов возвращает `Ready` после активации, `Failed` с причиной отказа или `Cancelled` после отмены и успешного возврата в меню. Повтор после сбоя дороги создаёт новую сцену и спецификацию с новым ID. [SceneLoadService](../Assets/Scripts/UI/Services/SceneLoadService.cs) · [SceneLoader](../Assets/Scripts/GameLogic/Services/SceneLoader.cs) · [RunSession](../Assets/Scripts/GameLogic/Services/RunSession.cs)

IC-10 начинает с первой главы каталога. Переключение региона во время забега, подтверждённый рубеж и сохранение профиля, лечение на пороге, выплаты и экран итога описаны как следующие этапы MVP. [Главы и контрольные точки](ic-07-08-mvp.md#главы-и-контрольные-точки)

Исходники тестов содержат сценарии проверки снимка, двух быстрых нажатий Play, отказов меню, дороги и бойца, отмены Single и позднего результата загрузки. [EditMode](../Assets/Tests/EditMode/ChapterCatalogTests.cs) · [PlayMode](../Assets/Tests/PlayMode/SceneTransitionTests.cs)
