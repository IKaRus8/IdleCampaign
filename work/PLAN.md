# IC-04 · Настроить единый ввод для меню на Android

## Состояние

Статус: готово
Сейчас: —
Далее: ожидать отдельного поручения владельца на слияние PR №10.
Ревизия: codex/ic-04-android-input, база dev 82f1ca2, проверенный коммит 906b051, далее только запись ревью в плане. R1 меняет ProjectSettings.asset, RoadScene.unity, MainMenuController.cs, TabbedMenuController.cs и RoadRunTests.cs. Дополнительно карточка IC-04, work/README.md и новый work/PLAN.md.

## Задача

Проблема: Android предупреждает о Both. RoadScene содержит StandaloneInputModule, меню регистрирует ClickEvent только в Awake.
Цель: выполнить IC-04 по поручению владельца и Backlog.md 1.55.3 на 82f1ca2 после обновления Unity.
Границы: система ввода, зависимости сцен и плагинов, привязка существующего меню и проверка PlayMode, карточка и рабочие записи. Вёрстка N-001, задержка и повтор Play из IC-10, переход на Core, сохранения и бой вне задачи. Ветка и PR в dev с GitHub Codex review, без merge.
Критерии: на устройстве после каждого касания Home → Store → Squad → Home выделена одна вкладка и видна соответствующая панель. Одно касание Play вызывает один переход в RoadScene. Ввод мышью в Editor также работает. После отключения и повторного создания UIDocument каждая кнопка по-прежнему вызывает действие ровно один раз.

## Preflight

D:/Work/Projects/IdleCampaign. До и после fetch dev, origin/dev и сервер 82f1ca2eeb5e041e1576c2aa12858b8bff94819a. Индекс пуст, до работ только три изменённых и три новых UserSettings, исключить и сверить SHA-256. Планов IC-04 нет. Проверены AGENTS, WORKFLOW, PROJECT, project-engineering, idle-workflow, idle-git, work/README, docs/backlog-workflow и журналы на базе. IC-03 → IC-02 → IC-01 в Done. IC-06 также требует IC-05, уже Done. Пробный push ветки успешен.
Unity 6000.7.1f1 (d6f3d73be958) в рабочей копии и HEAD. Оркестратор владеет Editor и сборкой, QA — проверкой Android. Отчёты в %LOCALAPPDATA%/Temp/Idle-IC04-82f1ca2, отдельные тестовые данные. Python 3.12.10.

## Решение до кода

Оркестратор принял решение developer. В StartMenuScene ввод поступает в UI Toolkit, вкладками управляет TabbedMenuController, Play вызывает ISceneLoadService.LoadLevelScene. Input System 6.7.0 уже установлен. Включить только его, убрать из RoadScene отдельный EventSystem со StandaloneInputModule, поскольку загрузочная панель не принимает ввод. Устаревший Input Manager не нужен игровым скриптам. В OnEnable и Update сравнивать текущий корень документа с привязанным, при замене или отключении снимать старые подписки и подключать кнопки нового дерева. OnEnable одного контроллера недостаточно, если отключают только UIDocument. API загрузки, данные и поведение Play сохраняются.

## Шаги

- [x] P1 | Оркестратор, developer и QA сверяют путь ввода и среду | Принято решение, определены сценарии и выборка | См. решение до кода, D1 и P1 в проверках.
- [x] P2 | Developer после P1 меняет ввод и добавляет регрессию, оркестратор проверяет сборку | Одна система, привязка после пересоздания, результаты PlayMode и Android | R1 4/4, APK и каталог собраны, приёмка ввода в P4.
- [x] P3 | Независимый code_reviewer после статической проверки P2 проверяет состав и поведение | Замечания проверены на версии поставки | Проверены 5/5 SHA-256 R1, замечаний нет.
- [x] P4 | QA после P3 принимает сценарии | Подтверждены критерии карточки на проверенной версии | 3/3 на R1, QA и независимая визуальная проверка, см. P4.
- [x] P5 | Оркестратор после приёмки проверяет состав, коммитит и публикует PR | Подтверждены head, база, статусы и GitHub Codex review | PR №10 готов, GitHub Codex завершил ревью без замечаний.

