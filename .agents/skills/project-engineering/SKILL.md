---
name: project-engineering
description: Работа с требованиями, кодом, инструкциями, ревью и приёмкой IdleCampaign. Применяй при подготовке и проверке изменений в этом репозитории.
---

# Инженерная работа в IdleCampaign

Прочти [AGENTS.md](../../../AGENTS.md), [маршруты](../../../.codex/agent-system/WORKFLOW.md), [карту процесса](../../../.codex/agent-system/PROJECT.md) и своё поручение. Открой навык роли из профиля. Команды выполняй в корне проверяемой рабочей копии.

## Карта проекта

В [прототипе](../../../PROJECT.md) отряд автоматически движется по коридору и сражается с врагами. Для новых требований используй поручение, принятые спецификации и [карточки IC](../../../docs/backlog-workflow.md). [Архитектура](../../../ARCHITECTURE.md) описывает целевые границы. На `d7cf69b` пакет Core из WordArena отсутствует, а `GameLogic.asmdef` ещё ссылается на `UI` по GUID. Перед правкой сверь связи с текущей веткой, сценами и кодом.

| Область | Штатный путь и владелец |
| --- | --- |
| Старт | `Assets/Scenes/Boot.unity` → `StartSceneController.Start` → `ISceneLoadService.LoadMenuScene` → ключ `StartMenuScene`. В `Assets/Resources/ProjectContext.prefab` подключён `ProjectInstaller`, который связывает сервисы загрузки и создаёт `AddressablesManager`. |
| Меню | `Assets/Scripts/UI/UIDocuments/BootUIDocument.uxml` и `UI/UIStyle/TabbedMenu.uss`. В `StartMenuScene` обработчик `MainMenuController` по нажатию `PlayButton` вызывает `LoadLevelScene`. Сервис в `UI/Services/SceneLoadService.cs` запрашивает `RoadScene` через Addressables. Вкладками управляет `TabbedMenuController`. |
| Сцена игры | `DI/Installers/RoadSceneMainInstaller.cs` собирает зависимости сцены через Zenject. `InitGameSceneController` ждёт инициализации `SceneLoader` через UniTask. Ключ `DogPBR` даёт объект игрока, его принимает `SquadUnitsProvider`. |
| Дорога и враги | `GameLogic/Controllers/RoadController.cs` отслеживает контакт с игроком. `SegmentContainer` переносит сегмент, перестраивает NavMesh и обновляет `EdgeSegmentPos`. Подписчик UniRx `EnemyManager` вызывает `EnemySpawner`. При успешной случайной проверке тот обращается к `EnemyFactory`. Фабрика ищет точку на NavMesh для `DogPolyart`. Список групп принадлежит `EnemySquadsProvider`. |
| Бой | `PlayerSquadController` и `EnemySquadsController` в FixedUpdate вызывают `SquadUnitsStateManager` и `SquadEnemyStateManager`. Состояния в `GameLogic/State` и `GameLogic/StateEnemy`, радиусы в `GameInfoModels/UnitOptions.cs` и `EnemyOptions.cs`. Здоровье и смерть принадлежат `Models/Unit.cs` и `Models/Enemy.cs`. |

Короткие пути к C# и UI даны от `Assets/Scripts`. Проверь границы сборок по `.asmdef`, включая ссылки через GUID, и срок жизни привязок Zenject. Сверяй ключи с `Assets/AddressableAssetsData/AssetGroups`, версии пакетов с `Packages/manifest.json` и `Packages/packages-lock.json`. Сохраняй GUID. Создавай и переноси ассеты вместе с их `.meta` средствами Unity. Не включай постороннюю пересериализацию, Library, Temp, Logs и локальные настройки в доставку.

## Подготовка и версия

```powershell
git rev-parse --show-toplevel
git rev-parse HEAD
git status --porcelain=v2 --branch --untracked-files=all
git remote
git diff --check
git diff --cached --check
```

Для изменений без коммита укажи базу, перечень проверенных файлов и, когда требуется точное сравнение, их SHA-256 через `Get-FileHash -LiteralPath <файл>`. Сверь новые файлы отдельно от вывода diff. Изменения Git выполняет оркестратор.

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

На `d7cf69b` в HEAD и рабочей копии указана Unity 6000.7.1f1. Не откатывай миграцию и не запускай автоматическое обновление по аналогии с другой веткой. В отслеживаемых `Assets/Scripts` на этой ревизии поиск игровых NUnit-тестов не дал совпадений. Код 1 у поиска без совпадений означает пустую выборку. Тестовые примеры Zenject в `Assets/Plugins` не покрывают поведение игры.

Для изменения игры проверь компиляцию и затронутые сборки. Проведи релевантные EditMode и PlayMode тесты при их наличии. Для нового поведения добавь проверку по принятому решению. У Unity один владелец на checkout. При открытом Editor согласуй проверку в нём, не удаляй файл блокировки. Для свободной копии пример запуска через PowerShell 7 приведён ниже. Перед запуском задай `$env:UNITY_EDITOR` путём к подходящему Unity.exe и `$filter` именем существующего теста из Test Runner. Для PlayMode замени значение `$platform`.

```powershell
$platform = 'EditMode'
if (!$filter -or !$env:UNITY_EDITOR) { throw 'Укажи редактор и тест' }
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$xml = Join-Path $out.FullName "$platform.xml"
$log = Join-Path $out.FullName "$platform.log"
& $env:UNITY_EDITOR -batchmode -projectPath $PWD.Path -runTests -testPlatform $platform -testFilter $filter -testResults $xml -logFile $log | Out-Host
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $xml)) { throw "Проверь $log" }
([xml](Get-Content -LiteralPath $xml -Raw)).SelectNodes('//test-case') | Select-Object fullname,result
```

Сопоставь XML с ожидаемыми полными именами, количеством и результатом каждого случая. Пустой отчёт или пропуск не закрывает проверку. Учитывай ошибки компиляции и исключения в журнале. Приложи пути к свежим XML и логу. Используй отдельные тестовые данные, не трогай пользовательские сохранения.

Для проверки игрового пути открой в Editor `Assets/Scenes/Boot.unity` и войди в Play Mode. В `ProjectSettings/EditorBuildSettings.asset` на `d7cf69b` список сцен пуст, поэтому проверку в Editor и запуск сборки учитывай отдельно.

1. Дождись меню. Проверь переключение Home → Squad → Home. На каждом шаге должна быть одна выбранная вкладка и одна видимая панель. Нажми Play штатным вводом. Различай физическое устройство, виртуальный ввод через Input System и отправку события панели UI Toolkit.
2. Дождись загрузки RoadScene, появления игрока и скрытия панели загрузки. Проверь движение, смену сегментов и отсутствие ошибок Addressables и NavMesh.
3. Для правок боя проверь появление противника, сближение, атаку, урон, смерть и продолжение движения. Зафиксируй фактическую встречу. Пропуск случайного появления сам по себе не подтверждает неисправность.
4. Зафиксируй версию, среду, действительные результаты и ограничения. Для UI приложи сопоставимые кадры. По завершении проверь diff и сообщи о любых побочных изменениях.
