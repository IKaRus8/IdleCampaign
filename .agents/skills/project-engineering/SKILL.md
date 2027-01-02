---
name: project-engineering
description: Работа с требованиями, кодом, инструкциями, ревью и приёмкой IdleCampaign. Применяй при подготовке и проверке изменений в этом репозитории.
---

# Инженерная работа в IdleCampaign

Прочти [AGENTS.md](../../../AGENTS.md), [маршруты](../../../.codex/agent-system/WORKFLOW.md), [карту процесса](../../../.codex/agent-system/PROJECT.md) и своё поручение. Открой навык роли из профиля. Команды выполняй в корне проверяемой рабочей копии.

## Карта проекта

В [прототипе](../../../PROJECT.md) отряд автоматически движется по коридору и сражается с врагами. Для новых требований используй поручение, принятые спецификации и [карточки IC](../../../docs/backlog-workflow.md). [Архитектура](../../../ARCHITECTURE.md) описывает целевые границы. В `ca86905` пакет Core из WordArena отсутствует, а `GameLogic.asmdef` ссылается на `UI` по GUID. Перед правкой сверь связи с текущей веткой, сценами и кодом. Применяй направление миграции в пределах поручения, сверяй фактический состав пакетов по манифесту и lock-файлу.

| Область | Штатный путь и владелец |
| --- | --- |
| Старт | `Assets/Scenes/Boot.unity` → `StartSceneController.Start` → `ISceneLoadService.LoadMenuScene` → ключ `StartMenuScene`. В `Assets/Resources/ProjectContext.prefab` подключён `ProjectInstaller`, который связывает сервисы загрузки и создаёт `AddressablesManager`. |
| Меню | `Assets/Scripts/UI/UIDocuments/BootUIDocument.uxml` и `UI/UIStyle/TabbedMenu.uss`. В `StartMenuScene` обработчик `MainMenuController` по нажатию `PlayButton` вызывает `LoadLevelScene`. Сервис в `UI/Services/SceneLoadService.cs` запрашивает `RoadScene` через Addressables. Вкладками управляет `TabbedMenuController`. |
| Сцена игры | `DI/Installers/RoadSceneMainInstaller.cs` собирает зависимости сцены через Zenject. `InitGameSceneController` ждёт инициализации `SceneLoader` через UniTask. Ключ `DogPBR` даёт объект игрока, его принимает `SquadUnitsProvider`. |
| Дорога и враги | `GameLogic/Controllers/RoadController.cs` отслеживает контакт с игроком. `SegmentContainer` переносит сегмент, перестраивает NavMesh и обновляет `EdgeSegmentPos`. Подписчик UniRx `EnemyManager` вызывает `EnemySpawner`. При успешной случайной проверке тот обращается к `EnemyFactory`. Фабрика ищет точку на NavMesh для `DogPolyart`. Список групп принадлежит `EnemySquadsProvider`. |
| Бой | `PlayerSquadController` и `EnemySquadsController` в `FixedUpdate` вызывают машины состояний в `GameLogic/State` и `GameLogic/StateEnemy`. `RoadCombatOptions` читает радиусы из снимка `RunSession`. Здоровьем и гибелью владеет `Combat.Fighter`, удар подтверждает `TryAttack`. [Контракт боя](../../../ARCHITECTURE.md#удар-и-отображение). |

Короткие пути к C# и UI даны от `Assets/Scripts`. Проверь границы сборок по `.asmdef`, включая ссылки через GUID, и срок жизни привязок Zenject. Сверяй ключи с `Assets/AddressableAssetsData/AssetGroups`, версии пакетов с `Packages/manifest.json` и `Packages/packages-lock.json`. Сохраняй GUID. Создавай и переноси ассеты вместе с их `.meta` средствами Unity. Не включай постороннюю пересериализацию, Library, Temp, Logs и локальные настройки в доставку.

## Границы кода Unity

- Начни с реального вызова и владельца. Владелец проверяет вход, меняет состояние и возвращает подтверждённый результат. Потребители используют штатную операцию и доступное представление состояния. Сверь влияние на ближайших потребителей. Дублирование правила, ручная синхронизация и обход общей операции требуют исправления при подтверждённом нарушении.
- Для Zenject сверь владельца привязок, момент создания, срок жизни и освобождение. Держи инсталлер декларативным, включая тела отложенных делегатов. Готовность и ошибки обрабатывает владелец операции. Для UniTask и UniRx проверь отмену, повторный вход, освобождение и отсутствие поздних вызовов после уничтожения владельца.
- Для новых и изменяемых конфигов проследи путь от авторского ассета через разрешение ссылок и проверку полей к модели, которую получает потребитель. Держи Unity-объект на стороне загрузки, передавай данные неизменяемой моделью там, где это предусмотрено согласованным контрактом. Сверь время жизни модели и дескриптора Addressables, включая ошибку загрузки. Для сохранений проверь прежний формат, чтение и порядок записи, частичный отказ, повтор и восстановление. Объём миграции определяет утверждённое решение.
- В UI Toolkit вывод обновляй из состояния владельца. Штатный ввод передавай к публичной операции через обработчик или презентер, когда такой слой предусмотрен решением. Проверь подписки и ввод при отключении, повторной привязке и отмене в той же сцене. При новой публичной границе зафиксируй гарантии вызова и отказа. Editor-код держи в сборке редактора.

## Подготовка и версия

```powershell
git rev-parse --show-toplevel
git rev-parse HEAD
git status --porcelain=v2 --branch --untracked-files=all
git remote
git diff --check
git diff --cached --check
```

Для изменений без коммита укажи базу, перечень проверенных файлов и, когда требуется точное сравнение, их SHA-256 через `Get-FileHash -LiteralPath <файл>`. Сверь новые файлы отдельно от вывода diff. Изменения Git выполняет оркестратор по [навыку доставки](../idle-git/SKILL.md). Делегат сверяет границы проверяемой версии и передаёт результат через оркестратора.

## Проверка агентской системы

Из корня репозитория в PowerShell используй Git и Python 3.11+ со стандартной библиотекой. После изменения правил, профилей, навыков, шаблонов или рабочих записей проверь комплект. После изменения валидатора прогони тесты на временных данных.

```powershell
python --version
python -B tools/validate_agent_system.py
python -B -m unittest discover -s tools -p test_agent_system.py -v
```

Входы из поставки вызывают те же проверки. При изменении точек входа сверь результаты обеих пар команд.

```powershell
python -B .codex/validate_agent_system.py
python -B .codex/test_agent_system.py -v
```

По умолчанию валидатор допускает отсутствие активного плана. При наличии плана проверяет и его. Обе команды `validate_agent_system.py` принимают один режим за запуск.

- `--require-plan` требует активный план и ссылку. Применяй перед реализацией, после обновления состояния и перед коммитом или публикацией с активным планом.
- `--close-plan` проверяет готовность, доказательства, уведомления и передачу вопросов и находок. Для передачи сверь запись в соответствующем журнале и ссылку из плана.
- `--closed-plan` сверяет готовый снимок в `HEAD^` с [закрывающим коммитом](../../../.codex/agent-system/WORKFLOW.md#закрытие-плана-и-передача-записей) в `HEAD`. Эти проверки сами не меняют файлы или историю.

Сразу после команды проверь `$LASTEXITCODE`. Для валидатора 0 означает успех, 1 — обнаруженные проблемы, 2 — ошибку аргументов. Для тестов ожидай 0 и `OK` без пропусков. Сверь имена и число случаев с `tools/test_agent_system.py`. Выбери [поведенческую пробу](../../../.codex/agent-system/scenarios.md) и укажи режим. Отдельно подтверди реальный запуск роли по истории действий.

## Проверка продукта

Сначала выполни чтение из корня в PowerShell. Версия в рабочей копии определяет редактор для текущих файлов.

```powershell
Get-Content -LiteralPath ProjectSettings/ProjectVersion.txt
git show HEAD:ProjectSettings/ProjectVersion.txt
git status --short -- Assets/Scripts Packages ProjectSettings
git grep -n -E 'NUnit.Framework|\[(UnityTest|Test|TestCase)' -- 'Assets/Scripts/*.cs'
```

На `ca86905` в HEAD и рабочей копии указана Unity 6000.7.1f1. Не откатывай миграцию и не запускай автоматическое обновление по аналогии с другой веткой. В отслеживаемых `Assets/Scripts` на этой ревизии поиск игровых NUnit-тестов не дал совпадений. Код 1 у поиска без совпадений означает пустую выборку. Тестовые примеры Zenject в `Assets/Plugins` не покрывают поведение игры.

### Быстрые проверки Unity

Выбери проверки по [правилу ранней стадии](../../../.codex/agent-system/WORKFLOW.md#ранняя-стадия-разработки). По diff сверь парные `.meta` затронутых ассетов. Когда требуется прогон Unity, совмести подтверждение компиляции и импорта затронутых ассетов с целевыми проверками. Выбирай EditMode для правил и сервисов, PlayMode или штатный проход для сцен, ресурсов, кадров и ввода. Добавляй целевой NUnit-случай по принятому решению, когда он нужен для прямого критерия или конкретного риска регрессии. Проверяй результат у потребителя и используй реальные реализации там, где подмена может скрыть сбой.

Собери связанные правки и проверки до прогона. Используй checkout задачи и его кэш Unity. Отдельную копию или прогрев используй, когда они нужны для конкретной проверки или изоляции.

На время запуска оркестратор назначает одного владельца Unity на checkout. Он ведёт импорт, прогон и диагностику до результата. К уже открытому Editor подключайся напрямую по согласованию с его владельцем. Любой новый запуск, в том числе из скрипта, проводи через пользовательскую обёртку `unity-editor-gate.ps1` или штатную интеграцию с `unity_editor_gate.py`. Для обёртки используй PowerShell с загруженным профилем пользователя и доступом к командным строкам процессов Windows. Сохраняй файл блокировки и журналы действующих процессов. На время прогона сохрани состав файлов, сверь `git status` до и после. Подготовь отдельные фикстуры и временные данные. Если возможна запись прогресса, заранее подтверди изолированный путь. Подготавливай условия штатными методами или тестовыми подменами. Запрещены изменения игры, публичных API, флаги и обходные ветки ради тестов или CLI.

### Выборка и отчёт Unity

До прогона определи полные имена и число ожидаемых NUnit-случаев, включая параметры, и запиши их отдельно от отчёта. Используй Test Runner либо ранее проверенную выборку после сверки добавленных, удалённых и переименованных случаев. В открытом Editor запусти выбранные случаи через Test Runner и сохрани свежий результат. Для нового запуска выполни пример из корня checkout задачи. Заранее задай `$env:UNITY_EDITOR` абсолютным путём к Unity.exe версии из `ProjectSettings/ProjectVersion.txt`, `$filter` фильтром существующих тестов и `$expectedTests` массивом точных полных имён выбранных случаев. Для прогона PlayMode замени `$platform`.

```powershell
$project = (Resolve-Path -LiteralPath '.').Path
$platform = 'EditMode'
if (!$filter -or !$env:UNITY_EDITOR -or !$expectedTests) { throw 'Укажи редактор, фильтр и ожидаемые случаи' }
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$xml = Join-Path $out.FullName "$platform.xml"
$log = Join-Path $out.FullName "$platform.log"
$expectedTests | Set-Content -LiteralPath (Join-Path $out.FullName 'expected.txt') -Encoding utf8
$startedAt = [DateTime]::UtcNow
& "$HOME/.codex/tools/unity-editor-gate/unity-editor-gate.ps1" run --project $project '--' $env:UNITY_EDITOR -projectPath $project -batchmode -runTests -testPlatform $platform -testFilter $filter -testResults $xml -logFile $log | Out-Host
$unityExit = $LASTEXITCODE
if (!(Test-Path -LiteralPath $xml)) { throw "Unity exit $unityExit. Отчёт отсутствует. Журнал $log" }
$report = [xml](Get-Content -LiteralPath $xml -Raw)
$cases = @($report.SelectNodes('/test-run//test-case'))
$actual = @($cases | ForEach-Object { $_.GetAttribute('fullname') })
$expected = @($expectedTests | Sort-Object -CaseSensitive -Unique)
$unmatched = @(Compare-Object -ReferenceObject $expected -DifferenceObject $actual -CaseSensitive)
$platforms = @($report.SelectNodes('/test-run//test-suite/properties/property[@name="platform"]') |
    ForEach-Object { $_.GetAttribute('value') } | Sort-Object -CaseSensitive -Unique)
$notPassed = @($report.SelectNodes('/test-run[not(@result="Passed")] | /test-run//test-suite[not(@result="Passed")] | /test-run//test-case[not(@result="Passed")]'))
$cases | Select-Object fullname,result
$unmatched | Format-Table
if ($unityExit -ne 0 -or (Get-Item -LiteralPath $xml).LastWriteTimeUtc -lt $startedAt -or
    $expected.Count -ne @($expectedTests).Count -or $cases.Count -ne $expected.Count -or
    $platforms.Count -ne 1 -or $platforms[0] -cne $platform -or $unmatched.Count -or $notPassed.Count) {
    throw "Unity exit $unityExit. Сверь отчёт $xml и журнал $log"
}
```

Сопоставь XML с ожидаемой платформой и временем запуска, сверь полные имена (без дублей), счётчики `test-run` и результат каждого случая. Если XML содержит время старта, оно должно соответствовать текущему запуску с учётом точности записи Unity. Пустой отчёт или пропуск оставляет соответствующий критерий открытым даже при коде выхода 0. При расхождении проверь обнаружение тестов, фильтр, ошибки компиляции и исключения в логе. Верни checkout, ревизию и состав незакоммиченных правок, версию Unity, команду или сценарий, код выхода, точную выборку, фактические числа и ограничения, пути к свежим XML и журналу.

Когда критерий требует проверки игрового пути, открой в Editor `Assets/Scenes/Boot.unity` и войди в Play Mode. Пройди через штатный вход до затронутого результата. В `ProjectSettings/EditorBuildSettings.asset` на `ca86905` включена `Assets/Scenes/Boot.unity`. Проверяй сборку отдельно, если критерий зависит от профиля сборки, зависимостей или поведения на целевом устройстве.

1. Дождись меню. Для правок вкладок проверь Home → Squad → Home. На каждом шаге должна быть одна выбранная вкладка и одна видимая панель. Если проверка продолжается на дороге, нажми Play штатным вводом. Различай физическое устройство, виртуальный ввод через Input System и отправку события панели UI Toolkit.
2. Дождись загрузки RoadScene, появления игрока и скрытия панели загрузки. Проверь затронутое поведение на дороге и ошибки, связанные с ним.
3. Для правок боя проверь появление противника, сближение, атаку, урон, смерть и продолжение движения. Зафиксируй фактическую встречу. Пропуск случайного появления сам по себе не подтверждает неисправность.
4. Зафиксируй версию, среду, действительные результаты и ограничения. Для UI приложи сопоставимые кадры. По завершении проверь diff и сообщи о любых побочных изменениях.