## Решения

- D1 | агент | Input System, удаление неиспользуемого EventSystem и привязка к текущему дереву документа | Разбор потребителей, нет зависимостей от объекта дороги, UIDocument может меняться отдельно | сообщено

- D2 | пользователь | Принять проверку касаний на эмуляторе вместо телефона для IC-04 | Нет подключённого телефона, владелец разрешил установить в изолированную папку эмулятор и Android 15, принял Android SDK License Agreement | сообщено

## Вопросы и находки

## Изменения плана

P3 начат на готовом diff после проверки компилятором. Дорогие запуски Unity из P2 продолжаются в изоляции. Приёмка P4 зависит от P2 и P3. По D2 реальное устройство заменено отдельным эмулятором для IC-04.

## Проверки

P1. По списку моделей запущены раздельно developer и qa_engineer на gpt-6.2-sol high, fork_turns=none. Штатный анализ Unity и подготовка сценариев. Git diff --check и проверка индекса без ошибок. Установка Unity и AndroidPlayer доступна. ADB не видит телефона. Для изоляции скопированы 1940 отслеживаемых входов, без UserSettings. План выборки — три RoadRunTests, регрессия на повторное создание UIDocument, мышь через Input System, касания Home → Store → Squad → Home → Play и проверка перехода. Точные имена до запуска сохранить отдельно.

P2. Продолжение developer на той же модели. Проверены Roslyn Unity 6000.7.1f1 для UI без ENABLE_LEGACY_INPUT_MANAGER и тестового файла с DLL Unity/NUnit, код 0. Git diff --check прошёл. Единственная правка PlayerSettings — activeInputHandler 2 → 1. В сцене удалены только четыре документа YAML одного объекта. Три старых и один новый тест класса IdleCampaign.Tests.PlayMode.RoadRunTests — BootStartsMarchWithDefaultRandom, FailedRollMovesRoadWithoutSpawning, SuccessfulRollKillsEnemyAndResumesMovement, MenuButtonsRebindAfterDocumentRecreation. Отдельных EditMode тестов игры нет.
P3. Новый изолированный code_reviewer, gpt-6.2-sol high, fork_turns=none, штатное ревью пяти файлов R1 с SHA-256. Продолжение qa_engineer на прежних параметрах для изолированного эмулятора.

P2. На Windows 11 изолированный импорт 6000.7.1f1 с -batchmode -buildTarget Android -quit завершился кодом 0. Сообщение PostProcessAssembly об обрыве запроса в процессе компиляции не привело к ошибке сборки. Предупреждения об исходных версиях сериализации известны по N-002. Снимок R1 перед запуском совпал с 1940/1940 исходниками. Для проверок в снимке использованы только дополнительные Editor-скрипты IC-03 с заменой пути временной папки. Сверены шесть исходных UserSettings.
P2. Unity -batchmode -buildTarget Android -runTests -testPlatform PlayMode -testFilter IdleCampaign.Tests.PlayMode.RoadRunTests, early.log, early.xml, early-expected.txt. Код 0, платформа PlayMode, запуск 17:22:53–17:24:19 UTC, ровно 4/4 по именам, без пропусков. При перепривязке проверены старые кнопки, вкладки и по одному вызову Play после выключения/включения документа и его замены на том же объекте. Три реальных перехода от Boot в соседних тестах, движение после гибели врага со скоростью 29,882. Панельные события не заменяют системный ввод. Валидатор плана прошёл, 69/69 имён Python unittest совпали, agent-tests.log.
P3. Независимое ревью R1 сверило все пять SHA-256, подписки, границы теста, пакет Input System, отсутствие игрового потребителя старого EventSystem и соседний маршрут. Дефектов не выявлено. Проверка штатного ввода остаётся в P2 и P4.

P2. Unity -batchmode -buildTarget Android -quit -executeMethod IC03Build.Run, build.log. Первый Boot, ARM64 IL2CPP, 0 ошибок, 4 предупреждения, без предупреждения Both. Параметр Preferences восстановлен. Каталог содержит StartMenuScene, RoadScene, DogPBR, DogPolyart и 6 бандлов. IdleCampaign.apk 45 535 396 байт, SHA-256 76CFAAA9C06D57B8CDF4550E3346E9B7ECE42055D70EF095C8709495C7293216. После сборки в снимке изменились редакторские SceneTemplateSettings.json и пустые коллекции отключённого MultiplayerManager.asset. В рабочей копии изменений этих файлов нет. Хеши пяти файлов совпадают с ревью, R1.sha256 имеет SHA-256 D366BF409B6A6B47DA224477A0E8325E914F7B971946EBFDE52EDEAD2E94F7D5.
P4. После ревью продолжено поручение QA с той же моделью. Backlog.md 1.55.3 перевёл IC-04 в Review, связи перечитаны. QA подтвердил XML, SHA-256, отсутствие прежней установки и установку APK. Первый вызов NativeSmoke.Run после тестов вышел с кодом 0 при занятой ArtifactDB, событий нет, native.log исключён. Повторный вызов после выхода из сборки пишет mouse.log.

P4. На R1 повторный NativeSmoke.Run в Editor с виртуальной мышью Input System и временной политикой фокуса для batchmode. В mouse.log код 0 и PASS, 4 нажатия, отпускания и ClickEvent, по одному StartMenuScene и RoadScene, на каждом шаге одна панель и выделенная вкладка. Панель загрузки скрыта, DogPBR и DogPolyart на NavMesh. Настройки проверки восстановлены.
P4. QA подтвердил 3/3 на Android 15 API 35, отдельный AVD Pixel 4, 1080×2280 при 440 dpi, трансляция ARM64, OpenGL ES 3.1. Физический телефон по D2 не проверяли. Холодный старт превысил ожидание am start -W, Fully drawn через 49,928 с, PID 3998. В android/acceptance-taps.log первая попытка Store при разрыве ADB не доставлена, исходное состояние сверено повторным кадром. Затем по одному adb shell input tap на Store, Squad, Home и Play. На кадрах 01–04 один выбранный фон и одна панель, начальный и повторный Home идентичны. На 05 и 06 дорога, движение и нет панели загрузки. В acceptance-app.log не обнаружены ошибки Unity, Addressables и NavMesh. В Release точное число загрузок напрямую не логируется, однократность дополнительно подтверждена в mouse.log и тестом со счётчиком. Проба 2 в реальном маршруте IC-04 охватывает возврат Home через Squad.
P4. Отдельно запущен ux_ui_designer, gpt-6.2-sol high, fork_turns=none, штатная проверка сопоставимых кадров R1. Состояния вкладок и переход приняты. Сохраняется известное перекрытие подписей N-001, исходные UXML и USS совпадают с базой.

P4. Строка системного журнала об ANR при холодном старте относится к Google Play Services. Данные am_anr и am_crash не содержат IdleCampaign. В карточке отмечены три критерия, статус Review. Сверены IC-01–03, IC-06, IC-45, IC-47 и IC-59.

P5. [PR №10](https://github.com/IKaRus8/IdleCampaign/pull/10) открыт из codex/ic-04-android-input в dev. При проверке head 906b051af6384dbe84a9d826b4fba979a1716178, база 82f1ca2eeb5e041e1576c2aa12858b8bff94819a, восемь путей, конфликтов нет. [GitHub Codex review](https://github.com/IKaRus8/IdleCampaign/pull/10#issuecomment-8230193437) завершено на 906b051 без замечаний. В обсуждениях строк, статусах коммита и GitHub Actions записей нет. После ревью добавлена только эта запись о доставке в work/PLAN.md, состав R1 и сценарии не изменились. Результаты ревью и QA применимы.

## Передача

[PR №10](https://github.com/IKaRus8/IdleCampaign/pull/10) готов к решению владельца. IC-04 остаётся в Review, план активен до отдельного разрешения на merge. Оркестратор проверяет итоговый head после записи плана. Локальные APK, отчёты и кадры хранятся в %LOCALAPPDATA%/Temp/Idle-IC04-82f1ca2, сводка QA в android/acceptance-summary.md. Эмулятор выключен.
